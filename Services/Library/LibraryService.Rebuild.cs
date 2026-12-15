using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using NullWave.Helpers;
using NullWave.Models;
using Serilog;

namespace NullWave.Services;

public sealed record RebuildResult(int Added, int Relinked, int Skipped);

public partial class LibraryService
{
    /// <summary>
    /// Brings back library entries from the audio files in the download folders, using what is inside the files:
    /// the source passport (link, date) and the normal tags. Files the library already uses are left alone. A file that
    /// matches an entry whose own file is gone is linked to that entry instead of adding a second one.
    /// </summary>
    public RebuildResult RebuildFromFiles(CancellationToken ct = default) => ImportAudioFiles(EnumerateDownloadedAudio(), ct);

    /// <summary>Adds the audio files in one folder (subfolders too) that the library does not know yet, where they lie.</summary>
    public RebuildResult ImportFolder(string folder, CancellationToken ct = default, bool remember = false)
    {
        if (!Directory.Exists(folder)) return new RebuildResult(0, 0, 0);
        var files = Directory.EnumerateFiles(folder, "*.*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true })
            .Where(AudioFiles.IsAudio);
        return ImportAudioFiles(files, ct, remember);
    }

    // shortcut: kept per run of the app and keyed by write time; a skipped song whose twin is later deleted is retried after a restart.
    private readonly Dictionary<string, DateTime> _notImported = new(StringComparer.OrdinalIgnoreCase);

    /// <param name="remember">Skip files that were unreadable or already in the library last time and have not changed since (the inbox scans often).</param>
    private RebuildResult ImportAudioFiles(IEnumerable<string> audioFiles, CancellationToken ct, bool remember = false)
    {
        if (_metadata == null) return new RebuildResult(0, 0, 0);
        var linked = GetAll().Where(t => !string.IsNullOrEmpty(t.FilePath)).Select(t => t.FilePath!).ToHashSet(StringComparer.OrdinalIgnoreCase);
        int added = 0, relinked = 0, skipped = 0;

        foreach (var file in audioFiles.Where(f => !linked.Contains(f)).ToList())
        {
            ct.ThrowIfCancellationRequested();
            var written = remember ? File.GetLastWriteTimeUtc(file) : default;
            if (remember && _notImported.TryGetValue(file, out var seen) && seen == written) { skipped++; continue; }
            try
            {
                var passport = SourcePassport.Read(file);
                var (title, artist, duration) = _metadata.FetchFromLocalFile(file);
                var (album, number) = _metadata.FetchAlbumAndTrackNumber(file);
                var source = passport == null ? TrackSource.Local : SourceDetector.Detect(passport.SourceUrl);
                var track = new Track
                {
                    Title = title, Artist = artist, Album = album, TrackNumber = number, Duration = duration,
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
        return new RebuildResult(added, relinked, skipped);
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
        return GetAll().FirstOrDefault(t => (string.IsNullOrEmpty(t.FilePath) || !File.Exists(t.FilePath))
            && ((!string.IsNullOrEmpty(candidate.Url) && string.Equals(t.Url, candidate.Url, StringComparison.OrdinalIgnoreCase))
                || TrackNormalizer.NormalizeForCompare($"{t.Artist} - {t.Title}") == wanted));
    }
}
