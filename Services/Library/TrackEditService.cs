using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Models;
using Serilog;

namespace NullWave.Services;

/// <summary>
/// Makes new library tracks from a track's file: a kept part, several parts, or several tracks joined. The original
/// file and track are never touched; results are written next to the source and added to the library.
/// </summary>
public sealed class TrackEditService
{
    private readonly LibraryService _library;
    private readonly Func<IReadOnlyList<string>, string, CancellationToken, Task<bool>> _run;

    public TrackEditService(LibraryService library, Func<IReadOnlyList<string>, string, CancellationToken, Task<bool>>? run = null)
    {
        _library = library;
        _run = run ?? TrackEditor.RunAsync;
    }

    /// <summary>The tracks this can edit: a real file on disk (not radio, not a stream or an unfinished download).</summary>
    public static bool CanEdit(Track t) => t.MediaType != MediaType.Radio && !string.IsNullOrEmpty(t.FilePath) && File.Exists(t.FilePath);

    /// <summary>Keeps [start, end) as a new track. <paramref name="end"/> null keeps everything after start. Returns the new track, or null when ffmpeg failed or the range is wrong.</summary>
    public async Task<Track?> CropAsync(Track source, TimeSpan start, TimeSpan? end, CancellationToken ct = default)
    {
        if (!CanEdit(source) || start < TimeSpan.Zero || start >= source.Duration || (end is { } e && (e <= start || e > source.Duration))) return null;
        var stop = end ?? source.Duration;
        return await MakeAsync(source, "cut", start, stop, 0, ct);
    }

    /// <summary>Splits at the cut points into parts titled "Title (part 1 of 3)". Returns the tracks made (empty when the cuts are wrong or ffmpeg failed; parts made before a failure are kept).</summary>
    /// <param name="titles">Names for the parts (chapter titles); a part with an empty or missing name keeps the "part 1 of 3" form.</param>
    public async Task<IReadOnlyList<Track>> SplitAsync(Track source, IReadOnlyList<TimeSpan> cuts, CancellationToken ct = default, IReadOnlyList<string>? titles = null)
    {
        var made = new List<Track>();
        if (!CanEdit(source) || TrackEditor.PlanParts(cuts, source.Duration) is not { } parts) return made;
        for (var i = 0; i < parts.Count; i++)
        {
            var named = titles != null && i < titles.Count && !string.IsNullOrWhiteSpace(titles[i]) ? titles[i].Trim() : null;
            var track = await MakeAsync(source, $"part {i + 1} of {parts.Count}", parts[i].Start, parts[i].End, i + 1, ct, named);
            if (track == null) break;
            made.Add(track);
        }
        return made;
    }

    /// <summary>Joins tracks in the given order into one. Only files of one format can be joined without re-encoding; others return null.</summary>
    public async Task<Track?> MergeAsync(IReadOnlyList<Track> tracks, CancellationToken ct = default)
    {
        if (tracks.Count < 2 || !tracks.All(CanEdit)) return null;
        var extension = Path.GetExtension(tracks[0].FilePath!);
        if (tracks.Any(t => !string.Equals(Path.GetExtension(t.FilePath!), extension, StringComparison.OrdinalIgnoreCase))) return null;
        if (extension.ToLowerInvariant() is not (".flac" or ".mp3" or ".opus")) // FLAC is decoded; players follow a change inside the other two
        {
            var keys = new HashSet<string>();
            foreach (var track in tracks) keys.Add(await TrackEditor.ReadStreamKeyAsync(track.FilePath!, ct));
            if (keys.Count > 1) return null;
        }

        var first = tracks[0];
        var directory = Path.GetDirectoryName(first.FilePath!)!;
        var output = TrackEditor.FreePath(directory, $"{first.Title} (joined)", extension);
        var list = Path.Combine(Path.GetTempPath(), "nw-concat-" + Guid.NewGuid().ToString("N") + ".txt");
        try
        {
            var flac = extension.Equals(".flac", StringComparison.OrdinalIgnoreCase);
            if (!flac) await File.WriteAllTextAsync(list, TrackEditor.ConcatList(tracks.Select(t => t.FilePath!)), ct);
            var args = flac ? TrackEditor.MergeFlacArgs([.. tracks.Select(t => t.FilePath!)], output, await FormatsAsync(tracks, ct)) : TrackEditor.MergeArgs(list, output);
            if (!await _run(args, output, ct)) return null;
        }
        finally { try { File.Delete(list); } catch (IOException) { } }

        var merged = Describe(first, $"{first.Title} (joined)", output, TimeSpan.FromTicks(tracks.Sum(t => t.Duration.Ticks)), 0);
        return Register(merged, output);
    }

    // Null when a file can't be read: the join then keeps the format of the first file.
    private static async Task<IReadOnlyList<TrackEditor.AudioFormat>?> FormatsAsync(IReadOnlyList<Track> tracks, CancellationToken ct)
    {
        var formats = new List<TrackEditor.AudioFormat>();
        foreach (var track in tracks)
        {
            if (await TrackEditor.ReadFormatAsync(track.FilePath!, ct) is not { } format) return null;
            formats.Add(format);
        }
        return formats;
    }

    private async Task<Track?> MakeAsync(Track source, string label, TimeSpan start, TimeSpan end, int number, CancellationToken ct, string? ownTitle = null)
    {
        var extension = Path.GetExtension(source.FilePath!);
        var title = ownTitle ?? $"{source.Title} ({label})";
        var output = TrackEditor.FreePath(Path.GetDirectoryName(source.FilePath!)!, title, extension);
        var bits = extension.Equals(".flac", StringComparison.OrdinalIgnoreCase) ? (await TrackEditor.ReadFormatAsync(source.FilePath!, ct))?.Bits ?? 0 : 0;
        if (!await _run(TrackEditor.CutArgs(source.FilePath!, output, start, end, bits), output, ct)) return null;
        return Register(Describe(source, title, output, end - start, number), output);
    }

    private static Track Describe(Track source, string title, string path, TimeSpan duration, int number) => new()
    {
        Title = title, Artist = source.Artist, Album = source.Album, TrackNumber = number,
        Duration = duration, FilePath = path, AlbumArtPath = source.AlbumArtPath,
        MediaType = source.MediaType, Source = TrackSource.Local, DateAdded = DateTime.UtcNow,
    };

    private Track? Register(Track track, string path)
    {
        // Cutting the same song again repeats the title, which the library would refuse: number it like the file.
        var title = track.Title;
        for (var n = 2; n < 100 && _library.IsDuplicate(track); n++) // capped: a stale entry for this path stays a duplicate under any title, Add then refuses it
            track.Title = $"{title} ({n})";
        if (_library.Add(track)) return track;
        Log.Warning("[TrackEditor] The library refused the new track {Title}", track.Title);
        try { File.Delete(path); } catch (IOException) { }   // no track points at it, so do not leave the file behind
        return null;
    }
}
