using System;
using System.IO;
using System.Linq;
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
    /// Run first thing at start, before anything opens a file: when the marker exists, deletes everything in the data folder except
    /// the single-instance lock, then the marker. Returns true when it ran.
    /// </summary>
    public static bool FinishPendingWipe(string dataDir)
    {
        var marker = Path.Combine(dataDir, PendingMarker);
        if (!File.Exists(marker)) return false;
        EnsureSafeToWipe(dataDir);
        foreach (var file in Directory.EnumerateFiles(dataDir, "*", SearchOption.AllDirectories))
            if (!file.Equals(marker, StringComparison.OrdinalIgnoreCase) && !Path.GetFileName(file).Equals(LockFile, StringComparison.OrdinalIgnoreCase))
                DeleteFile(file);
        foreach (var dir in Directory.EnumerateDirectories(dataDir))
        {
            try { Directory.Delete(dir, recursive: true); }
            catch (Exception ex) { Log.Warning(ex, "[SecureDeleteService] Could not remove directory: {Dir}", dir); }
        }
        DeleteFile(marker);
        return true;
    }

    public void DeleteEverything()
    {
        EnsureSafeToWipe(_nullwaveDir);

        DeleteApiKeys();
        DeleteLogs();

        if (!Directory.Exists(_nullwaveDir)) return;

        foreach (var file in Directory.EnumerateFiles(_nullwaveDir, "*", SearchOption.AllDirectories))
            DeleteFile(file);

        foreach (var dir in Directory.EnumerateDirectories(_nullwaveDir))
        {
            try { Directory.Delete(dir, recursive: true); }
            catch (Exception ex) { Log.Warning(ex, "[SecureDeleteService] Could not remove directory: {Dir}", dir); }
        }

        Log.Warning("NullWave data fully wiped");
    }

    private static void DeleteFile(string path)
    {
        try { File.Delete(path); }
        catch (Exception ex) { Log.Error(ex, "Delete failed for {Path}", path); }
    }
}