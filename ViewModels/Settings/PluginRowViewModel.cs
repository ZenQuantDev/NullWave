using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Media;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Material.Icons;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;
using NullWave.Services.Plugins;
using NullWave.Services.Plugins.Store;
using Serilog;
using NullWave.Plugins.Contracts;

namespace NullWave.ViewModels.Settings;

public partial class PluginRowViewModel : ObservableObject, IDisposable
{
    private readonly IPlugin _plugin;
    private readonly Action<bool> _persistToggle;
    private readonly IPluginHost _host;
    private CancellationTokenSource? _initCts;

    public PluginManifest Manifest { get; }

    public string Name => _plugin.Name switch
    {
        "yt-dlp Downloader" => LocalizationService.Instance["Settings_Integrations_Plugin_YtDlp_Name"],
        "Last.fm" => LocalizationService.Instance["Settings_Integrations_Plugin_LastFm_Name"],
        "OpenWeather" => LocalizationService.Instance["Settings_Integrations_Plugin_OpenWeather_Name"],
        "Ollama Local AI" => LocalizationService.Instance["Settings_Integrations_Plugin_Ollama_Name"],
        _ => _plugin.Name
    };

    /// <summary>Plugins that ship with NullWave have a translated text; others show the one they bring.</summary>
    public string Description => PluginTrust.BuiltInIds.Contains(Manifest.Id)
        ? LocalizationService.Instance["Settings_Integrations_PluginDesc_" + Manifest.Id.ToLowerInvariant()]
        : _plugin.Description;

    /// <summary>Only for plugins made by someone else; the ones that ship with NullWave need no author on every card.</summary>
    public string? AuthorText => PluginTrust.BuiltInIds.Contains(Manifest.Id) ? null : PluginUi.By(Manifest.Author);
    public string VersionLabel => Manifest.BuiltIn
        ? LocalizationService.Instance["Settings_Plugins_BuiltIn"]
        : Manifest.Version;
    public MaterialIconKind PrimaryIcon => PluginUi.IconFor(Manifest.Kinds);
    /// <summary>What the list of AI apps says next to the name.</summary>
    public string AiNote => PluginUi.AiRank(Manifest.Id) switch
    {
        0 => LocalizationService.Instance["Settings_Smart_Recommended"],
        1 => LocalizationService.Instance["Settings_Smart_App_Second"],
        _ => ""
    };

    private PluginState EffectiveState => !IsEnabled ? PluginState.Disabled : State;

    /// <summary>"Available" and "Disabled" repeat what the toggle already shows, so only the other states get a badge.</summary>
    public bool HasStatusBadge => EffectiveState is not (PluginState.Available or PluginState.Disabled);

    public string StatusText => EffectiveState switch
    {
        PluginState.Available => LocalizationService.Instance["Settings_Integrations_Status_Available"],
        PluginState.Loading => LocalizationService.Instance["Settings_Integrations_Status_Loading"],
        PluginState.Error => LocalizationService.Instance["Settings_Integrations_Status_Error"],
        PluginState.Disabled => LocalizationService.Instance["Settings_Integrations_Status_Disabled"],
        PluginState.Unavailable => LocalizationService.Instance["Settings_Plugins_NeedsSetup"],
        _ => LocalizationService.Instance["Settings_Integrations_Status_Unknown"]
    };

    public string? SetupPage => EffectiveState != PluginState.Unavailable
        ? null
        : Manifest.Id switch
        {
            "lastfm" or "openweather" => "ApiKeys",
            "yt-dlp" => "Updates",
            _ when Manifest.Kinds.Contains(ProviderKind.Mood) => "SmartFeatures", // what is missing is the AI app, not a key
            _ => HasSecretSettings ? "ApiKeys" : null
        };

    /// <summary>Where the plugin runs and how far it is held back. Empty for the plugins that ship with NullWave.</summary>
    public string IsolationText => IsolationKey is { } key ? LocalizationService.Instance[key] : "";
    public string IsolationTip => IsolationKey is { } key ? LocalizationService.Instance[key + "_Tip"] : "";
    public bool HasIsolationText => IsolationKey != null;

    private string? IsolationKey => _plugin is OutOfProcessProvider p
        ? p.Tier switch
        {
            ConfinementTier.AppContainer => "Plugin_Isolation_Confined",
            ConfinementTier.Job => "Plugin_Isolation_Limited",
            _ => "Plugin_Isolation_Process",   // includes "not started yet": no claim is made before the process exists
        }
        : Manifest.BuiltIn || PluginTrust.BuiltInIds.Contains(Manifest.Id) ? null : "Plugin_Isolation_InApp";

    public bool NeedsAttention => IsEnabled && State == PluginState.Unavailable;

    // Only plugins in the user plugins folder can be uninstalled; built-in and bundled ones ship with the app.
    private bool? _canUninstall;
    public bool CanUninstall => _canUninstall ??= (_plugin is OutOfProcessProvider || !PluginTrust.BuiltInIds.Contains(Manifest.Id))
        && PluginTrust.FindUserPluginDir(Manifest.Id, NullWavePaths.PluginsDir) != null;

    /// <summary>The settings declared in plugin.json, shown when the row is expanded.</summary>
    public IReadOnlyList<PluginSettingViewModel> Settings { get; }
    public bool HasSettings => Settings.Count > 0;
    /// <summary>Keys and tokens, also listed on the API keys page.</summary>
    public IEnumerable<PluginSettingViewModel> SecretSettings => Settings.Where(s => s.IsSecret);
    public bool HasSecretSettings => SecretSettings.Any();
    [ObservableProperty] private bool _isSettingsOpen;
    [RelayCommand] private void ToggleSettings() => IsSettingsOpen = !IsSettingsOpen;

    // A changed setting (a key, an address) takes effect at once: the plugin reads its settings on initialize.
    private readonly AsyncLocal<bool> _initializing = new(); // true only inside the plugin's own InitializeAsync

    private void OnSettingChanged(string key)
    {
        if (_initializing.Value || OutOfProcessProvider.IsSavingOwnSetting) return; // a plugin that saves a value itself knows it already
        if (_plugin.IsEnabled) Dispatcher.UIThread.Post(Reinitialize);
    }

    // --- Account connection for scrobble services. Last.fm keeps its own block in General -> Metadata and scrobbling. ---

    private IScrobbleProvider? Scrobbler => _plugin is IScrobbleProvider s && Manifest.Id != "lastfm" ? s : null;
    private string? _connectState;

    /// <summary>Listed under General -> Metadata and scrobbling while enabled.</summary>
    public bool ShowInScrobbleList => Scrobbler != null && IsEnabled;

    // A scrobbler with a secret setting (ListenBrainz's user token) connects through that setting, not the browser.
    public bool NeedsToken => ShowInScrobbleList && Scrobbler is { IsConnected: false }
        && Manifest.Settings.Any(f => f.Kind == PluginSettingKind.Secret);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanConnect))]
    private bool _isConnectPending;

    public bool CanConnect => Scrobbler is { IsConnected: false } && EffectiveState == PluginState.Available && !IsConnectPending;
    public bool IsConnected => Scrobbler?.IsConnected == true;
    public string? ConnectedText => Scrobbler is { IsConnected: true, AccountName: not null } s
        ? string.Format(LocalizationService.Instance["Settings_Plugins_ConnectedAs"], s.AccountName)
        : null;

    [RelayCommand]
    private async Task ConnectAsync()
    {
        if (Scrobbler is not { } scrobbler) return;
        var start = await ProviderCaller.CallAsync(scrobbler, scrobbler.BeginConnectAsync);
        if (start == null)
        {
            ToastService.Instance.Show(string.Format(LocalizationService.Instance["Settings_Plugins_ConnectFailed"], Name), ToastType.Warning);
            return;
        }
        _connectState = start.State;
        _host.OpenUrl(start.AuthorizeUrl);
        IsConnectPending = true;
    }

    [RelayCommand]
    private async Task FinishConnectAsync()
    {
        if (Scrobbler is not { } scrobbler || _connectState is not { } state) return;
        var result = await ProviderCaller.CallAsync(scrobbler, t => scrobbler.CompleteConnectAsync(state, t),
            new ScrobbleConnectResult(false));
        if (result.Success)
        {
            _connectState = null;
            IsConnectPending = false;
            ToastService.Instance.Show(string.Format(LocalizationService.Instance["Settings_Plugins_ConnectedAs"], result.AccountName), ToastType.Success);
        }
        else
        {
            ToastService.Instance.Show(result.Error ?? string.Format(LocalizationService.Instance["Settings_Plugins_ConnectFailed"], Name), ToastType.Warning);
        }
        NotifyStatus();
    }

    [RelayCommand]
    private async Task DisconnectAsync()
    {
        if (Scrobbler is not { } scrobbler) return;
        if (!await ProviderCaller.CallAsync(scrobbler, async t => { await scrobbler.DisconnectAsync(t); return true; }, false))
            ToastService.Instance.Show(LocalizationService.Instance["Settings_Keys_RemoveFailed"], ToastType.Error, 10000); // the saved login is still there
        NotifyStatus();
    }

    [ObservableProperty]
    private PluginState _state;

    [ObservableProperty]
    private bool _isEnabled;

    [ObservableProperty]
    private bool _isBusy;

    public IBrush StatusDotBrush => EffectiveState switch
    {
        PluginState.Available => SettingsViewModel.ThemeBrush("BrushGreen"),
        PluginState.Loading => SettingsViewModel.ThemeBrush("BrushAmber"),
        PluginState.Error => SettingsViewModel.ThemeBrush("BrushRed"),
        PluginState.Disabled => SettingsViewModel.ThemeBrush("BrushTextMuted"),
        _ => SettingsViewModel.ThemeBrush("BrushAmber")
    };

    public PluginRowViewModel(
        IPlugin plugin,
        Action<bool> persistToggle,
        PluginManifest? manifest = null,
        IPluginHost? host = null)
    {
        _plugin = plugin;
        _persistToggle = persistToggle;
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _state = plugin.State;
        _isEnabled = plugin.IsEnabled;
        Manifest = manifest ?? BuiltInPluginManifest.FromBuiltIn(plugin);
        Settings = Manifest.Settings.Select(field => new PluginSettingViewModel(field, _host)).ToList();
        _host.SettingChanged += OnSettingChanged;
        LocalizationService.Instance.PropertyChanged += OnLocalizationChanged;
    }

    partial void OnStateChanged(PluginState value)
    {
        NotifyStatus();
    }

    partial void OnIsEnabledChanged(bool value)
    {
        NotifyStatus();
    }

    private void NotifyStatus()
    {
        OnPropertyChanged(nameof(IsolationText));
        OnPropertyChanged(nameof(IsolationTip));
        OnPropertyChanged(nameof(HasIsolationText));
        OnPropertyChanged(nameof(StatusDotBrush));
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(HasStatusBadge));
        OnPropertyChanged(nameof(SetupPage));
        OnPropertyChanged(nameof(NeedsAttention));
        OnPropertyChanged(nameof(CanConnect));
        OnPropertyChanged(nameof(IsConnected));
        OnPropertyChanged(nameof(ConnectedText));
        OnPropertyChanged(nameof(ShowInScrobbleList));
        OnPropertyChanged(nameof(NeedsToken));
    }

    /// <summary>Shows the current state of the plugin again.</summary>
    public void RefreshFromPlugin()
    {
        State = _plugin.State;
        IsEnabled = _plugin.IsEnabled;
        NotifyStatus();
    }

    private void OnLocalizationChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(Description));
        OnPropertyChanged(nameof(AuthorText));
        OnPropertyChanged(nameof(AiNote));
        OnPropertyChanged(nameof(VersionLabel));
        NotifyStatus();
    }

    public void Dispose()
    {
        _host.SettingChanged -= OnSettingChanged;
        LocalizationService.Instance.PropertyChanged -= OnLocalizationChanged;
        _initCts?.Cancel();
        _initCts?.Dispose();
    }

    /// <summary>True when the row fits the search text and the chosen group.</summary>
    public bool Matches(string query, string category) =>
        PluginUi.Matches(Manifest.Kinds, Manifest.Author, Name, Description, query, category);

    /// <summary>The user moved the switch: turns the plugin on or off and saves that.</summary>
    public void UserToggled(bool newValue)
    {
        if (_plugin.IsEnabled == newValue) return;

        _plugin.IsEnabled = newValue;
        _persistToggle(newValue);
        IsEnabled = newValue;
        NotifyStatus();

        Reinitialize();
    }

    /// <summary>Runs the plugin's InitializeAsync again, e.g. after the keys it reads were saved or deleted.</summary>
    public void Reinitialize()
    {
        _initCts?.Cancel();
        _initCts?.Dispose();
        _initCts = new CancellationTokenSource();

        _ = ReinitializeAsync(_initCts.Token);
    }

    private async Task ReinitializeAsync(CancellationToken ct)
    {
        await Dispatcher.UIThread.InvokeAsync(() => IsBusy = true);

        try
        {
            var wasEnabled = _plugin.IsEnabled;

            await Task.Run(() =>
            {
                _initializing.Value = true;
                return _plugin.InitializeAsync(_host, ct);
            }, ct).WaitAsync(PluginManager.DefaultInitTimeout, ct);

            if (ct.IsCancellationRequested) return;

            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                State = _plugin.State;
                NotifyStatus();
            });

            if (!wasEnabled) return;

            var message = State switch
            {
                PluginState.Available => string.Format(LocalizationService.Instance["Settings_Integrations_Plugin_Connected"], Name),
                PluginState.Error => string.Format(LocalizationService.Instance["Settings_Integrations_Plugin_Failed"], Name),
                PluginState.Unavailable => string.Format(LocalizationService.Instance["Settings_Integrations_Plugin_Unavailable"], Name),
                _ => null
            };

            if (message != null)
            {
                var type = State == PluginState.Available ? ToastType.Success : ToastType.Warning;
                Dispatcher.UIThread.Post(() => ToastService.Instance.Show(message, type));
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            _plugin.State = PluginState.Error;
            await Dispatcher.UIThread.InvokeAsync(() => State = PluginState.Error);
            Log.Error(ex, "[PluginRowViewModel] Initialization failed for {Name}", Name);
        }
        finally
        {
            if (!ct.IsCancellationRequested)
            {
                await Dispatcher.UIThread.InvokeAsync(() => IsBusy = false);
            }
        }
    }
}