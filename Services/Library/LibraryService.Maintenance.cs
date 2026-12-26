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

public partial class LibraryService
{
    /// <summary>Saves many tracks in one transaction: one by one, each waits for the disk.</summary>
    private void SaveAll(IEnumerable<Track> tracks) => _db.RunInTransaction(() => { foreach (var t in tracks) _db.Update(t); });

    /// <summary>Saves keys made by <see cref="SongKeys"/>. A song that was removed or got another file meanwhile is skipped. Returns how many were saved.</summary>
    public int SaveSongKeys(IReadOnlyList<(Guid Id, string File, string Hash)> keys)
    {
        if (keys.Count == 0) return 0;
        var songs = GetAll().ToDictionary(t => t.Id);
        var changed = new List<Track>();
        foreach (var (id, file, hash) in keys)
            if (songs.TryGetValue(id, out var track) && track.FilePath == file) { track.ContentHash = hash; changed.Add(track); }
        SaveAll(changed);
        return changed.Count;
    }

    private void CleanupBadUrls()
    {
        List<Track> bad;
        lock (_tracksLock)
        {
            bad = _tracks.Where(t => !string.IsNullOrEmpty(t.Url)
                                     && !SourceDetector.IsPlayableUrl(t.Url)
                                     && string.IsNullOrEmpty(t.FilePath)
                                     && !t.IsOffline).ToList();
        }
        if (bad.Count == 0) return;

        foreach (var t in bad)
        {
            t.IsOffline = true;
            Log.Warning("[LibraryService] Found unplayable URL, marking as offline: {Url}", t.Url);
        }
        SaveAll(bad);
        StateVersion++;
        Log.Information("[LibraryService] Marked {Count} bad tracks as offline in DB", bad.Count);
    }

    /// <summary>For tracks whose file is gone, looks among audio files no track uses for a match (like <see cref="TryRelink"/>) and points the track at it. Returns how many were fixed.</summary>
    public int RelinkMissingFiles()
    {
        var missing = GetAll().Where(t => !string.IsNullOrEmpty(t.FilePath) && !File.Exists(t.FilePath)).ToList();
        if (missing.Count == 0) return 0;

        var orphans = EnumerateUnlinkedAudio().ToList();
        if (orphans.Count == 0) return 0;

        int relinked = 0;

        foreach (var track in missing)
        {
            var match = orphans.FirstOrDefault(RelinkMatcher(track));

            if (match != null)
            {
                track.FilePath = match;
                _db.Update(track);
                orphans.Remove(match);
                relinked++;
                Log.Information("[LibraryService] Relinked track {Title} to {Path}", track.Title, match);
            }
        }

        if (relinked > 0) StateVersion++;
        Log.Information("[LibraryService] Auto-relinked {Count} missing tracks using filename suffixes.", relinked);
        return relinked;
    }

    /// <summary>Same, for one track. False if its file exists or no unlinked file matches.</summary>
    public bool TryRelink(Track track)
    {
        if (track == null || string.IsNullOrEmpty(track.FilePath) || File.Exists(track.FilePath))
            return false;

        var match = EnumerateUnlinkedAudio().FirstOrDefault(RelinkMatcher(track));

        if (match == null) return false;

        track.FilePath = match;
        _db.Update(track);
        StateVersion++;

        Log.Information("[LibraryService] TryRelink repaired {Title} -> {Path}", track.Title, match);
        return true;
    }

    /// <summary>The library was not read, or only in part: a song that is missing here may still exist.</summary>
    internal bool LoadFailed => _db.LoadFailed;

    /// <summary>Full paths of every file a track points at.</summary>
    internal HashSet<string> LinkedFiles() =>
        GetAll().Where(t => !string.IsNullOrEmpty(t.FilePath)).Select(t => Path.GetFullPath(t.FilePath!)).ToHashSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>Downloaded audio that no track points at: a file belongs to one track.</summary>
    private IEnumerable<string> EnumerateUnlinkedAudio()
    {
        if (LoadFailed) return []; // a file may belong to a song that could not be read
        var linked = LinkedFiles();
        return EnumerateDownloadedAudio().Where(f => !linked.Contains(Path.GetFullPath(f)));
    }

    private Func<string, bool> RelinkMatcher(Track track)
    {
        // A missing folder usually means an unplugged drive: then only a file carrying this track's own id or video id may
        // replace the path (that still repairs a moved folder), never a look-alike name.
        var folderThere = FolderReachable(track.FilePath!);
        var urlId = ExtractYouTubeId(track.Url);
        var id8 = track.Id.ToString("N")[..8];
        var wanted = folderThere ? TrackNormalizer.NormalizeForCompare($"{track.Artist} - {track.Title}") : string.Empty;
        return f => MatchesRelinkCandidate(f, id8, urlId, wanted);
    }

    /// <summary>
    /// Audio files in every folder NullWave downloads into (the chosen folder and the built-in one),
    /// subfolders included. A folder that is missing or unreadable is logged and skipped, so one
    /// unplugged drive does not stop repairs in the other folder.
    /// </summary>
    private IEnumerable<string> EnumerateDownloadedAudio()
    {
        var active = NullWavePaths.ResolveDownloadsDir(_prefs?.Current.DownloadDirectory);
        foreach (var (dir, _) in NullWavePaths.ManagedDownloadFolders(active))
        {
            List<string> files;
            try
            {
                if (!Directory.Exists(dir)) continue;
                files = Directory.EnumerateFiles(dir, "*.*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true })
                    .Where(AudioFiles.IsAudio)
                    .ToList();
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "[LibraryService] Cannot scan download folder {Dir}", dir);
                continue;
            }
            foreach (var f in files) yield return f;
        }
    }

    /// <summary>
    /// Matches either the legacy [nw-id8-videoId] format, the new FileNamer [nw-id8] format,
    /// or falls back to a normalized "Artist - Title" comparison.
    /// </summary>
    private static bool MatchesRelinkCandidate(string filePath, string id8, string? urlId, string wanted)
    {
        var fileName = Path.GetFileNameWithoutExtension(filePath);

        // New FileNamer format: "... [nw-{id8}]"
        if (fileName.Contains($"[nw-{id8}]", StringComparison.OrdinalIgnoreCase)) return true;

        // Legacy format: "... [nw-{id8}-{videoId}]"
        if (fileName.Contains($"[nw-{id8}-", StringComparison.OrdinalIgnoreCase)) return true;

        // Legacy video-id-only suffix
        if (urlId != null && fileName.Contains($"-{urlId}]", StringComparison.OrdinalIgnoreCase)) return true;

        // Normalized-name fallback for files renamed by older Sync versions.
        // Guard: a track with empty artist/title has an empty wanted key, which would
        // match any other empty-named file. Only match when wanted is non-empty.
        return !string.IsNullOrWhiteSpace(wanted)
            && TrackNormalizer.NormalizeForCompare(fileName) == wanted;
    }

    private static string? ExtractYouTubeId(string? url)
    {
        if (string.IsNullOrEmpty(url)) return null;
        var match = Regex.Match(url, @"(?:v=|\/)([0-9A-Za-z_-]{11})");
        return match.Success ? match.Groups[1].Value : null;
    }

    private async Task BackfillAlbumArt()
    {
        if (_metadata == null) return;
        List<Track> targets;
        lock (_tracksLock)
        {
            targets = _tracks.Where(t => string.IsNullOrEmpty(t.AlbumArtPath) &&
                                         !string.IsNullOrEmpty(t.FilePath)).ToList();
        }
        targets = targets.Where(t => File.Exists(t.FilePath)).ToList(); // disk checks stay outside the lock
        if (targets.Count == 0) return;

        await Task.Delay(1500);

        var results = new List<(Track Track, string Path)>();
        int count = 0;
        foreach (var t in targets)
        {
            try
            {
                var art = await _metadata.ExtractAlbumArtAsync(t.FilePath!);
                if (!string.IsNullOrEmpty(art)) results.Add((t, art));
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "[LibraryService] Art backfill failed for {Path}", t.FilePath);
            }
            if (++count % 25 == 0) await Task.Delay(16);
        }
        ApplyArtBatch(results);
    }

    private void BackfillYouTubeThumbnails(CancellationToken ct = default)
    {
        List<Track> yt;
        lock (_tracksLock) { yt = _tracks.Where(t => t.Source == TrackSource.YouTube && string.IsNullOrEmpty(t.AlbumArtPath) && !string.IsNullOrEmpty(t.Url)).ToList(); }
        if (yt.Count == 0) return;

        var results = new List<(Track Track, string Path)>();
        foreach (var t in yt)
        {
            if (ct.IsCancellationRequested) break; // keep what was fetched; the rest is fetched next start
            try
            {
                var id = YouTubeMetadataFetcher.ExtractYouTubeId(t.Url!);
                if (string.IsNullOrEmpty(id)) continue;
                var path = YouTubeMetadataFetcher.FetchThumbnailAsync(id).GetAwaiter().GetResult();
                if (!string.IsNullOrEmpty(path)) results.Add((t, path));
            }
            catch (Exception ex) { Log.Warning(ex, "[LibraryService] YT thumb backfill failed for {Title}", t.Title); }
        }
        ApplyArtBatch(results);
    }

    private void BackfillSoundCloudThumbnails(CancellationToken ct = default)
    {
        List<Track> sc;
        lock (_tracksLock) { sc = _tracks.Where(t => t.Source == TrackSource.SoundCloud && string.IsNullOrEmpty(t.AlbumArtPath) && !string.IsNullOrEmpty(t.Url)).ToList(); }
        if (sc.Count == 0) return;

        var fetcher = new YtDlpMetadataFetcher("SoundCloud");
        var results = new List<(Track Track, string Path)>();
        var metaUpdates = new List<(Track Track, string? Title, string? Artist)>();

        static bool NoTitle(Track t) => t.Title == t.Url || string.IsNullOrWhiteSpace(t.Title);
        static bool NoArtist(Track t) => t.Artist == "Unknown" || string.IsNullOrWhiteSpace(t.Artist);

        foreach (var t in sc)
        {
            if (ct.IsCancellationRequested) break;
            try
            {
                var (title, artist, thumb, _) = fetcher.FetchAsync(t.Url!).GetAwaiter().GetResult();
                if (!string.IsNullOrEmpty(thumb) && string.IsNullOrEmpty(t.AlbumArtPath)) results.Add((t, thumb));

                string? newTitle = null, newArtist = null;
                if (NoTitle(t) && !string.IsNullOrWhiteSpace(title)) newTitle = title;
                if (NoArtist(t) && !string.IsNullOrWhiteSpace(artist)) newArtist = artist;
                if (newTitle != null || newArtist != null) metaUpdates.Add((t, newTitle, newArtist));
            }
            catch (Exception ex) { Log.Warning(ex, "[LibraryService] SC backfill failed for {Title}", t.Title); }
        }

        if (results.Count == 0 && metaUpdates.Count == 0) return;

        Dispatcher.UIThread.Post(() =>
        {
            // A cover, title or artist the person set while the search ran stays.
            results.RemoveAll(r => !string.IsNullOrEmpty(r.Track.AlbumArtPath) && File.Exists(r.Track.AlbumArtPath));
            foreach (var (t, p) in results) t.AlbumArtPath = p;
            foreach (var (t, ti, ar) in metaUpdates)
            {
                if (ti != null && NoTitle(t)) t.Title = ti;
                if (ar != null && NoArtist(t)) t.Artist = ar;
            }
            StateVersion++;
            _ = Task.Run(() => SaveAll(results.Select(r => r.Track).Concat(metaUpdates.Select(m => m.Track))));
        });
    }

    private void ApplyArtBatch(List<(Track Track, string Path)> results)
    {
        if (results.Count == 0) return;
        Dispatcher.UIThread.Post(() =>
        {
            // A cover picked while the search ran stays.
            results.RemoveAll(r => !string.IsNullOrEmpty(r.Track.AlbumArtPath) && File.Exists(r.Track.AlbumArtPath));
            foreach (var (t, p) in results) t.AlbumArtPath = p;
            StateVersion++;
            _ = Task.Run(() => SaveAll(results.Select(r => r.Track)));
        });
    }

    /// <summary>Deletes the cached YouTube thumbnails (files named yt_...) and clears those tracks' covers so the backfill fetches them again. Returns how many tracks were cleared.</summary>
    public int RefetchYouTubeThumbnails()
    {
        List<Track> affected;
        lock (_tracksLock)
        {
            affected = _tracks.Where(t => !string.IsNullOrEmpty(t.AlbumArtPath) &&
                                          Path.GetFileName(t.AlbumArtPath!)
                                              .StartsWith("yt_", StringComparison.OrdinalIgnoreCase))
                .ToList();
        }
        if (affected.Count == 0) return 0;

        int deleted = 0;
        foreach (var t in affected)
        {
            var path = t.AlbumArtPath!;
            try { if (File.Exists(path)) { File.Delete(path); deleted++; } } catch { }
            BitmapCacheService.InvalidatePath(path);
            t.AlbumArtPath = null;
        }

        SaveAll(affected);
        StateVersion++;
        Dispatcher.UIThread.Post(() => LibraryChanged?.Invoke(this, EventArgs.Empty));

        Log.Information("[LibraryService] YouTube thumb heal: cleared {Count} path(s), deleted {Deleted} file(s)",
            affected.Count, deleted);
        return affected.Count;
    }

    /// <summary>Looks again for missing YouTube and SoundCloud covers.</summary>
    public void RebackfillThumbnails(CancellationToken ct = default) { BackfillYouTubeThumbnails(ct); BackfillSoundCloudThumbnails(ct); }

    /// <summary>Re-reads the cover from the audio file. A cover the person chose themselves, or a file without a picture, is left alone.</summary>
    public async Task RefreshAlbumArtAsync(Track t)
    {
        if (_metadata == null || string.IsNullOrEmpty(t.FilePath) || NullWavePaths.IsCustomArt(t.AlbumArtPath)) return;
        // A file without a picture ("Cover inside audio files": None) keeps the library cover.
        if (await _metadata.ExtractAlbumArtAsync(t.FilePath!) is not { } art) return;
        t.AlbumArtPath = art;
        _db.Update(t);
        StateVersion++;
        OnLibraryChanged();
    }

    /// <summary>Clears every automatic cover from the library and deletes the cached cover files; covers the person picked are kept. Returns how many tracks were cleared.</summary>
    public int ClearAllArt()
    {
        List<Track> targets;
        lock (_tracksLock) { targets = _tracks.Where(t => !string.IsNullOrEmpty(t.AlbumArtPath) && !NullWavePaths.IsUserArt(t.AlbumArtPath)).ToList(); }
        if (targets.Count == 0) return 0;

        foreach (var t in targets) t.AlbumArtPath = null;
        SaveAll(targets);
        StateVersion++;

        Dispatcher.UIThread.Post(() => LibraryChanged?.Invoke(this, EventArgs.Empty));
        // The art folder also holds playlist covers (pl_) and the imported wallpaper; only track art is cache.
        try { if (Directory.Exists(NullWavePaths.ArtCacheDir)) foreach (var f in Directory.EnumerateFiles(NullWavePaths.ArtCacheDir).Where(IsTrackArtCache)) try { File.Delete(f); } catch { } } catch { }
        return targets.Count;
    }

    /// <summary>True for a cover file NullWave cached for a track (not the person's own picture, a playlist cover or a wallpaper), so it is safe to delete.</summary>
    internal static bool IsTrackArtCache(string path)
    {
        var name = Path.GetFileName(path);
        return !NullWavePaths.IsUserArt(path)
            && !name.StartsWith("pl_", StringComparison.OrdinalIgnoreCase)
            && !name.StartsWith("wallpaper", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Reads the length from the file for tracks that have none yet. Returns how many were filled in.</summary>
    public int BackfillDurations()
    {
        if (_metadata == null) return 0;
        int updated = 0;
        var targets = GetAll().Where(t => t.Duration == TimeSpan.Zero && !string.IsNullOrEmpty(t.FilePath) && File.Exists(t.FilePath)).ToList();
        foreach (var t in targets)
        {
            var (_, _, dur) = _metadata.FetchFromLocalFile(t.FilePath!);
            if (dur > TimeSpan.Zero) { t.Duration = dur; Update(t); updated++; }
        }
        return updated;
    }

    /// <summary>Counts tracks whose file is missing. With removeDeadEntries it clears the path too, but only if the folder is there: a missing folder is probably an unplugged drive, so its paths are kept.</summary>
    public (int total, int missing, int removed) RepairPaths(bool removeDeadEntries = false)
    {
        var withPath = GetAll().Where(t => !string.IsNullOrEmpty(t.FilePath)).ToList();
        int missing = 0, removed = 0;
        foreach (var t in withPath)
        {
            if (File.Exists(t.FilePath)) continue;
            missing++;
            // A missing folder usually means an unplugged or offline drive: keep the path for when it is back.
            if (removeDeadEntries && FolderReachable(t.FilePath!)) { t.FilePath = null; _db.Update(t); removed++; }
        }
        if (removed > 0) StateVersion++;
        return (withPath.Count, missing, removed);
    }

    /// <summary>Scans a folder for audio files no track uses and links each to a track that has no working file. A file matches when its name equals the title and names the artist; failing that, when it contains all the words of a title of two or more words. Returns how many were linked.</summary>
    public int ReimportAssets(string dir)
    {
        if (!Directory.Exists(dir)) return 0;
        var all = GetAll();
        var linked = all.Where(t => !string.IsNullOrEmpty(t.FilePath)).Select(t => t.FilePath!).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var files = Directory.EnumerateFiles(dir, "*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true }).Where(AudioFiles.IsAudio)
            .Where(f => !linked.Contains(f)).ToList(); // a file belongs to one track
        // A missing folder usually means an unplugged drive: that path is right, leave it.
        var candidates = all.Where(t => string.IsNullOrEmpty(t.FilePath)
            || (!File.Exists(t.FilePath) && FolderReachable(t.FilePath!))).ToList();

        var matchedIds = new HashSet<Guid>(); var matchedFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase); var toUpdate = new List<Track>();
        foreach (var f in files)
        {
            var name = Path.GetFileNameWithoutExtension(f);
            var exact = candidates.FirstOrDefault(t => !matchedIds.Contains(t.Id) && string.Equals(t.Title, name, StringComparison.OrdinalIgnoreCase) && NamesArtist(f, t.Artist));
            if (exact != null) { exact.FilePath = f; matchedIds.Add(exact.Id); matchedFiles.Add(f); toUpdate.Add(exact); continue; }
        }

        var titleWords = candidates.Select(t => (Track: t, Words: Tokenize(t.Title))).Where(c => c.Words.Count >= 2).ToList();
        foreach (var f in files)
        {
            if (matchedFiles.Contains(f)) continue;
            var fTok = Tokenize(Path.GetFileNameWithoutExtension(f));
            if (fTok.Count == 0) continue;
            var match = titleWords.FirstOrDefault(c => !matchedIds.Contains(c.Track.Id) && c.Words.IsSubsetOf(fTok) && NamesArtist(f, c.Track.Artist)).Track;
            if (match != null) { match.FilePath = f; matchedIds.Add(match.Id); matchedFiles.Add(f); toUpdate.Add(match); }
        }

        if (toUpdate.Count > 0) { SaveAll(toUpdate); StateVersion++; }
        return toUpdate.Count;
    }

    /// <summary>A known artist must be named by the file or its folder, else two songs with one title get swapped.</summary>
    private static bool NamesArtist(string file, string artist)
    {
        if (TrackNormalizer.IsPlaceholderArtist(artist)) return true;
        var words = Tokenize($"{Path.GetFileName(Path.GetDirectoryName(file))} {Path.GetFileNameWithoutExtension(file)}");
        // shortcut: an artist of only 1-2 Latin letters has no words to compare, so is not checked.
        return TrackNormalizer.SplitArtistCredits(artist).Any(a => Tokenize(a).IsSubsetOf(words));
    }

    /// <summary>Compares each track's title and artist with the tags in its file (loosely: decorations, "feat." and accents are ignored) and lists the ones that still differ. Changes nothing.</summary>
    public (int Checked, List<LinkMismatch> Mismatches) VerifyLinks()
    {
        var mismatches = new List<LinkMismatch>();
        if (_metadata == null) return (0, mismatches);
        var withFile = GetAll().Where(t => !string.IsNullOrEmpty(t.FilePath) && File.Exists(t.FilePath)).ToList();
        foreach (var t in withFile)
        {
            try
            {
                var (eT, eA, _) = _metadata.FetchFromLocalFile(t.FilePath!);
                if (string.IsNullOrWhiteSpace(eT) || TrackNormalizer.LooselyMatch(t.Title, eT, t.Artist, eA)) continue;
                mismatches.Add(new LinkMismatch(t.Id, t.Title, t.Artist, eT, eA, t.FilePath!));
            }
            catch { }
        }
        return (withFile.Count, mismatches);
    }

    /// <summary>Groups artist names that are spelled differently but normalise to the same key (see TrackNormalizer.NormalizeArtistKey) and proposes the most common spelling as the name to keep.</summary>
    public List<ArtistMergeGroup> FindSimilarArtistGroups()
    {
        return GetAll().Where(t => !string.IsNullOrWhiteSpace(t.Artist))
            .GroupBy(t => TrackNormalizer.NormalizeArtistKey(t.Artist))
            .Where(g => g.Select(t => t.Artist).Distinct(StringComparer.Ordinal).Count() > 1)
            .Select(g => {
                var v = g.GroupBy(t => t.Artist, StringComparer.Ordinal).Select(vg => (Name: vg.Key, Count: vg.Count())).OrderByDescending(x => x.Count).ThenBy(x => x.Name).ToList();
                return new ArtistMergeGroup(v[0].Name, v.Select(x => x.Name).ToList(), g.Count());
            }).OrderByDescending(g => g.TotalTracks).ToList();
    }

    /// <summary>Renames every track in the group to the chosen artist name. Returns how many changed.</summary>
    public int MergeArtistGroup(ArtistMergeGroup group)
    {
        var set = group.Variants.ToHashSet(StringComparer.Ordinal);
        var toUpdate = GetAll().Where(t => set.Contains(t.Artist)).ToList();
        foreach (var t in toUpdate) t.Artist = group.CanonicalName;
        if (toUpdate.Count > 0) { SaveAll(toUpdate); StateVersion++; }
        return toUpdate.Count;
    }

    /// <summary>Fills albums that are empty; a tag already there is never replaced.</summary>
    public int SetMissingAlbums(IReadOnlyList<(Track Track, string Album)> found)
    {
        var changed = new List<Track>();
        foreach (var (track, album) in found)
        {
            if (!string.IsNullOrWhiteSpace(track.Album) || string.IsNullOrWhiteSpace(album)) continue;
            track.Album = album.Trim();
            changed.Add(track);
        }
        if (changed.Count > 0) { SaveAll(changed); StateVersion++; }
        return changed.Count;
    }

    /// <summary>Gives songs without tags the genre and year in their own files. A song that has tags is left alone. Returns how many changed.</summary>
    public int SetMissingTags(IReadOnlyList<(Track Track, List<string> Tags)> found)
    {
        var changed = found.Where(f => f.Track.Tags.Count == 0 && f.Tags.Count > 0).ToList();
        foreach (var (track, tags) in changed) track.Tags = tags;
        if (changed.Count > 0) { SaveAll(changed.ConvertAll(c => c.Track)); StateVersion++; }
        return changed.Count;
    }

    /// <summary>Repairs one mislabelled album: the old title is the album, the old artist is the song.</summary>
    public int FixMislabelledAlbum(MislabelledAlbum group, string artist)
    {
        var name = string.IsNullOrWhiteSpace(artist) ? "Unknown" : artist.Trim();
        foreach (var t in group.Tracks)
        {
            (t.Title, t.Artist) = (t.Artist, name);
            if (string.IsNullOrWhiteSpace(t.Album)) t.Album = group.Album;
            t.TitleForceCleaned = true;
            // The file has them the wrong way round, so the swap check is skipped. With no artist typed the file is
            // left alone: "Unknown" must never be written into it.
            if (!string.IsNullOrWhiteSpace(artist)) UpdateFileTags(t, userEdit: true);
            _db.Update(t);
        }
        StateVersion++;
        return group.Tracks.Count;
    }

    /// <summary>Takes over the names AcoustID gave, for the songs the user ticked. An album that is already there stays.</summary>
    public int ApplyIdentified(IReadOnlyList<(Track Track, SongMatch Match)> accepted)
    {
        foreach (var (track, match) in accepted)
        {
            (track.Title, track.Artist, track.TitleForceCleaned) = (match.Title, match.Artist, true);
            if (string.IsNullOrWhiteSpace(track.Album)) track.Album = match.Album ?? track.Album;
            (track.AcoustId, track.MbRecordingId) = (match.AcoustId, match.RecordingId);
            UpdateFileTags(track, userEdit: true);
        }
        if (accepted.Count > 0) { SaveAll(accepted.Select(a => a.Track).ToList()); StateVersion++; }
        return accepted.Count;
    }

    public sealed record TitleChange(Track Track, string NewTitle, string NewArtist, string? NewAlbum)
    {
        public string Before => $"{Track.Artist} - {Track.Title}";
        public string After => $"{NewArtist} - {NewTitle}";
    }

    /// <summary>What a title cleanup would change (Changes) and the tracks it would only mark as checked (Unchanged). Nothing is written.</summary>
    public sealed record TitleCleanupPlan(List<TitleChange> Changes, List<Track> Unchanged);

    /// <summary>Works out what the title cleanup would change and returns the list. Nothing is changed until <see cref="ApplyTitleCleanup"/>.</summary>
    public TitleCleanupPlan PlanTitleCleanup()
    {
        var all = GetAll();
        var cleanedBefore = all.Where(t => t.TitleForceCleaned).Select(t => t.Id).ToHashSet();
        var title = all.ToDictionary(t => t.Id, t => t.Title);
        var artist = all.ToDictionary(t => t.Id, t => t.Artist);
        var album = all.ToDictionary(t => t.Id, t => t.Album);
        var changed = new HashSet<Guid>();
        var unchanged = new List<Track>();
        var untagged = TrackNormalizer.SharedAlbumSuffixes(
            all.Where(t => TrackNormalizer.IsPlaceholderArtist(t.Artist)).Select(t => TrackNormalizer.CleanTitle(t.Title)));
        foreach (var t in all)
        {
            if (!t.TitleForceCleaned && TrackNormalizer.IsPlaceholderArtist(t.Artist)
                && TrackNormalizer.StripAlbumSuffix(TrackNormalizer.CleanTitle(t.Title), untagged) is { } shared)
            {
                title[t.Id] = shared.Title;
                if (string.IsNullOrWhiteSpace(album[t.Id])) album[t.Id] = shared.Album;
                changed.Add(t.Id);
                continue;
            }
            if (t.TitleForceCleaned && !TrackNormalizer.HasExoticSeparator(t.Title)) continue;
            var cleanedTitle = TrackNormalizer.CleanTitle(t.Title);
            var parsed = TrackNormalizer.TrySplit(cleanedTitle);
            if (parsed == null || string.IsNullOrWhiteSpace(parsed.Value.Artist) || string.IsNullOrWhiteSpace(parsed.Value.Title) ||
                (parsed.Value.Artist == t.Artist && parsed.Value.Title == t.Title) ||
                (!TrackNormalizer.LooselyMatch(parsed.Value.Artist, t.Artist, "", "") && !TrackNormalizer.IsPlaceholderArtist(t.Artist)))
            { unchanged.Add(t); continue; }

            title[t.Id] = parsed.Value.Title;
            artist[t.Id] = TrackNormalizer.WithTitleGuest(parsed.Value.Artist, cleanedTitle);
            changed.Add(t.Id);
        }

        // Album uploads ("C418 - Haggstrom - Minecraft Volume Alpha") leave a shared " - <album>" tail on
        // every title of that artist; strip it and keep it as the album.
        foreach (var group in all.GroupBy(t => TrackNormalizer.NormalizeArtistKey(artist[t.Id])))
        {
            var albums = TrackNormalizer.SharedAlbumSuffixes(group.Select(t => title[t.Id]));
            if (albums.Count == 0) continue;
            foreach (var t in group)
            {
                if (cleanedBefore.Contains(t.Id) || TrackNormalizer.StripAlbumSuffix(title[t.Id], albums) is not { } split) continue;
                title[t.Id] = split.Title;
                if (string.IsNullOrWhiteSpace(album[t.Id])) album[t.Id] = split.Album;
                changed.Add(t.Id);
                unchanged.Remove(t);
            }
        }
        var changes = all.Where(t => changed.Contains(t.Id))
            .Select(t => new TitleChange(t, title[t.Id], artist[t.Id], album[t.Id] != t.Album ? album[t.Id] : null)).ToList();
        return new TitleCleanupPlan(changes, unchanged);
    }

    /// <summary>Applies a plan from <see cref="PlanTitleCleanup"/> and marks those tracks as cleaned. Returns how many changed.</summary>
    public int ApplyTitleCleanup(TitleCleanupPlan plan)
    {
        var toUpdate = new List<Track>();
        foreach (var c in plan.Changes)
        {
            c.Track.Title = c.NewTitle; c.Track.Artist = c.NewArtist; c.Track.TitleForceCleaned = true;
            if (c.NewAlbum != null) c.Track.Album = c.NewAlbum;
            toUpdate.Add(c.Track);
            UpdateFileTags(c.Track);
        }
        foreach (var t in plan.Unchanged) { t.TitleForceCleaned = true; toUpdate.Add(t); }
        if (toUpdate.Count > 0) { SaveAll(toUpdate); StateVersion++; }
        return plan.Changes.Count;
    }

    /// <summary>Plan and apply in one step.</summary>
    public int ForceCleanTitles() => ApplyTitleCleanup(PlanTitleCleanup());

    /// <summary>Finds audio files in the downloads folder that no track points to. Unless dryRun, it moves them into an "_orphans" subfolder (never deletes). It refuses to run when the library has no linked files, or when more than half of 10 or more files look orphaned, because the library paths are then probably stale.</summary>
    public (int Scanned, int Orphaned, int Moved, int Failed) SweepOrphanedFiles(string downloadsDir, bool dryRun = true, bool onlyMarkedFiles = false)
    {
        if (!Directory.Exists(downloadsDir)) return (0, 0, 0, 0);

        var known = LinkedFiles();

        if (known.Count == 0 || LoadFailed)
        {
            Log.Warning("[LibraryService] SweepOrphanedFiles aborted: the library has no linked files or could not be read completely.");
            return (0, -1, 0, 0); 
        }

        // Same S6 rule as recycling and tag writes: in a user-picked folder only files NullWave
        // wrote (the "[nw-" marker) are candidates, so the user's own songs there are never moved.
        var files = Directory.GetFiles(downloadsDir, "*.*", SearchOption.TopDirectoryOnly)
            .Where(AudioFiles.IsAudio)
            .Where(f => !onlyMarkedFiles || Path.GetFileName(f).Contains(TagWritePolicy.RecoveryMarker, StringComparison.OrdinalIgnoreCase))
            .ToList();

        // One level down: artist folders. There only marked files count, so anything else kept in a subfolder is safe.
        var activeDir = Path.GetFullPath(NullWavePaths.ResolveDownloadsDir(_prefs?.Current.DownloadDirectory));
        files.AddRange(Directory.GetDirectories(downloadsDir)
            .Where(d => Path.GetFileName(d) is not (OrphansFolder or RecycleBin.FallbackFolder) && !string.Equals(Path.GetFullPath(d), activeDir, StringComparison.OrdinalIgnoreCase))
            .SelectMany(d => Directory.EnumerateFiles(d, "*.*", new EnumerationOptions { IgnoreInaccessible = true }))
            .Where(f => AudioFiles.IsAudio(f) && Path.GetFileName(f).Contains(TagWritePolicy.RecoveryMarker, StringComparison.OrdinalIgnoreCase)));

        // SWEEP GUARD: Abort if DB paths are stale and it looks like everything is orphaned
        var orphanCount = files.Count(f => !known.Contains(Path.GetFullPath(f)));
        if (files.Count >= 10 && orphanCount * 2 > files.Count)
        {
            Log.Warning("[LibraryService] SweepOrphanedFiles aborted: {Orphans}/{Files} files look orphaned - DB paths are probably stale.", orphanCount, files.Count);
            return (files.Count, -1, 0, 0);
        }

        int orphaned = 0, moved = 0, failed = 0;

        var orphansDir = Path.Combine(downloadsDir, OrphansFolder);

        foreach (var f in files)
        {
            var full = Path.GetFullPath(f);
            if (known.Contains(full)) continue;
            orphaned++;

            if (dryRun) continue;

            try
            {
                Directory.CreateDirectory(orphansDir);
                var name = Path.GetFileNameWithoutExtension(f);
                var extension = Path.GetExtension(f);
                for (var suffix = 0; ; suffix++)
                {
                    var destName = suffix == 0 ? Path.GetFileName(f) : $"{name}_{suffix}{extension}";
                    var dest = Path.Combine(orphansDir, destName);
                    if (File.Exists(dest) || Directory.Exists(dest))
                        continue;

                    try
                    {
                        File.Move(f, dest);
                        break;
                    }
                    catch (IOException) when (File.Exists(dest) || Directory.Exists(dest))
                    {
                        // Another file occupied this name after the existence check.
                    }
                }
                moved++;
            }
            catch (IOException ex)
            {
                Log.Warning(ex, "[LibraryService] Failed to move orphaned file {Path}", f);
                failed++;
            }
            catch (UnauthorizedAccessException ex)
            {
                Log.Warning(ex, "[LibraryService] Failed to move orphaned file {Path}", f);
                failed++;
            }
        }

        return (files.Count, orphaned, moved, failed);
    }

    /// <summary>Finds groups of the same song and merges each into one track (plays, favourites and playlists move to it). Only sure matches are merged here; looser guesses go through the Review window.</summary>
    public (int Scanned, int DuplicateGroups, int Removed) RemoveDuplicates(bool dryRun = true)
    {
        var scanned = GetAll().Count;
        var groups = FindDuplicateGroups(includeLoose: false); // loose pairs are guesses: only Review may merge them
        if (dryRun) return (scanned, groups.Count, 0);
        var removed = 0;
        foreach (var group in groups) removed += MergeDuplicates(group[0], group.Skip(1));
        return (scanned, groups.Count, removed);
    }

    /// <summary>Folds the other tracks into the one to keep: plays, favourite, last played and tags move over, playlist
    /// places follow, and the others leave the library. Returns how many were removed.</summary>
    public int MergeDuplicates(Track keeper, IEnumerable<Track> others)
    {
        var removed = 0;
        foreach (var dup in others.Where(d => d.Id != keeper.Id).ToList())
        {
            keeper.PlayCount += dup.PlayCount;
            keeper.IsFavorite |= dup.IsFavorite;
            if (dup.LastPlayed > keeper.LastPlayed || keeper.LastPlayed == null) keeper.LastPlayed = dup.LastPlayed;
            if (keeper.Tags.Count == 0) foreach (var tag in dup.Tags) keeper.Tags.Add(tag);
            TrackMerged?.Invoke(dup.Id, keeper); // before Remove, which drops the entry from its playlists
            _db.MovePlays(dup.Id, keeper.Id);
            Remove(dup.Id);
            removed++;
        }
        if (removed > 0) { _db.Update(keeper); StateVersion++; }
        return removed;
    }

    /// <summary>Tracks that look like the same song. In each group the first is the suggested one to keep (a verified file,
    /// then a file on disk, then most played, favourite, oldest); the rest are its duplicates.</summary>
    public List<List<Track>> FindDuplicateGroups(bool includeLoose = true)
    {
        var result = new List<List<Track>>();
        var groups = GetAll()
            .Where(t => !TrackNormalizer.IsPlaceholderTitle(t.Title) && !TrackNormalizer.IsPlaceholderArtist(t.Artist))
            .GroupBy(t => TrackNormalizer.IdentityKey(t.Title, t.Artist))
            .Where(g => g.Key != $"ta:|" && g.Count() > 1)
            .ToList();

        // Live and studio versions share a name; lengths more than 10 s apart are not the same recording.
        static bool SameRecording(Track a, Track b) =>
            a.Duration == TimeSpan.Zero || b.Duration == TimeSpan.Zero || (a.Duration - b.Duration).Duration() <= TimeSpan.FromSeconds(10);

        foreach (var group in groups)
        {
            var ordered = group.OrderByDescending(t => HasVerifiedFile(t))
                .ThenByDescending(t => !string.IsNullOrEmpty(t.FilePath) && File.Exists(t.FilePath))
                .ThenByDescending(t => t.PlayCount)
                .ThenByDescending(t => t.IsFavorite)
                .ThenBy(t => t.DateAdded)
                .ToList();

            var keeper = ordered[0];
            var dups = ordered.Skip(1).Where(d => SameRecording(keeper, d)).ToList();
            if (dups.Count > 0) result.Add([keeper, .. dups]);
        }

        if (!includeLoose) return result;

        // A local file with swapped or album-name tags carries the song name as its "artist", so name matching
        // misses it. Same song name and length within 2 s is close enough to ask the user in the review list.
        var grouped = result.SelectMany(g => g).Select(t => t.Id).ToHashSet();
        var all = GetAll().Where(t => t.Duration > TimeSpan.Zero && !grouped.Contains(t.Id)).ToList();
        var byTitle = all.Where(t => !TrackNormalizer.IsPlaceholderTitle(t.Title))
            .ToLookup(t => TrackNormalizer.NormalizeForCompare(t.Title));
        foreach (var odd in all.Where(t => t.Source == TrackSource.Local))
        {
            var keeper = byTitle[TrackNormalizer.NormalizeForCompare(odd.Artist)]
                .FirstOrDefault(k => k.Id != odd.Id && !grouped.Contains(k.Id) && (k.Duration - odd.Duration).Duration() <= TimeSpan.FromSeconds(2));
            if (keeper == null) continue;
            grouped.Add(keeper.Id);
            grouped.Add(odd.Id);
            result.Add([keeper, odd]);
        }

        return result;
    }

    /// <summary>Compacts the database file and returns its size before and after, in KB.</summary>
    public (long BeforeKB, long AfterKB) VacuumDatabase()
    {
        var before = new FileInfo(_db.DbPath).Length / 1024;
        _db.Vacuum();
        return (before, new FileInfo(_db.DbPath).Length / 1024);
    }
}