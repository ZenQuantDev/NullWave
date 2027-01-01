using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using NullWave.Helpers;
using NullWave.Models;
using Serilog;

namespace NullWave.Services;

public partial class LibraryService
{
    /// <summary>Goes through every local track whose file exists and brings tags and file name in line with the library (a dry run only counts what would change). Returns scanned, retagged, renamed, skipped and failed counts.</summary>
    public FileSyncReport SyncLocalFilesWithLibrary(bool dryRun, string? currentlyPlayingPath)
    {
        int scanned = 0, retagged = 0, renamed = 0, skipped = 0, failed = 0;
        foreach (var t in GetAll())
        {
            if (string.IsNullOrEmpty(t.FilePath) || !File.Exists(t.FilePath)) continue;
            scanned++;
            try
            {
                var (wasRetagged, wasRenamed) = SyncOne(t, dryRun, currentlyPlayingPath);
                if (wasRetagged) retagged++;
                if (wasRenamed) renamed++;
            }
            catch (IOException) { skipped++; }
            catch (Exception ex) { failed++; Log.Warning(ex, "[LibraryService] Sync failed for {Path}", t.FilePath); }
        }
        if (!dryRun && (retagged > 0 || renamed > 0)) StateVersion++;
        return new FileSyncReport(scanned, retagged, renamed, skipped, failed);
    }

    /// <summary>Syncs one local file's tags and name with the library; a failure is logged, not thrown.</summary>
    public void NormalizeLocalFile(Track t)
    {
        if (string.IsNullOrEmpty(t.FilePath) || !File.Exists(t.FilePath)) return;
        try { SyncOne(t, false, null); StateVersion++; }
        catch (Exception ex) { Log.Warning(ex, "[LibraryService] Normalize failed for {Path}", t.FilePath); }
    }

    // Tag writes, renames and the passport write on one file must not overlap: a rename in the middle of the passport write lost it.
    private readonly object _fileOps = new();

    private (bool Retagged, bool Renamed) SyncOne(Track track, bool dryRun, string? currentlyPlayingPath)
    {
        lock (_fileOps) return SyncOneLocked(track, dryRun, currentlyPlayingPath);
    }

    private (bool Retagged, bool Renamed) SyncOneLocked(Track track, bool dryRun, string? currentlyPlayingPath)
    {
        if (currentlyPlayingPath != null && string.Equals(Path.GetFullPath(track.FilePath!), Path.GetFullPath(currentlyPlayingPath), StringComparison.OrdinalIgnoreCase))
            return (false, false);

        // S6 SAFETY GUARD: Never touch imported user files. Only sync files NullWave downloaded.
        if (!IsManagedDownload(track.FilePath))
            return (false, false);

        bool retagged = false, renamed = false;
        if (_metadata != null)
        {
            var (fT, fA, _) = _metadata.FetchFromLocalFile(track.FilePath!);

            // A file with title and artist the wrong way round is the broken side: the library is kept and the file fixed.
            // (Copying the file's values into the library turned "Wet Hands" by C418 into "Minecraft Volume Alpha" by "Wet Hands".)
            var swapped = !TrackNormalizer.LooselyMatch(track.Title, fT, track.Artist, fA) &&
                           TrackNormalizer.LooselyMatch(track.Title, fA, track.Artist, fT);
            if (swapped || !string.Equals(fT, track.Title, StringComparison.Ordinal) || !string.Equals(fA, track.Artist, StringComparison.Ordinal))
            {
                // N2 FIX: route through the central CanWriteTags rule.
                bool shouldWrite = CanWriteTags(track.FilePath);
                if (shouldWrite)
                {
                    if (!dryRun) _metadata.WriteTagsToFile(track.FilePath!, track.Title, track.Artist, allowSwapped: swapped);
                    retagged = true;
                }
            }
        }

        var dir = Path.GetDirectoryName(track.FilePath!)!;
        var ext = Path.GetExtension(track.FilePath!);

        var name = FileNamer.Generate(track.Artist, track.Title, track.Id.ToString(), ext);
        var target = Path.Combine(dir, name);

        if (!string.Equals(Path.GetFileName(track.FilePath!), name, StringComparison.OrdinalIgnoreCase))
        {
            if (File.Exists(target)) return (retagged, false);
            if (!dryRun)
            {
                File.Move(track.FilePath!, target);
                LyricsFile.Follow(track.FilePath!, target);
                track.FilePath = target;
                _db.Update(track);
            }
            renamed = true;
        }
        return (retagged, renamed);
    }

    /// <summary>
    /// The library is the source of truth: file tags are written from it, never the other way round.
    /// <paramref name="userEdit"/> is true when the user typed these names, which also repairs a file whose title and artist are swapped.
    /// </summary>
    public void UpdateFileTags(Track track, bool userEdit = false)
    {
        if (_metadata == null || string.IsNullOrEmpty(track.FilePath) || !File.Exists(track.FilePath)) return;
        // N2: central enforcement.
        if (!CanWriteTags(track.FilePath))
        {
            Log.Debug("[LibraryService] TagWriteMode denied write for {Path}", track.FilePath);
            return;
        }
        _metadata.WriteTagsToFile(track.FilePath, track.Title, track.Artist, allowSwapped: userEdit);
    }

    /// <summary>
    /// Writes the source passport into a file NullWave downloaded (only where tag writes are allowed) and stores its hash.
    /// The hash is taken after the last tag write; later writes refresh it through <see cref="RefreshSourceHash"/>.
    /// </summary>
    public bool StampPassport(Track track, string? ytDlpVersion)
    {
        lock (_fileOps)
        {
            if (string.IsNullOrEmpty(track.FilePath) || string.IsNullOrEmpty(track.Url) || !System.IO.File.Exists(track.FilePath)) return false;
            if (!CanWriteTags(track.FilePath)) return false;
            if (!SourcePassport.Write(track.FilePath, new PassportInfo(track.Url, DateTime.UtcNow, ytDlpVersion))) return false;
            try { track.SourceHash = SourcePassport.HashFile(track.FilePath); }
            // Another program holds the file. The caller is an event handler, where an error would close NullWave.
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Log.Debug(ex, "[Passport] could not hash {Path}", track.FilePath);
                return false;
            }
        }
        Update(track);
        return true;
    }

    /// <summary>A tag write changed the file, so the stored hash would report false damage. Only tracks that have a hash are touched.</summary>
    private void RefreshSourceHash(string path)
    {
        Track? track;
        lock (_tracksLock)
            track = _tracks.FirstOrDefault(t => t.SourceHash != null && string.Equals(t.FilePath, path, StringComparison.OrdinalIgnoreCase));
        if (track == null) return;
        try { track.SourceHash = SourcePassport.HashFile(path); Update(track); }
        catch (IOException ex) { Log.Debug(ex, "[Passport] hash refresh failed {Path}", path); }
    }

    /// <summary>
    /// Hashes every file that has a stored hash. A changed file is reported once and its new hash adopted, so only new damage is
    /// reported next time (NullWave cannot tell damage from an edit made in another tag editor).
    /// </summary>
    public IntegrityReport CheckFileIntegrity(CancellationToken ct = default)
    {
        List<Track> candidates;
        lock (_tracksLock) candidates = _tracks.Where(t => t.SourceHash != null && !string.IsNullOrEmpty(t.FilePath)).ToList();
        // Disk checks stay outside the lock. A missing folder is an unplugged drive, not lost files (same rule as RepairPaths).
        candidates = candidates.Where(t => System.IO.File.Exists(t.FilePath) || FolderReachable(t.FilePath!)).ToList();
        var missing = new List<Track>();
        var changed = new List<Track>();
        foreach (var t in candidates)
        {
            ct.ThrowIfCancellationRequested();
            string? now = null;
            try
            {
                var health = IntegrityReport.Classify(System.IO.File.Exists(t.FilePath), t.SourceHash!, () => now = SourcePassport.HashFile(t.FilePath!));
                if (health == FileHealth.Missing) missing.Add(t);
                else if (health == FileHealth.Changed) { changed.Add(t); t.SourceHash = now; t.ContentHash = null; Update(t); }
            }
            catch (IOException ex) { Log.Debug(ex, "[Integrity] could not read {Path}", t.FilePath); }   // locked right now: next week
        }
        Log.Information("[Integrity] checked {Count}: {Missing} missing, {Changed} changed", candidates.Count, missing.Count, changed.Count);
        return new IntegrityReport(candidates.Count, missing, changed);
    }
}
