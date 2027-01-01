using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using NullWave.Helpers;
using NullWave.Plugins.Contracts;
using Serilog;

namespace NullWave.Services.Plugins.Store;

/// <summary>plugins.json. The Ed25519 signature in plugins.json.sig covers the file's exact bytes.</summary>
public sealed record StoreIndex(int FormatVersion, IReadOnlyList<StoreEntry> Plugins)
{
    /// <summary>Rises with every published index; the app refuses a lower one than it has seen (an old copy replayed). Optional for now.</summary>
    public long? Serial { get; init; }
}

/// <summary>One plugin version. <paramref name="Signature"/> covers the 32 bytes of the package's SHA-256.</summary>
public sealed record StoreEntry(
    string Id, string Name, string Author, string Version, string Description, ProviderKind[] Kinds,
    string DownloadUrl, string Sha256, string Signature)
{
    public string? ApiVersion { get; init; }
    public string? MinHostVersion { get; init; }
    public string? License { get; init; }
    public string? RepoUrl { get; init; }
    public string? SourceCommit { get; init; }
    /// <summary>The same websites as in the package's plugin.json, shown before Install is pressed.</summary>
    public string[]? AllowedDomains { get; init; }
}

/// <summary>A refusal with a message that can be shown to the user.</summary>
public class StoreException(string message) : Exception(message);

public enum StoreListProblem { Unreachable, NotSigned, BadSignature, Older }

/// <summary>The plugin list itself cannot be used; the store page has a translated text for each case.</summary>
public sealed class StoreListException(StoreListProblem problem, string message) : StoreException(message)
{
    public StoreListProblem Problem { get; } = problem;
}

/// <summary>
/// Verification and installation of store packages. Nothing here touches the network: the caller supplies the bytes.
/// Store installs carry <see cref="Marker"/>, which makes discovery run them out of process.
/// </summary>
public sealed class PluginStore(string userRoot, string bundledRoot, string publicKey = StoreSignature.PublicKey)
{
    public const string Marker = ".nullwave-store";
    public const string NotConfigured = "The plugin store is not configured yet.";
    public const int MaxIndexBytes = 1024 * 1024;
    public const int MaxPackageBytes = 20 * 1024 * 1024;
    public const long MaxExtractedBytes = 50L * 1024 * 1024;
    public const int MaxFiles = 500;

    private static readonly Regex ValidId = new(@"^[a-z0-9][a-z0-9._-]{0,63}\z", RegexOptions.CultureInvariant);

    /// <summary>Reads the store's plugin list only after the size limit and the signature check pass; otherwise it throws and nothing from the file is used.</summary>
    public StoreIndex ReadIndex(byte[] json, string signature)
    {
        RequireKey();
        if (json.Length > MaxIndexBytes) throw new StoreException("The store index is too large.");
        if (!StoreSignature.Verify(json, signature, publicKey))
            throw new StoreListException(StoreListProblem.BadSignature, "The store index signature does not match; nothing from it is used.");
        try
        {
            var index = JsonSerializer.Deserialize<RawIndex>(json, PluginDiscovery.ManifestJsonOptions);
            if (index is not { FormatVersion: 1, Plugins: not null })
                throw new StoreException("This store index format is not supported by this NullWave.");
            return new StoreIndex(index.FormatVersion, index.Plugins.Select(ReadEntry).OfType<StoreEntry>().ToList()) { Serial = index.Serial };
        }
        catch (JsonException ex)
        {
            throw new StoreException($"The store index is not valid JSON: {ex.Message}");
        }
    }

    private sealed record RawIndex(int FormatVersion, JsonElement[]? Plugins, long? Serial = null);

    // One entry this version cannot read (say, a newer plugin kind) must not hide the others.
    private static StoreEntry? ReadEntry(JsonElement item)
    {
        try { return item.Deserialize<StoreEntry>(PluginDiscovery.ManifestJsonOptions); }
        catch (JsonException ex)
        {
            Log.Warning("[PluginStore] Skipped a store entry this NullWave cannot read: {Message}", ex.Message);
            return null;
        }
    }

    /// <summary>
    /// Verifies, unpacks and installs (or updates) a package. <paramref name="entry"/> must come from
    /// <see cref="ReadIndex"/>. Returns null when <paramref name="consent"/> declines; nothing is changed then.
    /// The caller records the approval with <see cref="PluginTrust.Approve"/>.
    /// </summary>
    public async Task<string?> InstallAsync(StoreEntry entry, byte[] package, Func<PluginManifest, Task<bool>> consent)
    {
        RequireKey();
        if (entry.Id == null || !ValidId.IsMatch(entry.Id) || entry.Id.EndsWith('.'))
            throw new StoreException("The plugin id is not valid.");
        RequireSupportedKinds(entry.Kinds);
        RequireCompatible(entry.ApiVersion, entry.MinHostVersion);

        if (package.Length > MaxPackageBytes) throw new StoreException("The package is too large.");
        var hash = SHA256.HashData(package);
        if (!string.Equals(Convert.ToHexString(hash), entry.Sha256, StringComparison.OrdinalIgnoreCase))
            throw new StoreException("The package does not match the SHA-256 in the store index.");
        if (!StoreSignature.Verify(hash, entry.Signature, publicKey))
            throw new StoreException("The package signature does not match.");

        var builtIn = PluginTrust.IsBuiltInStorePlugin(entry.Id);
        var bundled = BundledVersion(entry.Id);
        if (!builtIn && (PluginTrust.BuiltInIds.Contains(entry.Id) || bundled != null))
            throw new StoreException($"'{entry.Id}' ships with NullWave; the store cannot replace it.");
        if (bundled != null && AppVersionInfo.Satisfies(bundled, entry.Version))
            throw new StoreException($"NullWave already has '{entry.Id}' {bundled}.");
        var installed = ManifestsUnder(userRoot)
            .Where(p => SameId(p.Manifest.Id, entry.Id) && !File.Exists(Path.Combine(p.Dir, PluginTrust.UninstallMarker)))
            .ToList();
        if (installed.Any(p => !File.Exists(Path.Combine(p.Dir, Marker))))
            throw new StoreException($"A plugin '{entry.Id}' was installed by hand; uninstall it first.");
        if (installed.Any(p => !AppVersionInfo.Satisfies(entry.Version, p.Manifest.Version)))
            throw new StoreException("A newer version is already installed.");
        // PluginTrust.Install replaces a folder named after the id: only a store install or a pending removal may go.
        var folder = Path.Combine(userRoot, entry.Id);
        if (Directory.Exists(folder) && !File.Exists(Path.Combine(folder, Marker)) && !File.Exists(Path.Combine(folder, PluginTrust.UninstallMarker)))
            throw new StoreException($"The folder '{entry.Id}' in the plugins folder is already in use.");

        // Outside the plugins folder, so discovery never sees a half-unpacked plugin.
        var staging = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(userRoot))!, $"plugin-staging-{Guid.NewGuid():N}");
        try
        {
            Extract(package, staging);
            var manifest = PluginTrust.ReadManifest(staging, out var error)
                           ?? throw new StoreException($"The package is not a plugin: {error}");
            if (manifest.Id != entry.Id || manifest.Version != entry.Version || !manifest.Kinds.ToHashSet().SetEquals(entry.Kinds))
                throw new StoreException("The package's plugin.json does not match the store entry.");
            RequireSupportedKinds(manifest.Kinds);
            RequireCompatible(manifest.ApiVersion, manifest.MinHostVersion);
            var p = manifest.Permissions;
            // NullWave's own plugins keep the keys they had inside the app; the names are shown in the question.
            if (p.ReadLibrary || p.WriteLibrary || p.ExecuteProcesses || (p.AccessApiKeys && !builtIn))
                throw new StoreException("Store plugins may only ask for network access for now.");
            if (!new HashSet<string>(p.AllowedDomains, StringComparer.OrdinalIgnoreCase).SetEquals(entry.AllowedDomains ?? []))
                throw new StoreException("The websites in the package's plugin.json are not the ones in the store entry.");

            if (!await consent(manifest)) return null;

            File.WriteAllText(Path.Combine(staging, Marker), entry.Sha256);
            var dest = PluginTrust.Install(staging, manifest, userRoot, fromStore: true);
            Log.Information("[PluginStore] Installed {Id} {Version}", manifest.Id, manifest.Version);
            return dest;
        }
        finally
        {
            try { if (Directory.Exists(staging)) Directory.Delete(staging, recursive: true); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Log.Debug(ex, "[PluginStore] Could not remove the staging folder");
            }
        }
    }

    /// <summary>Ids and versions of the plugins this store installed (they carry <see cref="Marker"/>), for "installed" and "update available".</summary>
    public IReadOnlyDictionary<string, string> InstalledVersions() =>
        ManifestsUnder(userRoot)
            .Where(p => File.Exists(Path.Combine(p.Dir, Marker)) && !File.Exists(Path.Combine(p.Dir, PluginTrust.UninstallMarker)))
            .GroupBy(p => p.Manifest.Id, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First().Manifest.Version, StringComparer.OrdinalIgnoreCase);

    /// <summary>Ids of every plugin on this computer: in the app and in the plugins folder, without the ones about to be removed.</summary>
    public IReadOnlySet<string> PresentIds() =>
        ManifestsUnder(bundledRoot).Concat(ManifestsUnder(userRoot).Where(p => !File.Exists(Path.Combine(p.Dir, PluginTrust.UninstallMarker))))
            .Select(p => p.Manifest.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>The version of a plugin that ships with this NullWave, or null.</summary>
    public string? BundledVersion(string id) => ManifestsUnder(bundledRoot).FirstOrDefault(p => SameId(p.Manifest.Id, id)).Manifest?.Version;

    /// <summary>Removes a store-installed plugin at the next start. False when there is none (bundled plugins never match).</summary>
    public bool Uninstall(string id)
    {
        var dirs = ManifestsUnder(userRoot)
            .Where(p => SameId(p.Manifest.Id, id) && File.Exists(Path.Combine(p.Dir, Marker)))
            .ToList();
        foreach (var p in dirs) PluginTrust.MarkForUninstall(p.Dir);
        return dirs.Count > 0;
    }

    private void RequireKey()
    {
        if (!StoreSignature.IsPublicKey(publicKey)) throw new StoreException(NotConfigured);
    }

    private static void RequireSupportedKinds(ProviderKind[]? kinds)
    {
        if (!OutOfProcessProvider.Supports(kinds))
            throw new StoreException($"Plugins of this kind cannot be installed from the store yet: {string.Join(", ", kinds ?? [])}.");
    }

    /// <summary>Throws unless the plugin's API version and minimum app version fit this NullWave.</summary>
    internal static void RequireCompatible(string? apiVersion, string? minHostVersion)
    {
        if (!ContractsInfo.IsCompatible(apiVersion))
            throw new StoreException($"The plugin needs plugin API {apiVersion}; this NullWave offers {ContractsInfo.ApiVersion}.");
        if (!string.IsNullOrWhiteSpace(minHostVersion) && !AppVersionInfo.Satisfies(AppVersionInfo.Current, minHostVersion))
            throw new StoreException($"The plugin needs NullWave {minHostVersion} or newer.");
    }

    private static bool SameId(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private static IEnumerable<(PluginManifest Manifest, string Dir)> ManifestsUnder(string root)
    {
        foreach (var dir in PluginDiscovery.EnumeratePluginDirectories([root]))
            if (PluginTrust.ReadManifest(dir, out _) is { } manifest)
                yield return (manifest, dir);
    }

    /// <summary>Unpacks with limits on file count and real (not declared) size; no entry may leave the target folder.</summary>
    internal static void Extract(byte[] package, string target)
    {
        try
        {
            using var zip = new ZipArchive(new MemoryStream(package), ZipArchiveMode.Read);
            if (zip.Entries.Count > MaxFiles) throw new StoreException("The package has too many files.");
            Directory.CreateDirectory(target);
            var root = Path.GetFullPath(target).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            long total = 0;
            var buffer = new byte[81920];
            foreach (var item in zip.Entries)
            {
                var name = item.FullName.Replace('\\', '/');
                var parts = name.TrimEnd('/').Split('/');
                // ':' covers drive letters and NTFS streams; trailing dots or spaces are silently dropped by Windows.
                if (name.Contains(':') || parts.Any(s => s.Length == 0 || s.EndsWith('.') || s.EndsWith(' ')))
                    throw new StoreException($"The package has an unsafe path: {item.FullName}");
                if (name.EndsWith('/')) continue;
                if (parts[^1].StartsWith(".nullwave", StringComparison.OrdinalIgnoreCase))
                    throw new StoreException("The package contains a reserved file name.");

                var path = Path.GetFullPath(Path.Combine([target, .. parts]));
                if (!path.StartsWith(root, comparison))
                    throw new StoreException($"The package has an unsafe path: {item.FullName}");
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                using var source = item.Open();
                using var file = new FileStream(path, FileMode.CreateNew);
                int read;
                while ((read = source.Read(buffer)) > 0)
                {
                    if ((total += read) > MaxExtractedBytes) throw new StoreException("The package unpacks to too much data.");
                    file.Write(buffer, 0, read);
                }
            }
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or ArgumentException)
        {
            throw new StoreException($"The package could not be unpacked: {ex.Message}");
        }
    }
}
