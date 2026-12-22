using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using NullWave.Helpers;
using NullWave.Plugins.Contracts;
using NullWave.Services.Plugins;
using Serilog;

namespace NullWave.Services.SmartSorting;

public class WeatherInfo
{
    public string Condition { get; set; } = "Unknown";
    public double TemperatureC { get; set; }
    public string Description { get; set; } = string.Empty;
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public DateTime FetchedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Weather for mood playlists, from the active weather provider (Settings → Integrations). Keeps a one-hour
/// cache, persisted to disk, and answers with the stale cache when the provider fails.
/// </summary>
public class WeatherService
{
    private readonly Func<IWeatherProvider?> _provider;
    private readonly string _cachePath;
    private WeatherInfo? _cachedWeather;
    private static readonly TimeSpan CacheDuration = TimeSpan.FromHours(1);

    public WeatherService(Func<IWeatherProvider?> provider, string? cachePath = null)
    {
        _provider = provider;
        _cachePath = cachePath ?? Path.Combine(NullWavePaths.DataDir, "weather_cache.json");
        LoadCacheFromDisk();
    }

    private void LoadCacheFromDisk()
    {
        try
        {
            if (File.Exists(_cachePath))
            {
                var json = File.ReadAllText(_cachePath);
                _cachedWeather = JsonSerializer.Deserialize<WeatherInfo>(json);
                if (_cachedWeather != null)
                {
                    Log.Debug("[WeatherService] Loaded weather cache from disk (fetched at {Time})", _cachedWeather.FetchedAt);
                }
            }
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[WeatherService] Failed to load weather cache from disk");
            _cachedWeather = null;
        }
    }

    private void SaveCacheToDisk()
    {
        try
        {
            if (_cachedWeather != null)
            {
                var json = JsonSerializer.Serialize(_cachedWeather);
                File.WriteAllText(_cachePath, json);
            }
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[WeatherService] Failed to save weather cache to disk");
        }
    }

    /// <summary>True when an enabled, configured weather provider is active.</summary>
    public bool IsConfigured => _provider() != null;

    private bool IsCacheValid => _cachedWeather != null && (DateTime.UtcNow - _cachedWeather.FetchedAt) < CacheDuration;

    /// <summary>Returns the current weather: the cache if it is fresh, else a new request to the weather provider; falls back to the stale cache on failure and null if there is no provider.</summary>
    public async Task<WeatherInfo?> GetWeatherAsync(double latitude, double longitude, bool forceRefresh = false)
    {
        // Weather of another place is no answer, not even an old one.
        if (_cachedWeather is { } w && (w.Latitude != latitude || w.Longitude != longitude)) _cachedWeather = null;
        if (!forceRefresh && IsCacheValid)
        {
            return _cachedWeather;
        }

        if (_provider() is not { } provider)
        {
            Log.Warning("[WeatherService] No weather provider is available");
            return null;
        }

        var report = await ProviderCaller.CallAsync(provider, ct => provider.GetCurrentWeatherAsync(latitude, longitude, ct));
        if (report == null)
        {
            // Return stale cache on failure rather than null
            return _cachedWeather;
        }

        _cachedWeather = new WeatherInfo
        {
            Condition = report.Condition,
            TemperatureC = report.TemperatureC,
            Description = report.Description,
            Latitude = latitude,
            Longitude = longitude,
            FetchedAt = DateTime.UtcNow
        };

        SaveCacheToDisk();

        Log.Information("[WeatherService] Weather fetched: {Condition}, {Temp}°C",
            _cachedWeather.Condition, _cachedWeather.TemperatureC);

        return _cachedWeather;
    }
}
