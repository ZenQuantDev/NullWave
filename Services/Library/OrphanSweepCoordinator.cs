using System;
using System.IO;
using System.Threading.Tasks;
using Serilog;
using NullWave.Helpers;

namespace NullWave.Services;

/// <param name="GuardRefused">The safety check refused the chosen folder; nothing moved.</param>
/// <param name="Relinked">Broken library links NullWave repaired on its own before sweeping.</param>
/// <param name="SkippedFolders">Extra folders (the old built-in one) skipped by their safety check.</param>
public sealed record OrphanSweepResult(
    int Scanned,
    int Orphaned,
    int Moved,
    int Failed,
    bool GuardRefused,
    bool Cancelled,
    bool UsedFallback,
    int Relinked = 0,
    int SkippedFolders = 0);

/// <summary>
/// Runs the orphan sweep over every folder NullWave downloads into, and recovers on its own where it
/// safely can:
/// - chosen folder missing or not writable: use the built-in folder (UsedFallback);
/// - chosen folder looks stale (most files unlinked): repair library links once, then check again;
/// - old built-in folder looks stale: skip just that folder and still sweep the chosen one.
/// Only the chosen folder's safety check can stop the whole run.
/// </summary>
public static class OrphanSweepCoordinator
{
    /// <summary>Scans the folder (or the default one if the configured one is unusable) and reports what a sweep would move, without moving anything.</summary>
    public static async Task<OrphanSweepResult> PreviewAsync(
        LibraryService library,
        string? configuredDirectory,
        string defaultDirectory)
    {
        var (directory, usedFallback) = ResolveDirectory(configuredDirectory, defaultDirectory);
        var scan = await SweepAllAsync(library, directory, defaultDirectory, dryRun: true);

        var relinked = 0;
        if (scan.Refused)
        {
            // Usually the files are fine and the library points at old paths (folder moved, drive
            // letter changed). The same repair as Settings > Repair paths fixes that; then look again.
            relinked = await Task.Run(library.RelinkMissingFiles);
            Log.Information("[OrphanSweep] Safety check tripped; auto-repaired {Count} link(s)", relinked);
            if (relinked > 0)
                scan = await SweepAllAsync(library, directory, defaultDirectory, dryRun: true);
        }

        return new OrphanSweepResult(scan.Scanned, scan.Refused ? -1 : scan.Orphaned, 0, scan.Failed,
            scan.Refused, false, usedFallback, relinked, scan.Skipped);
    }

    /// <summary>Previews first; if nothing is orphaned or the safety guard refuses it stops, otherwise asks the user to confirm the counts and then moves the orphans.</summary>
    public static async Task<OrphanSweepResult> SweepAsync(
        LibraryService library,
        string? configuredDirectory,
        string defaultDirectory,
        Func<int, int, Task<bool>> confirm)
    {
        var preview = await PreviewAsync(library, configuredDirectory, defaultDirectory);
        if (preview.GuardRefused || preview.Orphaned == 0)
            return preview;

        if (!await confirm(preview.Scanned, preview.Orphaned))
            return preview with { Cancelled = true };

        var (directory, usedFallback) = ResolveDirectory(configuredDirectory, defaultDirectory);
        var scan = await SweepAllAsync(library, directory, defaultDirectory, dryRun: false);

        return new OrphanSweepResult(
            scan.Scanned, scan.Refused ? -1 : scan.Orphaned, scan.Moved, scan.Failed, scan.Refused, false,
            usedFallback || preview.UsedFallback, preview.Relinked, scan.Skipped);
    }

    private readonly record struct Scan(int Scanned, int Orphaned, int Moved, int Failed, bool Refused, int Skipped);

    // The chosen folder comes first, so if its check refuses, nothing has moved yet.
    private static async Task<Scan> SweepAllAsync(
        LibraryService library, string directory, string defaultDirectory, bool dryRun)
    {
        var folders = NullWavePaths.ManagedDownloadFolders(directory, defaultDirectory);
        int scanned = 0, orphaned = 0, moved = 0, failed = 0, skipped = 0;
        for (var i = 0; i < folders.Count; i++)
        {
            var (dir, onlyMarked) = folders[i];
            var r = await Task.Run(() => library.SweepOrphanedFiles(dir, dryRun, onlyMarked));
            if (r.Orphaned == -1)
            {
                if (i == 0) return new Scan(r.Scanned, 0, 0, r.Failed, Refused: true, 0);
                Log.Warning("[OrphanSweep] Skipping {Dir}: most of its files are not in the library", dir);
                skipped++;
                continue;
            }
            scanned += r.Scanned; orphaned += r.Orphaned; moved += r.Moved; failed += r.Failed;
        }
        return new Scan(scanned, orphaned, moved, failed, Refused: false, skipped);
    }

    private static (string Directory, bool UsedFallback) ResolveDirectory(
        string? configuredDirectory,
        string defaultDirectory)
    {
        if (string.IsNullOrWhiteSpace(configuredDirectory))
            return (EnsureWritable(defaultDirectory), false);

        if (IsWritable(configuredDirectory))
            return (configuredDirectory, false);

        Log.Warning(
            "[OrphanSweep] Configured downloads directory is missing or not writable; falling back to {Directory}",
            defaultDirectory);
        return (EnsureWritable(defaultDirectory), true);
    }

    private static string EnsureWritable(string directory)
    {
        Directory.CreateDirectory(directory);
        if (!IsWritable(directory))
            throw new IOException($"The default downloads directory is not writable: {directory}");
        return directory;
    }

    private static bool IsWritable(string directory)
    {
        if (!Directory.Exists(directory))
            return false;

        var probe = Path.Combine(directory, $".nullwave-write-probe-{Guid.NewGuid():N}");
        try
        {
            using var stream = new FileStream(
                probe, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
            return true;
        }
        catch (IOException ex)
        {
            Log.Warning(ex, "[OrphanSweep] Cannot write to downloads directory {Directory}", directory);
            return false;
        }
        catch (UnauthorizedAccessException ex)
        {
            Log.Warning(ex, "[OrphanSweep] Cannot write to downloads directory {Directory}", directory);
            return false;
        }
    }
}
