using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services.Metadata;
using Serilog;

namespace NullWave.Services;

public record LinkMismatch(Guid TrackId, string StoredTitle, string StoredArtist, string EmbeddedTitle, string EmbeddedArtist, string FilePath);
public record ArtistMergeGroup(string CanonicalName, List<string> Variants, int TotalTracks);
public record FileSyncReport(int Scanned, int Retagged, int Renamed, int Skipped, int Failed);

public partial class LibraryService : IDisposable
{
    private readonly DatabaseService _db;
    private readonly MetadataService? _metadata;
    private readonly PreferencesService? _prefs;
    private List<Track> _tracks;
    private readonly object _tracksLock = new();
    private readonly List<QueueEntry> _queue = new();

    private readonly Dictionary<string, Guid> _identityIndex = new();
    private readonly Dictionary<Guid, string[]> _identityKeys = new(); // what is in the index for each track
    private int _identityIndexVersion = -1;

    private System.Threading.Timer? _changeTimer;
    private int _changePending;

    public event EventHandler? LibraryChanged;
    public event EventHandler<Guid>? TrackRemovedFromLibrary;
    /// <summary>Removed songs are back (Undo).</summary>
    public event Action<IReadOnlyList<Track>>? TracksRestored;
    /// <summary>A duplicate (first) is about to be removed in favour of the kept track (second).</summary>
    public event Action<Guid, Track>? TrackMerged;
    /// <summary>Writes a backup copy of the library database to the given path.</summary>
    public void BackupDatabase(string path) => _db.BackupToPath(path);
    public event EventHandler? QueueChanged;
    public int StateVersion { get; private set; } = 0;

    public LibraryService(DatabaseService db, MetadataService? metadata = null, PreferencesService? prefs = null, bool startBackgroundWork = true)
    {
        _db = db;
        _metadata = metadata;
        _prefs = prefs;
        lock (_tracksLock) { _tracks = _db.LoadAll(); }
        MetadataService.FileTagsWritten += RefreshSourceHash;
        Log.Information("[LibraryService] Loaded {Count} tracks from DB", _tracks.Count);
        Log.Information("[LibraryService] By type: {Counts}",
            string.Join(", ", _tracks.GroupBy(t => t.MediaType).Select(g => $"{g.Key}={g.Count()}")));

        if (!startBackgroundWork) return;

        _ = Task.Run(CleanupBadUrls);
        _ = Task.Run(BackfillAlbumArt);
        _ = Task.Run(() => BackfillYouTubeThumbnails());
        _ = Task.Run(() => BackfillSoundCloudThumbnails());
        _ = Task.Run(SweepUnusedUserArt);
        _ = Task.Run(SquareNewCovers);

        _ = Task.Run(async () =>
        {
            await Task.Delay(1500);
            // Each picture once, and no more than the cache keeps: the rest would be decoded and thrown away again.
            var targets = GetAll().Select(t => t.AlbumArtPath).Where(p => !string.IsNullOrEmpty(p)).Distinct()
                .Where(File.Exists).Take(BitmapCacheService.MaxEntries).ToList();
            if (targets.Count == 0) return;

            var warmed = new List<Avalonia.Media.IImage>(targets.Count);
            int i = 0;
            foreach (var path in targets)
            {
                try
                {
                    var img = BitmapCacheService.DecodeSync(path!, 96);
                    if (img != null) warmed.Add(img);
                }
                catch { }
                if (++i % 40 == 0) await Task.Delay(8);
            }
            Log.Information("[LibraryService] Decoded {Count}/{Total} track art bitmaps", warmed.Count, targets.Count);
            BitmapPrewarm.PrewarmGpuTextures(warmed, 24, 96);
        });
    }

    /// <summary>
    /// S6: Returns true if the file is inside a NullWave-managed downloads directory.
    /// The default DownloadsDir is always managed. A user-configured DownloadDirectory
    /// is only treated as managed when the file's name contains the "[nw-" marker
    /// NullWave writes - so pointing this pref at a personal music folder doesn't
    /// silently retag everything in it.
    /// </summary>
    private bool IsManagedDownload(string? filePath)
        => TagWritePolicy.IsManagedDownload(
            filePath, NullWavePaths.DownloadsDir, _prefs?.Current.DownloadDirectory);

    /// <summary>Central rule for tag writes. All callers (Add, Sync, ForceClean) go through this.</summary>
    internal bool CanWriteTags(string? filePath)
        => TagWritePolicy.CanWrite(
            filePath,
            _prefs?.Current.TagWriteMode ?? TagWriteMode.DownloadsOnly,
            NullWavePaths.DownloadsDir,
            _prefs?.Current.DownloadDirectory);

    private void EnsureIdentityIndex()
    {
        if (_identityIndexVersion == StateVersion) return;
        _identityIndex.Clear();
        _identityKeys.Clear();
        foreach (var t in _tracks) Index(t);
        _identityIndexVersion = StateVersion;
    }

    private void Index(Track track)
    {
        var keys = _identityKeys[track.Id] = GetIdentityKeys(track).ToArray();
        foreach (var k in keys) _identityIndex.TryAdd(k, track.Id);
    }

    /// <summary>Puts the changed track in the list. The index stays good when nothing in it changed: an import saves every new song again for its cover and album.</summary>
    private void Replace(Track track)
    {
        lock (_tracksLock)
        {
            var idx = _tracks.FindIndex(t => t.Id == track.Id);
            if (idx >= 0) _tracks[idx] = track;
            var good = _identityIndexVersion == StateVersion && _identityKeys.TryGetValue(track.Id, out var keys) && keys.SequenceEqual(GetIdentityKeys(track));
            StateVersion++;
            _identityIndexVersion = good ? StateVersion : -1;
        }
    }

    private static IEnumerable<string> GetIdentityKeys(Track t)
    {
        if (!string.IsNullOrWhiteSpace(t.Url)) yield return $"url:{t.Url.ToLowerInvariant()}";
        if (!string.IsNullOrWhiteSpace(t.FilePath))
            yield return $"path:{(OperatingSystem.IsWindows() ? t.FilePath.ToLowerInvariant() : t.FilePath)}";

        var normTitle = TrackNormalizer.NormalizeForCompare(t.Title);
        var normArtist = TrackNormalizer.NormalizeForCompare(t.Artist);
        if (normTitle.Length > 0 && normArtist.Length > 0)
            yield return $"ta:{normArtist}|{normTitle}";
    }

    /// <summary>A snapshot copy of the whole library, safe to loop over while other threads add or remove tracks.</summary>
    public IReadOnlyList<Track> GetAll()
    {
        lock (_tracksLock) return _tracks.ToList().AsReadOnly();
    }

    /// <summary>Adds a track. Returns false (and logs why) if the file path contains "..", the file is missing, or a track with the same identity (url, file or title and artist) already exists. Also writes tags, starts cover extraction and tidies the title.</summary>
    public bool Add(Track track)
    {
        if (!string.IsNullOrEmpty(track.FilePath))
        {
            var importedPath = track.FilePath;
            if (importedPath.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                .Any(segment => string.Equals(segment, "..", StringComparison.Ordinal)))
            {
                Log.Warning("[LibraryService] Blocked invalid or traversal file path: {Path}", importedPath);
                return false;
            }

            string fullPath;
            try { fullPath = Path.GetFullPath(importedPath); }
            catch (Exception ex) when (ex is ArgumentException or IOException or NotSupportedException)
            {
                Log.Warning("[LibraryService] Blocked invalid or traversal file path: {Path}", importedPath);
                return false;
            }

            if (!File.Exists(fullPath))
            {
                Log.Warning("[LibraryService] Not added, the file does not exist: {Path}", importedPath);
                return false;
            }
            track.FilePath = fullPath;
        }

        lock (_tracksLock)
        {
            EnsureIdentityIndex();
            if (GetIdentityKeys(track).Any(k => _identityIndex.TryGetValue(k, out var existingId) && existingId != track.Id))
                return false;

            _tracks.Add(track);
            Index(track);
            StateVersion++;
            _identityIndexVersion = StateVersion;
        }

        _db.Insert(track);
        RememberRemoved(track.FilePath, removed: false); // added on purpose: the inbox may see it again
        OnLibraryChanged();

        UpdateFileTags(track);

        if (!string.IsNullOrEmpty(track.FilePath) && string.IsNullOrEmpty(track.AlbumArtPath) && _metadata != null)
        {
            _ = Task.Run(async () =>
            {
                try
                {
                    var artPath = await _metadata.ExtractAlbumArtAsync(track.FilePath);
                    if (!string.IsNullOrEmpty(artPath))
                    {
                        track.AlbumArtPath = artPath;
                        Update(track);
                    }
                }
                catch (Exception ex) { Log.Warning(ex, "Background album art extraction failed for {Path}", track.FilePath); }
            });
        }

        if (_prefs?.Current.AutoCleanMetadata == true)
        {
            // Callers (downloader, importer) already resolved artist/title; only tidy here, never re-split.
            var (cleanArtist, cleanTitle) = TrackNormalizer.TidyWithKnownArtist(track.Title, track.Artist);
            if (cleanTitle != track.Title || cleanArtist != track.Artist)
            {
                track.Title = cleanTitle;
                track.Artist = cleanArtist;
                Update(track);
            }
        }
        return true;
    }

    /// <summary>Puts a removed track back exactly as it was (Undo). The rules for new songs do not count here: its drive may be unplugged, or a second song may have the same name.</summary>
    public void Restore(Track track) => Restore([track]);

    /// <summary>The same for many tracks, saved in one transaction: one by one this froze the window for seconds.</summary>
    public void Restore(IReadOnlyList<Track> tracks)
    {
        List<Track> back;
        lock (_tracksLock)
        {
            var have = _tracks.Select(t => t.Id).ToHashSet();
            back = tracks.Where(t => have.Add(t.Id)).ToList();
            if (back.Count == 0) return;
            _tracks.AddRange(back);
            StateVersion++;
            _identityIndexVersion = -1;
        }
        _db.RunInTransaction(() => { foreach (var t in back) _db.Insert(t); });
        RememberRemoved(back.Select(t => t.FilePath), removed: false);
        TracksRestored?.Invoke(back);
        OnLibraryChanged();
    }

    /// <summary>Count tracks per source for sidebar filtering.</summary>
    public Dictionary<TrackSource, int> GetSourceCounts()
    {
        var counts = new Dictionary<TrackSource, int>();
        lock (_tracksLock)
        {
            foreach (var track in _tracks) counts[track.Source] = counts.GetValueOrDefault(track.Source) + 1;
        }
        return counts;
    }

    /// <summary>
    /// Removes a track and optionally recycles its file. Unmanaged (user-imported) files are
    /// NEVER deleted, even if recycleFile is true - they are only removed from the DB.
    /// </summary>
    public void Remove(Guid id, bool recycleFile = false)
    {
        if (TakeOut([id], remember: !recycleFile) is not [var track]) return;

        if (recycleFile && !string.IsNullOrEmpty(track.FilePath) && File.Exists(track.FilePath))
        {
            // Unified rule: only managed downloads may be recycled.
            if (IsManagedDownload(track.FilePath))
            {
                if (RecycleBin.SendToRecycleBin(track.FilePath))
                {
                    Log.Information("[LibraryService] Recycled file for track {Title}", track.Title);
                    LyricsFile.Remove(track.FilePath);
                }
                else
                    Log.Warning("[LibraryService] Failed to recycle file for track {Title}: {Path}", track.Title, track.FilePath);
            }
            else
            {
                Log.Warning("[LibraryService] Refused to recycle unmanaged user file: {Path}", track.FilePath);
            }
            if (File.Exists(track.FilePath)) RememberRemoved(track.FilePath, removed: true); // still there, so the inbox would add it again
        }
    }

    /// <summary>Removes many tracks at once, in one database transaction. No file is touched.</summary>
    public void Remove(IReadOnlyCollection<Guid> ids) => TakeOut(ids, remember: true);

    private List<Track> TakeOut(IReadOnlyCollection<Guid> ids, bool remember)
    {
        var wanted = ids.ToHashSet();
        List<Track> gone;
        lock (_tracksLock)
        {
            gone = _tracks.Where(t => wanted.Contains(t.Id)).ToList();
            if (gone.Count == 0) return gone;

            _tracks.RemoveAll(t => wanted.Contains(t.Id));
            StateVersion++;
            _identityIndexVersion = -1; // rebuilt on the next check: it may be stale here, and another track can share a key
        }

        int removedFromQueue;
        lock (_queue) removedFromQueue = _queue.RemoveAll(e => wanted.Contains(e.Track.Id));
        if (removedFromQueue > 0) QueueChanged?.Invoke(this, EventArgs.Empty);

        _db.RunInTransaction(() => { foreach (var t in gone) _db.Delete(t.Id); });
        if (remember) RememberRemoved(gone.Select(t => t.FilePath), removed: true);
        OnLibraryChanged();
        foreach (var t in gone) TrackRemovedFromLibrary?.Invoke(this, t.Id);
        return gone;
    }

    /// <summary>Replaces the stored copy of the track and queues the database write. Bumps <see cref="StateVersion"/> so views refresh.</summary>
    public void Update(Track track)
    {
        _db.UpdateAsync(track);
        Replace(track);
        OnLibraryChanged();
    }

    /// <summary>Same as <see cref="Update"/> but runs on a background thread, for metadata that arrives late.</summary>
    public Task UpdateTrackMetadataAsync(Track track)
    {
        return Task.Run(() =>
        {
            _db.UpdateAsync(track);
            Replace(track);
        });
    }

    /// <summary>Sorts by the chosen field. For Length, tracks with an unknown length go last in both directions.</summary>
    internal static IReadOnlyList<Track> SortTracks(IEnumerable<Track> source, SortField field, bool ascending, Playlist? playlist = null)
    {
        if (field == SortField.Custom) return source.ToList();
        return (field switch
        {
            SortField.Title => By(t => t.Title).ThenBy(t => t.Artist),
            SortField.Artist => By(t => t.Artist),
            SortField.Source => By(t => t.Source),
            SortField.PlayCount => By(t => t.PlayCount),
            SortField.LastPlayed => By(t => t.LastPlayed),
            SortField.Length => ascending
                ? source.OrderBy(t => t.Duration <= TimeSpan.Zero).ThenBy(t => t.Duration)
                : source.OrderBy(t => t.Duration <= TimeSpan.Zero).ThenByDescending(t => t.Duration),
            _ => By(t => playlist?.GetDateAdded(t.Id) ?? t.DateAdded)
        }).ThenBy(t => t.Title, StringComparer.OrdinalIgnoreCase).ToList();

        IOrderedEnumerable<Track> By<T>(Func<Track, T> key) => ascending ? source.OrderBy(key) : source.OrderByDescending(key);
    }

    /// <summary>Plain "contains" search in title and artist (case ignored); an empty query returns everything sorted.</summary>
    public IReadOnlyList<Track> Search(string query, SortField field = SortField.DateAdded, bool ascending = true)
    {
        if (string.IsNullOrWhiteSpace(query)) return GetSorted(field, ascending);
        List<Track> snapshot;
        lock (_tracksLock) snapshot = _tracks.ToList();
        var results = snapshot.Where(t => t.Title.Contains(query, StringComparison.OrdinalIgnoreCase) || t.Artist.Contains(query, StringComparison.OrdinalIgnoreCase));
        return SortTracks(results, field, ascending);
    }

    /// <summary>Full-text search through the database index; the ids of matches, or null if the index cannot answer.</summary>
    public HashSet<Guid>? SearchFts(string query) => _db.SearchFts(query);
    /// <summary>Rebuilds the full-text search index.</summary>
    public void RebuildFtsIndex() => _db.RebuildFtsIndex();
    /// <summary>Tracks from one source (local, YouTube...).</summary>
    public IReadOnlyList<Track> FilterBySource(TrackSource source) => GetAll().Where(t => t.Source == source).ToList();
    /// <summary>Tracks marked as favorite.</summary>
    public IReadOnlyList<Track> GetFavorites() => GetAll().Where(t => t.IsFavorite).ToList();
    /// <summary>The newest tracks by date added (20 by default).</summary>
    public IReadOnlyList<Track> GetRecentlyAdded(int count = 20) => GetAll().OrderByDescending(t => t.DateAdded).Take(count).ToList();

    /// <summary>The whole library sorted by one field.</summary>
    public IReadOnlyList<Track> GetSorted(SortField field, bool ascending = true)
    {
        var snapshot = GetAll();
        return SortTracks(snapshot, field, ascending);
    }

    /// <summary>Flips the favourite flag and saves. Unknown id: nothing happens.</summary>
    public void ToggleFavorite(Guid id)
    {
        Track? track;
        lock (_tracksLock) track = _tracks.FirstOrDefault(t => t.Id == id);
        if (track == null) return;
        track.IsFavorite = !track.IsFavorite;
        _db.UpdateAsync(track);
        StateVersion++;
    }

    /// <summary>Shows what sync has already saved.</summary>
    public void UseSynced(IReadOnlyCollection<SyncedSong> songs)
    {
        foreach (var (track, favorite, plays, last) in songs)
        {
            (track.IsFavorite, track.PlayCount, track.LastPlayed) = (favorite, plays, last);
            _db.UpdateAsync(track); // a save from before the sync may still be on its way
        }
        StateVersion++;
        OnLibraryChanged();
    }

    /// <summary>Counts one play, stamps the last-played time and adds a row to the song history when that is on. Unknown id: nothing happens.</summary>
    /// <returns>The id of the history row, for <see cref="UpdatePlaySeconds"/>; null when none was saved.</returns>
    public string? RecordPlay(Guid id, DateTime? startedUtc = null, double seconds = 0)
    {
        Track? track;
        lock (_tracksLock) track = _tracks.FirstOrDefault(t => t.Id == id);
        if (track == null) return null;
        track.PlayCount++;
        track.LastPlayed = DateTime.UtcNow;
        _db.UpdateAsync(track);
        StateVersion++;
        var play = SavePlay(track, startedUtc ?? DateTime.UtcNow.AddSeconds(-seconds), seconds);
        OnLibraryChanged(); // after the row, so that lists built from the history already see it
        return play;
    }

    /// <summary>True if another track already has the same identity key (see <see cref="Add"/>).</summary>
    public bool IsDuplicate(Track newTrack) => FindExisting(newTrack) != null;

    /// <summary>Another track of the library with the same link, file, or artist and title; null when there is none.</summary>
    public Track? FindExisting(Track probe)
    {
        lock (_tracksLock)
        {
            EnsureIdentityIndex();
            foreach (var key in GetIdentityKeys(probe))
                if (_identityIndex.TryGetValue(key, out var id) && id != probe.Id) return _tracks.FirstOrDefault(t => t.Id == id);
            return null;
        }
    }

    // The queue is changed from background threads (Remove runs in Task.Run) and from the UI thread,
    // so every access holds this lock. GetQueue hands out a copy. Events fire after the lock is released.
    /// <summary>A copy of the play queue, in order.</summary>
    public IReadOnlyList<QueueEntry> GetQueue() { lock (_queue) return _queue.ToList(); }
    /// <summary>Puts a library track in the queue as a manual entry. One already queued by hand is not added twice; one the app had lined up moves to the manual part.</summary>
    public void AddToQueue(Guid id)
    {
        Track? track;
        lock (_tracksLock) track = _tracks.FirstOrDefault(t => t.Id == id);
        if (track == null) return;
        lock (_queue)
        {
            if (_queue.Any(e => e.IsManual && e.Track.Id == track.Id)) return;
            _queue.RemoveAll(e => e.Track.Id == track.Id);
            int insertIndex = _prefs?.Current.QueueManualInsertAtBlockEnd == true ? _queue.FindIndex(e => !e.IsManual) : 0;
            if (insertIndex < 0) insertIndex = _queue.Count;
            _queue.Insert(insertIndex, new QueueEntry(track, IsManual: true));
        }
        QueueChanged?.Invoke(this, EventArgs.Empty);
    }
    // By reference: the same track can sit in the queue twice (manual + auto-fill), and QueueEntry is a record.
    /// <summary>The person moved an entry (null) or took this one out, so the queue is no longer as it was filled.</summary>
    public event Action<QueueEntry?>? QueueArrangedByHand;

    /// <summary>Removes this exact queue entry (by reference), so two entries of one track are told apart.
    /// <paramref name="byHand"/> is false when the app drops one that played or left its list.</summary>
    public void RemoveFromQueue(QueueEntry entry, bool byHand = true)
    {
        lock (_queue)
        {
            var i = _queue.FindIndex(x => ReferenceEquals(x, entry));
            if (i < 0) return;
            _queue.RemoveAt(i);
        }
        if (byHand) QueueArrangedByHand?.Invoke(entry);
        QueueChanged?.Invoke(this, EventArgs.Empty);
    }
    /// <summary>Puts one automatic entry at this place (clamped to the queue).</summary>
    public void InsertAutoQueue(int index, Track track)
    {
        lock (_queue) _queue.Insert(Math.Clamp(index, 0, _queue.Count), new QueueEntry(track, IsManual: false));
        QueueChanged?.Invoke(this, EventArgs.Empty);
    }
    /// <summary>Puts a saved queue back at start-up. Ignored if the queue already has entries.</summary>
    public void RestoreQueue(IEnumerable<QueueEntry> entries)
    {
        lock (_queue) { if (_queue.Count > 0) return; _queue.AddRange(entries); }
        QueueChanged?.Invoke(this, EventArgs.Empty);
    }
    /// <summary>Empties the queue.</summary>
    public void ClearQueue()
    {
        lock (_queue) { if (_queue.Count == 0) return; _queue.Clear(); }
        QueueChanged?.Invoke(this, EventArgs.Empty);
    }
    /// <summary>Removes the automatically filled entries and keeps the ones the person added.</summary>
    public void ClearAutoQueue()
    {
        lock (_queue) _queue.RemoveAll(e => !e.IsManual);
        QueueChanged?.Invoke(this, EventArgs.Empty);
    }
    /// <summary>Takes the first track off the queue and returns it, or null when the queue is empty.</summary>
    public Track? DequeueNext()
    {
        QueueEntry next;
        lock (_queue) { if (_queue.Count == 0) return null; next = _queue[0]; _queue.RemoveAt(0); }
        QueueChanged?.Invoke(this, EventArgs.Empty);
        return next.Track;
    }
    /// <summary>Tops up the automatic part of the queue to the "auto-fill size" setting (default 20) from the given candidates.</summary>
    public void FillQueue(IEnumerable<Track> autoTracks)
    {
        var target = _prefs?.Current.QueueAutoFillSize ?? 20;
        var candidates = autoTracks.Take(target).ToList(); // enumerate outside the lock
        lock (_queue)
        {
            var needed = target - _queue.Count(e => !e.IsManual);
            if (needed <= 0) return;
            _queue.AddRange(candidates.Take(needed).Select(t => new QueueEntry(t, IsManual: false)));
        }
        QueueChanged?.Invoke(this, EventArgs.Empty);
    }
    /// <summary>Moves one entry to a new position. False if either index is out of range.</summary>
    public bool MoveQueueItem(int from, int to)
    {
        lock (_queue)
        {
            if (from < 0 || to < 0 || from >= _queue.Count || to >= _queue.Count) return false;
            var e = _queue[from]; _queue.RemoveAt(from); _queue.Insert(to, e);
        }
        QueueArrangedByHand?.Invoke(null);
        QueueChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    /// <summary>Tells the pages that tracks changed. Changes within a quarter of a second become one event, raised on the UI thread.</summary>
    private void OnLibraryChanged()
    {
        if (Interlocked.Exchange(ref _changePending, 1) == 1) return;
        _changeTimer ??= new System.Threading.Timer(_ =>
        {
            Interlocked.Exchange(ref _changePending, 0);
            if (Avalonia.Application.Current is null) return; // only between two UI tests: there is no UI thread to post to, and posting then can crash
            Dispatcher.UIThread.Post(() => LibraryChanged?.Invoke(this, EventArgs.Empty));
        });
        _changeTimer.Change(250, Timeout.Infinite);
    }

    /// <summary>Stops listening for tag writes, stops the change timer and closes the database.</summary>
    public void Dispose()
    {
        MetadataService.FileTagsWritten -= RefreshSourceHash;
        _changeTimer?.Dispose();
        _db.Dispose();
    }
}