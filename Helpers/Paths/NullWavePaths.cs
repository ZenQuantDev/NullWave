using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

namespace NullWave.Helpers;

public static class NullWavePaths
{
    public static bool IsWindows => RuntimeInformation.IsOSPlatform(OSPlatform.Windows);
    public static bool IsLinux => RuntimeInformation.IsOSPlatform(OSPlatform.Linux);
    public static bool IsMacOS => RuntimeInformation.IsOSPlatform(OSPlatform.OSX);

    private static string? HomeOverride
    {
        get
        {
            var value = Environment.GetEnvironmentVariable("NULLWAVE_HOME");
            // FIX: Strip trailing separator so IsInside() matches correctly
            return string.IsNullOrWhiteSpace(value) ? null : Path.TrimEndingDirectorySeparator(value);
        }
    }

    public static string DataDir
    {
        get
        {
            if (HomeOverride is { } home) return home;
#if DEBUG
            // SAFETY NET: In debug builds, default to a sandbox folder
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "NullWaveDev");
#else
            return IsWindows
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "NullWave")
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nullwave");
#endif
        }
    }

    /// <summary>Every folder DataDir falls back to without NULLWAVE_HOME (release and debug), i.e. real user data.</summary>
    public static string[] DefaultDataDirs =>
    [
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "NullWave"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nullwave"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "NullWaveDev"),
    ];

    public static string LegacyDataDir
    {
        get
        {
            if (HomeOverride is { } home) return Path.Combine(home, "legacy-none");
#if DEBUG
            return Path.Combine(DataDir, "legacy-none");   // sandbox never touches real legacy data
#else
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nullwave");
#endif
        }
    }

    public static string LogsDir      => Path.Combine(DataDir, "logs");
    public static string DownloadsDir => Path.Combine(DataDir, "downloads");

    /// <summary>
    /// The one rule for "where downloads live": the folder the user picked in onboarding/Settings,
    /// else the default. Downloads, copy-imports and the maintenance tools must all use this.
    /// </summary>
    public static string ResolveDownloadsDir(string? configured) =>
        string.IsNullOrWhiteSpace(configured) ? DownloadsDir : configured;

    /// <summary>
    /// True when <paramref name="dir"/> is the built-in downloads folder. Only that folder belongs to
    /// NullWave alone; a user-picked folder may also hold the user's own music, so code that scans it
    /// must only touch files NullWave wrote (the "[nw-" marker).
    /// </summary>
    public static bool IsDefaultDownloadsDir(string dir, string? defaultDir = null) =>
        string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(dir)),
            Path.TrimEndingDirectorySeparator(Path.GetFullPath(defaultDir ?? DownloadsDir)),
            StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Every folder that can hold NullWave downloads, active folder first. When the user picked a
    /// folder, the built-in one is listed too: downloads made before the switch still live there.
    /// OnlyMarked = only files NullWave named (the "[nw-" marker) belong to NullWave in that folder.
    /// </summary>
    public static IReadOnlyList<(string Dir, bool OnlyMarked)> ManagedDownloadFolders(string activeDir, string? defaultDir = null)
    {
        var def = defaultDir ?? DownloadsDir;
        return IsDefaultDownloadsDir(activeDir, def)
            ? new[] { (activeDir, false) }
            : new[] { (activeDir, true), (def, false) };
    }
    public static string ArtCacheDir  => Path.Combine(DataDir, "art");
    public static string LyricsCacheDir => Path.Combine(DataDir, "lyrics");
    public static string SoundPrintsDir => Path.Combine(DataDir, "sound");   // fingerprints for "Find duplicates by sound"

    /// <summary>Cover the user picked by hand ("custom_…"), the automatic cover kept for Reset ("orig_…"),
    /// or the cover editor's untouched picture and settings ("src_…", "edit_…").
    /// Automatic art refreshes never overwrite or delete these.</summary>
    public static bool IsUserArt(string? path)
    {
        var name = string.IsNullOrEmpty(path) ? "" : Path.GetFileName(path);
        return name.StartsWith("custom_", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("orig_", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("src_", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("edit_", StringComparison.OrdinalIgnoreCase);
    }
    /// <summary>True when the file name starts with "custom_", meaning the user picked this art.</summary>
    public static bool IsCustomArt(string? path) =>
        !string.IsNullOrEmpty(path) && Path.GetFileName(path).StartsWith("custom_", StringComparison.OrdinalIgnoreCase);
    public static string BackupsDir   => Path.Combine(DataDir, "backups");
    public static string DatabasePath => Path.Combine(DataDir, "library.db");
    public static string LegacyDatabasePath => Path.Combine(LegacyDataDir, "library.db");
    public static string ProfilePath  => Path.Combine(DataDir, "profile.json");
    public static string AvatarPath   => Path.Combine(DataDir, "avatar.png");
    public static string PrefsPath        => Path.Combine(DataDir, "prefs.json");
    public static string KeymapPath       => Path.Combine(DataDir, "keymap.json");
    public static string BadgesPath       => Path.Combine(DataDir, "badges.json");
    public static string ProfileAssetsDir => Path.Combine(DataDir, "profile-assets");
    public static string PluginsDir => Path.Combine(DataDir, "plugins");
    public static string ScenesDir => Path.Combine(DataDir, "scenes");   // W9: user scenes (*.json)
    /// <summary>Downloaded wallpapers. Not "wallpapers": a data folder the user chose may hold their own folder of that name, and a wipe empties this one.</summary>
    public static string WallpaperCatalogDir => Path.Combine(DataDir, "wallpaper-catalog");
    /// <summary>Plugins shipped with the app, next to the executable. Read-only in practice.</summary>
    public static string BundledPluginsDir => Path.Combine(AppContext.BaseDirectory, "plugins");
    /// <summary>User-installed plugins are probed first. They cannot use a bundled plugin's id (PluginTrust.BuiltInIds).</summary>
    public static IReadOnlyList<string> PluginRoots => new[] { PluginsDir, BundledPluginsDir };

    /// <summary>Creates the data, logs, downloads, art cache, backups and plugins folders if they don't exist.</summary>
    public static void EnsureDirectories()
    {
        Directory.CreateDirectory(DataDir);
        Directory.CreateDirectory(LogsDir);
        Directory.CreateDirectory(DownloadsDir);
        Directory.CreateDirectory(ArtCacheDir);
        Directory.CreateDirectory(BackupsDir);
        Directory.CreateDirectory(PluginsDir);
    }
}