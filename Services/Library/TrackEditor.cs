using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Helpers;
using Serilog;

namespace NullWave.Services;

/// <summary>A chapter of a file (a mix or an audiobook): where it starts and what it is called.</summary>
public sealed record Chapter(TimeSpan Start, string Title);

/// <summary>
/// The ffmpeg side of the track editor: argument lists, time parsing and part planning, with no library or UI in it.
/// Cuts and joins copy the audio as it is (no re-encoding), so they are fast and lose no quality; for the formats
/// NullWave plays, every frame starts a decodable chunk, so a cut lands within a frame of the time asked for.
/// FLAC is the exception, written anew without loss: see <see cref="Codec"/> and <see cref="MergeFlacArgs"/>.
/// </summary>
public static class TrackEditor
{
    public const int MaxParts = 200;

    /// <summary>"90", "1:30", "1:02:03" or "1:30.5" (hours:minutes:seconds, any tail may be fractional). Empty or negative is refused.</summary>
    public static bool TryParseTime(string? text, out TimeSpan time)
    {
        time = default;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var parts = text.Trim().Split(':');
        if (parts.Length > 3) return false;
        double seconds = 0;
        foreach (var part in parts)
        {
            if (!double.TryParse(part, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) || n < 0 || !double.IsFinite(n)) return false;
            seconds = seconds * 60 + n;
        }
        if (seconds > TimeSpan.MaxValue.TotalSeconds / 2) return false;
        time = TimeSpan.FromSeconds(seconds);
        return true;
    }

    /// <summary>The same notation back: m:ss, or h:mm:ss from an hour up.</summary>
    public static string FormatTime(TimeSpan t) =>
        t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}" : $"{t.Minutes}:{t.Seconds:00}";

    /// <summary>Cut points typed as "10:00, 25:30" (comma, semicolon or space between). Null when any of them is not a time.</summary>
    public static List<TimeSpan>? ParseCuts(string? text)
    {
        var cuts = new List<TimeSpan>();
        foreach (var piece in (text ?? "").Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!TryParseTime(piece, out var t)) return null;
            cuts.Add(t);
        }
        return cuts;
    }

    /// <summary>The parts a track is split into at these cut points: null when they are not strictly rising, are not inside the track, or give too many parts.</summary>
    public static List<(TimeSpan Start, TimeSpan End)>? PlanParts(IReadOnlyList<TimeSpan> cuts, TimeSpan duration)
    {
        if (cuts.Count == 0 || cuts.Count >= MaxParts) return null;
        var parts = new List<(TimeSpan, TimeSpan)>();
        var start = TimeSpan.Zero;
        foreach (var cut in cuts)
        {
            if (cut <= start || cut >= duration) return null;
            parts.Add((start, cut));
            start = cut;
        }
        parts.Add((start, duration));
        return parts;
    }

    /// <summary>The chapters in ffprobe's JSON (<c>-show_chapters</c>). Entries without a readable start are skipped; a missing title becomes empty.</summary>
    public static List<Chapter> ParseChapters(string? json)
    {
        var chapters = new List<Chapter>();
        if (string.IsNullOrWhiteSpace(json)) return chapters;
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("chapters", out var list) || list.ValueKind != System.Text.Json.JsonValueKind.Array) return chapters;
            foreach (var c in list.EnumerateArray())
            {
                if (!c.TryGetProperty("start_time", out var s) || !TryParseTime(s.GetString(), out var start)) continue;
                var title = c.TryGetProperty("tags", out var tags) && tags.TryGetProperty("title", out var t) ? t.GetString() ?? "" : "";
                chapters.Add(new Chapter(start, title.Trim()));
            }
        }
        catch (System.Text.Json.JsonException) { }
        return chapters;
    }

    /// <summary>The cut points and part titles that follow from chapters: none when they do not rise or leave the track. A first chapter that
    /// starts after the beginning gets an "intro" part before it, so the parts always cover the whole track.</summary>
    public static (List<TimeSpan> Cuts, List<string> Titles)? PlanChapterParts(IReadOnlyList<Chapter> chapters, TimeSpan duration, string introTitle)
    {
        if (chapters.Count == 0) return null;
        var cuts = new List<TimeSpan>();
        var titles = new List<string>();
        if (chapters[0].Start > TimeSpan.FromSeconds(1)) { titles.Add(introTitle); cuts.Add(chapters[0].Start); }
        titles.Add(chapters[0].Title);
        for (var i = 1; i < chapters.Count; i++) { cuts.Add(chapters[i].Start); titles.Add(chapters[i].Title); }
        return cuts.Count > 0 && PlanParts(cuts, duration) != null ? (cuts, titles) : null;
    }

    /// <summary>Reads a file's chapters with ffprobe. Empty when there are none, or ffprobe is missing.</summary>
    public static async Task<List<Chapter>> ReadChaptersAsync(string path, CancellationToken ct = default)
    {
        try
        {
            var result = await ProcessRunner.RunAsync("ffprobe", ["-v", "error", "-print_format", "json", "-show_chapters", path], TimeSpan.FromSeconds(30), ct);
            return result.ExitCode == 0 ? ParseChapters(result.StandardOutput) : [];
        }
        catch (System.ComponentModel.Win32Exception) { return []; }
    }

    private static string Seconds(TimeSpan t) => t.TotalSeconds.ToString("0.###", CultureInfo.InvariantCulture);

    /// <summary>Without a fixed block size the FLAC encoder refuses a cut that starts a few samples before the end of a block.</summary>
    private const string FixedBlocks = "asetnsamples=n=4096:p=0";

    /// <summary>ffmpeg writes 24 bits into a FLAC unless this is said. Only for sources with more: with it, 24 bits become 32.</summary>
    private static readonly string[] FullDepth = ["-strict", "experimental"];

    /// <summary>A copied FLAC keeps the header of its source, so other players show the wrong length. Writing it anew is lossless.</summary>
    private static string[] Codec(string output, int bits) =>
        !output.EndsWith(".flac", StringComparison.OrdinalIgnoreCase) ? ["copy"]
        : bits > 24 ? ["flac", "-af", FixedBlocks, .. FullDepth] : ["flac", "-af", FixedBlocks];

    /// <summary>Copies [start, end) of the first audio stream (end null = to the end), keeping the tags.</summary>
    public static IReadOnlyList<string> CutArgs(string input, string output, TimeSpan start, TimeSpan? end, int bits = 0)
    {
        var args = new List<string> { "-hide_banner", "-nostdin", "-y", "-ss", Seconds(start), "-i", input };
        if (end is { } e) { args.Add("-t"); args.Add(Seconds(e - start)); }
        args.AddRange(["-map", "0:a:0", "-map_metadata", "0", "-c", .. Codec(output, bits), "-avoid_negative_ts", "make_zero", output]);
        return args;
    }

    /// <summary>Joins the files named in a concat list into one, copying the audio.</summary>
    public static IReadOnlyList<string> MergeArgs(string listFile, string output) =>
        ["-hide_banner", "-nostdin", "-y", "-f", "concat", "-safe", "0", "-i", listFile, "-map", "0:a:0", "-map_metadata", "0", "-c", "copy", output];

    /// <summary>Sample rate, bits and channels of an audio file.</summary>
    public sealed record AudioFormat(int Rate, int Bits, int Channels, string Layout);

    /// <summary>Reads the format of a FLAC file with ffprobe; null when that fails.</summary>
    public static async Task<AudioFormat?> ReadFormatAsync(string path, CancellationToken ct = default)
    {
        try
        {
            var result = await ProcessRunner.RunAsync("ffprobe", ["-v", "error", "-print_format", "json", "-select_streams", "a:0",
                "-show_entries", "stream=sample_rate,bits_per_raw_sample,channels,channel_layout", path], TimeSpan.FromSeconds(30), ct);
            if (result.ExitCode != 0) return null;
            using var doc = JsonDocument.Parse(result.StandardOutput);
            var s = doc.RootElement.GetProperty("streams")[0];
            return new(int.Parse(s.GetProperty("sample_rate").GetString()!, CultureInfo.InvariantCulture),
                int.Parse(s.GetProperty("bits_per_raw_sample").GetString()!, CultureInfo.InvariantCulture),
                s.GetProperty("channels").GetInt32(), s.GetProperty("channel_layout").GetString()!);
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or JsonException or KeyNotFoundException or FormatException
            or InvalidOperationException or IndexOutOfRangeException) { return null; }
    }

    /// <summary>What has to be the same in all files that are joined without decoding; else the rest plays as noise or at a wrong speed. Empty when ffprobe fails.</summary>
    public static async Task<string> ReadStreamKeyAsync(string path, CancellationToken ct = default)
    {
        try
        {
            var result = await ProcessRunner.RunAsync("ffprobe", ["-v", "error", "-select_streams", "a:0", "-show_data_hash", "md5", "-show_entries",
                "stream=codec_name,profile,sample_rate,channels,bits_per_sample,bits_per_raw_sample,extradata_hash" + (path.EndsWith(".wma", StringComparison.OrdinalIgnoreCase) ? ",bit_rate" : ""), // WMA decodes by its bit rate
                "-of", "csv=p=0", path], TimeSpan.FromSeconds(30), ct);
            var key = result.ExitCode == 0 ? result.StandardOutput.Trim() : "";
            // Vorbis keeps its decoding tables in the header, once per file. For other formats the header may differ without harm.
            var hash = key.StartsWith("vorbis,", StringComparison.Ordinal) ? -1 : key.IndexOf(",MD5:", StringComparison.Ordinal);
            return hash < 0 ? key : key[..hash];
        }
        catch (System.ComponentModel.Win32Exception) { return ""; }
    }

    /// <summary>
    /// Joins FLAC files by decoding them: a concat list drops, without an error, a file whose blocks are larger than those of the first.
    /// ffmpeg gives the result the format of the first file, so files that differ are all brought to the best one first.
    /// </summary>
    public static IReadOnlyList<string> MergeFlacArgs(IReadOnlyList<string> inputs, string output, IReadOnlyList<AudioFormat>? formats = null)
    {
        var args = new List<string> { "-hide_banner", "-nostdin", "-y" };
        foreach (var input in inputs) { args.Add("-i"); args.Add(input); }
        var convert = "";
        var streams = string.Concat(Enumerable.Range(0, inputs.Count).Select(i => $"[{i}:a:0]"));
        if (formats != null && formats.Distinct().Count() > 1)
        {
            var widest = formats.MaxBy(f => f.Channels)!;
            var best = $"aformat=sample_rates={formats.Max(f => f.Rate)}:channel_layouts={widest.Layout}:sample_fmts={(formats.Max(f => f.Bits) > 16 ? "s32" : "s16")}";
            convert = string.Concat(formats.Select((f, i) => // mono by hand: ffmpeg makes it 3 dB quieter
                $"[{i}:a:0]{(f.Channels == 1 && widest.Channels == 2 ? "pan=stereo|c0=c0|c1=c0," : "")}{best}[f{i}];"));
            streams = string.Concat(Enumerable.Range(0, inputs.Count).Select(i => $"[f{i}]"));
        }
        args.AddRange(["-filter_complex", $"{convert}{streams}concat=n={inputs.Count}:v=0:a=1,{FixedBlocks}[a]", "-map", "[a]", "-map_metadata", "0", "-c", "flac"]);
        if (formats?.Any(f => f.Bits > 24) == true) args.AddRange(FullDepth);
        args.Add(output);
        return args;
    }

    /// <summary>The text of an ffmpeg concat list: one quoted path per line, a quote inside a path written as '\''.</summary>
    public static string ConcatList(IEnumerable<string> paths) =>
        string.Concat(paths.Select(p => $"file '{p.Replace("'", "'\\''")}'\n"));

    /// <summary>A file name in this folder that does not exist yet: "stem.ext", then "stem (2).ext" and so on.</summary>
    public static string FreePath(string directory, string stem, string extension)
    {
        stem = string.Concat(stem.Select(c => FileNamer.InvalidChars.Contains(c) || c < 32 ? '_' : c)).Trim();
        if (stem.Length == 0) stem = "track";
        stem = FileNamer.TruncateToByteLimit(stem.Length > 120 ? stem[..120] : stem, 240); // Linux counts bytes: 255 for a name
        var path = Path.Combine(directory, stem + extension);
        for (var n = 2; File.Exists(path); n++) path = Path.Combine(directory, $"{stem} ({n}){extension}");
        return path;
    }

    /// <summary>Runs ffmpeg and says whether it made the file. A half-written output is removed.</summary>
    public static Task<bool> RunAsync(IReadOnlyList<string> args, string output, CancellationToken ct) => RunAsync(args, output, TimeSpan.FromMinutes(10), ct);

    /// <param name="limit">null: only <paramref name="ct"/> stops it.</param>
    public static async Task<bool> RunAsync(IReadOnlyList<string> args, string output, TimeSpan? limit, CancellationToken ct)
    {
        var result = await ProcessRunner.RunAsync("ffmpeg", args.ToList(), limit, ct);
        var ok = result.ExitCode == 0 && File.Exists(output) && new FileInfo(output).Length > 0;
        if (ok) return true;
        Log.Warning("[TrackEditor] ffmpeg failed (exit {Code}): {Error}", result.ExitCode, Tail(result.StandardError));
        try { if (File.Exists(output)) File.Delete(output); } catch (IOException) { }
        return false;
    }

    private static string Tail(string text) => text.Length <= 400 ? text : text[^400..];
}
