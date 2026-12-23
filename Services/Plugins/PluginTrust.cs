using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Plugins.Contracts;
using Serilog;

namespace NullWave.Services.Plugins;

/// <summary>
/// Install-time trust for user plugins. A plugin in the user plugins folder loads only after the user
/// approved its declared permissions, and only while its files still match the SHA-256 fingerprint taken
/// at approval: a swapped or added DLL needs a new approval. Bundled plugins ship with the app and are
/// trusted. This is consent and tamper detection, not a sandbox: an approved plugin runs in-process.
/// </summary>
public static class PluginTrust
{
    public const string UninstallMarker = ".nullwave-uninstall";
    private const string ConfigName = "PluginTrust";

    /// <summary>Ids of the plugins that ship with NullWave. A user plugin can never take one of them.
    /// A test keeps this in step with the plugins folder.</summary>
    public static readonly IReadOnlySet<string> BuiltInIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "yt-dlp", "accuweather", "deezer", "jan", "koboldcpp", "lastfm", "librefm", "listenbrainz", "llamacpp",
        "lmstudio", "lrclib", "metnorway", "musicbrainz", "ollama", "openmeteo", "openweather", "radiobrowser", "weatherapi",
    };

    /// <summary>True for a built-in plugin that the store may also carry. yt-dlp is part of the app itself.</summary>
    public static bool IsBuiltInStorePlugin(string id) =>
        BuiltInIds.Contains(id) && !string.Equals(id, "yt-dlp", StringComparison.OrdinalIgnoreCase);

    /// <summary>SHA-256 over every file's relative path and bytes (the uninstall marker excluded).</summary>
    public static string Fingerprint(string dir)
    {
        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var file in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories)
                     .Where(f => !string.Equals(Path.GetFileName(f), UninstallMarker, StringComparison.Ordinal))
                     .OrderBy(f => f, StringComparer.Ordinal))
        {
            sha.AppendData(Encoding.UTF8.GetBytes(Path.GetRelativePath(dir, file).Replace('\\', '/') + "\n"));
            sha.AppendData(File.ReadAllBytes(file));
        }
        return Convert.ToHexString(sha.GetHashAndReset());
    }

    /// <summary>True when a folder is the root or below it (compares full paths; ignores case on Windows).</summary>
    public static bool IsInside(string dir, string root)
    {
        var full = Path.GetFullPath(dir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var r = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        return full.StartsWith(r, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
    }

    /// <summary>A plugin is trusted if it ships in the bundled plugins folder, or the user approved its exact current files.</summary>
    public static bool IsTrusted(Preferences prefs, PluginManifest manifest, string dir) =>
        IsInside(dir, NullWavePaths.BundledPluginsDir) || IsApproved(prefs, manifest.Id, dir);

    /// <summary>True when the stored approval matches the plugin folder's current fingerprint, so a changed plugin must be approved again.</summary>
    public static bool IsApproved(Preferences prefs, string id, string dir)
    {
        var cfg = prefs.PluginConfigs.FirstOrDefault(c => c.Name == ConfigName);
        return cfg != null && cfg.Settings.TryGetValue(id, out var approved)
               && string.Equals(approved, Fingerprint(dir), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Stores the plugin's current fingerprint as the user's approval.</summary>
    public static void Approve(PreferencesService prefs, string id, string dir)
    {
        var fingerprint = Fingerprint(dir);
        prefs.Update(p => Config(p).Settings[id] = fingerprint);
        Log.Information("[PluginTrust] Approved plugin {Id} ({Fingerprint})", id, fingerprint[..12]);
    }

    /// <summary>Removes the user's approval for a plugin.</summary>
    public static void Revoke(PreferencesService prefs, string id) =>
        prefs.Update(p => Config(p).Settings.Remove(id));

    private static PluginConfig Config(Preferences p)
    {
        var cfg = p.PluginConfigs.FirstOrDefault(c => c.Name == ConfigName);
        if (cfg == null) { cfg = new PluginConfig { Name = ConfigName }; p.PluginConfigs.Add(cfg); }
        return cfg;
    }

    /// <summary>The text shown before a plugin is allowed to run: who made it, what it declares and how it runs (store plugins get their own process).</summary>
    public static string DescribePermissions(PluginManifest m, Func<string, string> loc, bool fromStore = false)
    {
        string F(string key, params object[] args) => string.Format(System.Globalization.CultureInfo.CurrentCulture, loc(key), args);
        var p = m.Permissions;
        var lines = new List<string>();
        if (p.Network) lines.Add(loc("Plugin_Trust_Network") + (p.AllowedDomains.Count > 0 ? $" ({string.Join(", ", p.AllowedDomains)})" : ""));
        if (p.Network && m.Settings.Any(f => f.AllowsHost)) lines.Add(loc("Plugin_Trust_OwnServer"));
        if (p.AccessApiKeys) lines.Add(F("Plugin_Trust_ApiKeys", string.Join(", ", p.ApiKeys)));
        if (p.ExecuteProcesses) lines.Add(loc("Plugin_Trust_Processes"));
        if (p.ReadLibrary) lines.Add(loc("Plugin_Trust_ReadLibrary"));
        if (p.WriteLibrary) lines.Add(loc("Plugin_Trust_WriteLibrary"));
        if (lines.Count == 0) lines.Add(loc("Plugin_Trust_NoPermissions"));
        return F("Plugin_Trust_By", m.Name, m.Version, m.Author) + "\n\n" +
               string.Join("\n", lines.Select(l => "• " + l)) + "\n\n" + loc(fromStore ? "Plugin_Trust_WarningStore" : "Plugin_Trust_Warning");
    }

    /// <summary>Reads and validates plugin.json in <paramref name="dir"/>; null plus an error when it is not a loadable plugin.</summary>
    public static PluginManifest? ReadManifest(string dir, out string? error)
    {
        error = null;
        var path = Path.Combine(dir, "plugin.json");
        if (!File.Exists(path)) { error = "The folder has no plugin.json."; return null; }
        try
        {
            var manifest = JsonSerializer.Deserialize<PluginManifest>(File.ReadAllText(path), PluginDiscovery.ManifestJsonOptions);
            error = manifest == null ? "plugin.json is empty." : PluginDiscovery.ValidateManifest(manifest);
            return error == null ? manifest : null;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            error = $"plugin.json could not be read: {ex.Message}";
            return null;
        }
    }

    /// <summary>Copies a plugin folder into the user plugins folder as &lt;id&gt; and returns the destination.
    /// Only the store, which has checked the signature, may bring a newer copy of a built-in plugin.</summary>
    public static string Install(string sourceDir, PluginManifest manifest, string userRoot, bool fromStore = false)
    {
        if (NullWave.Helpers.FileNamer.ReplaceInvalid(manifest.Id) != manifest.Id || manifest.Id is "." or "..")
            throw new InvalidOperationException($"Plugin id '{manifest.Id}' is not a valid folder name.");

        if (BuiltInIds.Contains(manifest.Id) && !(fromStore && IsBuiltInStorePlugin(manifest.Id)))
            throw new InvalidOperationException($"'{manifest.Id}' is the name of a built-in plugin.");

        var dest = Path.Combine(userRoot, manifest.Id);
        if (string.Equals(Path.GetFullPath(sourceDir).TrimEnd('\\', '/'), Path.GetFullPath(dest), StringComparison.OrdinalIgnoreCase))
        {
            // Re-approving a plugin that already sits in place.
            File.Delete(Path.Combine(dest, UninstallMarker));
            ReplaceOtherCopies(manifest.Id, userRoot, dest);
            return dest;
        }

        // The old copy may be loaded (its DLLs locked): the new one goes beside it, the old goes at the next start.
        if (Directory.Exists(dest))
            dest = Path.Combine(userRoot, $"{manifest.Id}-{manifest.Version}-{DateTime.UtcNow:yyyyMMddHHmmssfff}");

        try
        {
            foreach (var file in Directory.EnumerateFiles(sourceDir, "*", SearchOption.AllDirectories)
                         .Where(f => Path.GetFileName(f) != UninstallMarker))
            {
                var target = Path.Combine(dest, Path.GetRelativePath(sourceDir, file));
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(file, target, overwrite: true);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            if (Directory.Exists(dest)) Directory.Delete(dest, recursive: true);
            throw;
        }

        ReplaceOtherCopies(manifest.Id, userRoot, dest);
        return dest;
    }

    private static void ReplaceOtherCopies(string id, string userRoot, string keep)
    {
        foreach (var other in UserPluginDirs(id, userRoot)
                     .Where(d => !string.Equals(Path.GetFullPath(d), Path.GetFullPath(keep), StringComparison.OrdinalIgnoreCase)))
            File.WriteAllText(Path.Combine(other, UninstallMarker), "replaced");
    }

    /// <summary>Finds the user-plugins folder whose manifest has this id (null for bundled or missing plugins).</summary>
    public static string? FindUserPluginDir(string id, string userRoot) => UserPluginDirs(id, userRoot).FirstOrDefault();

    /// <summary>Every folder holding this id, leftovers of hand updates included.</summary>
    public static IReadOnlyList<string> UserPluginDirs(string id, string userRoot)
    {
        if (!Directory.Exists(userRoot)) return [];
        return Directory.GetDirectories(userRoot)
            .Where(d => !File.Exists(Path.Combine(d, UninstallMarker)))
            .Where(d => string.Equals(ReadManifest(d, out _)?.Id, id, StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    /// <summary>Marks a plugin for removal. Its DLLs may be loaded now, so the folder goes at the next start.</summary>
    public static void MarkForUninstall(string dir) =>
        File.WriteAllText(Path.Combine(dir, UninstallMarker), "uninstall");

    /// <summary>Deletes plugin folders marked for removal. Runs before discovery, so nothing is loaded yet.</summary>
    public static void SweepUninstalled(string userRoot)
    {
        if (!Directory.Exists(userRoot)) return;
        foreach (var dir in Directory.GetDirectories(userRoot).Where(d => File.Exists(Path.Combine(d, UninstallMarker))))
        {
            try
            {
                Directory.Delete(dir, recursive: true);
                Log.Information("[PluginTrust] Removed uninstalled plugin folder {Dir}", Path.GetFileName(dir));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Log.Warning("[PluginTrust] Could not remove {Dir}: {Message}", Path.GetFileName(dir), ex.Message);
            }
        }
    }
}
