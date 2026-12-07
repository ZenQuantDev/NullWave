using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Plugins.Contracts;

namespace NullWave.Plugins.MusicBrainz;

/// <summary>
/// Canonical names and community tags from MusicBrainz, cover art from the Cover Art Archive. No key; the service
/// allows one request per second per IP and needs an identifying User-Agent (the host's plugin User-Agent).
/// </summary>
public sealed class MusicBrainzPlugin : IMetadataProvider
{
    private const string Api = "https://musicbrainz.org/ws/2";
    private static readonly TimeSpan MinGap = TimeSpan.FromMilliseconds(1100);
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static DateTime _lastCall = DateTime.MinValue;
    private IPluginHost? _host;

    public string Id => "musicbrainz";
    public string Name => "MusicBrainz";
    public string Description => "Open music encyclopedia: correct names, genre tags and cover art, no key needed";
    public PluginState State { get; set; } = PluginState.Unavailable;
    public bool IsEnabled { get; set; } = true;

    public ProviderDescriptor Descriptor { get; } = new("musicbrainz", ProviderKind.Metadata, "MusicBrainz", PluginId: "musicbrainz");

    public MetadataCapabilities Capabilities =>
        MetadataCapabilities.Search | MetadataCapabilities.TrackInfo | MetadataCapabilities.ArtistInfo |
        MetadataCapabilities.Tags | MetadataCapabilities.Artwork;

    public Task<bool> InitializeAsync(IPluginHost host, CancellationToken ct = default)
    {
        _host = host;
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
        if (string.IsNullOrWhiteSpace(title)) return null;
        var query = string.IsNullOrWhiteSpace(artist)
            ? $"recording:{Phrase(title)}"
            : $"recording:{Phrase(title)} AND artist:{Phrase(artist)}";
        using var doc = await GetJsonAsync($"{Api}/recording?query={Uri.EscapeDataString(query)}&limit=1&fmt=json", ct);
        return doc == null ? null : ParseRecording(doc.RootElement);
    }

    public async Task<ArtistDetails?> GetArtistInfoAsync(string artist, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(artist)) return null;
        using var doc = await GetJsonAsync(
            $"{Api}/artist?query={Uri.EscapeDataString($"artist:{Phrase(artist)}")}&limit=1&fmt=json", ct);
        return doc == null ? null : ParseArtist(doc.RootElement);
    }

    private async Task<JsonDocument?> GetJsonAsync(string url, CancellationToken ct)
    {
        if (_host == null || State != PluginState.Available) return null;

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
                return null;
            }
            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            return await JsonDocument.ParseAsync(stream, cancellationToken: ct);
        }
        finally
        {
            Gate.Release();
        }
    }

    // A Lucene phrase: quotes and backslashes in names must not end the phrase early.
    internal static string Phrase(string value) =>
        "\"" + value.Trim().Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";

    internal static TrackDetails? ParseRecording(JsonElement root)
    {
        if (!root.TryGetProperty("recordings", out var recordings) || recordings.ValueKind != JsonValueKind.Array ||
            recordings.GetArrayLength() == 0)
            return null;

        var rec = recordings[0];
        var title = rec.TryGetProperty("title", out var t) ? t.GetString() : null;
        var artist = Credit(rec);
        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(artist)) return null;

        string? art = null;
        if (rec.TryGetProperty("releases", out var releases) && releases.ValueKind == JsonValueKind.Array &&
            releases.GetArrayLength() > 0 && releases[0].TryGetProperty("id", out var releaseId))
            art = $"https://coverartarchive.org/release/{releaseId.GetString()}/front-500";

        return new TrackDetails(title, artist) { Tags = Tags(rec), AlbumArtUrl = art };
    }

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
