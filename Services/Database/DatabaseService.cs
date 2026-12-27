using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using NullWave.Helpers;
using NullWave.Models;
using SQLite;
using Serilog;

namespace NullWave.Services;

/// <param name="FromBackup">False: there was no usable backup, so the library started empty.</param>
public sealed record DatabaseRecovery(bool FromBackup);

public enum RestoreCheck { Ready, Damaged, NewerVersion }

public partial class DatabaseService : IDisposable
{
    /// <summary>The user_version this build writes. Raise it with every migration.</summary>
    internal const int CurrentSchemaVersion = 13;

    /// <summary>The library was last written by a newer NullWave.</summary>
    public bool FromNewerVersion { get; private set; }

    private readonly SQLiteConnection _db;
    private readonly PreferencesService? _prefs;
    private bool _disposed;
    private bool _ftsAvailable;
    public string DbPath { get; }

    private readonly object _dbLock = new();
    private readonly object _writeLock = new();
    private readonly Dictionary<Guid, Track> _pendingWrites = new();
    private readonly Channel<Guid> _writeSignal = Channel.CreateUnbounded<Guid>(
        new UnboundedChannelOptions { SingleReader = true });
    private Task? _writerTask;
    private readonly CancellationTokenSource _migrationCts = new();

    public int SchemaVersion
    {
        get { lock (_dbLock) return _db.ExecuteScalar<int>("PRAGMA user_version;"); }
    }

    public DatabaseService(PreferencesService? prefs = null)
    {
        _prefs = prefs;
        var path = NullWavePaths.DatabasePath;
        DbPath = path;

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        ApplyPendingRestore(path);
        MigrateLegacyDatabaseIfNeeded(path);
        // The schema counts too: a development build changes it while the app version stays the same.
        BackupBeforeUpgrade(path, NullWavePaths.BackupsDir, $"{NullWave.Helpers.AppVersionInfo.Current}-schema{CurrentSchemaVersion}");
        CreateRollingBackupIfNeeded(path);

        try { _db = Open(path); }
        catch (SQLiteException ex) when (ex.Result is SQLite3.Result.Corrupt or SQLite3.Result.NonDBFile)
        {
            Log.Error(ex, "[DatabaseService] The library database is damaged");
            Recovery = ReplaceDamaged(path, NullWavePaths.BackupsDir);
            _db = Open(path);
        }

        FromNewerVersion = SchemaVersion > CurrentSchemaVersion;
        MigrateSchema();
        EnsureFts5Index();

        Log.Information("[DatabaseService] Opened DB at {Path} with WAL mode enabled", path);
        
        _writerTask = Task.Run(WriterLoop);
    }

    /// <summary>Set when a damaged database was moved aside at this start.</summary>
    public DatabaseRecovery? Recovery { get; }

    private static SQLiteConnection Open(string path)
    {
        var db = new SQLiteConnection(path);
        try
        {
            db.ExecuteScalar<string>("PRAGMA journal_mode=WAL;");
            db.Execute("PRAGMA synchronous=NORMAL;");

            db.CreateTable<TrackRecord>();
            db.CreateTable<PlaylistRecord>();
            db.CreateTable<PlaylistTrackRecord>();
            db.CreateTable<PlaylistFolderRecord>();
            db.CreateTable<ListeningSegmentRecord>();
            db.CreateTable<PlayRecord>();
            db.CreateTable<FollowedListRecord>();
            db.CreateTable<FollowedItemRecord>();
            db.CreateTable<TransitionRecord>();
            db.CreateTable<GameRecord>();
            db.CreateTable<FollowedArtistRecord>();
            db.CreateTable<SeenReleaseRecord>();
            db.CreateTable<SyncItemRecord>();
            db.CreateTable<SyncPlayRecord>();
            db.CreateTable<SyncLinkRecord>();
            db.CreateTable<SyncJoinedRecord>();
            db.CreateTable<SyncQuestionRecord>();
            db.CreateTable<SyncDeviceRecord>();

            // A half-written file still opens; only reading its pages shows it. Table by table, so that a broken
            // search index (rebuildable) does not send the library back to an older backup.
            if (!TablesPass(db)) throw SQLiteException.New(SQLite3.Result.Corrupt, "a table did not pass its check");
            return db;
        }
        catch
        {
            db.Dispose(); // the file must be free to move aside
            throw;
        }
    }

    /// <summary>Queues a save of the track. Writes to the same track merge, and a background loop writes them one at a time, so callers never wait on the disk.</summary>
    public void UpdateAsync(Track track)
    {
        bool signal;
        lock (_writeLock)
        {
            signal = !_pendingWrites.ContainsKey(track.Id);
            _pendingWrites[track.Id] = track;
        }
        if (signal) _writeSignal.Writer.TryWrite(track.Id);
    }

    private async Task WriterLoop()
    {
        var reader = _writeSignal.Reader;
        var ids = new List<Guid>(WriteBatch);
        while (await reader.WaitToReadAsync())
        {
            // What is waiting goes into one transaction: a commit for each song made bulk changes about ten times slower.
            // Not all of it at once, so that others get the database in between.
            ids.Clear();
            while (ids.Count < WriteBatch && reader.TryRead(out var next)) ids.Add(next);
            if (!WriteBatchNow(ids)) await Task.Delay(500); // locked or full: not in a tight loop
        }
    }

    /// <summary>False when the database takes nothing now; what was not written is queued again.</summary>
    private bool WriteBatchNow(List<Guid> ids)
    {
        lock (_dbLock) // until the songs are on disk or queued again, or FlushWrites would return early
        {
            var tracks = new List<Track>(ids.Count);
            lock (_writeLock) foreach (var id in ids) if (_pendingWrites.Remove(id, out var track)) tracks.Add(track);
            if (RunInTransaction(() => tracks.ForEach(t => WriteQueued(t)))) return true;
            // A failed transaction takes the whole batch with it: then each song is saved by itself.
            for (var i = 0; i < tracks.Count; i++)
                try { WriteQueued(tracks[i]); }
                catch (SQLiteException ex)
                {
                    Log.Warning("[DatabaseService] The database takes nothing now ({Result}); {Count} saves wait", ex.Result, tracks.Count - i);
                    foreach (var track in tracks.Skip(i)) Requeue(track);
                    return false;
                }
            return true;
        }
    }

    private void Requeue(Track track)
    {
        lock (_writeLock)
            if (!_pendingWrites.TryAdd(track.Id, track)) return; // a newer save of this song waits already
        _writeSignal.Writer.TryWrite(track.Id);
    }

    private const int WriteBatch = 500;

    // Throws when it is worth trying again later; a song that can never be written is logged and dropped.
    private void WriteQueued(Track track)
    {
        try { UpdateTrackRecord(TrackRecord.FromTrack(track)); }
        catch (Exception ex) when (ex is not SQLiteException { Result: SQLite3.Result.Busy or SQLite3.Result.Locked or SQLite3.Result.Full or SQLite3.Result.IOError or SQLite3.Result.ReadOnly or SQLite3.Result.CannotOpen })
        {
            Log.Error(ex, "[DatabaseService] Queued write failed for {Id}", track.Id);
        }
    }

    /// <summary>Blocks until every queued save has reached the database. Call before reading back or closing.</summary>
    /// <returns>False when the database stayed locked or full: the saves still wait.</returns>
    public bool FlushWrites()
    {
        var waited = System.Diagnostics.Stopwatch.StartNew();
        while (true)
        {
            // The writer holds the database while songs are neither on disk nor queued: look only when it is free.
            lock (_dbLock) lock (_writeLock) if (_pendingWrites.Count == 0) return true;
            if (waited.Elapsed > FlushPatience)
            {
                Log.Warning("[DatabaseService] Queued saves could not be written in {Seconds} s", (int)FlushPatience.TotalSeconds);
                return false;
            }
            Thread.Sleep(5);
        }
    }

    internal TimeSpan FlushPatience { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>True when the library could not be read, so "no track uses this file" must not be trusted.</summary>
    public bool LoadFailed { get; private set; }

    /// <summary>Reads every track. On a read error it returns an empty list and sets <see cref="LoadFailed"/> rather than throwing.</summary>
    public List<Track> LoadAll()
    {
        lock (_dbLock)
        {
            try
            {
                var tracks = _db.Table<TrackRecord>().ToList().Select(r => r.ToTrack()).ToList();
                // sqlite-net ends a query quietly on a read error, so a short list is the only sign. COUNT does throw.
                LoadFailed = tracks.Count < _db.ExecuteScalar<int>("SELECT COUNT(*) FROM Tracks");
                return tracks;
            }
            catch (Exception ex)
            {
                LoadFailed = true;
                Log.Error(ex, "[DatabaseService] Failed to load tracks");
                return new List<Track>();
            }
        }
    }

    /// <summary>Adds the track, or updates it if the id already exists. Errors are logged, not thrown.</summary>
    public void Insert(Track track)
    {
        try { SaveTrackRecord(TrackRecord.FromTrack(track)); }
        catch (Exception ex) { Log.Error(ex, "[DatabaseService] Insert failed for {Title}", track.Title); }
    }

    /// <summary>Saves changes to an existing track. Never inserts, so a late background save cannot bring back a deleted track.</summary>
    public void Update(Track track) => TryUpdate(track);

    /// <summary>Saves the track now and says whether that worked, for callers that must undo something when it did not.</summary>
    public bool TryUpdate(Track track)
    {
        try { UpdateTrackRecord(TrackRecord.FromTrack(track)); return true; }
        catch (Exception ex) { Log.Error(ex, "[DatabaseService] Update failed for {Title}", track.Title); return false; }
    }

    // Update never inserts: a background job saving a track the user already deleted must not bring it back.
    private void UpdateTrackRecord(TrackRecord record)
    {
        lock (_dbLock) _db.Update(record);
    }

    private void SaveTrackRecord(TrackRecord record)
    {
        lock (_dbLock)
        {
            _db.RunInTransaction(() =>
            {
                if (_db.Find<TrackRecord>(record.Id) == null) _db.Insert(record);
                else _db.Update(record);
            });
        }
    }

    /// <summary>Removes the track and drops any queued save for it.</summary>
    public void Delete(Guid id)
    {
        lock (_dbLock)
        {
            lock (_writeLock) _pendingWrites.Remove(id);
            try { _db.Delete<TrackRecord>(id.ToString()); }
            catch (Exception ex) { Log.Error(ex, "[DatabaseService] Delete failed for {Id}", id); }
        }
    }

    /// <summary>Runs the action in one database transaction (all or nothing). A failure rolls back and is logged.</summary>
    public bool RunInTransaction(Action action)
    {
        lock (_dbLock)
        {
            try { _db.RunInTransaction(action); return true; }
            catch (Exception ex) { Log.Error(ex, "[DatabaseService] Transaction failed"); return false; }
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _migrationCts.Cancel();
        _writeSignal.Writer.TryComplete();
        try { _writerTask?.Wait(2000); } catch { }
        lock (_dbLock)
        {
            // Saves that found the database locked: one last try.
            List<Track> left;
            lock (_writeLock) { left = [.. _pendingWrites.Values]; _pendingWrites.Clear(); }
            foreach (var track in left)
                try { WriteQueued(track); }
                catch (SQLiteException ex) { Log.Error(ex, "[DatabaseService] {Count} saves are lost: the database could not be written at the end", left.Count); break; }
            try { _db.ExecuteScalar<string>("PRAGMA wal_checkpoint(TRUNCATE);"); } catch { }
            _db.Close();
        }
        _migrationCts.Dispose();
    }
}