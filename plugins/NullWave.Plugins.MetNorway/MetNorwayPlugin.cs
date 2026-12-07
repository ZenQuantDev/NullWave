using System;
using System.Globalization;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Plugins.Contracts;

namespace NullWave.Plugins.MetNorway;

/// <summary>
/// Current weather from MET Norway (the data behind Yr): no key, worldwide. Its terms require an identifying
/// User-Agent with contact, which the host's plugin User-Agent carries.
/// </summary>
public sealed class MetNorwayPlugin : IWeatherProvider
{
    private IPluginHost? _host;

    public string Id => "metnorway";
    public string Name => "MET Norway (Yr)";
    public string Description => "Free worldwide weather from the Norwegian Meteorological Institute, no key needed";
    public PluginState State { get; set; } = PluginState.Unavailable;
    public bool IsEnabled { get; set; } = true;

    public ProviderDescriptor Descriptor { get; } = new("metnorway", ProviderKind.Weather, "MET Norway (Yr)", PluginId: "metnorway");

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

        // The terms ask for at most 4 decimals, so nearby requests share the service's cache.
        var url = string.Create(CultureInfo.InvariantCulture,
            $"https://api.met.no/weatherapi/locationforecast/2.0/compact?lat={latitude:0.####}&lon={longitude:0.####}");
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
        if (!root.TryGetProperty("properties", out var props) ||
            !props.TryGetProperty("timeseries", out var series) || series.ValueKind != JsonValueKind.Array ||
            series.GetArrayLength() == 0 || !series[0].TryGetProperty("data", out var data) ||
            !data.TryGetProperty("instant", out var instant) || !instant.TryGetProperty("details", out var details) ||
            !details.TryGetProperty("air_temperature", out var temp) || temp.ValueKind != JsonValueKind.Number)
            return null;

        var symbol = Symbol(data, "next_1_hours") ?? Symbol(data, "next_6_hours") ?? "";
        var name = symbol.Split('_')[0]; // clearsky_day -> clearsky
        return new WeatherReport(Condition(name), temp.GetDouble(), name);
    }

    private static string? Symbol(JsonElement data, string period) =>
        data.TryGetProperty(period, out var p) && p.TryGetProperty("summary", out var s) &&
        s.TryGetProperty("symbol_code", out var code) ? code.GetString() : null;

    /// <summary>MET symbol name (without _day/_night) to the condition words the mood map knows.</summary>
    internal static string Condition(string symbol) => symbol switch
    {
        _ when symbol.Contains("thunder", StringComparison.Ordinal) => "Thunderstorm",
        _ when symbol.Contains("snow", StringComparison.Ordinal) || symbol.Contains("sleet", StringComparison.Ordinal) => "Snow",
        _ when symbol.StartsWith("lightrain", StringComparison.Ordinal) => "Drizzle",
        _ when symbol.Contains("rain", StringComparison.Ordinal) => "Rain",
        "fog" => "Fog",
        "clearsky" or "fair" => "Clear",
        _ => "Clouds" // partlycloudy, cloudy, unknown
    };
}
