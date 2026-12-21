using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;
using NullWave.Plugins.Contracts;

namespace NullWave.Store.LautFm;

/// <summary>
/// laut.fm stations from the public API (https://api.laut.fm). Search is one request; top stations read the listener
/// counts once and then fetch details for at most <see cref="MaxTopDetails"/> stations, one at a time. Everything is
/// cached for ten minutes so browsing does not hammer a free service.
/// </summary>
public sealed class LautFmPlugin : IRadioProvider
{
    internal const string Api = "https://api.laut.fm";
    internal const int MaxTopDetails = 20;
    private static readonly TimeSpan CacheFor = TimeSpan.FromMinutes(10);

    private IPluginHost? _host;
    /// <summary>NullWave stops a plugin that is silent for 8 seconds, so a slow connection gets the stations found so far; the cache lets the next call go on.</summary>
    internal TimeSpan TopBudget { get; init; } = TimeSpan.FromSeconds(4);
    // Requests are answered side by side, so the cache is shared between threads.
    private readonly ConcurrentDictionary<string, (RadioStationInfo? Station, DateTime AtUtc)> _stations = new(StringComparer.Ordinal);
    private (Dictionary<string, int> Counts, DateTime AtUtc)? _listeners;

    public ProviderDescriptor Descriptor { get; } = new("lautfm", ProviderKind.Radio, "laut.fm", PluginId: "lautfm");
    public string Id => "lautfm";
    public string Name => "laut.fm";
    public string Description => "User-made stations from laut.fm";
    public PluginState State { get; set; } = PluginState.Unavailable;
    public bool IsEnabled { get; set; } = true;

    public Task<bool> InitializeAsync(IPluginHost host, CancellationToken ct = default)
    {
        _host = host;
        State = IsEnabled ? PluginState.Available : PluginState.Disabled;
        return Task.FromResult(IsEnabled);
    }

    public Task ShutdownAsync(CancellationToken ct = default) => Task.CompletedTask;

    public async Task<List<RadioStationInfo>> SearchStationsAsync(string query, int limit = 50, CancellationToken ct = default)
    {
        var q = query.Trim();
        if (q.Length == 0) return await GetTopStationsAsync(limit, ct);
        var json = await GetAsync($"{Api}/search/stations?query={Uri.EscapeDataString(q)}&limit={Math.Clamp(limit, 1, 50)}", ct);
        return json == null ? [] : ParseSearch(json).Take(limit).ToList();
    }

    public async Task<List<RadioStationInfo>> GetTopStationsAsync(int limit = 50, CancellationToken ct = default)
    {
        var clock = Stopwatch.StartNew();
        var counts = await ListenersAsync(ct);
        var result = new List<RadioStationInfo>();
        foreach (var (name, listeners) in counts.OrderByDescending(p => p.Value).Take(Math.Min(limit, MaxTopDetails)))
        {
            if (result.Count > 0 && clock.Elapsed > TopBudget) break;
            if (await GetStationAsync(name, ct) is { } s) result.Add(s with { ClickCount = listeners });
        }
        return result;
    }

    public async Task<RadioStationInfo?> GetStationAsync(string stationId, CancellationToken ct = default)
    {
        if (!IsValidName(stationId)) return null;
        if (_stations.TryGetValue(stationId, out var hit) && DateTime.UtcNow - hit.AtUtc < CacheFor) return hit.Station;
        var json = await GetAsync($"{Api}/station/{stationId}", ct);
        if (json == null || ParseObject(json) is not { } root) return null;   // not cached: a network failure must not hide the station for ten minutes
        var station = ParseStation(root);
        _stations[stationId] = (station, DateTime.UtcNow);
        return station;
    }

    public async Task<string?> ResolveStreamUrlAsync(string stationId, CancellationToken ct = default) =>
        (await GetStationAsync(stationId, ct))?.StreamUrl;

    private async Task<Dictionary<string, int>> ListenersAsync(CancellationToken ct)
    {
        if (_listeners is { } l && DateTime.UtcNow - l.AtUtc < CacheFor) return l.Counts;
        var json = await GetAsync($"{Api}/listeners", ct);
        if (json == null || ParseObject(json) is not { } root) return _listeners?.Counts ?? [];
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var p in root.EnumerateObject())
            if (IsValidName(p.Name) && p.Value.ValueKind == JsonValueKind.Number && p.Value.TryGetInt32(out var n)) counts[p.Name] = n;
        _listeners = (counts, DateTime.UtcNow);
        return counts;
    }

    private async Task<string?> GetAsync(string url, CancellationToken ct)
    {
        if (_host == null) return null;
        try { return await _host.Http.GetStringAsync(url, ct); }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            _host.Log(LogLevel.Warning, $"laut.fm request failed: {ex.Message}");
            return null;
        }
    }

    /// <summary>A JSON object, or null for anything else (a hotel Wi-Fi login page answers 200 with HTML).</summary>
    private static JsonElement? ParseObject(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.ValueKind == JsonValueKind.Object ? doc.RootElement.Clone() : null;
        }
        catch (JsonException) { return null; }
    }

    /// <summary>Station names are lowercase letters, digits, '-' and '_' (they go into the request path).</summary>
    internal static bool IsValidName(string? name) =>
        !string.IsNullOrEmpty(name) && name.Length <= 64 && name.All(c => c is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '-' or '_');

    /// <summary>Flattens /search/stations (results[].items[].station); duplicates across categories are kept once.</summary>
    internal static List<RadioStationInfo> ParseSearch(string json)
    {
        var result = new List<RadioStationInfo>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        if (ParseObject(json) is not { } root || !root.TryGetProperty("results", out var results) || results.ValueKind != JsonValueKind.Array) return result;
        foreach (var r in results.EnumerateArray())
            if (r.ValueKind == JsonValueKind.Object && r.TryGetProperty("items", out var items) && items.ValueKind == JsonValueKind.Array)
                foreach (var i in items.EnumerateArray())
                    if (i.ValueKind == JsonValueKind.Object && i.TryGetProperty("station", out var s) && ParseStation(s) is { } st && seen.Add(st.Id))
                        result.Add(st);
        return result;
    }

    /// <summary>One station object; null without a valid name or an https stream.</summary>
    internal static RadioStationInfo? ParseStation(JsonElement s)
    {
        if (s.ValueKind != JsonValueKind.Object) return null;
        var name = Text(s, "name");
        var stream = Https(Text(s, "stream_url"));
        if (!IsValidName(name) || stream == null) return null;
        string? genre = s.TryGetProperty("genres", out var g) && g.ValueKind == JsonValueKind.Array
            ? string.Join(",", g.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()).Take(3))
            : null;
        string? logo = s.TryGetProperty("images", out var img) && img.ValueKind == JsonValueKind.Object ? Https(Text(img, "station_120x120")) : null;
        return new RadioStationInfo(name!, Text(s, "display_name") ?? name!, string.IsNullOrEmpty(genre) ? null : genre,
            null, null, stream, logo);
    }

    private static string? Text(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static string? Https(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps ? u.ToString() : null;
}
