using System;
using System.Collections.Generic;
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

    /// <summary>Builds yt-dlp arguments that only print the best audio stream address for the url, plus the network options and environment from the settings.</summary>
    internal static List<string> StreamArgs(string url, Preferences prefs, out Dictionary<string, string>? env)
    {
        var args = new List<string> { "-g", "-f", "bestaudio[ext=m4a]/best[ext=mp4]/best", "--no-playlist", "--no-warnings" };
        env = YtDlpArgs.AppendNetworkArgs(args, prefs);
        args.Add("--");
        args.Add(url);
        return args;
    }

    /// <summary>A short-lived address the player can stream, to listen without adding. Null when yt-dlp gives none.
    /// m4a/mp4 first: YouTube answers the webm address with 403 when the player, not yt-dlp, asks for it.</summary>
    public static async Task<string?> StreamUrlAsync(string url, CancellationToken ct)
    {
        var args = StreamArgs(url, PreferencesService.Shared.Current, out var env);
        var result = await ProcessRunner.RunAsync("yt-dlp", args, Timeout, ct, resolveViaPath: true, environment: env);
        return result.StandardOutput.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault(l => l.StartsWith("http", StringComparison.OrdinalIgnoreCase));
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
