using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NullWave.Helpers;
using NullWave.Services.Security;
using Serilog;

namespace NullWave.Services;

public class SecureDeleteService
{
    private readonly KeyStoreService _keyStore;
    private readonly string _nullwaveDir;

    public SecureDeleteService(KeyStoreService keyStore)
    {
        _keyStore = keyStore;
        _nullwaveDir = NullWavePaths.DataDir;
    }

    /// <summary>
    /// Refuses to proceed unless the target directory is unambiguously NullWave's own
    /// data folder (or a temp folder standing in for it during tests).
    /// </summary>
    internal static void EnsureSafeToWipe(string dir)
    {
        var full = Path.GetFullPath(dir);
        var dataDir = Path.GetFullPath(NullWavePaths.DataDir);

        var isDataDir = string.Equals(full, dataDir, StringComparison.OrdinalIgnoreCase);
        var isTempFolder = full.StartsWith(Path.GetFullPath(Path.GetTempPath()), StringComparison.OrdinalIgnoreCase);

        if (!isDataDir && !isTempFolder)
            throw new InvalidOperationException($"Refusing to wipe '{full}': not NullWave's data folder.");
    }

    public void DeleteApiKeys() => _keyStore.DeleteAllKeys();

    public void DeleteLogs()
    {
        var logDir = NullWavePaths.LogsDir;
        if (!Directory.Exists(logDir)) return;
        EnsureSafeToWipe(_nullwaveDir);
        if (new DirectoryInfo(logDir).LinkTarget != null) return; // a linked folder is not ours to empty

        foreach (var file in Directory.GetFiles(logDir, "*.log"))
            DeleteFile(file);

        Log.Warning("All logs have been deleted");
    }

    /// <summary>
    /// Copies the library database (with its write-ahead files) and the settings out of the data folder, into a new folder under
    /// <paramref name="root"/>, so a wipe done by mistake can be undone. API keys are not copied. Returns the folder, or null when there
    /// was nothing to copy or the copy failed (the caller then tells the user and may still go on).
    /// </summary>
    public static string? BackupBeforeWipe(string dataDir, string root, DateTime? now = null)
    {
        try
        {
            var files = new[] { "library.db", "library.db-wal", "library.db-shm", "prefs.json" }
                .Select(n => Path.Combine(dataDir, n)).Where(File.Exists).ToList();
            if (files.Count == 0) return null;
            var target = Path.Combine(root, "NullWave-before-wipe-" + (now ?? TimeProvider.System.GetLocalNow().DateTime).ToString("yyyyMMdd-HHmmss"));
            Directory.CreateDirectory(target);
            foreach (var file in files) File.Copy(file, Path.Combine(target, Path.GetFileName(file)), overwrite: true);
            SettingsSnapshot.Write(dataDir, SettingsSnapshot.PathFor(Path.Combine(target, "library.db")));
            return target;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warning(ex, "[SecureDeleteService] Could not back up before the wipe");
            return null;
        }
    }

    /// <summary>The backup made just before a wipe goes to the Documents folder, which the wipe never touches.</summary>
    public string? BackupBeforeWipe() => BackupBeforeWipe(_nullwaveDir, Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));

    private const string PendingMarker = "wipe.pending";
    private const string LockFile = "single.instance.lock";

    /// <summary>Marks the data folder to be emptied again at the next start, for files the running app still holds open (the database, logs).</summary>
    public void ScheduleLeftoverWipe()
    {
        try { File.WriteAllText(Path.Combine(_nullwaveDir, PendingMarker), "1"); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Log.Warning(ex, "[SecureDeleteService] Could not leave the wipe marker"); }
    }

    /// <summary>
    /// Run first thing at start, before anything opens a file: when the marker exists, empties the data folder (see
    /// <see cref="EmptyDataDir"/>) except the single-instance lock, then removes the marker. Returns true when it ran.
    /// </summary>
    public static bool FinishPendingWipe(string dataDir)
    {
        var marker = Path.Combine(dataDir, PendingMarker);
        if (!File.Exists(marker)) return false;
        EnsureSafeToWipe(dataDir);
        EmptyDataDir(dataDir, PendingMarker, LockFile);
        DeleteFile(marker);
        return true;
    }

    public void DeleteEverything()
    {
        EnsureSafeToWipe(_nullwaveDir);

        DeleteApiKeys();
        DeleteLogs();

        if (!Directory.Exists(_nullwaveDir)) return;

        EmptyDataDir(_nullwaveDir);

        Log.Warning("NullWave data fully wiped");
    }

    // What NullWave creates at the top of its data folder (see NullWavePaths). NULLWAVE_HOME can point at a folder that also
    // holds the user's own files, so only these go there.
    // shortcut: a new file or folder in the data folder has to be added here, or a wipe of a custom folder leaves it behind.
    private static readonly Regex OwnedFile = new(
        @"^(library\.db|keys\.enc|prefs\.json|profile\.json|badges\.json|badges-override\.json|keymap\.json|avatar\.png|loudness\.json" +
        @"|enrich-tried\.json|file-ops\.json|weather_cache\.json|scrobble-backlog\.json|thumb-404-cache\.json|dev-control\.json" +
        @"|settings\.restoring\.zip|keep-covers|last-version\.txt|wipe\.pending|single\.instance\.lock)" +
        @"(-wal|-shm|-journal|\.restoring|\.recovering|\.pre-restore|\.v1\.bak|\.v\d+-backup|\.(bad|damaged|rejected)-\d{8}-\d{6}|(\.[0-9a-f]{32})?\.tmp)*\z",
        RegexOptions.IgnoreCase);

    private static readonly Regex OwnedFolder = new(
        @"^(logs|downloads|art|lyrics|backups|profile-assets|plugins|scenes|wallpaper-catalog|dev-screenshots|legacy-none|(backup|restore)-[0-9a-f]{32})\z",
        RegexOptions.IgnoreCase);

    private static bool IsDefaultDataDir(string dir)
    {
        static string Norm(string d) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(d));
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        return NullWavePaths.DefaultDataDirs.Any(d => string.Equals(Norm(d), Norm(dir), comparison));
    }

    private static void EmptyDataDir(string dataDir, params string[] keep) =>
        Empty(new DirectoryInfo(dataDir), IsDefaultDataDir(dataDir)
            ? null
            : e => (e is DirectoryInfo ? OwnedFolder : OwnedFile).IsMatch(e.Name), keep);

    // One level at a time: a folder link or junction is removed as a link, never walked into.
    private static void Empty(DirectoryInfo dir, Func<FileSystemInfo, bool>? wanted, string[] keep)
    {
        foreach (var entry in dir.GetFileSystemInfos())
        {
            if (keep.Contains(entry.Name, StringComparer.OrdinalIgnoreCase) || wanted?.Invoke(entry) == false) continue;
            if (entry is not DirectoryInfo sub) { DeleteFile(entry.FullName); continue; }
            try
            {
                if (sub.LinkTarget == null) Empty(sub, null, keep);
                sub.Delete();
            }
            catch (Exception ex) { Log.Warning(ex, "[SecureDeleteService] Could not remove directory: {Dir}", sub.FullName); }
        }
    }

    private static void DeleteFile(string path)
    {
        try { File.Delete(path); }
        catch (Exception ex) { Log.Error(ex, "Delete failed for {Path}", path); }
    }
}