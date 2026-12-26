using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Helpers;
using NullWave.Helpers.Diagnostics;
using NullWave.Models;
using Serilog;

namespace NullWave.Services;

public sealed record SearchHit(TrackSource Source, string Url, string Title, string Uploader, TimeSpan Duration, string? Thumbnail)
{
    // shortcut: flat results do not say "preview", so a SoundCloud track of about 30 s counts as one
    // (a real 30 s track is marked too); read the formats when yt-dlp lists them in flat mode.
    public bool IsPreview => Source == TrackSource.SoundCloud && Duration.TotalSeconds is >= 29 and <= 31;
}

public sealed record SearchOutcome(IReadOnlyList<SearchHit> Hits, bool Failed);

/// <summary>Searches YouTube and SoundCloud through yt-dlp (no API keys).</summary>
public static class OnlineSearch
{
    public const int PerSource = 15;
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan ListenTimeout = TimeSpan.FromMinutes(2); // long mixes
    private static readonly Regex YouTubeId = new("^[0-9A-Za-z_-]{11}$", RegexOptions.Compiled);

    /// <summary>The query stays inside one argument after "--", so it is never read as an option or by a shell.</summary>
    internal static List<string> BuildArgs(TrackSource source, string query, Preferences prefs, out Dictionary<string, string>? env)
    {
        var args = new List<string> { "--flat-playlist", "--dump-json", "--no-warnings" };
        env = YtDlpArgs.AppendNetworkArgs(args, prefs);
        args.Add("--");
        args.Add($"{(source == TrackSource.SoundCloud ? "sc" : "yt")}search{PerSource}:{query}");
        return args;
    }

    /// <summary>yt-dlp arguments that save the sound of <paramref name="url"/> as <paramref name="output"/>, in normal quality: a listen should start soon.</summary>
    internal static List<string> ListenArgs(string url, string output, Preferences prefs, out Dictionary<string, string>? env, IReadOnlyList<string>? format = null)
    {
        List<string> args = ["-q", .. format ?? ["-f", "bestaudio[ext=m4a][abr<=160]/bestaudio[abr<=160]/bestaudio/best"], "--no-playlist", "--no-warnings", "-o", output];
        env = YtDlpArgs.AppendNetworkArgs(args, prefs);
        args.Add("--");
        args.Add(url);
        return args;
    }

    /// <summary>Saves the sound to a temporary file, to listen without adding; the caller deletes it. Null when that fails.
    /// A file and not the stream address: YouTube answers most addresses with 403 when anyone but yt-dlp asks for them.</summary>
    public static Task<string?> FetchForListeningAsync(string url, CancellationToken ct) => FetchAsync(url, null, ct);

    /// <summary>The same in the format and quality of a normal download, for a file that may stay.</summary>
    public static async Task<string?> FetchForKeepingAsync(string url, CancellationToken ct)
    {
        var prefs = PreferencesService.Shared.Current;
        return await FetchAsync(url, DownloadService.SoundFormatArgs(await DownloadService.IsFfmpegAvailableAsync(), prefs.AudioFormat, prefs.AudioQuality, OperatingSystem.IsWindows()), ct);
    }

    private static async Task<string?> FetchAsync(string url, IReadOnlyList<string>? format, CancellationToken ct)
    {
        var name = "nullwave-listen-" + Guid.NewGuid().ToString("N");
        var args = ListenArgs(url, Path.Combine(Path.GetTempPath(), name + ".%(ext)s"), PreferencesService.Shared.Current, out var env, format);
        var result = await ProcessRunner.RunAsync("yt-dlp", args, ListenTimeout, ct, resolveViaPath: true, environment: env);
        var files = Directory.GetFiles(Path.GetTempPath(), name + ".*");
        if (result.ExitCode == 0 && !result.Canceled && files.Length == 1) return files[0];

        foreach (var file in files) DeleteQuietly(file); // stopped half-way
        if (!result.Canceled) Log.Warning("[OnlineSearch] Nothing to listen to (exit {Exit}, timed out {TimedOut}): {Error}", result.ExitCode, result.TimedOut, LastLine(result.StandardError));
        return null;
    }

    // shortcut: a file the player still holds stays in the temp folder until the system clears it.
    /// <summary>Deletes a file made for listening.</summary>
    public static void DeleteQuietly(string file)
    {
        try { File.Delete(file); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Log.Debug(ex, "[OnlineSearch] Listen file left behind"); }
    }

    /// <summary>One JSON object per line. Lines that are not a track of this source are skipped.</summary>
    internal static List<SearchHit> Parse(TrackSource source, string output)
    {
        var hits = new List<SearchHit>();
        foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!line.StartsWith('{')) continue;
            try
            {
                using var doc = JsonDocument.Parse(line);
                var root = doc.RootElement;
                string? Text(string name) =>
                    root.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String && v.GetString() is { Length: > 0 } s ? s : null;

                // SoundCloud's "url" is an API address; "webpage_url" is the page people paste.
                var url = source == TrackSource.YouTube
                    ? (Text("id") is { } id && YouTubeId.IsMatch(id) ? $"https://www.youtube.com/watch?v={id}" : null)
                    : Text("webpage_url")?.Split('?', '#')[0];
                var title = Text("title");
                if (url == null || title == null || SourceDetector.Detect(url) != source) continue;

                var seconds = root.TryGetProperty("duration", out var d) && d.ValueKind == JsonValueKind.Number ? d.GetDouble() : 0;
                var thumbnail = root.TryGetProperty("thumbnails", out var t) && t.ValueKind == JsonValueKind.Array && t.GetArrayLength() > 0
                    && t[t.GetArrayLength() - 1].TryGetProperty("url", out var tu) ? tu.GetString() : null;
                hits.Add(new SearchHit(source, url, title, Text("uploader") ?? Text("channel") ?? "",
                    TimeSpan.FromSeconds(Math.Clamp(seconds, 0, 360_000)), thumbnail));
            }
            catch (JsonException) { }
        }
        return hits;
    }

    /// <summary>Cancelling <paramref name="ct"/> kills the process.</summary>
    public static async Task<SearchOutcome> RunAsync(TrackSource source, string query, CancellationToken ct)
    {
        var args = BuildArgs(source, query, PreferencesService.Shared.Current, out var env);
        var result = await ProcessRunner.RunAsync("yt-dlp", args, Timeout, ct, resolveViaPath: true, environment: env);
        var hits = Parse(source, result.StandardOutput);
        var failed = hits.Count == 0 && result.ExitCode != 0 && !result.Canceled;
        if (failed)
            Log.Warning("[OnlineSearch] {Source} search failed (exit {Exit}, timed out {TimedOut}): {Error}", source, result.ExitCode, result.TimedOut,
                LastLine(result.StandardError));
        return new SearchOutcome(hits, failed);
    }

    // The last line says why; redacted because yt-dlp can repeat a proxy address.
    private static string LastLine(string stderr) =>
        DiagnosticsRedactor.RedactText(stderr.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).LastOrDefault() ?? "");
}
