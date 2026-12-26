using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Helpers;
using NullWave.Models;
using Serilog;

namespace NullWave.Services;

/// <summary>
/// Finds the same recording under different names by comparing how the songs sound (Chromaprint, through the FFmpeg that is
/// already used for downloads). Everything stays on this computer.
/// Fingerprints are saved as small files (about 8 KB for a song of 4 minutes) and not in the library: there they would all sit in memory.
/// </summary>
public static class SoundMatcher
{
    // Measured on 575 real songs: the same recording 0.92-1.00, a remake with another singer 0.90, different songs up to 0.72.
    internal const double SameRecording = 0.91;
    private const int MaxShift = 120;   // about 15 s of silence or intro before one of the two
    internal const int VideoShift = 730;  // about 90 s: a music video can start with a scene
    private static readonly TimeSpan MaxLengthGap = TimeSpan.FromSeconds(45);

    /// <summary>One 32-bit value for about each 0.12 s of sound; null when FFmpeg cannot read the file or has no Chromaprint.</summary>
    public static async Task<uint[]?> FingerprintAsync(string file, CancellationToken ct)
    {
        // shortcut: a temporary file, because ProcessRunner reads output as text; use a pipe if it learns bytes.
        var temp = Path.Combine(Path.GetTempPath(), $"nw-fp-{Guid.NewGuid():N}.bin");
        try
        {
            var run = await ProcessRunner.RunAsync("ffmpeg",
                ["-v", "error", "-nostdin", "-i", file, "-map", "0:a:0", "-ac", "1", "-ar", "11025", "-f", "chromaprint", "-fp_format", "raw", temp],
                TimeSpan.FromMinutes(2), ct);
            ct.ThrowIfCancellationRequested();
            if (run.ExitCode != 0 || !File.Exists(temp)) { Log.Debug("[SoundMatcher] No fingerprint for {File}: {Error}", file, run.StandardError); return null; }
            var bytes = await File.ReadAllBytesAsync(temp, ct);
            return MemoryMarshal.Cast<byte, uint>(bytes.AsSpan(0, bytes.Length / 4 * 4)).ToArray();
        }
        finally { try { File.Delete(temp); } catch (IOException) { } }
    }

    /// <summary>The fingerprint as AcoustID wants it: the first two minutes, packed, as text.</summary>
    public static async Task<string?> AcoustIdPrintAsync(string file, CancellationToken ct)
    {
        var run = await ProcessRunner.RunAsync("ffmpeg",
            ["-v", "error", "-nostdin", "-t", "120", "-i", file, "-map", "0:a:0", "-ac", "1", "-ar", "11025", "-f", "chromaprint", "-fp_format", "base64", "-"],
            TimeSpan.FromMinutes(1), ct);
        ct.ThrowIfCancellationRequested();
        return run.ExitCode == 0 ? run.StandardOutput.Trim() : null;
    }

    /// <summary>The saved fingerprint of a song, or a new one that is then saved. A file that changed since is read again.</summary>
    internal static async Task<uint[]?> SavedPrintAsync(Track track, string folder, Func<string, CancellationToken, Task<uint[]?>> read, CancellationToken ct)
    {
        var info = new FileInfo(track.FilePath!);
        var saved = Path.Combine(folder, $"{track.Id:N}.fp");
        long[] stamp = [info.Length, info.LastWriteTimeUtc.Ticks];
        try
        {
            if (File.Exists(saved))
            {
                var bytes = await File.ReadAllBytesAsync(saved, ct);
                if (bytes.Length > 16 && MemoryMarshal.Cast<byte, long>(bytes.AsSpan(0, 16)).SequenceEqual(stamp))
                    return MemoryMarshal.Cast<byte, uint>(bytes.AsSpan(16, (bytes.Length - 16) / 4 * 4)).ToArray();
            }
        }
        catch (IOException ex) { Log.Debug("[SoundMatcher] Saved fingerprint not readable: {Error}", ex.Message); }

        if (await read(track.FilePath!, ct) is not { Length: > 0 } print) return null;
        try
        {
            Directory.CreateDirectory(folder);
            await File.WriteAllBytesAsync(saved, [.. MemoryMarshal.AsBytes(stamp.AsSpan()), .. MemoryMarshal.AsBytes(print.AsSpan())], ct);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Log.Debug("[SoundMatcher] Fingerprint not saved: {Error}", ex.Message); }
        return print;
    }

    /// <summary>Deletes the saved fingerprints of songs that are no longer in the library.</summary>
    internal static void RemoveUnused(string folder, IEnumerable<Track> library)
    {
        if (!Directory.Exists(folder)) return;
        var keep = library.Select(t => $"{t.Id:N}.fp").ToHashSet();
        foreach (var file in Directory.EnumerateFiles(folder, "*.fp").Where(f => !keep.Contains(Path.GetFileName(f))))
            try { File.Delete(file); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>Groups of tracks that are the same recording; the first of each group is the suggested one to keep.</summary>
    /// <param name="tracks">The whole library: fingerprints of other songs are deleted.</param>
    public static async Task<(List<List<Track>> Groups, int Read)> FindGroupsAsync(IReadOnlyCollection<Track> tracks, CancellationToken ct)
    {
        var folder = NullWavePaths.SoundPrintsDir;
        RemoveUnused(folder, tracks);
        var prints = new System.Collections.Concurrent.ConcurrentBag<(Track Track, uint[] Print)>();
        var files = tracks.Where(t => t.MediaType == MediaType.Music && !string.IsNullOrEmpty(t.FilePath) && File.Exists(t.FilePath)).ToList();
        await Parallel.ForEachAsync(files, new ParallelOptions { MaxDegreeOfParallelism = Math.Clamp(Environment.ProcessorCount / 2, 1, 4), CancellationToken = ct },
            async (t, token) => { if (await SavedPrintAsync(t, folder, FingerprintAsync, token) is { } print) prints.Add((t, print)); });
        return (Group(prints, ct), prints.Count);
    }

    /// <summary>Groups songs that sound the same and are about equally long. The first of each group is the one to keep.</summary>
    internal static List<List<Track>> Group(IEnumerable<(Track Track, uint[] Print)> prints, CancellationToken ct = default)
    {
        // Most played, favourite, then oldest first, so the first of each group is the one to keep.
        var all = prints.OrderByDescending(p => p.Track.PlayCount).ThenByDescending(p => p.Track.IsFavorite).ThenBy(p => p.Track.DateAdded).ToArray();
        var matches = new List<int>[all.Length];
        Parallel.For(0, all.Length, new ParallelOptions { CancellationToken = ct }, i =>
        {
            matches[i] = Enumerable.Range(i + 1, all.Length - i - 1)
                .Where(j => (all[i].Track.Duration - all[j].Track.Duration).Duration() <= MaxLengthGap && Similarity(all[i].Print, all[j].Print) >= SameRecording).ToList();
        });

        var used = new HashSet<int>();
        var groups = new List<List<Track>>();
        for (var i = 0; i < all.Length; i++)
        {
            if (used.Contains(i)) continue;
            var others = matches[i].Where(used.Add).ToList();
            if (others.Count > 0) groups.Add([all[i].Track, .. others.Select(j => all[j].Track)]);
        }
        return groups;
    }

    /// <summary>Share of equal bits (0-1) at the best alignment of the two; unrelated songs sit near 0.5-0.7.</summary>
    internal static double Similarity(uint[] a, uint[] b) => Similarity(a, b, MaxShift);

    internal static double Similarity(uint[] a, uint[] b, int maxShift)
    {
        double best = 0;
        for (var shift = -maxShift; shift <= maxShift; shift++)
        {
            var from = Math.Max(0, -shift);
            var to = Math.Min(a.Length, b.Length - shift);
            if (to - from < Math.Max(80, Math.Min(a.Length, b.Length) / 2)) continue; // under 10 s, or only the end of one and the start of the other, proves nothing
            // A few values from the middle first: most pairs are different songs and end here.
            if (Share(a, b, from + (to - from) / 4, to - (to - from) / 4, shift, Math.Max(1, (to - from) / 60)) < 0.65) continue;
            best = Math.Max(best, Share(a, b, from, to, shift, 2));
        }
        return best;
    }

    private static double Share(uint[] a, uint[] b, int from, int to, int shift, int step)
    {
        int different = 0, count = 0;
        for (var i = from; i < to; i += step, count++) different += BitOperations.PopCount(a[i] ^ b[i + shift]);
        return count == 0 ? 0 : 1 - different / (32.0 * count);
    }
}
