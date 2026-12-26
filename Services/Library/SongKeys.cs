using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Helpers;
using Serilog;

namespace NullWave.Services;

/// <summary>Gives every song with a file a lasting key (<c>Track.ContentHash</c>): the SHA-256 of its sound only, so tags, cover, name and folder do not change it.</summary>
public static class SongKeys
{
    private const int GroupSize = 50;

    /// <summary>64 lower-case hex characters, or null when ffmpeg cannot read the file. The sound is copied, not decoded.</summary>
    public static async Task<string?> HashAudioAsync(string file, CancellationToken ct)
    {
        var run = await ProcessRunner.RunAsync("ffmpeg",
            ["-v", "error", "-nostdin", "-i", file, "-map", "0:a:0", "-c", "copy", "-f", "hash", "-hash", "sha256", "-"], TimeSpan.FromMinutes(5), ct);
        var hash = Regex.Match(run.StandardOutput, "^SHA256=([0-9a-f]{64})\\s*$", RegexOptions.IgnoreCase);
        return run.ExitCode == 0 && hash.Success ? hash.Groups[1].Value.ToLowerInvariant() : null;
    }

    /// <summary>Fills the missing keys, one file at a time, and saves them in groups. Stopping keeps what was done. Returns how many were saved.</summary>
    public static async Task<int> FillAsync(LibraryService library, Func<string, CancellationToken, Task<string?>> hash, CancellationToken ct)
    {
        var saved = 0;
        var group = new List<(Guid Id, string File, string Hash, DateTime Written)>();
        try
        {
            foreach (var (id, file) in library.GetAll().Where(t => t.ContentHash == null && !string.IsNullOrEmpty(t.FilePath)).Select(t => (t.Id, t.FilePath!)).ToList())
            {
                ct.ThrowIfCancellationRequested();
                if (!File.Exists(file)) continue;
                var written = File.GetLastWriteTimeUtc(file);
                if (await hash(file, ct) is not { } key) continue;
                group.Add((id, file, key, written));
                if (group.Count < GroupSize) continue;
                saved += Save();
                group.Clear();
            }
        }
        catch (OperationCanceledException) { }
        return saved + Save();

        // A file that was written since (downloaded again to the same path) has another sound by now; its key comes at the next start.
        int Save() => library.SaveSongKeys(group.Where(g => File.GetLastWriteTimeUtc(g.File) == g.Written).Select(g => (g.Id, g.File, g.Hash)).ToList());
    }
}
