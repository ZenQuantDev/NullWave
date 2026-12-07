using System.Globalization;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Plugins.Contracts;

namespace NullWave.Plugins.OpenMeteo;

/// <summary>Current weather from Open-Meteo: no key, free for non-commercial use.</summary>
public sealed class OpenMeteoPlugin : IWeatherProvider
{
    private IPluginHost? _host;

    public string Id => "openmeteo";
    public string Name => "Open-Meteo";
    public string Description => "Free local weather for mood playlists, no key needed";
    public PluginState State { get; set; } = PluginState.Unavailable;
    public bool IsEnabled { get; set; } = true;

    public ProviderDescriptor Descriptor { get; } = new("openmeteo", ProviderKind.Weather, "Open-Meteo", PluginId: "openmeteo");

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

    public async Task<WeatherReport?> GetCurrentWeatherAsync(double latitude, double longitude, CancellationToken ct = default)
    {
        if (_host == null || State != PluginState.Available) return null;

        var url = string.Create(CultureInfo.InvariantCulture,
            $"https://api.open-meteo.com/v1/forecast?latitude={latitude:0.####}&longitude={longitude:0.####}&current=temperature_2m,weather_code");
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
            !current.TryGetProperty("temperature_2m", out var temp) || temp.ValueKind != JsonValueKind.Number ||
            !current.TryGetProperty("weather_code", out var code) || code.ValueKind != JsonValueKind.Number)
            return null;

        var (condition, description) = Describe(code.GetInt32());
        return new WeatherReport(condition, temp.GetDouble(), description);
    }

    /// <summary>WMO weather code to the mood map's condition word and a short description.</summary>
    internal static (string Condition, string Description) Describe(int code) => code switch
    {
        0 => ("Clear", "clear sky"),
        1 => ("Clear", "mainly clear"),
        2 => ("Clouds", "partly cloudy"),
        3 => ("Clouds", "overcast"),
        45 or 48 => ("Fog", "fog"),
        >= 51 and <= 57 => ("Drizzle", "drizzle"),
        (>= 61 and <= 67) or (>= 80 and <= 82) => ("Rain", "rain"),
        (>= 71 and <= 77) or 85 or 86 => ("Snow", "snow"),
        >= 95 and <= 99 => ("Thunderstorm", "thunderstorm"),
        _ => ("Clouds", "")
    };
}
