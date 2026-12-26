using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using NullWave.Plugins.Contracts;
using static NullWave.Plugins.MusicBrainz.MusicBrainzPlugin;

namespace NullWave.Plugins.MusicBrainz;

/// <summary>
/// Genre tags and similar artists from ListenBrainz, the sister project of MusicBrainz (no key, same ids). It is
/// rarely busy and also knows the tags of the album and the artist. No answer is never an error here: it only adds.
/// </summary>
internal sealed partial class ListenBrainzData(IPluginHost host)
{
    private const string Labs = "https://labs.api.listenbrainz.org";
    private const string SimilarBy = "session_based_days_7500_session_300_contribution_5_threshold_10_limit_100_filter_True_skip_30";
    private const int SimilarCount = 6;

    /// <summary>Title, artist and tags of a song; null when it is unknown or has no tags. Never an album, a cover or a length: it may be another version of the song.</summary>
    public async Task<TrackDetails?> FindSongAsync(string title, string artist, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(artist)) return null;
        using var hits = await GetAsync($"{Labs}/acr-lookup/json?artist_credit_name={Uri.EscapeDataString(artist)}&recording_name={Uri.EscapeDataString(title)}", ct);
        if (hits == null || ParseLookup(hits.RootElement, title, artist) is not { } id) return null;
        using var song = await GetAsync($"https://api.listenbrainz.org/1/metadata/recording/?recording_mbids={Uri.EscapeDataString(id)}&inc=artist+tag+release", ct);
        return song != null && ParseTags(song.RootElement, id) is { Count: > 0 } tags ? new TrackDetails(title, artist) { Tags = tags } : null;
    }

    /// <summary>The artists people play together with this one, best first; empty on any failure.</summary>
    public async Task<IReadOnlyList<string>> SimilarArtistsAsync(string artistId, CancellationToken ct)
    {
        using var doc = await GetAsync($"{Labs}/similar-artists/json?artist_mbids={Uri.EscapeDataString(artistId)}&algorithm={SimilarBy}", ct);
        return doc == null ? [] : ParseSimilar(doc.RootElement);
    }

    private async Task<JsonDocument?> GetAsync(string url, CancellationToken ct)
    {
        try
        {
            using var response = await host.Http.GetAsync(url, ct);
            if (response.IsSuccessStatusCode) return JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            host.Log(LogLevel.Debug, $"ListenBrainz answered HTTP {(int)response.StatusCode}");
        }
        catch (Exception ex)
        {
            host.Log(LogLevel.Debug, $"ListenBrainz did not answer: {ex.GetType().Name}");
        }
        return null;
    }

    /// <summary>The id of the song in the answer; null when it is another song.</summary>
    internal static string? ParseLookup(JsonElement root, string title, string artist)
    {
        if (root.ValueKind != JsonValueKind.Array) return null;
        var hit = root.EnumerateArray().FirstOrDefault();
        var name = Joined(title);
        if (name.Length == 0 || name != Joined(Text(hit, "recording_name"))) return null;
        // One of them often names a guest that the other leaves out.
        HashSet<string> wanted = [.. Words(artist)], found = [.. Words(Text(hit, "artist_credit_name"))];
        return wanted.Count > 0 && found.Count > 0 && (wanted.IsSubsetOf(found) || found.IsSubsetOf(wanted)) ? Text(hit, "recording_mbid") : null;
    }

    /// <summary>The tags of the song; if it has none, of its album; if that has none, of the artist. Genres come before free words.</summary>
    internal static IReadOnlyList<string> ParseTags(JsonElement root, string recordingId)
    {
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty(recordingId, out var song) || song.ValueKind != JsonValueKind.Object || !song.TryGetProperty("tag", out var tags)) return [];
        return new[] { "recording", "release_group", "artist" }
            .Select(group => List(tags, group).Where(t => Text(t, "tag") != null)
                .OrderByDescending(t => Text(t, "genre_mbid") != null).ThenByDescending(t => Number(t, "count"))
                .Select(t => Text(t, "tag")!).ToList())
            .FirstOrDefault(names => names.Count > 0) ?? [];
    }

    internal static IReadOnlyList<string> ParseSimilar(JsonElement root) => root.ValueKind != JsonValueKind.Array ? [] :
        root.EnumerateArray().OrderByDescending(a => Number(a, "score")).Select(a => Text(a, "name")).OfType<string>()
            .Distinct(StringComparer.OrdinalIgnoreCase).Take(SimilarCount).ToList();

    private static double Number(JsonElement el, string name) =>
        el.ValueKind == JsonValueKind.Object && el.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : 0;

    private static string Joined(string? title) => string.Concat(Words(Brackets().Replace(title ?? "", "")));

    // Lower-case words without accents: "Beyoncé" is "beyonce".
    private static IEnumerable<string> Words(string? text) =>
        NoWord().Split(string.Concat((text ?? "").Normalize(NormalizationForm.FormD).Where(c => char.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)).ToLowerInvariant()).Where(w => w.Length > 0);

    [GeneratedRegex(@"[(\[][^)\]]*[)\]]")]
    private static partial Regex Brackets();

    [GeneratedRegex(@"[^\p{L}\p{N}]+")]
    private static partial Regex NoWord();
}
