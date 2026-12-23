using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using NullWave.Helpers;
using Serilog;

namespace NullWave.Services.Security;

internal delegate ProcessResult SecretServiceCommandRunner(
    IReadOnlyList<string> arguments,
    string? standardInput,
    TimeSpan timeout);

internal sealed class SecretServiceProtector : ISecretProtector
{
    private const string SchemaName = "dev.nullwave.keystore";
    private const string AttrApp = "application";
    private const string AttrPurpose = "purpose";
    private const string Label = "NullWave keystore master key";
    private const string SharedPurpose = "keystore-master";
    private const int KeyIdLength = 16;

    private readonly SecretServiceCommandRunner _commandRunner;
    // The normal data folder keeps the one key it always had. Any other folder (NULLWAVE_HOME, a dev build) gets a key of
    // its own, so "delete all keys" there cannot lock the user out of the real one.
    private readonly bool _usesSharedKey;
    private byte[]? _keyId;
    private bool? _isAvailable;

    public byte Id => 3;
    public string Name => "Linux Secret Service (GNOME Keyring / KWallet)";

    internal SecretServiceProtector(SecretServiceCommandRunner? commandRunner = null, string? storePath = null)
    {
        _commandRunner = commandRunner ?? RunSecretTool;
        _usesSharedKey = storePath == null || Path.GetDirectoryName(Path.GetFullPath(storePath)) ==
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nullwave");
    }

    // Starts the payload of a folder with its own key, followed by the key's id. It is part of the encrypted file, so the
    // two can never get out of step and a moved folder still finds its key.
    // shortcut: a copied folder shares the key with its original until one of them deletes it; fine until someone needs both.
    private static ReadOnlySpan<byte> KeyIdMarker => "NWKEYID1"u8;

    /// <summary>True when this folder should have its own key but its file was still written with the shared one.</summary>
    internal bool NeedsOwnKey => !_usesSharedKey && _keyId == null;

    private static string PurposeOf(byte[]? keyId) =>
        keyId == null ? SharedPurpose : $"{SharedPurpose}:{Convert.ToHexString(keyId).ToLowerInvariant()}";

    public bool IsAvailable
    {
        get
        {
            if (_isAvailable.HasValue) return _isAvailable.Value;
            if (!OperatingSystem.IsLinux()) return (_isAvailable = false).Value;

            try
            {
                // secret-tool has no --version (it prints its usage and exits 2), so ask the keyring for a value that
                // does not exist: exit 1 with no error text means "reached the keyring, nothing stored".
                var result = _commandRunner(new[] { "lookup", AttrApp, SchemaName, AttrPurpose, "availability-probe" }, null, TimeSpan.FromSeconds(5));
                _isAvailable = !result.TimedOut && !result.Canceled
                    && (result.ExitCode == 0 || (result.ExitCode == 1 && string.IsNullOrWhiteSpace(result.StandardError)));
                if (!_isAvailable.Value)
                    Log.Warning("[SecretService] secret-tool availability check failed (exit {ExitCode}, timed out: {TimedOut})",
                        result.ExitCode, result.TimedOut);
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "[SecretService] secret-tool availability check failed");
                _isAvailable = false;
            }

            return _isAvailable.Value;
        }
    }

    /// <summary>Encrypts with a master key kept in the Linux Secret Service (created on first use).</summary>
    public byte[] Protect(byte[] plain)
    {
        var keyId = _usesSharedKey ? null : _keyId ?? RandomNumberGenerator.GetBytes(KeyIdLength);
        var masterKey = GetOrCreateMasterKey(PurposeOf(keyId));
        var payload = new AesGcmProtector(Id, Name, masterKey).Protect(plain);
        if (keyId == null) return payload;
        _keyId = keyId;
        return [.. KeyIdMarker, .. keyId, .. payload];
    }

    /// <summary>Decrypts with the stored master key; throws if the key is missing from the Secret Service.</summary>
    public byte[] Unprotect(byte[] payload)
    {
        byte[]? keyId = null;
        if (payload.AsSpan().StartsWith(KeyIdMarker) && payload.Length > KeyIdMarker.Length + KeyIdLength)
        {
            keyId = _keyId = payload.AsSpan(KeyIdMarker.Length, KeyIdLength).ToArray();
            payload = payload[(KeyIdMarker.Length + KeyIdLength)..];
        }
        var masterKey = LookupMasterKey(PurposeOf(keyId)) ?? throw new InvalidOperationException("Master key missing from Secret Service");
        var aesProtector = new AesGcmProtector(Id, Name, masterKey);
        return aesProtector.Unprotect(payload);
    }

    /// <summary>Removes this folder's master key from the Secret Service; false (and a log line) if the command fails.</summary>
    internal bool ClearMasterKey()
    {
        var cleared = !_usesSharedKey || Clear(SharedPurpose);
        if (_keyId == null) return cleared;
        cleared &= Clear(PurposeOf(_keyId));
        if (cleared) _keyId = null;
        return cleared;
    }

    private bool Clear(string purpose)
    {
        var args = new[] { "clear", AttrApp, SchemaName, AttrPurpose, purpose };
        var result = _commandRunner(args, null, TimeSpan.FromSeconds(5));
        // Exit 1 without an error text means there was nothing to remove.
        if (!result.TimedOut && !result.Canceled &&
            (result.ExitCode == 0 || (result.ExitCode == 1 && string.IsNullOrWhiteSpace(result.StandardError))))
            return true;

        Log.Warning(
            "[SecretService] Failed to clear stored master key (exit {ExitCode}, timed out: {TimedOut}, canceled: {Canceled}): {Error}",
            result.ExitCode, result.TimedOut, result.Canceled, result.StandardError);
        return false;
    }

    private byte[] GetOrCreateMasterKey(string purpose)
    {
        var existing = LookupMasterKey(purpose);
        if (existing != null) return existing;

        var newKey = RandomNumberGenerator.GetBytes(32);
        StoreMasterKey(newKey, purpose);
        return newKey;
    }

    private byte[]? LookupMasterKey(string purpose)
    {
        var args = new[] { "lookup", AttrApp, SchemaName, AttrPurpose, purpose };
        var result = _commandRunner(args, null, TimeSpan.FromSeconds(5));

        if (result.TimedOut || result.Canceled)
            throw new InvalidOperationException("Secret Service timed out (keyring may be locked or unavailable)");

        if (result.ExitCode == 0 && !string.IsNullOrWhiteSpace(result.StandardOutput))
            return Convert.FromBase64String(result.StandardOutput.Trim());

        if (result.ExitCode == 1 && string.IsNullOrWhiteSpace(result.StandardError))
            return null;

        throw new InvalidOperationException($"Secret Service lookup failed: {result.StandardError}");
    }

    private void StoreMasterKey(byte[] key, string purpose)
    {
        var base64 = Convert.ToBase64String(key);
        var args = new[] { "store", "--label", Label, AttrApp, SchemaName, AttrPurpose, purpose };
        var result = _commandRunner(args, base64, TimeSpan.FromSeconds(10));

        if (result.ExitCode == 0 && !result.TimedOut && !result.Canceled)
            return;

        Log.Warning(
            "[SecretService] store failed (exit {ExitCode}, timed out: {TimedOut}, canceled: {Canceled}): {Error}",
            result.ExitCode, result.TimedOut, result.Canceled, result.StandardError);
        throw new InvalidOperationException($"secret-tool store failed: {result.StandardError}");
    }

    private static ProcessResult RunSecretTool(
        IReadOnlyList<string> arguments,
        string? standardInput,
        TimeSpan timeout)
    {
        var startInfo = new ProcessStartInfo("secret-tool")
        {
            RedirectStandardInput = standardInput != null,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        foreach (var argument in arguments)
            startInfo.ArgumentList.Add(argument);

        var stdout = new StringBuilder();
        var stderr = new StringBuilder();
        using var process = new Process { StartInfo = startInfo };
        process.OutputDataReceived += (_, e) => { if (e.Data != null) stdout.AppendLine(e.Data); };
        process.ErrorDataReceived += (_, e) => { if (e.Data != null) stderr.AppendLine(e.Data); };

        try
        {
            process.Start();
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode is 2 or 3)
        {
            return new ProcessResult(-1, string.Empty, ex.Message, false, false);
        }

        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        if (standardInput != null)
        {
            process.StandardInput.Write(standardInput);
            process.StandardInput.Close();
        }

        if (!process.WaitForExit((int)timeout.TotalMilliseconds))
        {
            try { process.Kill(entireProcessTree: true); }
            catch (InvalidOperationException) { }
            catch (Win32Exception ex) { Log.Warning(ex, "[SecretService] Could not stop timed-out secret-tool"); }
            process.WaitForExit();
            return new ProcessResult(-1, stdout.ToString(), stderr.ToString(), true, false);
        }

        process.WaitForExit();
        return new ProcessResult(process.ExitCode, stdout.ToString(), stderr.ToString(), false, false);
    }
}
