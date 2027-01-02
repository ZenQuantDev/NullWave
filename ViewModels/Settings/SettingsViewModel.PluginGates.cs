using System.Collections.Generic;
using System.Linq;
using NullWave.Plugins.Contracts;
using NullWave.Services.Plugins;
using NullWave.ViewModels.Settings;

namespace NullWave.ViewModels;

/// <summary>
/// Which plugin-bound settings are usable. A part whose plugin is not installed is hidden; a part whose
/// plugin is switched off is greyed out with a hint, except API keys: those are shown only while the plugin is on.
/// </summary>
public partial class SettingsViewModel
{
    private PluginRowViewModel? Row(string id) =>
        PluginRows.FirstOrDefault(r => string.Equals(r.Manifest.Id, id, System.StringComparison.OrdinalIgnoreCase));

    private bool AnyEnabled(ProviderKind kind) => PluginRows.Any(r => r.IsEnabled && r.Manifest.Kinds.Contains(kind));

    public bool HasLastFm => Row("lastfm") != null;
    public bool IsLastFmOn => Row("lastfm")?.IsEnabled == true;
    public bool IsOpenWeatherOn => Row("openweather")?.IsEnabled == true;
    public bool IsWeatherOn => AnyEnabled(ProviderKind.Weather);
    public bool IsMoodAiOn => AnyEnabled(ProviderKind.Mood);
    public bool CanUseLocalAi => AIFeaturesEnabled && IsMoodAiOn;

    // The "switched off" hint only for something that is installed (never while plugins are still loading).
    public bool IsLastFmOff => HasLastFm && !IsLastFmOn;
    public bool IsWeatherOff => PluginRows.Any(r => r.Manifest.Kinds.Contains(ProviderKind.Weather)) && !IsWeatherOn;

    private readonly ProviderRegistry _registry;

    private static bool IsAiApp(PluginRowViewModel r) => r.Manifest.Kinds.Contains(ProviderKind.Mood);
    /// <summary>The local AI apps to choose from, Ollama first. Always the same list, changed in place: a dropdown
    /// that gets a new list writes its old choice back, which would switch the previous app on again.</summary>
    public System.Collections.ObjectModel.ObservableCollection<PluginRowViewModel> AiApps { get; } = [];

    private void SyncAiApps()
    {
        var now = PluginRows.Where(IsAiApp).OrderBy(r => PluginUi.AiRank(r.Manifest.Id)).ThenBy(r => r.Manifest.Name).ToList();
        foreach (var gone in AiApps.Except(now).ToList()) AiApps.Remove(gone);
        for (var i = 0; i < now.Count; i++)
            if (i >= AiApps.Count || AiApps[i] != now[i]) AiApps.Insert(i, now[i]); // the order of the ones that stay never changes
    }
    public bool HasAiApps => PluginRows.Any(IsAiApp);
    /// <summary>No AI plugin is installed (not said while the plugins are still starting).</summary>
    public bool HasNoAiApp => _pluginsStarted && !HasAiApps;
    /// <summary>The one that is on. Choosing another switches this one off.</summary>
    public PluginRowViewModel? SelectedAiApp
    {
        get => PluginRows.FirstOrDefault(r => r.IsEnabled && IsAiApp(r));
        set => value?.UserToggled(true);
    }

    /// <summary>Two AI apps would each load a model into the same memory, so only one is on: the one just switched on,
    /// else the one in use, else the first in the list.</summary>
    public void KeepOneAiApp(PluginRowViewModel? chosen = null)
    {
        SyncAiApps();
        var on = AiApps.Where(r => r.IsEnabled).ToList();
        var active = _registry.GetActive(ProviderKind.Mood)?.Descriptor.Id;
        var keep = chosen ?? on.FirstOrDefault(r => r.Manifest.Id == active) ?? on.FirstOrDefault();
        if (keep == null) return;
        if (keep.Manifest.Id != active)
        {
            _ = _localAI.UnloadCurrentModelAsync(); // before the app it runs in is let go
            _registry.SetActive(ProviderKind.Mood, keep.Manifest.Id);
        }
        foreach (var other in on.Where(r => r != keep)) other.UserToggled(false);
    }

    private void RaisePluginGates()
    {
        SyncAiApps();
        foreach (var name in new[]
        {
            nameof(HasLastFm), nameof(IsLastFmOn), nameof(IsOpenWeatherOn),
            nameof(IsWeatherOn), nameof(IsMoodAiOn), nameof(CanUseLocalAi),
            nameof(IsLastFmOff), nameof(IsWeatherOff),
            nameof(HasAiApps), nameof(HasNoAiApp), nameof(SelectedAiApp),
        }) OnPropertyChanged(name);
        Sources?.Refresh();
    }

    private void OnPluginRowChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PluginRowViewModel.NeedsAttention)) // one of the 13 a plugin raises; each of these two goes to every control on the pages
        {
            OnPropertyChanged(nameof(IntegrationsNeedsAttention));
            OnPropertyChanged(nameof(ApiKeysNeedsAttention));
        }
        // Asked only once the plugin has started; before that no app would seem to answer.
        if (e.PropertyName == nameof(PluginRowViewModel.IsBusy) && sender is PluginRowViewModel { IsBusy: false } ready && ready == SelectedAiApp)
            _ = CheckAIConnectionAsync();
        if (e.PropertyName != nameof(PluginRowViewModel.IsEnabled)) return;
        if (sender is PluginRowViewModel { IsEnabled: true } row && IsAiApp(row)) KeepOneAiApp(row);
        RaisePluginGates();
    }
}
