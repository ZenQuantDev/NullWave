using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Helpers;
using Serilog;

namespace NullWave.Services.Security;

public class KeyStoreService
{
    private readonly string _storePath;
    private readonly byte[]? _encryptionKey;
    private readonly ISecretProtector? _activeProtector;
    private readonly ISecretProtector? _legacyProtector;
    private SecretServiceProtector? _secretServiceProtector;
    private readonly object _lock = new();
    private Dictionary<string, string>? _cache;
    public bool WasRecovered { get; private set; }
    public bool UsedFallback { get; private set; } // K2: Track if we fell back to legacy
    public bool UsesWeakerFallback => UsedFallback || _storedWithFallbackProtection || _activeProtector?.Id == 1;
    public bool SecretServiceClearFailed { get; private set; }
    /// <summary>True when the keys on disk can't be read now (their key store is missing, locked or does not answer); the file is left as it is.</summary>
    public bool IsProtectorMissing { get { Current(); return _protectorMissing; } }
    private bool _protectorMissing;
    /// <summary>True when new secrets reach disk under an OS secret store (DPAPI, Secret Service).</summary>
    public bool PersistsSecurely => _activeProtector is { Id: not LegacyProtectorId } && !UsedFallback;
    /// <summary>True when some secrets of this session live only in memory (no OS secret store, P6).</summary>
    public bool IsSessionOnly { get; private set; }
    private const byte LegacyProtectorId = 1;
    private Dictionary<string, string> _diskKeys = new();
    private bool _warnedSessionOnly;
    private bool _quarantineFailed;
    private string? _readOnlyReason;
    private bool _storedWithFallbackProtection;

    public KeyStoreService(string storePath)
    {
        _storePath = storePath;
        Directory.CreateDirectory(Path.GetDirectoryName(_storePath)!);
        MigrateLegacyIfNeeded();

        _encryptionKey = LegacyDerivedProtector.DeriveKey();

        if (OperatingSystem.IsWindows())
        {
            var dpapi = new DpapiProtector();
            _activeProtector = dpapi.IsAvailable ? dpapi : new LegacyDerivedProtector();
        }
        else if (OperatingSystem.IsLinux())
        {
            var secretService = new SecretServiceProtector(storePath: storePath);
            _secretServiceProtector = secretService;
            _activeProtector = secretService.IsAvailable ? secretService : new LegacyDerivedProtector();
        }
        else
        {
            _activeProtector = new LegacyDerivedProtector();
        }
        _legacyProtector = new LegacyDerivedProtector();
        Initialize();
    }

    internal KeyStoreService(string storePath, byte[] encryptionKey)
    {
        _storePath = storePath;
        _encryptionKey = encryptionKey;
        _activeProtector = new AesGcmProtector(2, "test", encryptionKey); // stands in for an OS store
        _legacyProtector = _activeProtector;
        Directory.CreateDirectory(Path.GetDirectoryName(_storePath)!);
        Initialize();
    }

    internal KeyStoreService(
        string storePath,
        byte[] legacyKey,
        ISecretProtector active,
        SecretServiceProtector? secretServiceProtector = null)
    {
        _storePath = storePath;
        _encryptionKey = legacyKey;
        _activeProtector = active;
        _secretServiceProtector = secretServiceProtector;
        _legacyProtector = new AesGcmProtector(1, "legacy", legacyKey);
        Directory.CreateDirectory(Path.GetDirectoryName(_storePath)!);
        Initialize();
    }

    private void Initialize()
    {
        var migratedNow = MigrateV1ToV2IfNeeded();
        lock (_lock)
        {
            LoadLocked();
            ReencryptLegacyIfPossible();
        }

        if (!migratedNow && !WasRecovered && _readOnlyReason == null)
        {
            var bak = _storePath + ".v1.bak";
            try
            {
                if (File.Exists(bak)) File.Delete(bak);
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "[KeyStoreService] Could not remove v1 backup");
            }
        }
    }

    // Keys written with the machine-derived fallback move into the OS store as soon as one is available. The same for a folder
    // whose file still uses the keyring key of the normal data folder.
    private void ReencryptLegacyIfPossible()
    {
        var needsOwnKey = _activeProtector is SecretServiceProtector { NeedsOwnKey: true };
        if (!(_storedWithFallbackProtection || needsOwnKey) || !PersistsSecurely || _readOnlyReason != null ||
            _quarantineFailed || _cache is not { Count: > 0 }) return;
        try
        {
            WriteBlob(_cache, _activeProtector!, verify: true);
            _storedWithFallbackProtection = false;
            Log.Information("[KeyStoreService] Re-encrypted {Count} keys with this folder's own key in {P}",
                _cache.Count, _activeProtector!.Name);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[KeyStoreService] Could not re-encrypt the keys with {P}; they stay readable as before",
                _activeProtector!.Name);
        }
    }

    private bool MigrateV1ToV2IfNeeded()
    {
        if (!File.Exists(_storePath)) return false;
        try
        {
            var blob = File.ReadAllBytes(_storePath);
            
            if (HasHeader(blob))
            {
                Log.Debug("[KeyStoreService] Keystore already v2 format");
                return false;
            }

            Log.Information("[KeyStoreService] Detected v1 keystore, attempting migration to v2");
            var json = Encoding.UTF8.GetString(DecryptLegacy(blob));
            var keys = JsonSerializer.Deserialize<Dictionary<string, string>>(json);
            if (keys == null || keys.Count == 0)
            {
                Log.Warning("[KeyStoreService] v1 keystore was empty, skipping migration");
                return false;
            }

            if (_activeProtector != null)
            {
                byte[] newBlob;
                try { newBlob = Seal(Encoding.UTF8.GetBytes(json), _activeProtector, verify: true); }
                catch (Exception ex)
                {
                    Log.Warning(ex, "[KeyStoreService] v1->v2 round-trip failed; keeping v1 file untouched");
                    return false;
                }

                var tmp = _storePath + ".tmp";
                WriteSecure(tmp, newBlob); // K4 FIX
                
                var backup = _storePath + ".v1.bak";
                File.Copy(_storePath, backup, overwrite: true);
                File.Move(tmp, _storePath, overwrite: true);
                
                Log.Information("[KeyStoreService] Migrated {Count} keys from v1 to v2 format. Backup at {Backup}", keys.Count, backup);
                return true;
            }
            return false;
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[KeyStoreService] v1→v2 migration failed, will use v1 format");
            return false;
        }
    }

    private static bool HasHeader(byte[] blob) => blob.Length >= 6 && blob.AsSpan(0, 4).SequenceEqual("NWKS"u8);

    // File layout: "NWKS", format version 2, protector id, payload.
    private static byte[] Seal(byte[] json, ISecretProtector protector, bool verify)
    {
        var payload = protector.Protect(json);
        if (verify && !protector.Unprotect(payload).AsSpan().SequenceEqual(json))
            throw new CryptographicException("Round-trip mismatch");
        return [.. "NWKS"u8, 2, protector.Id, .. payload];
    }

    private void MigrateLegacyIfNeeded()
    {
        try
        {
            var legacy = Path.Combine(NullWavePaths.LegacyDataDir, "keys.enc");
            if (File.Exists(_storePath) || !File.Exists(legacy)) return;
            if (string.Equals(Path.GetFullPath(legacy), Path.GetFullPath(_storePath),
                StringComparison.OrdinalIgnoreCase)) return;

            File.Move(legacy, _storePath);
            Log.Information("Migrated keys.enc to {Path}", _storePath);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Legacy keys.enc migration failed; continuing without it");
        }
    }

    /// <summary>A copy of all stored keys (name to value). Changing the copy changes nothing on disk.</summary>
    public Dictionary<string, string> LoadKeys()
    {
        return new Dictionary<string, string>(Current());
    }

    // For reading. The dictionary is replaced, never changed in place, so once it is there no lock is needed: a write that waits
    // for the keyring (SaveKeyWithoutWaiting) must not hold up the window, which reads keys often.
    private Dictionary<string, string> Current()
    {
        if (Volatile.Read(ref _cache) is { } keys) return keys;
        lock (_lock) return LoadLocked();
    }

    private Dictionary<string, string> LoadLocked()
    {
        if (_cache != null) return _cache;
        var loaded = LoadFromDiskLocked();
        _diskKeys = new Dictionary<string, string>(loaded);
        return loaded;
    }

    private Dictionary<string, string> LoadFromDiskLocked()
    {
        if (!File.Exists(_storePath)) return _cache = new Dictionary<string, string>();

        try
        {
            var blob = File.ReadAllBytes(_storePath);
            string json;
            
            if (HasHeader(blob))
            {
                // K3 FIX: Reject newer format versions explicitly
                if (blob[4] != 2)
                {
                    _readOnlyReason = $"Keystore format v{blob[4]} was written by a newer NullWave. Left untouched.";
                    Log.Error("[KeyStoreService] {Reason}", _readOnlyReason);
                    return _cache = new Dictionary<string, string>();
                }

                var protectorId = blob[5];
                var protector = protectorId == _activeProtector?.Id ? _activeProtector :
                                protectorId == _legacyProtector?.Id ? _legacyProtector : null;
                
                if (protector == null)
                {
                    _readOnlyReason = $"Keystore was written by protector {protectorId}, which isn't available here. Left untouched.";
                    _protectorMissing = true;
                    Log.Error("[KeyStoreService] {Reason}", _readOnlyReason);
                    return _cache = new Dictionary<string, string>();
                }

                _storedWithFallbackProtection =
                    protectorId == _legacyProtector?.Id && protectorId != _activeProtector?.Id;
                var payload = new byte[blob.Length - 6];
                Array.Copy(blob, 6, payload, 0, payload.Length);
                var plaintext = protector.Unprotect(payload);
                json = Encoding.UTF8.GetString(plaintext);
            }
            else
            {
                _storedWithFallbackProtection = true;
                json = Encoding.UTF8.GetString(DecryptLegacy(blob));
            }

            return _cache = JsonSerializer.Deserialize<Dictionary<string, string>>(json) ?? new();
        }
        catch (Exception ex) when (ex is CryptographicException or JsonException or FormatException or ArgumentException)
        {
            Quarantine(ex);
            return _cache = new Dictionary<string, string>();
        }
        catch (Exception ex)
        {
            _readOnlyReason = $"Keystore could not be read right now ({ex.GetType().Name}). Left untouched.";
            _protectorMissing = true;
            Log.Error(ex, "[KeyStoreService] {Reason}", _readOnlyReason);
            return _cache = new Dictionary<string, string>();
        }
    }

    private void Quarantine(Exception ex)
    {
        try
        {
            var bad = $"{_storePath}.bad-{UtcTime.FileStamp()}";
            File.Move(_storePath, bad);
            WasRecovered = true;
            Log.Error(ex, "Keystore could not be read (corrupted, or the machine or user changed). " +
                          "Moved to {Path}. API keys must be entered again", bad);
        }
        catch (Exception moveEx)
        {
            _quarantineFailed = true;
            Log.Error(moveEx, "Keystore is unreadable and could not be moved aside; refusing to overwrite it");
        }
    }

    /// <summary>Stores or replaces one key and writes the encrypted file straight away.</summary>
    public void SaveKey(string name, string value)
    {
        lock (_lock)
        {
            var keys = new Dictionary<string, string>(LoadLocked()) { [name] = value };
            Persist(keys);
        }
    }

    /// <summary>
    /// Like <see cref="SaveKey"/>, but a Linux keyring is written in the background: it can wait 10 s and more for a password
    /// or a first set-up (KWallet), and the window must not hang for that. The key can be read back at once.
    /// </summary>
    internal Task SaveKeyWithoutWaiting(string name, string value)
    {
        if (_activeProtector is not SecretServiceProtector)
        {
            SaveKey(name, value);
            return Task.CompletedTask;
        }

        lock (_lock) _cache = new Dictionary<string, string>(LoadLocked()) { [name] = value };
        return Task.Run(() =>
        {
            try
            {
                lock (_lock)
                {
                    var keys = new Dictionary<string, string>(LoadLocked());
                    if (keys.GetValueOrDefault(name) == value) Persist(keys); // else deleted or replaced meanwhile
                }
            }
            catch (Exception ex) { Log.Error(ex, "[KeyStoreService] {Name} could not be stored and lasts only until NullWave closes", name); }
        });
    }

    /// <summary>Removes one key. Does nothing if it is not there.</summary>
    public void DeleteKey(string name)
    {
        lock (_lock)
        {
            var keys = new Dictionary<string, string>(LoadLocked());
            if (keys.Remove(name)) Persist(keys);
        }
    }

    /// <summary>Removes every key whose name starts with <paramref name="prefix"/>.</summary>
    public void DeleteKeys(string prefix)
    {
        lock (_lock)
        {
            var keys = new Dictionary<string, string>(LoadLocked());
            var doomed = keys.Keys.Where(k => k.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).ToList();
            if (doomed.Count == 0) return;
            doomed.ForEach(k => keys.Remove(k));
            Persist(keys);
        }
    }

    /// <summary>True when a key or password the user entered is stored (the app makes its pairing key itself).</summary>
    public bool HasUserKeys
    {
        get { return Current().Keys.Any(k => !k.StartsWith("Identity:", StringComparison.Ordinal)); }
    }

    /// <summary>The stored value, or null if there is none.</summary>
    public string? GetKey(string name)
    {
        return Current().TryGetValue(name, out var value) ? value : null;
    }

    /// <summary>Deletes the encrypted key file itself (and with it every key).</summary>
    public void DeleteAllKeys()
    {
        lock (_lock)
        {
            if (File.Exists(_storePath))
            {
                File.Delete(_storePath);
                Log.Warning("All API keys have been deleted");
            }

            var dir = Path.GetDirectoryName(_storePath);
            if (dir != null && Directory.Exists(dir))
            {
                var prefix = Path.GetFileName(_storePath);
                foreach (var file in Directory.GetFiles(dir, $"{prefix}.*"))
                {
                    if (file.EndsWith(".v1.bak", StringComparison.OrdinalIgnoreCase) ||
                        file.Contains(".bad-", StringComparison.OrdinalIgnoreCase) ||
                        file.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase))
                    {
                        try { File.Delete(file); } catch { }
                    }
                }
            }
            _cache = new Dictionary<string, string>();
            _diskKeys = new Dictionary<string, string>();
            IsSessionOnly = false;
            _readOnlyReason = null;
            _quarantineFailed = false; // the unreadable file is gone
            _protectorMissing = false;
            UsedFallback = false;
            _storedWithFallbackProtection = false;
            SecretServiceClearFailed = false;

            if (_secretServiceProtector != null)
            {
                try
                {
                    SecretServiceClearFailed = !_secretServiceProtector.ClearMasterKey();
                }
                catch (Exception ex)
                {
                    SecretServiceClearFailed = true;
                    Log.Error(ex, "[KeyStoreService] Local keys were deleted but Secret Service cleanup failed");
                }
            }
        }
    }

    private void Persist(Dictionary<string, string> keys)
    {
        if (_quarantineFailed)
            throw new IOException("Keystore is unreadable and could not be moved aside; refusing to overwrite it.");
        if (_readOnlyReason != null)
            throw new IOException(_readOnlyReason);

        if (_activeProtector is { Id: not LegacyProtectorId })
        {
            try
            {
                WriteBlob(keys, _activeProtector);
                UsedFallback = false;
                IsSessionOnly = false;
                _storedWithFallbackProtection = false;
                return;
            }
            catch (Exception ex)
            {
                // K2: the OS store failed (e.g. keyring locked). Fail closed, see below.
                Log.Warning(ex, "[KeyStoreService] {P} failed", _activeProtector.Name);
                UsedFallback = true;
            }
        }
        KeepInMemory(keys);
    }

    // P6: without an OS secret store, new secrets are never written with the guessable machine-derived key.
    // They live in memory for this session. Keys already on disk stay readable. Deleting one reaches a file that already uses
    // that key (or removes the file when nothing is left); a file under an OS store is never downgraded, so the delete is
    // refused with an error and the caller can say the key is still there.
    private void KeepInMemory(Dictionary<string, string> keys)
    {
        var disk = new Dictionary<string, string>();
        foreach (var (name, value) in _diskKeys)
            if (keys.ContainsKey(name)) disk[name] = value;

        if (disk.Count < _diskKeys.Count)
        {
            if (disk.Count == 0) File.Delete(_storePath);
            else if (_storedWithFallbackProtection || _activeProtector is { Id: LegacyProtectorId })
                WriteBlob(disk, _legacyProtector!);
            else
                throw new IOException("The system key store is not available, so the key could not be removed. Unlock it and try again.");
            _diskKeys = disk;
        }

        _cache = new Dictionary<string, string>(keys);
        IsSessionOnly = keys.Count != _diskKeys.Count ||
            keys.Any(kv => !_diskKeys.TryGetValue(kv.Key, out var v) || v != kv.Value);
        if (IsSessionOnly && !_warnedSessionOnly)
        {
            _warnedSessionOnly = true;
            Log.Warning("[KeyStoreService] No OS secret store available: new keys are kept in memory only until NullWave closes");
        }
    }

    private void WriteBlob(Dictionary<string, string> keys, ISecretProtector protector, bool verify = false)
    {
        var json = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(keys));
        var blob = Seal(json, protector, verify);
        var tmp = _storePath + ".tmp";
        WriteSecure(tmp, blob); // K4 FIX

        ReplaceStoreFile(tmp);
        _cache = new Dictionary<string, string>(keys);
        _diskKeys = new Dictionary<string, string>(keys);
    }

    // K4 FIX: Secure temp file creation to prevent world-readable window
    private static void WriteSecure(string path, byte[] data)
    {
        try { File.Delete(path); } catch { }
        var o = new FileStreamOptions { Mode = FileMode.Create, Access = FileAccess.Write, Share = FileShare.None };
        if (!OperatingSystem.IsWindows()) o.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        using var fs = new FileStream(path, o);
        fs.Write(data);
        fs.Flush(flushToDisk: true); // before it replaces the old file: a power cut must not leave an empty key file
    }

    private void ReplaceStoreFile(string temporaryPath)
    {
        if (OperatingSystem.IsWindows() && File.Exists(_storePath))
        {
            var attributes = File.GetAttributes(_storePath);
            if ((attributes & FileAttributes.ReadOnly) != 0)
                File.SetAttributes(_storePath, attributes & ~FileAttributes.ReadOnly);
        }

        const int maxAttempts = 5;
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                File.Move(temporaryPath, _storePath, overwrite: true);
                return;
            }
            catch (IOException ex) when (attempt < maxAttempts && IsTransientReplaceFailure(ex.HResult))
            {
                Thread.Sleep(10 << attempt);
            }
            catch (UnauthorizedAccessException ex) when (attempt < maxAttempts && IsTransientReplaceFailure(ex.HResult))
            {
                Thread.Sleep(10 << attempt);
            }
        }
    }

    private static bool IsTransientReplaceFailure(int hresult) => hresult is
        unchecked((int)0x80070005) or
        unchecked((int)0x80070020) or
        unchecked((int)0x80070021);

    private byte[] DecryptLegacy(byte[] blob)
    {
        if (_encryptionKey == null)
            throw new InvalidOperationException("Encryption key not set");
        return new AesGcmProtector(LegacyProtectorId, "legacy", _encryptionKey).Unprotect(blob);
    }
}

[SupportedOSPlatform("windows")]
internal sealed class DpapiProtector : ISecretProtector
{
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("NullWave.KeyStore.v2");

    public byte Id => 2;
    public string Name => "Windows DPAPI";
    public bool IsAvailable => OperatingSystem.IsWindows();

    public byte[] Protect(byte[] plain) =>
        ProtectedData.Protect(plain, Entropy, DataProtectionScope.CurrentUser);

    public byte[] Unprotect(byte[] payload) =>
        ProtectedData.Unprotect(payload, Entropy, DataProtectionScope.CurrentUser);
}

internal sealed class LegacyDerivedProtector : ISecretProtector
{
    private readonly byte[] _key = DeriveKey();

    /// <summary>Derives the old fixed key from the machine id and user name (legacy only, kept so old files can still be opened).</summary>
    internal static byte[] DeriveKey() =>
        SHA256.HashData(Encoding.UTF8.GetBytes($"{GetMachineId()}:{Environment.UserName}:nullwave-keystore-v1"));

    public byte Id => 1;
    public string Name => "Legacy (Machine ID)";
    public bool IsAvailable => true;

    public byte[] Protect(byte[] plain) => new AesGcmProtector(Id, Name, _key).Protect(plain);
    public byte[] Unprotect(byte[] payload) => new AesGcmProtector(Id, Name, _key).Unprotect(payload);

    private static string GetMachineId()
    {
        if (NullWavePaths.IsLinux)
        {
            try { return File.ReadAllText("/etc/machine-id").Trim(); } catch { }
        }
        return Environment.MachineName;
    }
}