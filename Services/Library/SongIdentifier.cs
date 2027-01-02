using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Helpers;
using NullWave.Models;
using Serilog;

namespace NullWave.Services;

/// <summary>What a song is, as AcoustID knows it.</summary>
public sealed record SongMatch(string AcoustId, string RecordingId, string Title, string Artist, string? Album);

public enum IdentifyResult { Done, NoFfmpeg, KeyRefused, Offline }

/// <summary>
/// Finds out what a song is by its sound: the fingerprint is made on this PC, and only the fingerprint and the length go to
/// acoustid.org, when the user asks for it. Nothing is changed here; the caller shows the result first.
/// </summary>
public sealed class SongIdentifier(HttpClient http, string appKey, string userKey)
{
    /// <summary>
    /// NullWave's own application key, registered by the maintainer on 02-Jan-2027. Not a secret: AcoustID wants it shipped
    /// with the app. Each user adds their own key beside it. Empty hides everything about AcoustID.
    /// </summary>
    public static readonly string AppKey = "ge6zyXIcaS";

    public const string KeyName = "AcoustId"; // the user's own key in the key store; AcoustID requires one from 1 Jan 2027
    private const double GoodScore = 0.8;
    private static readonly TimeSpan MaxLengthGap = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(350); // at most 3 requests a second

    internal Func<string, CancellationToken, Task<string?>> Fingerprint { get; init; } = SoundMatcher.AcoustIdPrintAsync;
    internal Func<TimeSpan, CancellationToken, Task> Wait { get; init; } = Task.Delay;

    private sealed class KeyRefusedException : Exception;

    public static bool CanIdentify(Track t) => t is { MediaType: MediaType.Music, IsRadio: false } && System.IO.File.Exists(t.FilePath);

    /// <summary>Asks about each song in turn. Stops at a refused key or without internet and returns what was found until then.</summary>
    public async Task<(List<(Track Track, SongMatch Match)> Found, IdentifyResult Result)> FindAsync(IEnumerable<Track> tracks, CancellationToken ct)
    {
        var found = new List<(Track, SongMatch)>();
        int asked = 0, readable = 0;
        foreach (var track in tracks)
        {
            asked++;
            if (await Fingerprint(track.FilePath!, ct) is not { Length: > 0 } print) continue;
            if (readable++ > 0) await Wait(Pause, ct);
            try { if (await LookupAsync(track, print, ct) is { } match) found.Add((track, match)); }
            catch (KeyRefusedException) { return (found, IdentifyResult.KeyRefused); }
            catch (Exception ex) when (ex is HttpRequestException or JsonException || (ex is TaskCanceledException && !ct.IsCancellationRequested))
            {
                Log.Information("[SongIdentifier] Stopped: {Error}", ex.Message);
                return (found, IdentifyResult.Offline);
            }
        }
        return (found, asked > 0 && readable == 0 ? IdentifyResult.NoFfmpeg : IdentifyResult.Done);
    }

    private async Task<SongMatch?> LookupAsync(Track track, string print, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.acoustid.org/v2/lookup")
            {
                Content = new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["format"] = "json", ["meta"] = "recordings releasegroups compress",
                    ["duration"] = ((int)track.Duration.TotalSeconds).ToString(), ["fingerprint"] = print,
                }),
            };
            // Keys go in headers: an address ends up in logs.
            request.Headers.Add("Acoustid-App-Key", appKey);
            request.Headers.Add("Acoustid-User-Key", userKey);
            using var response = await http.SendAsync(request, ct);
            if (response.StatusCode == HttpStatusCode.TooManyRequests && attempt < 4)
            {
                await Wait(TimeSpan.FromSeconds(1 << attempt), ct); // 2, 4, 8 s
                continue;
            }
            if ((int)response.StatusCode is 429 or >= 500) throw new HttpRequestException($"AcoustID answered {(int)response.StatusCode}");
            return Pick(await response.Content.ReadAsStringAsync(ct), track);
        }
    }

    /// <summary>The best recording in the answer: sounds the same, is about as long, and, if there is a choice, already has this title.</summary>
    internal static SongMatch? Pick(string json, Track track)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (Text(root, "status") != "ok")
        {
            var code = root.TryGetProperty("error", out var error) && error.TryGetProperty("code", out var c) ? c.GetInt32() : 0;
            // 4 and 6: wrong application or user key. 21: a user key is required.
            if (code is 4 or 6 or 21) throw new KeyRefusedException();
            throw new HttpRequestException($"AcoustID error {code}");
        }
        return (from result in List(root, "results")
                let score = result.TryGetProperty("score", out var s) ? s.GetDouble() : 0
                where score >= GoodScore
                from recording in List(result, "recordings")
                let title = Text(recording, "title")
                let artist = Artists(List(recording, "artists"))
                where !string.IsNullOrWhiteSpace(title) && artist.Length > 0
                let length = recording.TryGetProperty("duration", out var d) && d.ValueKind == JsonValueKind.Number ? TimeSpan.FromSeconds(d.GetDouble()) : track.Duration
                where (length - track.Duration).Duration() <= MaxLengthGap
                let groups = List(recording, "releasegroups")
                orderby TrackNormalizer.LooselyMatch(title, track.Title, artist, track.Artist) descending, score descending, groups.Count descending
                select new SongMatch(Text(result, "id") ?? "", Text(recording, "id") ?? "", title!, artist,
                    groups.Where(g => Text(g, "type") == "Album" && List(g, "secondarytypes").Count == 0).Select(g => Text(g, "title")).FirstOrDefault()))
            .FirstOrDefault();
    }

    /// <summary>"A feat. B" with the words AcoustID gives between the names, else "A, B".</summary>
    private static string Artists(List<JsonElement> artists) => string.Concat(artists.Select((a, i) =>
        Text(a, "name") + (Text(a, "joinphrase") ?? (i < artists.Count - 1 ? ", " : "")))).Trim();

    private static string? Text(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static List<JsonElement> List(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Array ? [.. v.EnumerateArray()] : [];
}
