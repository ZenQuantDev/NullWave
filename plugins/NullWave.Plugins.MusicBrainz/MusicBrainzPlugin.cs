using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Plugins.Contracts;

namespace NullWave.Plugins.MusicBrainz;

/// <summary>
/// Canonical names and community tags from MusicBrainz, cover art from the Cover Art Archive, missing tags and
/// similar artists from ListenBrainz. No key; the service
/// allows one request per second per IP and needs an identifying User-Agent (the host's plugin User-Agent).
/// </summary>
public sealed class MusicBrainzPlugin : IMetadataProvider
{
    private const string Api = "https://musicbrainz.org/ws/2";
    private static readonly TimeSpan MinGap = TimeSpan.FromMilliseconds(1100);
    // It answers "busy, try again in a second" to about every second request. Five fit into the 8 seconds the app waits.
    private const int Attempts = 5;
    // The app waits 8 seconds for everything: a busy MusicBrainz must leave time for what ListenBrainz knows.
    private static readonly TimeSpan OwnLimit = TimeSpan.FromSeconds(6), SimilarLimit = TimeSpan.FromSeconds(1.5);
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static DateTime _lastCall = DateTime.MinValue;
    private IPluginHost? _host;
    private ListenBrainzData? _listenBrainz;

    public string Id => "musicbrainz";
    public string Name => "MusicBrainz";
    public string Description => "Open music encyclopedia: correct names, genre tags, similar artists and cover art, no key needed";
    public PluginState State { get; set; } = PluginState.Unavailable;
    public bool IsEnabled { get; set; } = true;

    public ProviderDescriptor Descriptor { get; } = new("musicbrainz", ProviderKind.Metadata, "MusicBrainz", PluginId: "musicbrainz");

    public MetadataCapabilities Capabilities =>
        MetadataCapabilities.Search | MetadataCapabilities.TrackInfo | MetadataCapabilities.ArtistInfo |
        MetadataCapabilities.Tags | MetadataCapabilities.Artwork | MetadataCapabilities.Releases;

    public Task<bool> InitializeAsync(IPluginHost host, CancellationToken ct = default)
    {
        _host = host;
        _listenBrainz = new ListenBrainzData(host);
        State = IsEnabled ? PluginState.Available : PluginState.Disabled;
        return Task.FromResult(IsEnabled);
    }

    public Task ShutdownAsync(CancellationToken ct = default)
    {
        State = PluginState.Unavailable;
        return Task.CompletedTask;
    }

    public async Task<TrackMatch?> SearchTrackAsync(string title, string artist, CancellationToken ct = default) =>
        await GetTrackInfoAsync(title, artist, ct) is { } details ? new TrackMatch(details.Title, details.Artist) : null;

    public async Task<TrackDetails?> GetTrackInfoAsync(string title, string artist, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(title) || _listenBrainz == null || State != PluginState.Available) return null;
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var other = _listenBrainz.FindSongAsync(title, artist, stop.Token); // asked at the same time, never throws
        try
        {
            var song = await Within(OwnLimit, t => FindRecordingAsync(title, artist, t), ct);
            if (song?.Tags.Count > 0) return song;
            var tagged = await other;
            return song == null || tagged == null ? song ?? tagged : song with { Tags = tagged.Tags };
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            if (await other is { } tagged) return tagged;
            throw;
        }
        finally
        {
            stop.Cancel();
        }
    }

    private static async Task<T> Within<T>(TimeSpan limit, Func<CancellationToken, Task<T>> ask, CancellationToken ct)
    {
        using var timer = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timer.CancelAfter(limit);
        return await ask(timer.Token);
    }

    private async Task<TrackDetails?> FindRecordingAsync(string title, string artist, CancellationToken ct)
    {
        // A famous song has hundreds of recordings with the same score, most of them concerts: the weights bring the released ones to the front.
        var query = $"+recording:{Phrase(title)}" + (string.IsNullOrWhiteSpace(artist) ? "" : $" +artist:{Phrase(artist)}")
            + " -video:true -comment:live status:official^50 primarytype:album^20 primarytype:single^10";
        using var doc = await GetJsonAsync($"{Api}/recording?query={Uri.EscapeDataString(query)}&limit=25&fmt=json", ct);
        return doc == null ? null : ParseRecording(doc.RootElement, title);
    }

    public async Task<ArtistDetails?> GetArtistInfoAsync(string artist, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(artist)) return null;
        using var doc = await Within(OwnLimit, t => GetJsonAsync(
            $"{Api}/artist?query={Uri.EscapeDataString($"artist:{Phrase(artist)}")}&limit=1&fmt=json", t), ct);
        if (doc == null || ParseArtist(doc.RootElement) is not { } found) return null;
        return Text(List(doc.RootElement, "artists").First(), "id") is not { } id ? found
            : found with { SimilarArtists = await Within(SimilarLimit, t => _listenBrainz!.SimilarArtistsAsync(id, t), ct) };
    }

    public async Task<IReadOnlyList<ArtistHit>?> FindArtistsAsync(string name, int limit, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(name)) return [];
        using var doc = await GetJsonAsync($"{Api}/artist?query={Uri.EscapeDataString($"artist:{Phrase(name)}")}&limit={limit}&fmt=json", ct);
        return doc == null ? null : ParseArtists(doc.RootElement);
    }

    public async Task<IReadOnlyList<ReleaseInfo>?> GetReleasesAsync(string artistId, DateOnly since, CancellationToken ct = default)
    {
        if (ReleasesUrl(artistId, since, DateOnly.FromDateTime(DateTime.UtcNow)) is not { } url) return null;
        using var doc = await GetJsonAsync(url, ct);
        return doc == null ? null : ParseReleases(doc.RootElement);
    }

    private async Task<JsonDocument?> GetJsonAsync(string url, CancellationToken ct)
    {
        for (var left = Attempts; ; left--)
        {
            var (doc, busy) = await AskAsync(url, ct);
            if (!busy || left <= 1) return doc;
        }
    }

    private async Task<(JsonDocument? Doc, bool Busy)> AskAsync(string url, CancellationToken ct)
    {
        if (_host == null || State != PluginState.Available) return (null, false);

        await Gate.WaitAsync(ct);
        try
        {
            var wait = _lastCall + MinGap - DateTime.UtcNow;
            if (wait > TimeSpan.Zero) await Task.Delay(wait, ct);
            _lastCall = DateTime.UtcNow;

            using var response = await _host.Http.GetAsync(url, ct);
            if (!response.IsSuccessStatusCode)
            {
                _host.Log(LogLevel.Debug, $"Request failed with HTTP {(int)response.StatusCode}");
                return (null, response.StatusCode == HttpStatusCode.ServiceUnavailable);
            }
            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            return (await JsonDocument.ParseAsync(stream, cancellationToken: ct), false);
        }
        finally
        {
            Gate.Release();
        }
    }

    // A Lucene phrase: quotes and backslashes in names must not end the phrase early.
    internal static string Phrase(string value) =>
        "\"" + value.Trim().Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";

    internal static TrackDetails? ParseRecording(JsonElement root, string wanted)
    {
        // The album version is the one with this very title that came out on the most studio releases.
        var rec = List(root, "recordings").OrderByDescending(r => Plain(Text(r, "title")) == Plain(wanted)).ThenByDescending(r => Length(r) != null)
            .ThenByDescending(r => StudioReleases(r).Count()).FirstOrDefault();
        var title = Text(rec, "title");
        var artist = title == null ? null : Credit(rec);
        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(artist)) return null;

        var album = StudioReleases(rec).Where(r => Kind(r) == "Album").FirstOrDefault();
        var release = new[] { album }.Concat(StudioReleases(rec)).Concat(List(rec, "releases")).FirstOrDefault(r => Text(r, "id") != null);
        var art = Text(Group(release), "id") is { } group ? $"https://coverartarchive.org/release-group/{group}/front-500"
            : Text(release, "id") is { } id ? $"https://coverartarchive.org/release/{id}/front-500" : null;

        return new TrackDetails(title, artist) { Tags = Tags(rec), AlbumArtUrl = art, Album = Text(album, "title"), Duration = Length(rec) };
    }

    private static string Plain(string? title) => string.Concat((title ?? "").Where(char.IsLetterOrDigit)).ToLowerInvariant();

    private static TimeSpan? Length(JsonElement rec) =>
        rec.TryGetProperty("length", out var l) && l.ValueKind == JsonValueKind.Number && l.TryGetInt32(out var ms) && ms > 0 ? TimeSpan.FromMilliseconds(ms) : null;

    private static JsonElement Group(JsonElement release) =>
        release.ValueKind == JsonValueKind.Object && release.TryGetProperty("release-group", out var g) ? g : default;

    private static string? Kind(JsonElement release) => Text(Group(release), "primary-type");

    private static IEnumerable<JsonElement> StudioReleases(JsonElement rec) => List(rec, "releases")
        .Where(r => Text(r, "status") == "Official" && Kind(r) is "Album" or "EP" or "Single" && !List(Group(r), "secondary-types").Any());

    internal static ArtistDetails? ParseArtist(JsonElement root)
    {
        if (!root.TryGetProperty("artists", out var artists) || artists.ValueKind != JsonValueKind.Array ||
            artists.GetArrayLength() == 0)
            return null;

        var a = artists[0];
        var name = a.TryGetProperty("name", out var n) ? n.GetString() : null;
        if (string.IsNullOrWhiteSpace(name)) return null;

        // MusicBrainz has no biography; its short "disambiguation" (e.g. "UK rock band") is the closest.
        var about = a.TryGetProperty("disambiguation", out var d) ? d.GetString() : null;
        return new ArtistDetails(name) { Bio = string.IsNullOrWhiteSpace(about) ? null : about };
    }

    internal static string? Text(JsonElement el, string name) =>
        el.ValueKind == JsonValueKind.Object && el.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String && v.GetString() is { } s && !string.IsNullOrWhiteSpace(s) ? s : null;

    internal static IEnumerable<JsonElement> List(JsonElement el, string name) =>
        el.ValueKind == JsonValueKind.Object && el.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Array ? v.EnumerateArray() : [];

    internal static IReadOnlyList<ArtistHit> ParseArtists(JsonElement root) =>
        List(root, "artists").Where(a => Text(a, "id") != null && Text(a, "name") != null)
            .Select(a => new ArtistHit(Text(a, "id")!, Text(a, "name")!) { About = Text(a, "disambiguation") ?? (a.TryGetProperty("area", out var area) ? Text(area, "name") : null) })
            .ToList();

    // Old music in a new cover. A film song or a mixtape is new music.
    private static readonly HashSet<string> OldMusic = ["Live", "Remix", "Compilation", "DJ-mix", "Demo", "Interview", "Spokenword", "Audiobook", "Audio drama", "Field recording"];

    // A release group is dated by its first release, so a new edition of an old album is not among the new ones.
    internal static string? ReleasesUrl(string artistId, DateOnly since, DateOnly today) => !Guid.TryParseExact(artistId, "D", out var id) ? null
        : $"{Api}/release-group?query={Uri.EscapeDataString($"arid:{id} AND firstreleasedate:[{since:yyyy-MM-dd} TO {today:yyyy-MM-dd}]")}&limit=100&fmt=json";

    internal static IReadOnlyList<ReleaseInfo> ParseReleases(JsonElement root)
    {
        var releases = new List<ReleaseInfo>();
        foreach (var group in List(root, "release-groups"))
        {
            var kind = Text(group, "primary-type") ?? "Album";
            if (Text(group, "id") is not { } id || Text(group, "title") is not { } title || kind is not ("Album" or "EP" or "Single")
                || List(group, "secondary-types").Any(t => t.ValueKind == JsonValueKind.String && OldMusic.Contains(t.GetString()!))
                || !DateOnly.TryParseExact(Text(group, "first-release-date"), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)) // often only a year
                continue;
            releases.Add(new ReleaseInfo(id, title, date, kind.ToLowerInvariant()) { CoverUrl = $"https://coverartarchive.org/release-group/{id}/front-250" });
        }
        return releases;
    }

    // "artist-credit": [{ name, joinphrase }] -> "Artist A feat. Artist B"
    private static string? Credit(JsonElement rec)
    {
        if (!rec.TryGetProperty("artist-credit", out var credits) || credits.ValueKind != JsonValueKind.Array) return null;
        var sb = new StringBuilder();
        foreach (var credit in credits.EnumerateArray())
        {
            sb.Append(credit.TryGetProperty("name", out var n) ? n.GetString() : "");
            sb.Append(credit.TryGetProperty("joinphrase", out var j) ? j.GetString() : "");
        }
        return sb.ToString().Trim();
    }

    private static IReadOnlyList<string> Tags(JsonElement el) =>
        el.TryGetProperty("tags", out var tags) && tags.ValueKind == JsonValueKind.Array
            ? tags.EnumerateArray()
                .OrderByDescending(tag => tag.TryGetProperty("count", out var c) && c.ValueKind == JsonValueKind.Number ? c.GetInt32() : 0)
                .Select(tag => tag.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "")
                .Where(name => name.Length > 0)
                .ToList()
            : Array.Empty<string>();
}
