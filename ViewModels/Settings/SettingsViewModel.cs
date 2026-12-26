using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input.Platform;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullWave.Helpers;
using NullWave.Helpers.Logging;
using NullWave.Models;
using NullWave.Plugins.Contracts;
using NullWave.Services;
using NullWave.Services.Plugins;
using NullWave.Services.Security;
using NullWave.Services.SmartSorting;
using NullWave.ViewModels.Settings;
using Serilog;
using Serilog.Events;

namespace NullWave.ViewModels;

public enum AIServiceState { Stopped, Starting, Running, Error }
public enum LastFmConnectionState { Disconnected, AwaitingAuth, Connected, Error }

public partial class SettingsViewModel : ObservableObject, IDisposable
{
    #region Fields & Services
    private readonly KeyStoreService _keyStore;
    private readonly SecureDeleteService _secureDelete;
    private readonly PreferencesService _prefsService;
    private readonly IUpdateService _updater;
    private readonly DependencyUpdateService _deps;
    private readonly ExternalAITagService _externalAI = new();
    private readonly LocalAIService _localAI;
    private readonly PluginManager _plugins;
    private readonly PluginHostFactory _hosts;
    private System.Threading.Timer? _aiHealthTimer;
    private System.ComponentModel.PropertyChangedEventHandler? _localeHandler;
    public bool IntegrationsNeedsAttention => PluginRows.Any(r => r.NeedsAttention);
    public bool ApiKeysNeedsAttention => PluginRows.Any(r => r.NeedsAttention && r.SetupPage == "ApiKeys");
    #endregion

    #region Constructor
    public SettingsViewModel(KeyStoreService keyStore, SecureDeleteService secureDelete, PreferencesService prefsService, LocalAIService localAI, PluginManager plugins, ProviderRegistry providerRegistry, PluginHostFactory hosts)
    {
        // Decode the painting thumbnails a few seconds after start, off the UI thread, so the Appearance tab opens without a stall.
        _ = Task.Delay(TimeSpan.FromSeconds(4)).ContinueWith(_ => NullWave.Helpers.Converters.AssetThumbConverter.Warm(WallpaperBuiltIns.All.Select(b => b.AssetPath)), TaskScheduler.Default);
        IsDevMode = CheckDevAccess();
        _wallpaperStore = new(CreateWallpaperStore);
        _keyStore = keyStore;
        _hosts = hosts;
        _secureDelete = secureDelete;
        _prefsService = prefsService;
        _localAI = localAI;
        _registry = providerRegistry;
        _plugins = plugins;
        GamepadService.Shared.ControllersChanged += () => Dispatcher.UIThread.Post(() => OnPropertyChanged(nameof(ControllerStatus)));
        Devices = new DevicesViewModel(prefsService, () => new IdentityService(keyStore));
        _updater = IsDevMode ? new FakeUpdateService() : new UpdateService(() => prefsService.Current.IncludePreReleases);
        if (_updater.HasStagedUpdate)
        {
            UpdateStaged = true;
            UpdateAvailable = true;
            LatestVersion = _updater.StagedVersion ?? string.Empty;
            UpdateStatus = string.Format(CultureInfo.CurrentCulture, L("Settings_Updates_Ready"), LatestVersion);
        }
        else UpdateStatus = L("Settings_Updates_Status_NotChecked");
        LastCheckUtc = _prefsService.Current.LastUpdateCheckUtc;
        _deps = new DependencyUpdateService();
        BuildDependencyRows();
        EffectsTierResolver.Shared.PropertyChanged += OnEffectsTierResolverPropertyChanged;
        WallpaperService.Instance.PropertyChanged += OnWallpaperServicePropertyChanged;
        
        // Initialize Sources tab
        Sources = new SourcesTabViewModel(providerRegistry, _prefsService);
        
        _isSettingsSidebarCollapsed = prefsService.Current.SettingsSidebarCollapsed;
        _selectedLanguage = HasChosenLanguage ? prefsService.Current.Language : "en-US";
        
        
        // API Keys Init
        _youtubeApiKey = ShowKey("YouTube");
        _acoustIdKey = ShowKey(SongIdentifier.KeyName);
        _spotifyClientId = ShowKey("Spotify:ClientId");
        _spotifyClientSecret = ShowKey("Spotify:ClientSecret");
        _soundCloudClientId = ShowKey("SoundCloud");
        _lastFmApiKey = ShowKey("LastFm");
        _lastFmApiSecret = ShowKey("LastFm:Secret");
        _openWeatherApiKey = ShowKey("OpenWeather");
        
        var existingUsername = _keyStore.GetKey("LastFm:Username");
        if (!string.IsNullOrEmpty(existingUsername) && !string.IsNullOrEmpty(_keyStore.GetKey("LastFm:SessionKey")))
        {
            _lastFmUsername = existingUsername;
            _lastFmState = LastFmConnectionState.Connected;
        }

        _ = DetectHardwareAsync();
        StartAIHealthCheck();
        
        PluginRows = new ObservableCollection<PluginRowViewModel>();
        foreach (var plugin in _plugins.Plugins)
        {
            var manifest = _plugins.GetManifest(plugin);
            PluginRows.Add(new PluginRowViewModel(
                plugin,
                enabled => PersistPluginEnabled(plugin, manifest, enabled),
                manifest,
                _hosts.For(manifest ?? BuiltInPluginManifest.FromBuiltIn(plugin))));
        }
        foreach (var row in PluginRows) row.PropertyChanged += OnPluginRowChanged;
        SyncAiApps();
        Hub = new IntegrationsHubViewModel(PluginRows);
        Store = new PluginStoreViewModel(_prefsService, () => PluginRuntime);
        Store.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(Store.Rows)) Hub.SetStore(Store.Rows); };
        Hub.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(Hub.IsStoreTab) && Hub.IsStoreTab) _ = Store.EnsureLoadedAsync(); };
        _plugins.PluginRegistered += OnPluginRegistered;
        _plugins.PluginRemoved += OnPluginRemoved;
        LogViewer = new LogViewerViewModel(_prefsService.Current.VerboseLogging, BuildSettingsSummary);

        // SettingsViewModel is ObservableObject (not ViewModelBase), so it needs its own
        // locale broadcast to refresh CurrentSettingsPageTitle/Description/Icon and every
        // other computed label on the page.
        _localeHandler = (_, e) =>
        {
            if (e.PropertyName is not (null or "Item[]")) return;
            Hub.Refresh(PluginRows); // chips and group headers hold their text
            Store.RefreshLabels();
            _audioOutputs = null; // "System default" is a text too
            if (!HasLastCheck && !UpdateAvailable && !UpdateStaged) UpdateStatus = L("Settings_Updates_Status_NotChecked");
            OnPropertyChanged((string?)null);
        };
        LocalizationService.Instance.PropertyChanged += _localeHandler;
    }
    #endregion

    #region Helpers
    /// <summary>The system report for a bug report. It contains folder paths, so it is redacted before it leaves the app.</summary>
    public string BuildDiagnosticsText()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"App Version: {VersionLabel}");
        sb.AppendLine($"Install Source: {InstallSourceInfo.DiagnosticsText}");
        sb.AppendLine($"OS: {OsLabel} ({RuntimeInformation.OSDescription})");
        sb.AppendLine($"Architecture: {RuntimeInformation.OSArchitecture} (Process: {RuntimeInformation.ProcessArchitecture})");
        sb.AppendLine($"Runtime: {RuntimeInformation.FrameworkDescription}");
        sb.AppendLine($"Language: {SelectedLanguage}");
        sb.AppendLine($"Data Directory: {NullWavePaths.DataDir}");
        sb.AppendLine($"Logs Directory: {NullWavePaths.LogsDir}");
        sb.AppendLine($"Timestamp: {DateTime.UtcNow:dd-MM-yyyy HH:mm:ss} UTC");
        
        // Redact all paths in the header text
        return NullWave.Helpers.Diagnostics.DiagnosticsRedactor.RedactText(sb.ToString());
    }

    private void OnPluginRegistered(IPlugin plugin, PluginManifest? manifest)
    {
        // Plugins load on a background thread; marshal to UI.
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            var id = manifest?.Id ?? plugin.Id;
            if (PluginRows.Any(r => string.Equals(r.Manifest.Id, id, StringComparison.OrdinalIgnoreCase))) return;

            var row = new PluginRowViewModel(
                plugin,
                enabled => PersistPluginEnabled(plugin, manifest, enabled),
                manifest,
                _hosts.For(manifest ?? BuiltInPluginManifest.FromBuiltIn(plugin)));

            row.PropertyChanged += OnPluginRowChanged;
            PluginRows.Add(row);
            Hub.Refresh(PluginRows);
            if (_pluginsStarted && row.IsEnabled && IsAiApp(row)) // installed just now
            {
                KeepOneAiApp(row);
                _ = CheckAIConnectionAsync();
            }
            RaisePluginGates();
        });
    }

    private bool _pluginsStarted;
    /// <summary>The plugins of this start are all here; one that comes later was installed by the user.</summary>
    public void PluginsStarted() { KeepOneAiApp(); _pluginsStarted = true; OnPropertyChanged(nameof(HasNoAiApp)); }

    /// <summary>Offers the plugins that are missing (after the setup, or after the update that moved them to the store).</summary>
    public Task OfferStarterPluginsAsync(bool afterSetup) =>
        Store.OfferStarterAsync(afterSetup, !string.IsNullOrWhiteSpace(OpenWeatherApiKey));

    private void PersistPluginEnabled(IPlugin plugin, PluginManifest? manifest, bool enabled)
    {
        switch (plugin.Name)
        {
            case "yt-dlp Downloader": _prefsService.Update(p => p.EnableYtDlp = enabled); return;
        }

        var id = manifest?.Id ?? plugin.Id;
        _prefsService.Update(p => PluginEnabledState.Persist(p, id, enabled));
    }

    private static string L(string key) => LocalizationService.Instance[key];

    private static void OpenFolder(string path)
    {
        ShellHelper.OpenFolder(path);
    }
    #endregion

    #region UI State & Navigation
    public DevicesViewModel Devices { get; }

    /// <summary>Music for games; set by MainViewModel, which has the library.</summary>
    public GameMusicViewModel? Games { get; set; }

    /// <summary>Quieter music while friends talk; set by MainViewModel, null where it does not work.</summary>
    public VoiceDuckViewModel? VoiceDuck { get; set; }
    public ObservableCollection<LiveNotification> ActiveToasts => ToastService.Instance.ActiveToasts;
    public ObservableCollection<PluginRowViewModel> PluginRows { get; private set; } = new();
    public SourcesTabViewModel Sources { get; }
    public PluginStoreViewModel Store { get; private set; } = null!;
    public IntegrationsHubViewModel Hub { get; }

    [RelayCommand] private void OpenPluginsFolder()
    {
        System.IO.Directory.CreateDirectory(NullWave.Helpers.NullWavePaths.PluginsDir);
        ShellHelper.OpenFolder(NullWave.Helpers.NullWavePaths.PluginsDir);
    }

    [RelayCommand] private Task InstallPluginFromFolder() => ChangePlugins(r => PluginInstallFlow.InstallFromFolderAsync(_prefsService, r));
    [RelayCommand] private Task InstallPluginFromZip() => ChangePlugins(r => PluginInstallFlow.InstallFromZipAsync(_prefsService, r));

    /// <summary>Set once the window's plugin services exist.</summary>
    public PluginRuntime? PluginRuntime { get; set; }

    // Every install, approval, reload and uninstall can change what did not load.
    private async Task ChangePlugins(Func<PluginRuntime, Task> change)
    {
        if (PluginRuntime is not { } runtime) return;
        await change(runtime);
        ShowPluginProblems(runtime.Discovery.Failures);
    }

    [RelayCommand]
    private Task ReloadPlugin(PluginRowViewModel? row) => row?.Manifest is { } manifest
        ? ChangePlugins(r => PluginInstallFlow.ReloadAsync(_prefsService, r, manifest))
        : Task.CompletedTask;

    private void OnPluginRemoved(IPlugin plugin) => Avalonia.Threading.Dispatcher.UIThread.Post(() =>
    {
        if (PluginRows.FirstOrDefault(r => string.Equals(r.Manifest.Id, plugin.Id, StringComparison.OrdinalIgnoreCase)) is not { } row) return;
        row.PropertyChanged -= OnPluginRowChanged;
        PluginRows.Remove(row);
        row.Dispose();
        Hub.Refresh(PluginRows);
        RaisePluginGates();
    });

    public ObservableCollection<PluginProblemViewModel> PluginProblems { get; } = new();
    public bool HasPluginProblems => PluginProblems.Count > 0;

    /// <summary>Lists the plugins that could not be loaded.</summary>
    public void ShowPluginProblems(IEnumerable<PluginLoadFailure> failures)
    {
        PluginProblems.Clear();
        foreach (var f in failures) PluginProblems.Add(new PluginProblemViewModel(f));
        OnPropertyChanged(nameof(HasPluginProblems));
    }

    [RelayCommand]
    private Task ReviewPlugin(PluginProblemViewModel? row) => row?.Failure is { Manifest: { } manifest } failure
        ? ChangePlugins(r => PluginInstallFlow.ReviewAsync(_prefsService, r, manifest, failure.Dir))
        : Task.CompletedTask;

    [RelayCommand]
    private async Task UninstallPlugin(PluginRowViewModel? row)
    {
        if (PluginRuntime is { } runtime && row?.Manifest is { } manifest
            && await PluginInstallFlow.UninstallAsync(_prefsService, _keyStore, runtime, manifest))
        {
            ShowPluginProblems(runtime.Discovery.Failures);
            Store.RefreshLabels(); // the store offers it again
        }
    }

    private bool _isSettingsSidebarCollapsed;
    public bool IsSettingsSidebarCollapsed
    {
        get => _isSettingsSidebarCollapsed;
        set
        {
            if (_isSettingsSidebarCollapsed == value) return;
            _isSettingsSidebarCollapsed = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsSettingsSidebarExpanded));
            OnPropertyChanged(nameof(SettingsSidebarWidth));
            OnPropertyChanged(nameof(SettingsSidebarCollapseIconKind));
            _prefsService.Update(p => p.SettingsSidebarCollapsed = value);
            
        }
    }
    public bool IsSettingsSidebarExpanded => !IsSettingsSidebarCollapsed;
    public double SettingsSidebarWidth => IsSettingsSidebarCollapsed ? 64 : 220;
    public Material.Icons.MaterialIconKind SettingsSidebarCollapseIconKind =>
        IsSettingsSidebarCollapsed ? Material.Icons.MaterialIconKind.ChevronRight : Material.Icons.MaterialIconKind.ChevronLeft;

    public Material.Icons.MaterialIconKind CurrentSettingsPageIcon => CurrentSettingsPage switch
    {
        "General" => Material.Icons.MaterialIconKind.TuneVariant,
        "Appearance" => Material.Icons.MaterialIconKind.Palette,
        "Audio" => Material.Icons.MaterialIconKind.MusicNote,
        "Downloads" => Material.Icons.MaterialIconKind.Download,
        "Integrations" => Material.Icons.MaterialIconKind.Puzzle,
        "ApiKeys" => Material.Icons.MaterialIconKind.Key,
        "SmartFeatures" => Material.Icons.MaterialIconKind.AutoFixHigh,
        "Maintenance" => Material.Icons.MaterialIconKind.Tools,
        "Updates" => Material.Icons.MaterialIconKind.Update,
        "About" => Material.Icons.MaterialIconKind.InformationOutline,
        "Help" => Material.Icons.MaterialIconKind.HelpCircle,
        "DevTools" => Material.Icons.MaterialIconKind.CodeTags,
        _ => Material.Icons.MaterialIconKind.Cog
    };

    [ObservableProperty] private int _currentSectionIndex = 0;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CurrentSettingsPageTitle))]
    [NotifyPropertyChangedFor(nameof(CurrentSettingsPageDescription))]
    [NotifyPropertyChangedFor(nameof(CurrentSettingsPageIcon))]
    private string _currentSettingsPage = "General";

    public string CurrentSettingsPageTitle => LocalizationService.Instance[$"Settings_PageTitle_{CurrentSettingsPage}"];
    public string CurrentSettingsPageDescription => LocalizationService.Instance[$"Settings_PageDesc_{CurrentSettingsPage}"];

    [ObservableProperty] private bool _isRepairing = false;

    [ObservableProperty] private string _selectedLanguage = "en-US";
    public List<KeyValuePair<string, string>> SupportedLanguages => LocalizationService.SupportedLanguages;
    public bool IsLanguageApplyVisible => SelectedLanguage != LocalizationService.Instance.CurrentLanguage;
    /// <summary>False until a language is saved, so onboarding may still pick the OS language.</summary>
    public bool HasChosenLanguage => !string.IsNullOrEmpty(_prefsService.Current.Language);
    
    partial void OnSelectedLanguageChanged(string value)
    {
        // A transient null/empty write-back from the ComboBox must never change the language.
        if (string.IsNullOrWhiteSpace(value)) return;
        // Swap live (fires "Item[]" -> the ctor broadcast refreshes every getter on this page),
        // AND persist immediately so a restart never falls back to en-US.
        LocalizationService.Instance.SetLanguage(value);
        _prefsService.Update(p => p.Language = value);
        OnPropertyChanged(nameof(IsLanguageApplyVisible));
        OnPropertyChanged(nameof(CurrentSettingsPageTitle));
        OnPropertyChanged(nameof(CurrentSettingsPageDescription));
        LanguageChangedRequested?.Invoke();
    }

    public bool HasCompletedOnboarding => _prefsService.Current.HasCompletedOnboarding;
    public string CurrentVersion => _updater.CurrentVersion;
    public string VersionCodename => CodenameFor(CurrentVersion);
    /// <summary>The flower name of a release line; a new line needs a new entry (a test checks the project version has one).</summary>
    internal static string CodenameFor(string version) =>
        version.StartsWith("0.6.", StringComparison.Ordinal) ? "Oxeye Daisy" : version.StartsWith("0.7.", StringComparison.Ordinal) ? "Christmas Rose" : string.Empty;
    public string VersionLabel => string.IsNullOrEmpty(VersionCodename) ? $"v{CurrentVersion}" : $"v{CurrentVersion} “{VersionCodename}”";
    public string OsLabel => OperatingSystem.IsWindows() ? "Windows" : OperatingSystem.IsLinux() ? "Linux" : OperatingSystem.IsMacOS() ? "macOS" : "Unknown";
    public string InstallSourceLabel => L("InstallSource_" + InstallSourceInfo.Current);
    public bool IsWindows => OperatingSystem.IsWindows();
    #endregion

    #region Dropdown Options
    public string[] BrowserCookieOptions { get; } = new[] { "", "firefox", "chrome", "chromium", "brave", "vivaldi", "edge" };
    public string[] ExportFormatOptions { get; } = new[] { "txt", "md", "json" };
    public string[] AudioQualityOptions { get; } = new[] { "best", "320", "192", "128", "96" };
    public string[] AudioFormatOptions { get; } = new[] { "mp3", "flac", "ogg", "m4a", "wav" };
    public int[] ConcurrentDownloadOptions { get; } = new[] { 1, 2, 3, 4, 5 };
    public int[] SkipWindowOptions { get; } = new[] { 5, 10, 15, 20, 30 };
    public int[] SkipPenaltyCapOptions { get; } = new[] { 2, 3, 5, 10 };
    public int[] BackupRetentionOptions { get; } = new[] { 1, 3, 5, 7, 10 };
    #endregion

    #region Events
    public event Action? LanguageChangedRequested;
    public event Action? ClearThumbnailsRequested;
    public event Action? GenerateMoodPlaylistRequested;
    public event Action? RefreshWeatherRequested;
    public event Action? ExportUntaggedTracksRequested;
    public event Func<Task<string?>>? ImportAiTagsRequested;
    public event Action<int>? MaxConcurrentDownloadsChanged;
    public event Action<int>? MaxDownloadsPerSiteChanged;
    public event Action? ModelChoiceChanged;
    public event Action<bool>? AIFeaturesEnabledChanged;
    public event Action<EffectsTier?>? DevEffectsTierOverrideChanged;
    public event Action? EffectsTierPreferencesChanged;
    public event Action? RepairPathsRequested;
    public event Action? ReimportAssetsRequested;
    public event Action? ForceMetaResyncRequested;
    public event Action? AutoFetchMetadataEnabled;
    public event Action? LastFmConnectRequested;
    public event Action? LastFmConfirmAuthRequested;
    public event Action? LastFmDisconnectRequested;
    public event Action? ClearYtDlpCacheRequested;
    public event Action<bool>? SweepOrphanedFilesRequested;
    public event Action? VacuumDatabaseRequested;
    public event Action? RebuildSearchIndexRequested;
    public event Action? VerifyLinksRequested;
    public event Action? HealthScoreRequested;
    public event Action? ReadFileTagsRequested;
    public event Action? InboxFolderPicked;
    public event Action? CheckFilesRequested;
    public event Action? RebuildFromFilesRequested;
    public event Action? ForceCleanTitlesRequested;
    public event Action? MergeSimilarArtistsRequested;
    public event Action<bool>? RemoveDuplicatesRequested;
    public event Action? ReviewDuplicatesRequested;
    public event Action? GenerateTagMoodPlaylistRequested;
    public event Action<bool>? SyncFilesRequested;
    public event Action? BackfillDurationsRequested;
    public event Action? ImportExistingLibraryRequested;
    public event Action? RestoreDatabaseRequested;
    #endregion

    #region Commands - General & Appearance
    [RelayCommand] private async Task BrowseDownloadDirAsync()
    {
        if (Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop || desktop.MainWindow == null) return;
        var folders = await desktop.MainWindow.StorageProvider.OpenFoldersAsync(new FolderPickerOpenOptions
        {
            Title = LocalizationService.Instance["Settings_Downloads_Picker_Title"]
        });
        if (folders.Count > 0) DownloadDirectory = folders[0].Path.LocalPath;
    }
    
    [RelayCommand] private async Task BrowseInboxFolderAsync()
    {
        if (Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop || desktop.MainWindow == null) return;
        var folders = await desktop.MainWindow.StorageProvider.OpenFoldersAsync(new FolderPickerOpenOptions
        {
            Title = LocalizationService.Instance["Settings_Downloads_Inbox_Picker"]
        });
        if (folders.Count > 0) { InboxFolder = folders[0].Path.LocalPath; InboxFolderPicked?.Invoke(); }
    }

    [RelayCommand] private void OpenDataFolder() => OpenFolder(NullWavePaths.DataDir);
    [RelayCommand] private void OpenLogsFolder() => OpenFolder(NullWavePaths.LogsDir);
    
    [RelayCommand] private void ApplyLanguage()
    {
        LocalizationService.Instance.SetLanguage(SelectedLanguage);
        _prefsService.Update(p => p.Language = SelectedLanguage);
        OnPropertyChanged(nameof(IsLanguageApplyVisible));
        LanguageChangedRequested?.Invoke();
        ToastService.Instance.Show(LocalizationService.Instance["Settings_General_Language_Updated"], ToastType.Success);
    }

    [RelayCommand] private void CompleteOnboarding()
    {
        _prefsService.Update(p => { p.HasCompletedOnboarding = true; p.SetupListOpen = true; });
        OnPropertyChanged(nameof(HasCompletedOnboarding));
        _ = CheckSetupListAsync();
    }

    [RelayCommand] private void ImportExistingLibrary() => ImportExistingLibraryRequested?.Invoke();
    [RelayCommand] private void ToggleSettingsSidebar() => IsSettingsSidebarCollapsed = !IsSettingsSidebarCollapsed;
    /// <summary>Shows the plugin store with the plugins of one kind.</summary>
    [RelayCommand] private async Task OpenPluginStore(string kind)
    {
        CurrentSettingsPage = "Integrations";
        Hub.Tab = "Store";
        await Store.EnsureLoadedAsync();
        Hub.Category = kind;
    }

    [RelayCommand] private void NavigateSettings(string page) { if (!string.IsNullOrWhiteSpace(page)) CurrentSettingsPage = page; }
    
    private string _backupPassword = "", _backupPasswordRepeat = "";
    /// <summary>Never saved anywhere. Set: a backup is encrypted with it, and an encrypted one is opened with it.</summary>
    public string BackupPassword
    {
        get => _backupPassword;
        set { _backupPassword = value ?? ""; OnPropertyChanged(); OnPropertyChanged(nameof(HasBackupPassword)); }
    }
    public string BackupPasswordRepeat
    {
        get => _backupPasswordRepeat;
        set { _backupPasswordRepeat = value ?? ""; OnPropertyChanged(); }
    }
    public bool HasBackupPassword => BackupPassword.Length > 0;

    [RelayCommand] private async Task BackupDatabaseAsync()
    {
        var encrypt = HasBackupPassword;
        if (encrypt && (BackupPassword.Length < EncryptedBackup.MinPasswordLength || BackupPassword != BackupPasswordRepeat))
        {
            ToastService.Instance.Show(LocalizationService.Instance["Settings_Maintenance_Backup_PasswordRules"], ToastType.Warning, 8000, scope: "maintenance");
            return;
        }
        var extension = encrypt ? EncryptedBackup.Extension : ".db";
        if (Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop || desktop.MainWindow == null) return;
        var file = await desktop.MainWindow.StorageProvider.SaveFileAsync(new FilePickerSaveOptions
        {
            Title = LocalizationService.Instance["Settings_Maintenance_Backup_Picker_Title"],
            SuggestedFileName = $"nullwave_backup_{DateTime.UtcNow:yyyyMMdd_HHmm}{extension}",
            FileTypeChoices = new[] { new FilePickerFileType(LocalizationService.Instance["Settings_Maintenance_Backup_FileType"]) { Patterns = new[] { "*" + extension } } }
        });
        if (file == null) return;
        // The ending decides whether the copy is encrypted, so a typed one must not contradict the password.
        if (!file.Path.LocalPath.EndsWith(extension, StringComparison.OrdinalIgnoreCase))
        {
            ToastService.Instance.Show(string.Format(LocalizationService.Instance["Settings_Maintenance_Backup_Ending"], extension), ToastType.Warning, 8000, scope: "maintenance");
            return;
        }
        BackupDatabaseRequested?.Invoke(file.Path.LocalPath);
    }

    [RelayCommand] private void SetThemeMode(string mode) => ThemeMode = mode;
    [RelayCommand] private void SetAccent(string name) => AccentColor = name;
    [RelayCommand] private void SetLogoLook(string look) => LogoLook = look;
    [RelayCommand] private void SetRowStyle(string style) => TrackRowStyle = style;
    [RelayCommand] private void SetFontScale(string v) => FontScale = v;
    [RelayCommand] private void SetSidebarWidth(string v) => SidebarWidth = v;
    [RelayCommand] private void SetProfileFrame(string style) => ProfileFrameStyle = style;
    #endregion

    #region IDisposable
    public void Dispose()
    {
        if (_localeHandler != null) LocalizationService.Instance.PropertyChanged -= _localeHandler;
        _plugins.PluginRegistered -= OnPluginRegistered;
        _plugins.PluginRemoved -= OnPluginRemoved;
        EffectsTierResolver.Shared.PropertyChanged -= OnEffectsTierResolverPropertyChanged;
        WallpaperService.Instance.PropertyChanged -= OnWallpaperServicePropertyChanged;
        StopHealthCheck();
        Devices.Dispose();
        LogViewer?.Dispose();
        Sources?.Dispose();
        foreach (var pluginRow in PluginRows)
            pluginRow.Dispose();
        GC.SuppressFinalize(this);
    }
    #endregion
}