using System;
using System.Collections.Concurrent;
using System.Globalization;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Plugins.Contracts;

namespace NullWave.Plugins.AccuWeather;

/// <summary>Current weather from AccuWeather. Needs a key from developer.accuweather.com in the plugin settings.</summary>
public sealed class AccuWeatherPlugin : IWeatherProvider
{
    private const string Api = "https://dataservice.accuweather.com";
    private IPluginHost? _host;
    private string _apiKey = "";
    // AccuWeather wants a location key first; one lookup per place, not per refresh.
    private readonly ConcurrentDictionary<string, string> _locationKeys = new();

    public string Id => "accuweather";
    public string Name => "AccuWeather";
    public string Description => "Local weather from AccuWeather for mood playlists";
    public PluginState State { get; set; } = PluginState.Unavailable;
    public bool IsEnabled { get; set; } = true;

    public ProviderDescriptor Descriptor { get; } = new("accuweather", ProviderKind.Weather, "AccuWeather", PluginId: "accuweather");

    public Task<bool> InitializeAsync(IPluginHost host, CancellationToken ct = default)
    {
        _host = host;
        if (!IsEnabled)
        {
            State = PluginState.Disabled;
            return Task.FromResult(false);
        }

        _apiKey = host.GetSetting<string>("apiKey") ?? "";
        State = _apiKey.Length > 0 ? PluginState.Available : PluginState.Unavailable;
        if (_apiKey.Length == 0) host.Log(LogLevel.Info, "No API key set in the plugin settings");
        return Task.FromResult(_apiKey.Length > 0);
    }

    public Task ShutdownAsync(CancellationToken ct = default)
    {
        State = PluginState.Unavailable;
        return Task.CompletedTask;
    }

    public async Task<WeatherReport?> GetCurrentWeatherAsync(double latitude, double longitude, CancellationToken ct = default)
    {
        if (_host == null || State != PluginState.Available) return null;

        var place = string.Create(CultureInfo.InvariantCulture, $"{Math.Round(latitude, 2)},{Math.Round(longitude, 2)}");
        if (!_locationKeys.TryGetValue(place, out var locationKey))
        {
            using var location = await GetJsonAsync($"{Api}/locations/v1/cities/geoposition/search?q={place}", ct);
            locationKey = location?.RootElement.TryGetProperty("Key", out var k) == true ? k.GetString() : null;
            if (string.IsNullOrEmpty(locationKey)) return null;
            _locationKeys[place] = locationKey;
        }

        using var doc = await GetJsonAsync($"{Api}/currentconditions/v1/{Uri.EscapeDataString(locationKey)}", ct);
        return doc == null ? null : Parse(doc.RootElement);
    }

    // The developer portal documents a Bearer header, older keys the apikey parameter: send both.
    private async Task<JsonDocument?> GetJsonAsync(string url, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{url}{(url.Contains('?') ? '&' : '?')}apikey={Uri.EscapeDataString(_apiKey)}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);
        using var response = await _host!.Http.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
        {
            _host.Log(LogLevel.Warning, $"Weather request failed with HTTP {(int)response.StatusCode}");
            return null;
        }
        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        return await JsonDocument.ParseAsync(stream, cancellationToken: ct);
    }

    internal static WeatherReport? Parse(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Array || root.GetArrayLength() == 0) return null;
        var now = root[0];
        if (!now.TryGetProperty("WeatherIcon", out var icon) || icon.ValueKind != JsonValueKind.Number ||
            !now.TryGetProperty("Temperature", out var temp) || !temp.TryGetProperty("Metric", out var metric) ||
            !metric.TryGetProperty("Value", out var value) || value.ValueKind != JsonValueKind.Number)
            return null;

        var text = now.TryGetProperty("WeatherText", out var t) ? t.GetString() ?? "" : "";
        return new WeatherReport(Condition(icon.GetInt32()), value.GetDouble(), text);
    }

    /// <summary>AccuWeather icon number (1–44) to the condition words the mood map knows.</summary>
    internal static string Condition(int icon) => icon switch
    {
        1 or 2 or 30 or 31 or 33 or 34 => "Clear",
        5 or 37 => "Haze",
        11 => "Fog",
        12 or 13 or 14 or 18 or 26 or 39 or 40 => "Rain",
        15 or 16 or 17 or 41 or 42 => "Thunderstorm",
        (>= 19 and <= 25) or 29 or 43 or 44 => "Snow",
        _ => "Clouds" // 3, 4, 6, 7, 8, 32 (windy), 35, 36, 38
    };
}
