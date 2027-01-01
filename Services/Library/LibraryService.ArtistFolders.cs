using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using NullWave.Helpers;
using NullWave.Models;
using Serilog;

namespace NullWave.Services;

public sealed record ArtistFolderMove(Track Track, string From, string To);
public sealed record ArtistFolderResult(int Moved, int Skipped, int Failed);

public partial class LibraryService
{
    /// <summary>
    /// What sorting the downloads into artist folders would move; nothing is changed. Only NullWave's own files lying directly in
    /// a download folder are taken, so split mixes keep their folder and a second run finds nothing. File names stay as they are:
    /// the "[nw-" part is how a lost file is found again.
    /// </summary>
    /// <param name="only">Just these tracks (new downloads); all of them when null.</param>
    public List<ArtistFolderMove> PlanArtistFolders(IReadOnlyCollection<Guid>? only = null)
    {
        var roots = DownloadRoots();
        var all = GetAll();
        // A song name read as the artist would get a folder of its own: those wait until the album is repaired.
        var mislabelled = SwappedTags.Find(all.Where(t => t.MediaType == MediaType.Music).ToList())
            .SelectMany(g => g.Tracks).Select(t => t.Id).ToHashSet();
        var folders = new Dictionary<(string Root, string Artist), string>();
        // Listed once: for every artist anew, a download folder with thousands of files made this take seconds.
        var onDisk = new Dictionary<string, List<string>>();
        var moves = new List<ArtistFolderMove>();
        int noArtist = 0, suspect = 0, notOurs = 0, missing = 0, sorted = 0;

        foreach (var t in all.OrderBy(t => t.Artist, StringComparer.Ordinal))
        {
            if (only != null && !only.Contains(t.Id)) continue;
            var key = TrackCollections.ArtistKey(t);
            if (key.Length == 0) { noArtist++; continue; }
            if (mislabelled.Contains(t.Id)) { suspect++; continue; }
            if (!IsManagedDownload(t.FilePath)) { notOurs++; continue; }
            if (!File.Exists(t.FilePath)) { missing++; continue; }
            var from = Path.GetFullPath(t.FilePath!);
            var parent = Path.GetDirectoryName(from)!;
            var root = roots.FirstOrDefault(r => string.Equals(r, parent, StringComparison.OrdinalIgnoreCase));
            if (root == null) { sorted++; continue; }

            if (!folders.TryGetValue((root, key), out var folder))
            {
                if (!onDisk.TryGetValue(root, out var names))
                    onDisk[root] = names = Directory.EnumerateDirectories(root).Select(d => Path.GetFileName(d)).ToList();
                folders[(root, key)] = folder = ArtistFolder(names, key, TrackCollections.MainArtist(t.Artist));
            }
            moves.Add(new ArtistFolderMove(t, from, Path.Combine(root, folder, Path.GetFileName(from))));
        }
        Log.Debug("[Library] Artist folders plan: {Moves} to move; left out: {NoArtist} without artist, {Suspect} mislabelled, {NotOurs} not downloaded by NullWave, {Missing} without a file, {Sorted} already in a folder",
            moves.Count, noArtist, suspect, notOurs, missing, sorted);
        return moves;
    }

    /// <summary>
    /// Carries out a plan from <see cref="PlanArtistFolders"/>. A song that is playing or has changed since the plan is skipped,
    /// no file is overwritten, and a file whose new path cannot be saved is moved back.
    /// </summary>
    public ArtistFolderResult ApplyArtistFolders(IReadOnlyList<ArtistFolderMove> plan, string? playingPath, CancellationToken ct = default)
    {
        int moved = 0, skipped = 0, failed = 0;
        var playing = string.IsNullOrEmpty(playingPath) ? null : Path.GetFullPath(playingPath);
        try
        {
            foreach (var (track, from, planned) in plan)
            {
                ct.ThrowIfCancellationRequested();
                lock (_fileOps)
                {
                    try
                    {
                        if (string.Equals(from, playing, StringComparison.OrdinalIgnoreCase) || !File.Exists(from)
                            || !string.Equals(Path.GetFullPath(track.FilePath ?? "."), from, StringComparison.OrdinalIgnoreCase)
                            || !StillHere(track))
                        { skipped++; continue; }

                        var directory = Path.GetDirectoryName(planned)!;
                        Directory.CreateDirectory(directory);
                        var to = FileNamer.FreePath(directory, Path.GetFileName(planned));
                        if (OperatingSystem.IsWindows() && to.Length > 259) { skipped++; continue; } // the name has to stay as it is

                        File.Move(from, to);
                        track.FilePath = to;
                        if (!_db.TryUpdate(track))
                        {
                            track.FilePath = from;
                            File.Move(to, from);
                            failed++;
                            continue;
                        }
                        FileOperationJournal.Instance.Record(FileOpType.Move, from, to, track.Id);
                        LyricsFile.Follow(from, to);
                        moved++;
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                    {
                        // Mostly a file that another program (or the cover and loudness readers) has open; it stays where it is and still plays.
                        Log.Warning("[Library] Could not move {Path} to its artist folder: {Reason}", from, ex.Message);
                        failed++;
                    }
                }
            }
        }
        finally
        {
            if (moved > 0) { StateVersion++; FileOperationJournal.Instance.Flush(); }
        }
        Log.Information("[Library] Artist folders: moved {Moved}, skipped {Skipped}, failed {Failed}", moved, skipped, failed);
        return new ArtistFolderResult(moved, skipped, failed);
    }

    private bool StillHere(Track track) { lock (_tracksLock) return _tracks.Contains(track); }

    // A folder that is already there for this artist is used, so Linux does not get both "Eminem" and "EMINEM".
    private static string ArtistFolder(IReadOnlyList<string> folders, string key, string artist)
    {
        var name = ExportService.FolderName(artist);
        var existing = folders
            .Where(d => d != OrphansFolder && (string.Equals(d, name, StringComparison.OrdinalIgnoreCase) || TrackNormalizer.NormalizeArtistKey(d) == key))
            .OrderBy(d => d, StringComparer.Ordinal)
            .FirstOrDefault();
        return existing ?? (name == OrphansFolder ? "Unknown" : name);
    }

    private const string OrphansFolder = "_orphans";

    private List<string> DownloadRoots() =>
        NullWavePaths.ManagedDownloadFolders(NullWavePaths.ResolveDownloadsDir(_prefs?.Current.DownloadDirectory))
            .Select(f => Path.TrimEndingDirectorySeparator(Path.GetFullPath(f.Dir))).ToList();

    /// <summary>
    /// Whether the place a file should be in can be reached, so that a file not there is really gone. For a download sorted into
    /// an artist folder that is the download folder (a folder deleted by hand is not an unplugged drive); for any other file, its
    /// own folder, so the user's own music on a drive inside the download folder keeps its paths.
    /// </summary>
    private bool FolderReachable(string path)
    {
        var folder = Path.GetDirectoryName(Path.GetFullPath(path));
        var root = Path.GetDirectoryName(folder);
        var inArtistFolder = root != null && IsManagedDownload(path)
            && DownloadRoots().Any(r => string.Equals(r, root, StringComparison.OrdinalIgnoreCase));
        return Directory.Exists(inArtistFolder ? root : folder);
    }
}
