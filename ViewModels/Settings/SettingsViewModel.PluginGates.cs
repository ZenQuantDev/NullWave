using System.Linq;
using NullWave.Plugins.Contracts;
using NullWave.ViewModels.Settings;

namespace NullWave.ViewModels;

/// <summary>
/// Which plugin-bound settings are usable. A part whose plugin is not installed is hidden; a part whose
/// plugin is switched off is greyed out with a hint.
/// </summary>
public partial class SettingsViewModel
{
    private PluginRowViewModel? Row(string id) =>
        PluginRows.FirstOrDefault(r => string.Equals(r.Manifest.Id, id, System.StringComparison.OrdinalIgnoreCase));

    private bool AnyEnabled(ProviderKind kind) => PluginRows.Any(r => r.IsEnabled && r.Manifest.Kinds.Contains(kind));

    public bool HasLastFm => Row("lastfm") != null;
    public bool IsLastFmOn => Row("lastfm")?.IsEnabled == true;
    public bool HasOpenWeather => Row("openweather") != null;
    public bool IsOpenWeatherOn => Row("openweather")?.IsEnabled == true;
    public bool HasOllama => Row("ollama") != null;
    public bool IsOllamaOn => Row("ollama")?.IsEnabled == true;
    public bool IsWeatherOn => AnyEnabled(ProviderKind.Weather);
    public bool IsMoodAiOn => AnyEnabled(ProviderKind.Mood);

    // The "switched off" hint only for something that is installed (never while plugins are still loading).
    public bool IsLastFmOff => HasLastFm && !IsLastFmOn;
    public bool IsOllamaOff => HasOllama && !IsOllamaOn;
    public bool IsWeatherOff => PluginRows.Any(r => r.Manifest.Kinds.Contains(ProviderKind.Weather)) && !IsWeatherOn;

    private void RaisePluginGates()
    {
        foreach (var name in new[]
        {
            nameof(HasLastFm), nameof(IsLastFmOn), nameof(HasOpenWeather), nameof(IsOpenWeatherOn),
            nameof(HasOllama), nameof(IsOllamaOn), nameof(IsWeatherOn), nameof(IsMoodAiOn),
            nameof(IsLastFmOff), nameof(IsOllamaOff), nameof(IsWeatherOff),
        }) OnPropertyChanged(name);
        Sources?.Refresh();
    }

    private void OnPluginRowChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        OnPropertyChanged(nameof(IntegrationsNeedsAttention));
        OnPropertyChanged(nameof(ApiKeysNeedsAttention));
        if (e.PropertyName == nameof(PluginRowViewModel.IsEnabled)) RaisePluginGates();
    }
}
