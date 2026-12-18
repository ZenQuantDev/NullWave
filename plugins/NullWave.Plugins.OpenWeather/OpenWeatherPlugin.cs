using System;
using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Plugins.Contracts;

namespace NullWave.Plugins.OpenWeather;

/// <summary>Current weather from api.openweathermap.org. NullWave caches the answers and maps them to moods.</summary>
public sealed class OpenWeatherPlugin : IWeatherProvider
{
    private const string KeyName = "OpenWeather";
    private IPluginHost? _host;
    private string? _apiKey;

    public string Id => "openweather";
    public string Name => "OpenWeather";
    public string Description => "Fetches local weather for AI mood playlists";
    public PluginState State { get; set; } = PluginState.Unavailable;
    public bool IsEnabled { get; set; } = true;

    public ProviderDescriptor Descriptor { get; } = new("openweather", ProviderKind.Weather, "OpenWeather", PluginId: "openweather");

    public Task<bool> InitializeAsync(IPluginHost host, CancellationToken ct = default)
    {
        _host = host;
        if (!IsEnabled)
        {
            State = PluginState.Disabled;
            return Task.FromResult(false);
        }

        // Read once per (re)initialization: the host re-initializes the plugin after the key is saved.
        _apiKey = host.GetApiKey(KeyName);
        if (string.IsNullOrWhiteSpace(_apiKey))
        {
            State = PluginState.Unavailable;
            host.Log(LogLevel.Info, "No API key configured; weather features use their fallback");
            return Task.FromResult(false);
        }

        State = PluginState.Available;
        return Task.FromResult(true);
    }

    public Task ShutdownAsync(CancellationToken ct = default)
    {
        State = PluginState.Unavailable;
        return Task.CompletedTask;
    }

    public async Task<WeatherReport?> GetCurrentWeatherAsync(double latitude, double longitude, CancellationToken ct = default)
    {
        if (_host == null || State != PluginState.Available || string.IsNullOrWhiteSpace(_apiKey)) return null;

        var url = string.Create(CultureInfo.InvariantCulture,
            $"https://api.openweathermap.org/data/2.5/weather?lat={latitude}&lon={longitude}&appid={Uri.EscapeDataString(_apiKey)}&units=metric");
        using var response = await _host.Http.GetAsync(url, ct);
        if (!response.IsSuccessStatusCode)
        {
            _host.Log(LogLevel.Warning, $"Weather request failed with HTTP {(int)response.StatusCode}");
            return null;
        }

        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        return Parse(await JsonDocument.ParseAsync(stream, cancellationToken: ct));
    }

    internal static WeatherReport? Parse(JsonDocument doc)
    {
        using (doc)
        {
            var root = doc.RootElement;
            if (!root.TryGetProperty("weather", out var weatherArray) || weatherArray.ValueKind != JsonValueKind.Array ||
                weatherArray.GetArrayLength() == 0 || !root.TryGetProperty("main", out var main) ||
                !main.TryGetProperty("temp", out var temp) || temp.ValueKind != JsonValueKind.Number)
                return null;

            var weather = weatherArray[0];
            return new WeatherReport(
                weather.TryGetProperty("main", out var m) ? m.GetString() ?? "Unknown" : "Unknown",
                temp.GetDouble(),
                weather.TryGetProperty("description", out var d) ? d.GetString() ?? "" : "");
        }
    }
}
