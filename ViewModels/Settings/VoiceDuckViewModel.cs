using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using NullWave.Services;
using Serilog;

namespace NullWave.ViewModels.Settings;

/// <summary>An app in the list "Which apps?".</summary>
public sealed partial class DuckAppRow(string app, string name, bool chosen, Action<string, bool> choose) : ObservableObject
{
    public string App => app;
    public string Name => name;
    [ObservableProperty] private bool _isChosen = chosen;
    partial void OnIsChosenChanged(bool value) => choose(app, value);
}

/// <summary>The card "Quieter while friends talk" in Settings > Audio (Windows only).</summary>
/// <param name="changed">The switch or the apps changed.</param>
public sealed class VoiceDuckViewModel(IAppSoundLevels levels, PreferencesService prefs, Action changed) : ObservableObject
{
    private static readonly (string App, string Name)[] Known =
        [("discord", "Discord"), ("ts3client_win64", "TeamSpeak 3"), ("teamspeak", "TeamSpeak"), ("mumble", "Mumble"), ("ms-teams", "Microsoft Teams"), ("zoom", "Zoom")];

    public bool IsOn
    {
        get => prefs.Current.DuckForVoice;
        set
        {
            prefs.Update(p => { p.DuckForVoice = value; if (value && p.DuckApps.Count == 0) p.DuckApps = [Known[0].App]; });
            changed();
            _ = RefreshAsync();
        }
    }

    public IReadOnlyList<DuckAppRow> VoiceApps { get; private set; } = [];
    /// <summary>Other apps that have a sound channel open now, and chosen ones that are closed.</summary>
    public IReadOnlyList<DuckAppRow> OtherApps { get; private set; } = [];
    public bool HasOtherApps => OtherApps.Count > 0;
    public bool DiscordChosen => prefs.Current.DuckApps.Contains(Known[0].App);

    /// <summary>Looks again which apps there are: when Settings opens, and after the switch was used.</summary>
    public async Task RefreshAsync()
    {
        IReadOnlyList<string> open = [];
        try { open = await Task.Run(levels.Apps); }
        catch (Exception ex) { Log.Debug("[Voice] Could not list the apps: {Error}", ex.GetType().Name); }
        var chosen = prefs.Current.DuckApps;
        VoiceApps = Known.Select(k => new DuckAppRow(k.App, k.Name, chosen.Contains(k.App), Choose)).ToList();
        OtherApps = open.Union(chosen).Except(Known.Select(k => k.App)).Order(StringComparer.Ordinal).Select(a => new DuckAppRow(a, a, chosen.Contains(a), Choose)).ToList();
        OnPropertyChanged(string.Empty);
    }

    private void Choose(string app, bool on)
    {
        prefs.Update(p => p.DuckApps = on ? [.. p.DuckApps, app] : p.DuckApps.Where(a => a != app).ToList());
        OnPropertyChanged(nameof(DiscordChosen));
        changed();
    }
}
