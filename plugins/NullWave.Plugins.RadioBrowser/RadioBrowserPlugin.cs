using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Plugins.Contracts;

namespace NullWave.Plugins.RadioBrowser;

public class RadioBrowserPlugin : IRadioProvider
{
    public ProviderDescriptor Descriptor { get; } = new("radiobrowser", ProviderKind.Radio, "Radio Browser", PluginId: "radiobrowser");

    private IPluginHost? _host;
    private string _serverUrl = "https://de1.api.radio-browser.info/json";

    // IPlugin properties (Hardcode the ID to match plugin.json)
    public string Id => "radiobrowser";
    public string Name => "Radio Browser";
    public string Description => "Browse and import community radio stations from the Radio Browser directory";
    public PluginState State { get; set; } = PluginState.Unavailable;
    public bool IsEnabled { get; set; } = true;

    public async Task<bool> InitializeAsync(IPluginHost host, CancellationToken ct = default)
    {
        _host = host;

        if (!IsEnabled)
        {
            State = PluginState.Disabled;
            _host?.Log(LogLevel.Info, "Radio Browser plugin disabled by user preference");
            return false;
        }

        try
        {
            // Discover the best server via DNS
            var server = await DiscoverServerAsync(ct);
            if (server != null)
                _serverUrl = $"https://{server}/json";

            // Quick connectivity check
            using var response = await host.Http.GetAsync($"{_serverUrl}/stats", ct);
            if (!response.IsSuccessStatusCode)
            {
                _host?.Log(LogLevel.Warning, $"Radio Browser server returned {(int)response.StatusCode}");
                State = PluginState.Unavailable;
                return false;
            }

            State = PluginState.Available;
            _host?.Log(LogLevel.Info, $"Radio Browser plugin initialized (server: {_serverUrl})");
            return true;
        }
        catch (Exception ex)
        {
            _host?.Log(LogLevel.Error, $"Radio Browser initialization failed: {ex.Message}");
            State = PluginState.Unavailable; // usually no network: ReadyAsync tries again
            return false;
        }
    }

    /// <summary>A start without a network must not leave the radio dead until restart.</summary>
    private async Task<bool> ReadyAsync(CancellationToken ct) =>
        State == PluginState.Available || (_host != null && IsEnabled && await InitializeAsync(_host, ct));

    public Task ShutdownAsync(CancellationToken ct = default)
    {
        State = PluginState.Unavailable;
        _host?.Log(LogLevel.Info, "Radio Browser plugin shut down");
        return Task.CompletedTask;
    }

    // IRadioProvider implementation

    public async Task<List<RadioStationInfo>> SearchStationsAsync(
        string query, int limit = 50, CancellationToken ct = default)
    {
        if (!await ReadyAsync(ct) || _host == null)
            return new List<RadioStationInfo>();

        try
        {
            var url = $"{_serverUrl}/stations/search?name={Uri.EscapeDataString(query)}&limit={limit}&order=clickcount&reverse=true&hidebroken=true";
            var json = await _host.Http.GetStringAsync(url, ct);
            var stations = JsonSerializer.Deserialize<List<RadioStationDto>>(json, JsonOptions) ?? new();
            
            var result = new List<RadioStationInfo>();
            foreach (var s in stations)
            {
                if (string.IsNullOrWhiteSpace(s.UrlResolved)) continue;
                result.Add(new RadioStationInfo(
                    s.StationUuid ?? Guid.NewGuid().ToString(),
                    s.Name ?? "Unknown",
                    s.Tags ?? "",
                    s.Country ?? "",
                    s.Language ?? "",
                    s.UrlResolved!,
                    s.Favicon ?? "",
                    s.ClickCount,
                    s.Votes
                ));
            }
            
            _host?.Log(LogLevel.Debug, $"Search returned {result.Count} stations for '{query}'");
            return result;
        }
        catch (Exception ex)
        {
            _host?.Log(LogLevel.Warning, $"Search failed: {ex.Message}");
            return new List<RadioStationInfo>();
        }
    }

    public async Task<List<RadioStationInfo>> GetTopStationsAsync(int limit = 50, CancellationToken ct = default)
    {
        if (!await ReadyAsync(ct) || _host == null)
            return new List<RadioStationInfo>();

        try
        {
            var url = $"{_serverUrl}/stations/topclick/{limit}?hidebroken=true";
            var json = await _host.Http.GetStringAsync(url, ct);
            var stations = JsonSerializer.Deserialize<List<RadioStationDto>>(json, JsonOptions) ?? new();
            
            var result = new List<RadioStationInfo>();
            foreach (var s in stations)
            {
                if (string.IsNullOrWhiteSpace(s.UrlResolved)) continue;
                result.Add(new RadioStationInfo(
                    s.StationUuid ?? Guid.NewGuid().ToString(),
                    s.Name ?? "Unknown",
                    s.Tags ?? "",
                    s.Country ?? "",
                    s.Language ?? "",
                    s.UrlResolved!,
                    s.Favicon ?? "",
                    s.ClickCount,
                    s.Votes
                ));
            }
            return result;
        }
        catch (Exception ex)
        {
            _host?.Log(LogLevel.Warning, $"GetTopStations failed: {ex.Message}");
            return new List<RadioStationInfo>();
        }
    }

    public async Task<RadioStationInfo?> GetStationAsync(string stationId, CancellationToken ct = default)
    {
        if (!await ReadyAsync(ct) || _host == null)
            return null;

        try
        {
            using var response = await _host.Http.GetAsync(
                $"{_serverUrl}/stations/byuuid/{Uri.EscapeDataString(stationId)}", ct);
            if (response.StatusCode == HttpStatusCode.NotFound)
                return null;

            response.EnsureSuccessStatusCode();
            var json = await response.Content.ReadAsStringAsync(ct);
            var station = JsonSerializer.Deserialize<List<RadioStationDto>>(json, JsonOptions)?.FirstOrDefault();
            if (station == null) return null;

            return new RadioStationInfo(
                station.StationUuid ?? stationId,
                station.Name ?? "Unknown",
                station.Tags ?? "",
                station.Country ?? "",
                station.Language ?? "",
                station.UrlResolved,
                station.Favicon ?? "",
                station.ClickCount,
                station.Votes);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _host?.Log(LogLevel.Warning, $"GetStation failed for {stationId}: {ex.Message}");
            throw;
        }
    }

    public async Task<string?> ResolveStreamUrlAsync(string stationId, CancellationToken ct = default)
    {
        if (!await ReadyAsync(ct) || _host == null)
            return null;

        try
        {
            var urlResponse = await _host.Http.GetStringAsync($"{_serverUrl}/url/{stationId}", ct);
            var dto = JsonSerializer.Deserialize<UrlResponseDto>(urlResponse, JsonOptions);
            return dto?.Url;
        }
        catch (Exception ex)
        {
            _host?.Log(LogLevel.Warning, $"ResolveStreamUrl failed for {stationId}: {ex.Message}");
            return null;
        }
    }

    private async Task<string?> DiscoverServerAsync(CancellationToken ct)
    {
        try
        {
            var servers = new[] {
                "de1.api.radio-browser.info",
                "de2.api.radio-browser.info",
                "fi1.api.radio-browser.info"
            };


            // All at once: one by one, two dead mirrors used up the whole start-up budget.
            using var quick = CancellationTokenSource.CreateLinkedTokenSource(ct);
            quick.CancelAfter(TimeSpan.FromSeconds(4));
            var probes = servers.Select(async server =>
            {
                try
                {
                    using var response = await _host!.Http.GetAsync($"https://{server}/json/stats", quick.Token);
                    return response.IsSuccessStatusCode ? server : null;
                }
                catch { return null; }
            }).ToList();

            while (probes.Count > 0)
            {
                var done = await Task.WhenAny(probes);
                probes.Remove(done);
                if (await done is not { } found) continue;
                quick.Cancel();
                await Task.WhenAll(probes); // they use the token being disposed
                return found;
            }
        }
        catch (Exception ex)
        {
            _host?.Log(LogLevel.Debug, $"Server discovery failed, using default: {ex.Message}");
        }

        return null; // use default
    }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };
}

// --- DTOs for Radio Browser API ---

internal class RadioStationDto
{
    [JsonPropertyName("stationuuid")]
    public string? StationUuid { get; set; }

    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("url_resolved")]
    public string? UrlResolved { get; set; }

    [JsonPropertyName("tags")]
    public string? Tags { get; set; }

    [JsonPropertyName("country")]
    public string? Country { get; set; }

    [JsonPropertyName("language")]
    public string? Language { get; set; }

    [JsonPropertyName("favicon")]
    public string? Favicon { get; set; }

    [JsonPropertyName("clickcount")]
    public int ClickCount { get; set; }

    [JsonPropertyName("votes")]
    public int Votes { get; set; }
}

internal class UrlResponseDto
{
    [JsonPropertyName("url")]
    public string? Url { get; set; }
}