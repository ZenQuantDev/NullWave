using System.Globalization;
using System.Text.Json;
using NullWave.Plugins.Contracts;

namespace NullWave.Plugins.Lrclib;

/// <summary>Lyrics from LRCLIB (lrclib.net): free, no key, synced where the community added timings.
/// Off by default: turning it on sends the playing track's title, artist, album and length to lrclib.net.</summary>
public sealed class LrclibPlugin : ILyricsProvider
{
    private IPluginHost? _host;

    public string Id => "lrclib";
    public string Name => "LRCLIB";
    public string Description => "Free synced lyrics from the open LRCLIB database, no key needed";
    public PluginState State { get; set; } = PluginState.Unavailable;
    public bool IsEnabled { get; set; } = false;

    public ProviderDescriptor Descriptor { get; } = new("lrclib", ProviderKind.Lyrics, "LRCLIB", PluginId: "lrclib");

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

    public async Task<Lyrics?> GetLyricsAsync(TrackInfo track, CancellationToken ct = default)
    {
        if (_host == null || State != PluginState.Available || string.IsNullOrWhiteSpace(track.Title)) return null;

        using var response = await _host.Http.GetAsync(RequestUrl(track), ct);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound) return null; // no lyrics for this track
        if (!response.IsSuccessStatusCode)
        {
            _host.Log(LogLevel.Warning, $"Lyrics request failed with HTTP {(int)response.StatusCode}");
            return null;
        }
        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
        return Parse(doc.RootElement);
    }

    /// <summary>/api/get matches exactly on title and artist; album and length (±2 s on their side) narrow it down.</summary>
    internal static string RequestUrl(TrackInfo track)
    {
        var url = "https://lrclib.net/api/get?track_name=" + Uri.EscapeDataString(track.Title)
                + "&artist_name=" + Uri.EscapeDataString(track.Artist ?? "");
        if (!string.IsNullOrWhiteSpace(track.Album)) url += "&album_name=" + Uri.EscapeDataString(track.Album);
        if (track.Duration is { TotalSeconds: > 0 } d) url += "&duration=" + ((int)Math.Round(d.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
        return url;
    }

    internal static Lyrics? Parse(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object) return null;
        if (root.TryGetProperty("instrumental", out var inst) && inst.ValueKind == JsonValueKind.True)
            return new Lyrics(LyricsKind.Instrumental, Array.Empty<LyricsLine>(), "LRCLIB");
        return LrcText.ToLyrics(Text(root, "syncedLyrics"), "LRCLIB") ?? LrcText.ToLyrics(Text(root, "plainLyrics"), "LRCLIB");
    }

    private static string? Text(JsonElement root, string name) =>
        root.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(v.GetString()) ? v.GetString() : null;
}
