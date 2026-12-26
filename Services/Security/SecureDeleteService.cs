using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NullWave.Helpers;
using NullWave.Services.Security;
using Serilog;

namespace NullWave.Services;

/// <summary>What a wipe spares. Keys and logs always go.</summary>
public sealed record WipeOptions(bool KeepMusic = false, bool KeepSettings = false)
{
    // shortcut: a new settings file has to be listed here too, or "keep settings" would not keep it.
    private static readonly string[] SettingsNames = ["prefs.json", "keymap.json", "profile.json", "badges.json", "badges-override.json", "avatar.png", "profile-assets"];

    public string[] KeepNames => [.. (KeepMusic ? new[] { "downloads" } : []), .. (KeepSettings ? SettingsNames : [])];
}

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

    /// <summary>Deletes every saved API key.</summary>
    public void DeleteApiKeys() => _keyStore.DeleteAllKeys();

    /// <summary>Deletes the .log files in the logs folder (and does nothing if that folder is a link).</summary>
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
    /// was nothing to copy. Throws when the copy failed, and leaves no half copy: the wipe must not go on then.
    /// </summary>
    public static string? BackupBeforeWipe(string dataDir, string root, DateTime? now = null)
    {
        var files = new[] { "library.db", "library.db-wal", "library.db-shm", "prefs.json" }
            .Select(n => Path.Combine(dataDir, n)).Where(File.Exists).ToList();
        if (files.Count == 0) return null;
        var target = Path.Combine(root, "NullWave-before-wipe-" + (now ?? TimeProvider.System.GetLocalNow().DateTime).ToString("yyyyMMdd-HHmmss"));
        Directory.CreateDirectory(target);
        try
        {
            // SQLite writes the copy: the app still has the library open, and a checkpoint between two file copies would tear it.
            if (files[0].EndsWith("library.db", StringComparison.Ordinal) && VacuumInto(files[0], Path.Combine(target, "library.db")))
                files.RemoveAll(f => Path.GetFileName(f).StartsWith("library.db", StringComparison.Ordinal));
            foreach (var file in files) File.Copy(file, Path.Combine(target, Path.GetFileName(file)), overwrite: true);
            if (!SettingsSnapshot.Write(dataDir, SettingsSnapshot.PathFor(Path.Combine(target, "library.db"))))
                throw new IOException("The settings could not be copied to " + target);
            return target;
        }
        catch
        {
            try { Directory.Delete(target, true); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Log.Debug(ex, "[SecureDeleteService] Could not remove the half copy"); }
            throw;
        }
    }

    // False for a damaged library: its files are then copied as they are.
    private static bool VacuumInto(string from, string to)
    {
        try { using var db = new SQLite.SQLiteConnection(from, SQLite.SQLiteOpenFlags.ReadOnly); db.Execute("VACUUM INTO ?", to); return true; }
        catch (SQLite.SQLiteException ex) when (ex.Result is SQLite.SQLite3.Result.Corrupt or SQLite.SQLite3.Result.NonDBFile) { File.Delete(to); return false; }
        catch (SQLite.SQLiteException ex) { throw new IOException("The library could not be copied: " + ex.Message, ex); }
    }

    /// <summary>The backup made just before a wipe goes to the Documents folder (the home folder on a system without one), which the wipe never touches.</summary>
    public string? BackupBeforeWipe()
    {
        var documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        return BackupBeforeWipe(_nullwaveDir, documents.Length > 0 ? documents : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
    }

    private const string PendingMarker = "wipe.pending";
    private const string LockFile = "single.instance.lock";

    /// <summary>Marks the data folder to be emptied again at the next start, for files the running app still holds open (the database, logs).</summary>
    public void ScheduleLeftoverWipe(WipeOptions? options = null)
    {
        // The marker lists the names to spare, so the next start does not remove what the user chose to keep.
        try { File.WriteAllLines(Path.Combine(_nullwaveDir, PendingMarker), (options ?? new WipeOptions()).KeepNames.Prepend("1")); }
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
        string[] spared;
        try { spared = File.ReadAllLines(marker); } catch (IOException) { spared = []; }
        EmptyDataDir(dataDir, [PendingMarker, LockFile, .. spared]);
        DeleteFile(marker);
        return true;
    }

    /// <param name="musicDirs">Folders whose songs go to the Recycle Bin (the data folder's own is always included).</param>
    /// <returns>How many songs went to the Recycle Bin and how many could not (those stay where they are).</returns>
    public (int Moved, int Failed) DeleteEverything(WipeOptions? options = null, IEnumerable<string>? musicDirs = null, Func<string, bool>? recycle = null)
    {
        options ??= new WipeOptions();
        EnsureSafeToWipe(_nullwaveDir);

        DeleteApiKeys();
        DeleteLogs();

        // Songs first, while their folders still exist; never hard-deleted.
        var songs = options.KeepMusic ? (0, 0) : RecycleSongs(MusicFiles(MusicFolders(musicDirs)), recycle ?? RecycleBin.SendToRecycleBin);

        if (!Directory.Exists(_nullwaveDir)) return songs;

        EmptyDataDir(_nullwaveDir, options.KeepNames);

        // A library from before 0.5.0 in the old folder would be taken over again at the next start.
        var old = NullWavePaths.LegacyDatabasePath;
        if (IsDefaultDataDir(_nullwaveDir) && File.Exists(old))
            foreach (var part in new[] { "", "-wal", "-shm" }) DeleteFile(old + part);

        Log.Warning("NullWave data wiped: {Moved} songs to the Recycle Bin, {Failed} left in place", songs.Item1, songs.Item2);
        return songs;
    }

    /// <summary>The data folder's own downloads folder plus the folders given, each only if it exists and is not a drive root or the home folder.</summary>
    private IEnumerable<string> MusicFolders(IEnumerable<string>? extra)
    {
        var home = Path.TrimEndingDirectorySeparator(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
        return (extra ?? []).Prepend(Path.Combine(_nullwaveDir, "downloads"))
            .Select(d => Path.TrimEndingDirectorySeparator(Path.GetFullPath(d)))
            .Where(d => Directory.Exists(d) && d != Path.TrimEndingDirectorySeparator(Path.GetPathRoot(d) ?? d)
                        && !string.Equals(d, home, StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>The songs under the folders: audio files only, links not followed.</summary>
    public static List<string> MusicFiles(IEnumerable<string> folders) => folders
        .SelectMany(d => Directory.EnumerateFiles(d, "*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint }))
        .Where(AudioFiles.IsAudio).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    /// <summary>What a wipe would move, for the question that asks first.</summary>
    public (int Count, long Bytes) CountMusic(IEnumerable<string>? musicDirs)
    {
        var files = MusicFiles(MusicFolders(musicDirs));
        long bytes = 0;
        foreach (var f in files) try { bytes += new FileInfo(f).Length; } catch (IOException) { }
        return (files.Count, bytes);
    }

    /// <summary>Moves each song to the recycle bin and counts the ones that could not be moved.</summary>
    internal static (int Moved, int Failed) RecycleSongs(IEnumerable<string> files, Func<string, bool> recycle)
    {
        int moved = 0, failed = 0;
        foreach (var file in files) { if (recycle(file)) moved++; else failed++; }
        return (moved, failed);
    }

    // What NullWave creates at the top of its data folder (see NullWavePaths). NULLWAVE_HOME can point at a folder that also
    // holds the user's own files, so only these go there.
    // shortcut: a new file or folder in the data folder has to be added here, or a wipe of a custom folder leaves it behind.
    private static readonly Regex OwnedFile = new(
        @"^(library\.db|keys\.enc|prefs\.json|profile\.json|badges\.json|badges-override\.json|keymap\.json|avatar\.png|loudness\.json" +
        @"|enrich-tried\.json|file-ops\.json|weather_cache\.json|scrobble-backlog\.json|thumb-404-cache\.json|dev-control\.json|download-queue\.json" +
        @"|settings\.restoring\.zip|keep-covers|sync-counter|last-version\.txt|removed-files\.txt|wipe\.pending|single\.instance\.lock)" +
        @"(-wal|-shm|-journal|\.restoring|\.recovering|\.pre-restore|\.v1\.bak|\.v\d+-backup|\.(bad|damaged|rejected)-\d{8}-\d{6}|(\.[0-9a-f]{32})?\.tmp)*\z",
        RegexOptions.IgnoreCase);

    private static readonly Regex OwnedFolder = new(
        @"^(logs|downloads|art|lyrics|sound|backups|profile-assets|plugins|scenes|wallpaper-catalog|store-cache|dev-screenshots|legacy-none|(backup|restore)-[0-9a-f]{32})\z",
        RegexOptions.IgnoreCase);

    private static bool IsDefaultDataDir(string dir)
    {
        static string Norm(string d) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(d));
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        return NullWavePaths.DefaultDataDirs.Any(d => string.Equals(Norm(d), Norm(dir), comparison));
    }

    private static void EmptyDataDir(string dataDir, params string[] keep)
    {
        // Songs still here could not go to the Recycle Bin, or lie in ".trash" on a drive without one: never hard-delete them.
        var downloads = Path.Combine(dataDir, "downloads");
        if (Directory.Exists(downloads) && MusicFiles([downloads]).Count > 0) keep = [.. keep, "downloads"];
        Empty(new DirectoryInfo(dataDir), IsDefaultDataDir(dataDir)
            ? null
            : e => (e is DirectoryInfo ? OwnedFolder : OwnedFile).IsMatch(e.Name), keep);
    }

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