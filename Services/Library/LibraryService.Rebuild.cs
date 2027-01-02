using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using NullWave.Helpers;
using NullWave.Models;
using Serilog;

namespace NullWave.Services;

public sealed record RebuildResult(int Added, int Relinked, int Skipped)
{
    /// <summary>Files still being copied, left for the next scan.</summary>
    public int Busy { get; init; }
}

public partial class LibraryService
{
    /// <summary>
    /// Brings back library entries from the audio files in the download folders, using what is inside the files:
    /// the source passport (link, date) and the normal tags. Files the library already uses are left alone. A file that
    /// matches an entry whose own file is gone is linked to that entry instead of adding a second one.
    /// </summary>
    public RebuildResult RebuildFromFiles(CancellationToken ct = default)
    {
        var result = ImportAudioFiles(EnumerateDownloadedAudio(), ct);
        LeaveSetAsideFolders(ct);
        return result;
    }

    // Files that were set aside (the leftover sweep, the recycle fallback). Adding them again would undo that.
    private static bool IsSetAside(string file) =>
        Path.GetFileName(Path.GetDirectoryName(file)) is OrphansFolder or RecycleBin.FallbackFolder;

    // A song of the library must not live where leftovers are kept: someone emptying that folder would delete it.
    private void LeaveSetAsideFolders(CancellationToken ct)
    {
        foreach (var track in GetAll().Where(t => !string.IsNullOrEmpty(t.FilePath) && IsSetAside(t.FilePath!)).ToList())
        {
            ct.ThrowIfCancellationRequested();
            lock (_fileOps)
            {
                var from = track.FilePath!;
                try
                {
                    if (!IsManagedDownload(from) || !File.Exists(from)) continue;
                    var to = FileNamer.FreePath(Path.GetDirectoryName(Path.GetDirectoryName(from))!, Path.GetFileName(from));
                    for (var attempt = 1; ; attempt++) // something can hold the file for a moment, as when tags are saved
                    {
                        try { File.Move(from, to); break; }
                        catch (IOException) when (attempt < 4) { Thread.Sleep(150); }
                    }
                    track.FilePath = to;
                    if (!_db.TryUpdate(track)) { track.FilePath = from; File.Move(to, from); continue; }
                    FileOperationJournal.Instance.Record(FileOpType.Move, from, to, track.Id);
                    LyricsFile.Follow(from, to);
                    StateVersion++;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    // No path in the log: it has the song name in it.
                    Log.Warning("[Rebuild] could not move a file back (track {Id}): {Reason}", track.Id, ex.GetType().Name);
                }
            }
        }
        FileOperationJournal.Instance.Flush();
    }

    /// <summary>Adds the audio files in one folder (subfolders too) that the library does not know yet, where they lie.</summary>
    public RebuildResult ImportFolder(string folder, CancellationToken ct = default, bool remember = false, TimeSpan settle = default)
    {
        if (!Directory.Exists(folder)) return new RebuildResult(0, 0, 0);
        var files = Directory.EnumerateFiles(folder, "*.*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true })
            .Where(AudioFiles.IsAudio);
        return ImportAudioFiles(files, ct, remember, settle);
    }

    // Files whose entry the user removed but kept on disk. The inbox must not bring them back; a manual Rebuild still does.
    // shortcut: kept by path only, so a different file that later gets the same name is skipped too; add the size if that happens.
    private HashSet<string>? _removedFiles;
    private readonly object _removedLock = new();
    private string RemovedFilesPath => Path.Combine(Path.GetDirectoryName(_db.DbPath)!, "removed-files.txt");

    private HashSet<string> LoadRemoved()
    {
        if (_removedFiles != null) return _removedFiles;
        _removedFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try { if (File.Exists(RemovedFilesPath)) _removedFiles.UnionWith(File.ReadAllLines(RemovedFilesPath)); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Log.Warning(ex, "[Library] Could not read the removed-files list"); }
        return _removedFiles;
    }

    private bool WasRemoved(string file) { lock (_removedLock) return LoadRemoved().Contains(file); }

    private void RememberRemoved(string? file, bool removed) => RememberRemoved([file], removed);

    private void RememberRemoved(IEnumerable<string?> files, bool removed)
    {
        lock (_removedLock)
        {
            var set = LoadRemoved();
            var changed = files.Where(f => !string.IsNullOrEmpty(f) && (removed ? set.Add(f) : set.Remove(f))).Select(f => f!).ToList();
            if (changed.Count == 0) return;
            try
            {
                if (removed) File.AppendAllLines(RemovedFilesPath, changed); // added at the end: the list is not rewritten
                else File.WriteAllLines(RemovedFilesPath, set);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Log.Warning(ex, "[Library] Could not save the removed-files list"); }
        }
    }

    /// <summary>
    /// True while another program still has the file open for writing (a copy or download in progress). Windows says so
    /// through the file lock. Linux does not (locks are advisory and cp or a file manager takes none), so there a file
    /// changed in the last <paramref name="settle"/> counts as still being written.
    /// </summary>
    internal static bool IsBeingWritten(string file, TimeSpan settle = default)
    {
        if (settle > TimeSpan.Zero && !OperatingSystem.IsWindows()
            && (DateTime.UtcNow - File.GetLastWriteTimeUtc(file)).Duration() < settle) return true; // Duration: a file from a wrong clock may be hours ahead
        try { using var _ = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read); return false; }
        catch (IOException) { return true; }
        catch (UnauthorizedAccessException) { return false; } // not ours to judge; reading it will say why
    }

    // shortcut: kept per run of the app and keyed by write time; a skipped song whose twin is later deleted is retried after a restart.
    private readonly Dictionary<string, DateTime> _notImported = new(StringComparer.OrdinalIgnoreCase);

    /// <param name="remember">Skip files that were unreadable or already in the library last time and have not changed since (the inbox scans often).</param>
    private RebuildResult ImportAudioFiles(IEnumerable<string> audioFiles, CancellationToken ct, bool remember = false, TimeSpan settle = default)
    {
        if (_metadata == null) return new RebuildResult(0, 0, 0);
        var linked = GetAll().Where(t => !string.IsNullOrEmpty(t.FilePath)).Select(t => t.FilePath!).ToHashSet(StringComparer.OrdinalIgnoreCase);
        int added = 0, relinked = 0, skipped = 0, busy = 0;

        var pending = audioFiles.Where(f => !linked.Contains(f)).ToList();

        // "Song - Album" files with no artist tag: the ending they share is the album, not the title (same rule as the Add box).
        // Files the loop below will skip anyway are not read here, so the inbox scan stays cheap.
        var albums = TrackNormalizer.SharedAlbumSuffixes(pending
            .Where(f => !remember || (!WasRemoved(f) && !(_notImported.TryGetValue(f, out var s) && s == File.GetLastWriteTimeUtc(f))))
            .Select(f => { try { return _metadata.FetchFromLocalFile(f); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or TagLib.CorruptFileException or TagLib.UnsupportedFormatException) { return default; } })
            .Where(m => m.Title != null && TrackNormalizer.IsPlaceholderArtist(m.Artist))
            .Select(m => m.Title).ToList());

        foreach (var file in pending)
        {
            ct.ThrowIfCancellationRequested();
            if (remember && WasRemoved(file)) { skipped++; continue; }
            var written = remember ? File.GetLastWriteTimeUtc(file) : default;
            if (remember && _notImported.TryGetValue(file, out var seen) && seen == written) { skipped++; continue; }
            if (IsBeingWritten(file, settle)) { busy++; continue; }
            try
            {
                var passport = SourcePassport.Read(file);
                var (title, artist, duration) = _metadata.FetchFromLocalFile(file);
                string? sharedAlbum = null;
                if (TrackNormalizer.IsPlaceholderArtist(artist))
                {
                    if (TrackNormalizer.StripAlbumSuffix(title, albums) is { } tail) (title, sharedAlbum) = tail;
                    if (TrackNormalizer.TrySplit(title) is { } split) (artist, title) = (split.Artist, split.Title);
                }
                var (album, number) = _metadata.FetchAlbumAndTrackNumber(file);
                var source = passport == null ? TrackSource.Local : SourceDetector.Detect(passport.SourceUrl);
                var track = new Track
                {
                    Title = title, Artist = artist, Album = album ?? sharedAlbum, TrackNumber = number, Duration = duration, Tags = _metadata.FetchTags(file),
                    FilePath = file, Url = passport?.SourceUrl,
                    Source = source == TrackSource.Unknown ? TrackSource.Local : source,
                    MediaType = _metadata.DetectLocalMediaType(file),
                    SourceHash = passport == null ? null : SourcePassport.HashFile(file)
                };
                if (passport != null && passport.DownloadedUtc != default) track.DateAdded = passport.DownloadedUtc.ToUniversalTime();

                // The file name carries the id NullWave gave the song: it is the surest match, whatever the tags say
                // (a file with title and artist swapped used to come back as a second, wrongly named song).
                var named = FindEntryByFileId(file);
                if (named != null && (string.IsNullOrEmpty(named.FilePath) || !File.Exists(named.FilePath)))
                { named.FilePath = file; named.SourceHash ??= track.SourceHash; Update(named); relinked++; }
                else if (named != null) { skipped++; if (remember) _notImported[file] = written; }
                else if (FindEntryWithoutFile(track) is { } existing) { existing.FilePath = file; existing.SourceHash ??= track.SourceHash; Update(existing); relinked++; }
                else if (IsSetAside(file)) skipped++;
                else if (IsDuplicate(track)) { skipped++; if (remember) _notImported[file] = written; }   // the library already has this song with a working file
                else { Add(track); added++; }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or TagLib.CorruptFileException or TagLib.UnsupportedFormatException)
            {
                Log.Debug(ex, "[Rebuild] skipped unreadable {Path}", file);
                skipped++;
                if (remember) _notImported[file] = written;
            }
        }
        Log.Information("[Rebuild] added {Added}, relinked {Relinked}, skipped {Skipped}", added, relinked, skipped);
        return new RebuildResult(added, relinked, skipped) { Busy = busy };
    }

    /// <summary>The entry whose id starts with the "[nw-xxxxxxxx]" in the file name, if the name has one.</summary>
    private Track? FindEntryByFileId(string file)
    {
        var name = Path.GetFileNameWithoutExtension(file);
        var at = name.LastIndexOf("[nw-", StringComparison.OrdinalIgnoreCase);
        if (at < 0 || name.Length < at + 12) return null;
        var id8 = name.Substring(at + 4, 8);
        return GetAll().FirstOrDefault(t => t.Id.ToString("N").StartsWith(id8, StringComparison.OrdinalIgnoreCase)
                                          || t.Id.ToString().StartsWith(id8, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>An entry for the same link (or the same artist and title) whose file no longer exists.</summary>
    private Track? FindEntryWithoutFile(Track candidate)
    {
        var wanted = TrackNormalizer.NormalizeForCompare($"{candidate.Artist} - {candidate.Title}");
        // The disk check comes last: it is the slow one, and this runs once per new file.
        return GetAll().FirstOrDefault(t => ((!string.IsNullOrEmpty(candidate.Url) && string.Equals(t.Url, candidate.Url, StringComparison.OrdinalIgnoreCase))
                // By name only when its file is really gone, not on an unplugged drive.
                || (TrackNormalizer.NormalizeForCompare($"{t.Artist} - {t.Title}") == wanted && (string.IsNullOrEmpty(t.FilePath) || FolderReachable(t.FilePath))))
            && (string.IsNullOrEmpty(t.FilePath) || !File.Exists(t.FilePath)));
    }
}
