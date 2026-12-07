using System;
using System.Globalization;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Plugins.Contracts;

namespace NullWave.Plugins.WeatherApi;

/// <summary>Current weather from WeatherAPI.com. Needs a free key from weatherapi.com in the plugin settings.</summary>
public sealed class WeatherApiPlugin : IWeatherProvider
{
    private IPluginHost? _host;
    private string _apiKey = "";

    public string Id => "weatherapi";
    public string Name => "WeatherAPI.com";
    public string Description => "Local weather from WeatherAPI.com for mood playlists";
    public PluginState State { get; set; } = PluginState.Unavailable;
    public bool IsEnabled { get; set; } = true;

    public ProviderDescriptor Descriptor { get; } = new("weatherapi", ProviderKind.Weather, "WeatherAPI.com", PluginId: "weatherapi");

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

        var url = string.Create(CultureInfo.InvariantCulture,
            $"https://api.weatherapi.com/v1/current.json?key={Uri.EscapeDataString(_apiKey)}&q={latitude:0.####},{longitude:0.####}");
        using var response = await _host.Http.GetAsync(url, ct);
        if (!response.IsSuccessStatusCode)
        {
            _host.Log(LogLevel.Warning, $"Weather request failed with HTTP {(int)response.StatusCode}");
            return null;
        }
        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
        return Parse(doc.RootElement);
    }

    internal static WeatherReport? Parse(JsonElement root)
    {
        if (!root.TryGetProperty("current", out var current) ||
            !current.TryGetProperty("temp_c", out var temp) || temp.ValueKind != JsonValueKind.Number ||
            !current.TryGetProperty("condition", out var condition) ||
            !condition.TryGetProperty("code", out var code) || code.ValueKind != JsonValueKind.Number)
            return null;

        var text = condition.TryGetProperty("text", out var t) ? t.GetString() ?? "" : "";
        return new WeatherReport(Condition(code.GetInt32()), temp.GetDouble(), text.Trim());
    }

    /// <summary>WeatherAPI condition code (1000–1282) to the condition words the mood map knows.</summary>
    internal static string Condition(int code) => code switch
    {
        1000 => "Clear",
        1003 or 1006 or 1009 => "Clouds",
        1030 => "Mist",
        1135 or 1147 => "Fog",
        1087 or (>= 1273 and <= 1282) => "Thunderstorm",
        1072 or (>= 1150 and <= 1171) => "Drizzle",
        1063 or (>= 1180 and <= 1201) or (>= 1240 and <= 1246) => "Rain",
        _ => "Snow" // snow, sleet, blizzard and ice pellets
    };
}
