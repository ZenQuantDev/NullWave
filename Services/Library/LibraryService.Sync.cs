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

    public void NormalizeLocalFile(Track t)
    {
        if (string.IsNullOrEmpty(t.FilePath) || !File.Exists(t.FilePath)) return;
        try { SyncOne(t, false, null); StateVersion++; } catch { }
    }

    private (bool Retagged, bool Renamed) SyncOne(Track track, bool dryRun, string? currentlyPlayingPath)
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

            if (!TrackNormalizer.LooselyMatch(track.Title, fT, track.Artist, fA) &&
                 TrackNormalizer.LooselyMatch(track.Title, fA, track.Artist, fT))
            {
                if (!dryRun)
                {
                    track.Title = TrackNormalizer.CleanTitle(fT);
                    track.Artist = TrackNormalizer.CleanArtist(fA);
                    _db.Update(track);
                }
                return (true, false);
            }

            if (!string.Equals(fT, track.Title, StringComparison.Ordinal) || !string.Equals(fA, track.Artist, StringComparison.Ordinal))
            {
                // N2 FIX: route through the central CanWriteTags rule.
                bool shouldWrite = CanWriteTags(track.FilePath);
                if (shouldWrite)
                {
                    if (!dryRun) _metadata.WriteTagsToFile(track.FilePath!, track.Title, track.Artist);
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
                track.FilePath = target;
                _db.Update(track);
            }
            renamed = true;
        }
        return (retagged, renamed);
    }

    public void UpdateFileTags(Track track)
    {
        if (_metadata == null || string.IsNullOrEmpty(track.FilePath) || !File.Exists(track.FilePath)) return;
        // N2: central enforcement.
        if (!CanWriteTags(track.FilePath))
        {
            Log.Debug("[LibraryService] TagWriteMode denied write for {Path}", track.FilePath);
            return;
        }
        _metadata.WriteTagsToFile(track.FilePath, track.Title, track.Artist);
    }

    /// <summary>
    /// Writes the source passport into a file NullWave downloaded (only where tag writes are allowed) and stores its hash.
    /// The hash is taken after the last tag write; later writes refresh it through <see cref="RefreshSourceHash"/>.
    /// </summary>
    public bool StampPassport(Track track, string? ytDlpVersion)
    {
        if (string.IsNullOrEmpty(track.FilePath) || string.IsNullOrEmpty(track.Url) || !System.IO.File.Exists(track.FilePath)) return false;
        if (!CanWriteTags(track.FilePath)) return false;
        if (!SourcePassport.Write(track.FilePath, new PassportInfo(track.Url, DateTime.UtcNow, ytDlpVersion))) return false;
        track.SourceHash = SourcePassport.HashFile(track.FilePath);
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
        lock (_tracksLock) candidates = _tracks.Where(t => t.SourceHash != null && !string.IsNullOrEmpty(t.FilePath)
                // A missing folder is an unplugged drive, not lost files (same rule as RepairPaths).
                && (System.IO.File.Exists(t.FilePath) || Directory.Exists(Path.GetDirectoryName(t.FilePath)))).ToList();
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
                else if (health == FileHealth.Changed) { changed.Add(t); t.SourceHash = now; Update(t); }
            }
            catch (IOException ex) { Log.Debug(ex, "[Integrity] could not read {Path}", t.FilePath); }   // locked right now: next week
        }
        Log.Information("[Integrity] checked {Count}: {Missing} missing, {Changed} changed", candidates.Count, missing.Count, changed.Count);
        return new IntegrityReport(candidates.Count, missing, changed);
    }
}
