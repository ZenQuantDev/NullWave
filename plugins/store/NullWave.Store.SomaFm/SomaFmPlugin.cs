using System.Text.Json;
using NullWave.Plugins.Contracts;

namespace NullWave.Store.SomaFm;

/// <summary>SomaFM stations from the public channel list (https://api.somafm.com/channels.json). One request, cached for an hour.</summary>
public sealed class SomaFmPlugin : IRadioProvider
{
    internal const string ChannelsUrl = "https://api.somafm.com/channels.json";
    private static readonly TimeSpan CacheFor = TimeSpan.FromHours(1);

    private IPluginHost? _host;
    private List<RadioStationInfo>? _cache;
    private DateTime _cachedAtUtc;

    public ProviderDescriptor Descriptor { get; } = new("somafm", ProviderKind.Radio, "SomaFM", PluginId: "somafm");
    public string Id => "somafm";
    public string Name => "SomaFM";
    public string Description => "Listener-supported, commercial-free internet radio from San Francisco";
    public PluginState State { get; set; } = PluginState.Unavailable;
    public bool IsEnabled { get; set; } = true;

    public Task<bool> InitializeAsync(IPluginHost host, CancellationToken ct = default)
    {
        _host = host;
        // No network call here: the list is fetched on first use, so a start without a network is harmless.
        State = IsEnabled ? PluginState.Available : PluginState.Disabled;
        return Task.FromResult(IsEnabled);
    }

    public Task ShutdownAsync(CancellationToken ct = default) => Task.CompletedTask;

    public async Task<List<RadioStationInfo>> GetTopStationsAsync(int limit = 50, CancellationToken ct = default) =>
        [.. (await ChannelsAsync(ct)).OrderByDescending(s => s.ClickCount).Take(limit)];

    public async Task<List<RadioStationInfo>> SearchStationsAsync(string query, int limit = 50, CancellationToken ct = default)
    {
        var q = query.Trim();
        var all = await ChannelsAsync(ct);
        return [.. all.Where(s => q.Length == 0
                || s.Name.Contains(q, StringComparison.OrdinalIgnoreCase)
                || (s.Genre?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false))
            .Take(limit)];
    }

    public async Task<RadioStationInfo?> GetStationAsync(string stationId, CancellationToken ct = default) =>
        (await ChannelsAsync(ct)).FirstOrDefault(s => s.Id == stationId);

    public async Task<string?> ResolveStreamUrlAsync(string stationId, CancellationToken ct = default) =>
        (await GetStationAsync(stationId, ct))?.StreamUrl;

    private async Task<List<RadioStationInfo>> ChannelsAsync(CancellationToken ct)
    {
        if (_cache != null && DateTime.UtcNow - _cachedAtUtc < CacheFor) return _cache;
        if (_host == null) return [];
        try
        {
            var json = await _host.Http.GetStringAsync(ChannelsUrl, ct);
            _cache = Parse(json);
            _cachedAtUtc = DateTime.UtcNow;
            State = PluginState.Available;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            _host.Log(LogLevel.Warning, $"SomaFM channel list failed: {ex.Message}");
            if (_cache == null) return [];
        }
        return _cache!;
    }

    /// <summary>Turns channels.json into stations; channels without an https mp3 or aac playlist are skipped.</summary>
    internal static List<RadioStationInfo> Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var result = new List<RadioStationInfo>();
        if (doc.RootElement.ValueKind != JsonValueKind.Object || !doc.RootElement.TryGetProperty("channels", out var channels) || channels.ValueKind != JsonValueKind.Array)
            return result;
        foreach (var c in channels.EnumerateArray().Where(c => c.ValueKind == JsonValueKind.Object))
        {
            var id = Text(c, "id");
            var title = Text(c, "title");
            var stream = BestPlaylist(c);
            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(title) || stream == null) continue;
            int.TryParse(Text(c, "listeners"), out var listeners);
            var genre = Text(c, "genre")?.Replace('|', ',');
            result.Add(new RadioStationInfo(id, title, genre, "US", "English", stream, Https(Text(c, "largeimage") ?? Text(c, "image")),
                ClickCount: listeners));
        }
        return result;
    }

    private static string? BestPlaylist(JsonElement channel)
    {
        if (!channel.TryGetProperty("playlists", out var lists) || lists.ValueKind != JsonValueKind.Array) return null;
        string? fallback = null;
        foreach (var p in lists.EnumerateArray().Where(p => p.ValueKind == JsonValueKind.Object))
        {
            var url = Https(Text(p, "url"));
            if (url == null) continue;
            var format = Text(p, "format");
            if (format == "mp3" && Text(p, "quality") == "highest") return url;
            if (format is "mp3" or "aac") fallback ??= url;
        }
        return fallback;
    }

    private static string? Text(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) ? v.ValueKind switch
        {
            JsonValueKind.String => v.GetString(),
            JsonValueKind.Number => v.GetRawText(),
            _ => null,
        } : null;

    private static string? Https(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps ? u.ToString() : null;
}
