using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Helpers;
using NullWave.Models;
using Serilog;

namespace NullWave.Services;

public enum ConvertQuality { Best, Good, Small }

/// <summary>How to convert: the format ("mp3", "m4a", "ogg", "opus" or "flac"), the folder (null: next to each song), and whether the library plays the new files from then on.</summary>
public sealed record ConvertOptions(string Format, ConvertQuality Quality, string? Folder, bool UseInLibrary);

/// <summary>Files made, songs that already had the format, and songs that failed.</summary>
public sealed record ConvertResult(int Made, int Already, int Failed);

/// <summary>
/// Writes songs in another format with FFmpeg. The original files are never changed or removed. Tags, cover and lyrics
/// are carried over; what the library knows better (title, artist, album) wins over the old file.
/// </summary>
public sealed class TrackConverter(LibraryService library, Func<IReadOnlyList<string>, string, CancellationToken, Task<bool>>? run = null)
{
    public static readonly string[] Formats = ["mp3", "m4a", "ogg", "opus", "flac"];

    private readonly Func<IReadOnlyList<string>, string, CancellationToken, Task<bool>> _run = run
        ?? ((args, output, ct) => TrackEditor.RunAsync(args, output, limit: null, ct)); // a long audiobook takes more than 10 minutes; the user can cancel
    private readonly Lock _naming = new();

    public static bool IsLossless(string? path) => Path.GetExtension(path)?.ToLowerInvariant() is ".flac" or ".wav";

    /// <summary>True when the file has this format already. An audiobook (.m4b) is an .m4a with another name.</summary>
    public static bool IsAlready(string? path, string format) =>
        Path.GetExtension(path)?.TrimStart('.').ToLowerInvariant() is { } e && (e == format || (e == "m4b" && format == "m4a"));

    /// <summary>The encoder options. "Best" is meant to sound like the source; "Small" is about half of it.</summary>
    internal static string[] Encoder(string format, ConvertQuality quality)
    {
        string Pick(string best, string good, string small) => quality switch { ConvertQuality.Best => best, ConvertQuality.Good => good, _ => small };
        return format switch
        {
            "mp3" => ["-c:a", "libmp3lame", "-q:a", Pick("0", "2", "5"), "-id3v2_version", "3"],
            "m4a" => ["-c:a", "aac", "-b:a", Pick("256k", "192k", "128k"), "-movflags", "+faststart"],
            "ogg" => ["-c:a", "libvorbis", "-q:a", Pick("8", "6", "4")],
            "opus" => ["-c:a", "libopus", "-b:a", Pick("192k", "128k", "96k")],
            "flac" => ["-c:a", "flac"],
            _ => throw new ArgumentOutOfRangeException(nameof(format), format, null)
        };
    }

    // The tags are written afterwards, the same way for every format; only the chapters come from ffmpeg.
    internal static IReadOnlyList<string> Args(string input, string output, string format, ConvertQuality quality) =>
        ["-hide_banner", "-nostdin", "-y", "-i", input, "-map", "0:a:0", "-map_metadata", "-1", "-map_chapters", "0", .. Encoder(format, quality), output];

    /// <summary>Converts the songs, a few at a time. Cancelling keeps the files that are finished.</summary>
    public async Task<ConvertResult> ConvertAsync(IReadOnlyList<Track> tracks, ConvertOptions options, IProgress<int>? progress = null, CancellationToken ct = default)
    {
        int made = 0, failed = 0, done = 0;
        var files = tracks.Where(TrackEditService.CanEdit).ToList();
        var todo = files.Where(t => !IsAlready(t.FilePath, options.Format)).ToList();
        var already = files.Count - todo.Count; // counted now: a song that uses its new file has the format afterwards
        if (options.Folder != null) Directory.CreateDirectory(options.Folder);
        try
        {
            await Parallel.ForEachAsync(todo, new ParallelOptions { MaxDegreeOfParallelism = Math.Clamp(Environment.ProcessorCount / 2, 1, 4), CancellationToken = ct }, async (track, stop) =>
            {
                var ok = await ConvertOneAsync(track, options, stop);
                if (ok) Interlocked.Increment(ref made);
                else if (!ct.IsCancellationRequested) Interlocked.Increment(ref failed); // not "stop": it follows a moment later
                progress?.Report(Interlocked.Increment(ref done));
            });
        }
        catch (OperationCanceledException) { }
        Log.Information("[Convert] {Made} songs to {Format}, {Failed} failed", made, options.Format, failed);
        return new ConvertResult(made, already, failed);
    }

    private async Task<bool> ConvertOneAsync(Track track, ConvertOptions options, CancellationToken ct)
    {
        var source = track.FilePath!;
        string? output = null;
        try
        {
            lock (_naming) // two songs may share a file name; the empty file keeps the name taken
            {
                output = TrackEditor.FreePath(options.Folder ?? Path.GetDirectoryName(source)!, Path.GetFileNameWithoutExtension(source), "." + options.Format);
                File.Create(output).Dispose();
            }
            if (await _run(Args(source, output, options.Format, options.Quality), output, ct))
            {
                CopyTags(track, source, output);
                if (options.UseInLibrary)
                {
                    track.FilePath = output;
                    track.ContentHash = null; // of the old file
                    library.Update(track);
                }
                return true;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            Log.Warning(ex, "[Convert] Could not convert {Path}", source);
        }
        try { if (output != null) File.Delete(output); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        return false;
    }

    /// <summary>Tags, cover and lyrics. The sound is finished by now, so a file with unreadable tags is kept, not thrown away.</summary>
    internal static bool CopyTags(Track track, string source, string output)
    {
        try
        {
            using var to = TagLib.File.Create(output);
            try
            {
                using var from = TagLib.File.Create(source);
                // Not Tag.CopyTo: it stops half way when the new file is an .m4a, and genre and year would be lost.
                var (old, tag) = (from.Tag, to.Tag);
                (tag.Album, tag.Year, tag.Track, tag.TrackCount, tag.Disc, tag.DiscCount) = (old.Album, old.Year, old.Track, old.TrackCount, old.Disc, old.DiscCount);
                if (old.AlbumArtists is { Length: > 0 }) tag.AlbumArtists = old.AlbumArtists;
                if (old.Genres is { Length: > 0 }) tag.Genres = old.Genres;
                if (old.Composers is { Length: > 0 }) tag.Composers = old.Composers;
                if (!string.IsNullOrEmpty(old.Comment)) tag.Comment = old.Comment;
                if (!string.IsNullOrEmpty(old.Copyright)) tag.Copyright = old.Copyright;
                if (old.BeatsPerMinute > 0) tag.BeatsPerMinute = old.BeatsPerMinute;
                tag.Pictures = old.Pictures;
                to.Tag.Lyrics = FileLyrics.AsText(from);
            }
            catch (Exception ex) { Log.Debug(ex, "[Convert] The old tags could not be read"); }

            to.Tag.Title = track.Title;
            to.Tag.Performers = TrackNormalizer.SplitArtistCredits(track.Artist).ToArray();
            if (!string.IsNullOrWhiteSpace(track.Album)) to.Tag.Album = track.Album;
            if (track.TrackNumber > 0) to.Tag.Track = (uint)track.TrackNumber;
            if (to.Tag.Pictures.Length == 0 && File.Exists(track.AlbumArtPath))
                to.Tag.Pictures = [new TagLib.Picture(new TagLib.ByteVector(LibraryService.EncodeCoverJpeg(track.AlbumArtPath))) { Type = TagLib.PictureType.FrontCover, MimeType = "image/jpeg" }];
            to.Save();
            return true;
        }
        catch (Exception ex) { Log.Warning(ex, "[Convert] Tags could not be written to {Path}", output); return false; }
    }
}
