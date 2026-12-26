using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Plugins.Contracts;

namespace NullWave.Plugins.Deezer;

/// <summary>
/// Track and artist lookups, album covers and artist pictures from Deezer's public API. No key, no account.
/// Deezer has no genre tags per track, so this provider does not offer Tags.
/// </summary>
public sealed class DeezerPlugin : IMetadataProvider
{
    private const string Api = "https://api.deezer.com";
    private IPluginHost? _host;

    public string Id => "deezer";
    public string Name => "Deezer";
    public string Description => "Track matches, album covers and artist pictures from Deezer, no key needed";
    public PluginState State { get; set; } = PluginState.Unavailable;
    public bool IsEnabled { get; set; } = true;

    public ProviderDescriptor Descriptor { get; } = new("deezer", ProviderKind.Metadata, "Deezer", PluginId: "deezer");

    public MetadataCapabilities Capabilities =>
        MetadataCapabilities.Search | MetadataCapabilities.TrackInfo | MetadataCapabilities.ArtistInfo | MetadataCapabilities.Artwork;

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

    // Plain "artist title" search: the artist:"…" track:"…" filter returned nothing when checked (2026-12-06).
    public async Task<TrackDetails?> GetTrackInfoAsync(string title, string artist, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(title)) return null;
        using var doc = await GetJsonAsync($"{Api}/search?q={Uri.EscapeDataString($"{artist} {title}".Trim())}&limit=1", ct);
        return doc == null ? null : ParseTrack(doc.RootElement);
    }

    public async Task<ArtistDetails?> GetArtistInfoAsync(string artist, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(artist)) return null;
        using var doc = await GetJsonAsync($"{Api}/search/artist?q={Uri.EscapeDataString(artist)}&limit=1", ct);
        if (doc == null || ParseArtist(doc.RootElement) is not { } found) return null;

        using var related = await GetJsonAsync($"{Api}/artist/{found.Id}/related?limit=6", ct);
        return found.Details with { SimilarArtists = related == null ? Array.Empty<string>() : Names(related.RootElement) };
    }

    private async Task<JsonDocument?> GetJsonAsync(string url, CancellationToken ct)
    {
        if (_host == null || State != PluginState.Available) return null;
        using var response = await _host.Http.GetAsync(url, ct);
        if (!response.IsSuccessStatusCode)
        {
            _host.Log(LogLevel.Debug, $"Request failed with HTTP {(int)response.StatusCode}");
            return null;
        }
        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        return await JsonDocument.ParseAsync(stream, cancellationToken: ct);
    }

    private static JsonElement? First(JsonElement root) =>
        root.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Array && data.GetArrayLength() > 0
            ? data[0]
            : null;

    private static string? Text(JsonElement el, string name) =>
        el.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    internal static TrackDetails? ParseTrack(JsonElement root)
    {
        if (First(root) is not { } track) return null;
        var title = Text(track, "title");
        var artist = track.TryGetProperty("artist", out var a) ? Text(a, "name") : null;
        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(artist)) return null;

        var cover = track.TryGetProperty("album", out var album) ? Text(album, "cover_xl") ?? Text(album, "cover_big") : null;
        var albumName = track.TryGetProperty("album", out var al) ? Text(al, "title") : null;
        var seconds = track.TryGetProperty("duration", out var d) && d.ValueKind == JsonValueKind.Number && d.TryGetInt32(out var n) && n > 0 ? n : (int?)null;
        return new TrackDetails(title, artist) { AlbumArtUrl = cover, Album = albumName, Duration = seconds is { } s ? TimeSpan.FromSeconds(s) : null };
    }

    internal static (long Id, ArtistDetails Details)? ParseArtist(JsonElement root)
    {
        if (First(root) is not { } artist || !artist.TryGetProperty("id", out var id) || id.ValueKind != JsonValueKind.Number)
            return null;
        var name = Text(artist, "name");
        if (string.IsNullOrWhiteSpace(name)) return null;

        return (id.GetInt64(), new ArtistDetails(name)
        {
            ImageUrl = Text(artist, "picture_xl") ?? Text(artist, "picture_big"),
            Listeners = artist.TryGetProperty("nb_fan", out var fans) && fans.ValueKind == JsonValueKind.Number ? fans.GetInt64() : null
        });
    }

    internal static IReadOnlyList<string> Names(JsonElement root) =>
        root.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Array
            ? data.EnumerateArray().Select(a => Text(a, "name") ?? "").Where(n => n.Length > 0).Take(6).ToList()
            : Array.Empty<string>();
}
