using System;
using System.Globalization;
using System.IO;
using System.Linq;
using NullWave.Helpers;
using SQLite;
using Serilog;

namespace NullWave.Services;

public partial class DatabaseService
{
    private void ApplyPendingRestore(string currentPath)
    {
        var restorePath = currentPath + ".restoring";
        if (!File.Exists(restorePath)) return;

        var backups = Path.Combine(Path.GetDirectoryName(currentPath)!, "backups");
        var preRestore = Path.Combine(backups, $"before-restore-{UtcTime.FileStamp()}.db");
        try
        {
            if (!IsValidDatabase(restorePath))
            {
                var rejected = $"{restorePath}.rejected-{UtcTime.FileStamp()}";
                File.Move(restorePath, rejected);
                Log.Error("[DatabaseService] Restore file failed the integrity check; current database kept. Moved to {Path}", rejected);
                return;
            }

            if (File.Exists(currentPath))
            {
                Directory.CreateDirectory(backups);
                File.Move(currentPath, preRestore, overwrite: true);
                MoveIfExists(currentPath + "-wal", preRestore + "-wal");
                MoveIfExists(currentPath + "-shm", preRestore + "-shm");
            }

            KeepCovers(currentPath);
            File.Move(restorePath, currentPath);
            MergeWal(preRestore);
            SettingsSnapshot.PairWith(preRestore);
            Log.Information("[DatabaseService] Restore applied. Previous database kept at {Path}", preRestore);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[DatabaseService] Failed to apply pending restore.");
            try
            {
                if (!File.Exists(currentPath) && File.Exists(preRestore))
                {
                    File.Move(preRestore, currentPath);
                    MoveIfExists(preRestore + "-wal", currentPath + "-wal");
                    MoveIfExists(preRestore + "-shm", currentPath + "-shm");
                }
            }
            catch (Exception rollbackEx)
            {
                Log.Error(rollbackEx, "[DatabaseService] Rollback failed; the previous database is at {Path}", preRestore);
            }
        }
    }

    /// <summary>Writes what is still in the -wal file into the database, so the .db alone is complete.</summary>
    internal static void MergeWal(string dbPath)
    {
        if (!File.Exists(dbPath + "-wal")) return;
        try
        {
            using (var conn = new SQLiteConnection(dbPath))
                conn.ExecuteScalar<string>("PRAGMA journal_mode=DELETE;");
            File.Delete(dbPath + "-shm");
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[DatabaseService] Could not merge the journal of {Path}", dbPath);
        }
    }

    /// <summary>Copies a database with what is still in its journal, as one complete file.</summary>
    private static void CopyDatabase(string from, string to)
    {
        File.Delete(to + "-wal"); // a stale one would be read into the copy
        File.Copy(from, to, overwrite: true);
        if (File.Exists(from + "-wal")) File.Copy(from + "-wal", to + "-wal");
        MergeWal(to);
    }

    /// <summary>A backup gets its real name only when it is complete and passes its check: half a copy (full disk) or a
    /// damaged one must not count as the newest backup or push a good one out.</summary>
    internal static bool CopyIfValid(string from, string target)
    {
        var temp = target + ".tmp";
        try
        {
            CopyDatabase(from, temp);
            if (!IsValidDatabase(temp)) return false;
            File.Move(temp, target, overwrite: true);
            return true;
        }
        finally
        {
            File.Delete(temp);
            File.Delete(temp + "-wal");
            File.Delete(temp + "-shm");
        }
    }

    /// <summary>Copies a backup next to the database, to be swapped in at the next start.</summary>
    internal static RestoreCheck StageRestore(string backupFile, string stagedPath)
    {
        CopyDatabase(backupFile, stagedPath);

        var check = !IsValidDatabase(stagedPath) ? RestoreCheck.Damaged
            : ReadSchemaVersion(stagedPath) > CurrentSchemaVersion ? RestoreCheck.NewerVersion
            : RestoreCheck.Ready;
        SettingsSnapshot.Stage(check == RestoreCheck.Ready ? backupFile : null, Path.GetDirectoryName(stagedPath)!);
        if (check != RestoreCheck.Ready) File.Delete(stagedPath);
        return check;
    }

    private static int ReadSchemaVersion(string path)
    {
        using var conn = new SQLiteConnection(path, SQLiteOpenFlags.ReadOnly);
        return conn.ExecuteScalar<int>("PRAGMA user_version;");
    }

    private static void MoveIfExists(string from, string to)
    {
        if (File.Exists(from)) File.Move(from, to, overwrite: true);
    }

    /// <summary>Table by table, so that a broken search index (it is rebuilt) does not condemn the library.</summary>
    private static bool TablesPass(SQLiteConnection db) =>
        db.QueryScalars<string>("SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'TracksFts%' AND name NOT LIKE 'sqlite_%';")
            .All(table => db.ExecuteScalar<string>($"PRAGMA quick_check(\"{table}\");") == "ok");

    /// <summary>Opens a database read-only and checks it has the Tracks table and passes the table checks. Any error means invalid.</summary>
    internal static bool IsValidDatabase(string path)
    {
        try
        {
            using var conn = new SQLiteConnection(path, SQLiteOpenFlags.ReadOnly);
            var hasTracks = conn.ExecuteScalar<int>(
                "SELECT count(*) FROM sqlite_master WHERE type='table' AND name='Tracks';");
            return hasTracks == 1 && TablesPass(conn);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[DatabaseService] Could not validate database file {Path}", path);
            return false;
        }
    }

    private void MigrateLegacyDatabaseIfNeeded(string currentPath)
    {
        try
        {
            if (File.Exists(currentPath)) return;

            string legacyPath = NullWavePaths.LegacyDatabasePath;

            if (File.Exists(legacyPath) &&
                !string.Equals(Path.GetFullPath(legacyPath), Path.GetFullPath(currentPath), StringComparison.OrdinalIgnoreCase))
            {
                Log.Information("[DatabaseService] Found legacy database at {LegacyPath}. Migrating to {CurrentPath}...", legacyPath, currentPath);

                File.Copy(legacyPath, currentPath, overwrite: false);

                if (File.Exists(legacyPath + "-wal")) File.Copy(legacyPath + "-wal", currentPath + "-wal", overwrite: false);
                if (File.Exists(legacyPath + "-shm")) File.Copy(legacyPath + "-shm", currentPath + "-shm", overwrite: false);

                Log.Information("[DatabaseService] Legacy database migration complete. Your tracks are back!");
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[DatabaseService] Failed to migrate legacy database.");
        }
    }

    /// <summary>
    /// A copy of the library before a different app version first opens it, whatever the rolling-backup settings say.
    /// The "before-" name keeps it out of pruning. The version is only recorded once the copy is good, so a failed
    /// copy (full disk) is tried again on the next start.
    /// </summary>
    // One per version change; the newest five are kept.
    internal static void BackupBeforeUpgrade(string dbPath, string backupDir, string version)
    {
        var marker = Path.Combine(Path.GetDirectoryName(dbPath)!, "last-version.txt");
        try
        {
            if (File.Exists(marker) && File.ReadAllText(marker).Trim() == version) return;
            if (File.Exists(dbPath))
            {
                Directory.CreateDirectory(backupDir);
                var target = Path.Combine(backupDir, $"before-{version}-{UtcTime.FileStamp()}.db");
                if (!CopyIfValid(dbPath, target)) return; // damaged: the file itself is set aside when it is opened
                SettingsSnapshot.Write(Path.GetDirectoryName(dbPath)!, SettingsSnapshot.PathFor(target));
                Log.Information("[DatabaseService] Backed up the library before running {Version}: {Backup}", version, target);
                File.WriteAllText(marker, version); // before pruning: or one stuck file means a new copy at every start
                PruneUpgradeBackups(backupDir);
            }
            File.WriteAllText(marker, version);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[DatabaseService] Could not back up the library before running {Version}", version);
        }
    }

    private const int UpgradeBackupsKept = 5;

    // Only the copies made before an upgrade ("before-<version>-schema<n>-<time>"), oldest first by that time.
    private static void PruneUpgradeBackups(string backupDir)
    {
        var old = Directory.GetFiles(backupDir, "before-*-schema*.db")
            .OrderByDescending(f => Path.GetFileNameWithoutExtension(f)[^"yyyyMMdd-HHmmss".Length..], StringComparer.Ordinal)
            .Skip(UpgradeBackupsKept);
        foreach (var file in old)
            try
            {
                File.Delete(file);
                File.Delete(SettingsSnapshot.PathFor(file));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Log.Debug(ex, "[DatabaseService] An old backup stays: {File}", file); }
    }

    /// <summary>
    /// Sets a damaged database aside (nothing is deleted) and puts the newest backup that passes its check in its
    /// place. Without one the app starts with an empty library.
    /// </summary>
    internal static DatabaseRecovery ReplaceDamaged(string dbPath, string backupDir)
    {
        // Automatic backups by the UTC stamp their names end in, those from a wrong clock after them; anything else (manual, replaced by a restore) last.
        var all = Directory.Exists(backupDir) ? Directory.GetFiles(backupDir, "*.db") : [];
        var good = all.OrderByDescending(f => IsAutomaticBackup(f))
            .ThenBy(IsFromTheFuture)
            .ThenByDescending(f => IsAutomaticBackup(f) ? Path.GetFileNameWithoutExtension(f)[^15..] : File.GetLastWriteTimeUtc(f).ToString("yyyyMMdd-HHmmss"), StringComparer.Ordinal)
            .FirstOrDefault(IsValidDatabase);

        // Ready before the damaged file moves: a copy that fails (full disk) leaves everything as it was.
        var ready = dbPath + ".recovering";
        if (good != null)
        {
            CopyDatabase(good, ready);
        }

        var damaged = $"{dbPath}.damaged-{UtcTime.FileStamp()}";
        KeepCovers(dbPath);
        File.Move(dbPath, damaged);
        MoveIfExists(dbPath + "-wal", damaged + "-wal");
        if (File.Exists(dbPath + "-shm")) File.Delete(dbPath + "-shm");
        if (good != null) File.Move(ready, dbPath);

        Log.Warning("[DatabaseService] Damaged library kept as {Damaged}; restored from {Backup}", damaged, good ?? "nothing");
        return new DatabaseRecovery(good != null);
    }

    private static bool IsAutomaticBackup(string path) =>
        System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(path), @"^(library|before-sync|before-\d[\w.+-]*)-\d{8}-\d{6}\.db$");

    // Made while the clock was ahead. Not the newest, whatever the name says: real backups come before it.
    private static bool IsFromTheFuture(string path) =>
        IsAutomaticBackup(path) && string.CompareOrdinal(Path.GetFileNameWithoutExtension(path)[^15..], UtcTime.FileStamp()) > 0;

    // 2: an older library does not know about newer covers, so the sweep would delete them.
    private static string KeepCoversMarker(string dbPath) => Path.Combine(Path.GetDirectoryName(dbPath)!, "keep-covers");
    private static void KeepCovers(string dbPath) => File.WriteAllText(KeepCoversMarker(dbPath), "");

    /// <summary>True for a month after the library was replaced by a backup.</summary>
    public bool RecentlyReplaced => File.Exists(KeepCoversMarker(DbPath))
        && DateTime.UtcNow - File.GetLastWriteTimeUtc(KeepCoversMarker(DbPath)) < TimeSpan.FromDays(30);

    private void CreateRollingBackupIfNeeded(string dbPath)
    {
        try
        {
            if (!File.Exists(dbPath)) return;
            if (new FileInfo(dbPath).Length < 10240) return;
            if (!(_prefs?.Current.EnableAutoBackups ?? true)) return;

            int retention = Math.Max(1, _prefs?.Current.BackupRetentionCount ?? 3);
            string backupDir = NullWavePaths.BackupsDir;
            Directory.CreateDirectory(backupDir);

            if (!BackupIsDue(dbPath, backupDir, DateTime.UtcNow)) return;

            string backupFileName = $"library-{UtcTime.FileStamp()}.db";
            string backupPath = Path.Combine(backupDir, backupFileName);

            if (!CopyIfValid(dbPath, backupPath))
            {
                Log.Warning("[DatabaseService] The library did not pass its check; older backups are kept");
                return;
            }

            SettingsSnapshot.Write(Path.GetDirectoryName(dbPath)!, SettingsSnapshot.PathFor(backupPath));
            Log.Information("[DatabaseService] Created rolling backup: {BackupFile}", backupFileName);
            PruneOldBackups(backupDir, retention);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[DatabaseService] Failed to create rolling backup.");
        }
    }

    /// <summary>
    /// A rolling backup is due when none exists, or the newest is over 24 hours old and the database changed since.
    /// Backups dated in the future do not count: they were made while the clock was wrong and would stop new ones until that day.
    /// </summary>
    internal static bool BackupIsDue(string dbPath, string backupDir, DateTime now)
    {
        var newest = Directory.GetFiles(backupDir, "library-*.db")
            .Select(f => TryParseBackupTime(f))
            .Where(t => t <= now)
            .OrderByDescending(t => t!.Value)
            .FirstOrDefault();

        if (newest == null) return true;
        if (now - newest.Value < TimeSpan.FromHours(24)) return false;

        var lastChange = new[] { dbPath, dbPath + "-wal" }
            .Where(f => File.Exists(f))
            .Max(f => File.GetLastWriteTimeUtc(f));

        return lastChange > newest.Value;
    }

    /// <summary>Reads the time from a "library-yyyyMMdd-HHmmss" backup file name, or null.</summary>
    internal static DateTime? TryParseBackupTime(string path)
    {
        var name = Path.GetFileNameWithoutExtension(path);
        const string prefix = "library-";
        if (!name.StartsWith(prefix, StringComparison.Ordinal)) return null;
        
        return DateTime.TryParseExact(name[prefix.Length..], "yyyyMMdd-HHmmss",
            CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var time)
            ? time
            : null;
    }

    /// <summary>Deletes all but the newest rolling backups. Those dated in the future go first, else they would push out every new one.</summary>
    internal static void PruneOldBackups(string backupDir, int retentionCount)
    {
        try
        {
            var backupFiles = Directory.GetFiles(backupDir, "library-*.db")
                .Select(f => new FileInfo(f))
                .OrderBy(f => IsFromTheFuture(f.Name))
                .ThenByDescending(f => f.Name, StringComparer.Ordinal)
                .ToList();

            if (backupFiles.Count > retentionCount)
            {
                var toDelete = backupFiles.Skip(retentionCount);
                foreach (var file in toDelete)
                {
                    file.Delete();
                    if (File.Exists(file.FullName + "-wal")) File.Delete(file.FullName + "-wal");
                    if (File.Exists(file.FullName + "-shm")) File.Delete(file.FullName + "-shm");
                    File.Delete(SettingsSnapshot.PathFor(file.FullName));
                    Log.Debug("[DatabaseService] Pruned old backup: {FileName}", file.Name);
                }
            }
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[DatabaseService] Failed to prune old backups.");
        }
    }

    /// <summary>Compacts the database file and logs the size before and after.</summary>
    public void Vacuum()
    {
        lock (_dbLock)
        {
            var sizeBefore = new FileInfo(DbPath).Length;
            _db.Execute("VACUUM;");
            var sizeAfter = new FileInfo(DbPath).Length;
            Log.Information("[DatabaseService] VACUUM complete: {Before}KB -> {After}KB", sizeBefore / 1024, sizeAfter / 1024);

            if (_ftsAvailable)
            {
                try { _db.Execute("INSERT INTO TracksFts(TracksFts) VALUES('rebuild');"); }
                catch (Exception ex) { Log.Warning(ex, "[DatabaseService] FTS rebuild after VACUUM failed"); }
            }
        }
    }

    /// <summary>Flushes pending writes and writes a backup to the given path through a temporary file, so a failure keeps the previous backup.</summary>
    public void BackupToPath(string targetPath)
    {
        FlushWrites();
        lock (_dbLock)
        {
            // Written beside the target and renamed, so a failure keeps the previous backup.
            var tmp = targetPath + ".tmp";
            if (File.Exists(tmp)) File.Delete(tmp);
            try
            {
                _db.Execute($"VACUUM INTO '{tmp.Replace("'", "''")}';");
                if (!IsValidDatabase(tmp)) throw new InvalidOperationException("Backup validation failed.");
                File.Move(tmp, targetPath, overwrite: true);
                SettingsSnapshot.Write(Path.GetDirectoryName(DbPath)!, SettingsSnapshot.PathFor(targetPath));
            }
            finally
            {
                if (File.Exists(tmp)) File.Delete(tmp);
            }
        }
    }
}