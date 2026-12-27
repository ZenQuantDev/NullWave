using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using NullWave.Plugins.Contracts;
using Avalonia.Threading;
using NullWave.Helpers;
using NullWave.Helpers.Diagnostics;
using NullWave.Helpers.Logging;
using NullWave.Models;
using NullWave.Services;
using NullWave.Services.Integration;
using NullWave.Services.Plugins;
using NullWave.ViewModels.Settings;
using NullWave.Services.Security;
using NullWave.Services.SmartSorting;
using NullWave.Services.Radio;
using NullWave.Services.FileSystem;
using NullWave.ViewModels.Base;
using Serilog;

namespace NullWave.ViewModels;

public partial class MainViewModel : ViewModelBase, IDisposable
{
    // --- Fields & Services ---
    private readonly KeyStoreService _keyStore = new(Path.Combine(NullWavePaths.DataDir, "keys.enc"));
    private SecureDeleteService _secureDelete = null!;
    private ConfigService _config = null!;
    private LibraryService _library = null!;
    private InboxWatcher? _inbox;   // kept alive for the life of the app
    private PlaylistService _playlists = null!;
    private MetadataLookup _metadataLookup = null!;
    private PluginHostFactory _pluginHosts = null!;
    private MetadataService _metadata = null!;
    private readonly UrlParserService _urlParser = new();
    private readonly ExportService _export = new();

    // Cheap: LibVLC starts later, reading the start options (ReplayGain, mono) from preferences at that moment.
    private readonly PlaybackService _playbackService = new(() => AudioSettings.EngineArgs(PreferencesService.Shared.Current, OperatingSystem.IsWindows()));

    private DownloadService _downloadService = null!;
    internal DownloadService Downloads => _downloadService;
    /// <summary>File > Exit.</summary>
    internal event Action? QuitRequested;
    private SpotifyBridgeService _spotifyBridge = null!;
    private PreferencesService _prefsService = null!;
    private LastFmEnrichmentService _enrichment = null!;
    private WeatherService _weatherService = null!;
    private LocalAIService _localAI = null!;
    private MoodPlaylistService _moodPlaylist = null!;
    private PowerStateService _powerState = null!;
    private EffectsTierResolver _effectsTier = null!;
    private PluginManager _plugins = null!;
    private IdentityService _identity = null!;

    private PlaylistFolder? _aiPlaylistsFolder;
    private string? _pendingScrobbleState;
    private readonly System.Collections.Concurrent.ConcurrentDictionary<PlaylistImport, LiveNotification> _playlistBatches = new();
    private bool _initialMoodPlaylistRun;
    private bool _deferredInitializationStarted;
    private DispatcherTimer? _libRefreshTimer;
    private readonly RefreshPace _libRefreshPace = new();
    private readonly System.Collections.Generic.HashSet<string> _runningMaintenance = new();
    private ProviderRegistry _providerRegistry = null!;
    private RadioStreamHealer _radioHealer = null!;
    private FileBrowserService _fileBrowserService = null!; 
    public ProviderRegistry ProviderRegistry => _providerRegistry;
    private PluginDiscovery? _discoveredPlugins;
    private PluginRuntime? _pluginRuntime;

    // --- UI State Properties ---
    private bool _isMenuBarVisible;
    public bool IsMenuBarVisible { get => _isMenuBarVisible; set { _isMenuBarVisible = value; OnPropertyChanged(); } }
    /// <summary>Shows or hides the in-window menu bar.</summary>
    public void ToggleMenuBar() => IsMenuBarVisible = !IsMenuBarVisible;

    private bool _isChangingPage;

    private bool _isCustomizingSidebar;
    public bool IsCustomizingSidebar { get => _isCustomizingSidebar; set { _isCustomizingSidebar = value; OnPropertyChanged(); } }

    private bool _isSidebarCollapsed;
    public bool IsSidebarCollapsed
    {
        get => _isSidebarCollapsed;
        set
        {
            _isSidebarCollapsed = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsSidebarExpanded));
            OnPropertyChanged(nameof(ShowFiltersBody));
            OnPropertyChanged(nameof(ShowSourcesBody));
            OnPropertyChanged(nameof(SidebarCollapseIconKind));
            OnPropertyChanged(nameof(SidebarWidth));
        }
    }
    public bool IsSidebarExpanded => !IsSidebarCollapsed;
    public bool ShouldShowOnboarding => !_prefsService.Current.HasCompletedOnboarding;

    public Material.Icons.MaterialIconKind SidebarCollapseIconKind =>
        IsSidebarCollapsed ? Material.Icons.MaterialIconKind.ChevronRight : Material.Icons.MaterialIconKind.ChevronLeft;

    public double SidebarWidth => IsSidebarCollapsed ? 72 : ThemeService.Instance.SidebarWidthPx;

    private string _globalSearchQuery = string.Empty;
    public string GlobalSearchQuery
    {
        get => _globalSearchQuery;
        set
        {
            _globalSearchQuery = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasGlobalSearchQuery));
            if (CurrentPage == "FileBrowser" && FileBrowser != null) FileBrowser.SearchQuery = value;
            
            // Route only to the visible library page + playlists.
            ActiveLibraryVM.SearchQuery = value;
            Playlist.SearchQuery = value;
            if (ActiveCollections != null) ActiveCollections.SearchQuery = value;
        }
    }
    public bool HasGlobalSearchQuery => !string.IsNullOrEmpty(GlobalSearchQuery);

    /// <summary>The sidebar playlist row to highlight: only while the Playlists page is open.</summary>
    public Guid SidebarActivePlaylistId =>
        CurrentPage == "Playlists" ? Playlist?.ActivePlaylistId ?? Guid.Empty : Guid.Empty;

    private string _currentPage = "Library";
    public string CurrentPage
    {
        get => _currentPage;
        set
        {
            if (_currentPage == value) return;
            _currentPage = value;
            _isChangingPage = true;
            if (Library != null) Library.ShowsWholeLibrary = value != "Library";
            
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsOnLibraryPage));
            OnPropertyChanged(nameof(SidebarActivePlaylistId));
            OnPropertyChanged(nameof(IsOnRadioPage));
            OnPropertyChanged(nameof(IsFileBrowserPage));
            OnPropertyChanged(nameof(ActiveTrackCount));
            OnPropertyChanged(nameof(ToolbarSortOptions));
            OnPropertyChanged(nameof(ToolbarCurrentSort));
            OnPropertyChanged(nameof(ToolbarSortAscending));
            OnPropertyChanged(nameof(ToolbarToggleSortDirectionCommand));
            
            OnPropertyChanged(nameof(HasTrackSort));
            if (ActiveCollections is { } collections)
            {
                collections.SearchQuery = _globalSearchQuery;
                collections.Refresh();
            }

            // Start/stop drive watcher based on current page
            if (value == "FileBrowser") FileBrowser?.StartDriveWatch();
            else FileBrowser?.StopDriveWatch();
            
            // 1.6: Re-apply the global query to the newly active page
            ActiveLibraryVM.SearchQuery = _globalSearchQuery;
            if (_currentPage == "Playlists") Playlist.SearchQuery = _globalSearchQuery;
            if (_currentPage == "FileBrowser" && FileBrowser != null) FileBrowser.SearchQuery = _globalSearchQuery;

            // Reset the flag after the UI has processed the ItemsSource change
            Dispatcher.UIThread.Post(() => _isChangingPage = false, DispatcherPriority.Background);
            
            UpdatePageWallpaper();
            _prefsService.Update(p => p.LastPage = value);
            Nav?.SetActivePage(value);
        }
    }

    /// <summary>Re-announces the page flags and refreshes the library views so every label follows the new language.</summary>
    public void OnLanguageChanged()
    {
        foreach (var filter in Library?.SourceFilters ?? []) filter.RefreshName();
        // Trigger refresh of all localized UI elements
        OnPropertyChanged(nameof(CurrentPage));
        OnPropertyChanged(nameof(IsOnLibraryPage));
        OnPropertyChanged(nameof(IsOnRadioPage));
        OnPropertyChanged(nameof(IsFileBrowserPage));
        
        // Refresh library views
        Library?.Refresh();
        RadioLibrary?.Refresh();
        AudiobookLibrary?.Refresh();
        Playlist?.Refresh();
        ActiveCollections?.Refresh();
        Profile?.RefreshLanguage();
    }
    public bool IsOnLibraryPage => CurrentPage == "Library";
    public bool IsOnRadioPage => CurrentPage == "Radio";
    public bool IsFileBrowserPage => CurrentPage == "FileBrowser";

    public CollectionsViewModel Albums { get; private set; } = null!;
    public CollectionsViewModel Artists { get; private set; } = null!;
    public CollectionsViewModel? ActiveCollections => CurrentPage switch { "Albums" => Albums, "Artists" => Artists, _ => null };
    /// <summary>The toolbar's sort applies to track lists and to the album and artist cards.</summary>
    public bool HasTrackSort => !IsFileBrowserPage
        && !(CurrentPage == "Library" && Library?.CurrentView == LibraryViewModel.LibraryView.Album);

    private static async System.Threading.Tasks.Task<bool> ConfirmAlbumsAsync(string message)
    {
        if (Avalonia.Application.Current?.ApplicationLifetime is not Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime { MainWindow: { } owner })
            return false;
        return await new Views.ConfirmDialog(LocalizationService.Instance["Collections_Find"], message).Safe().ShowDialog<bool>(owner);
    }

    private static async System.Threading.Tasks.Task<bool> ReviewMislabelledAsync(System.Collections.Generic.IReadOnlyList<MislabelledGroupViewModel> groups)
    {
        if (Avalonia.Application.Current?.ApplicationLifetime is not Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime { MainWindow: { } owner })
            return false;
        return await new Views.MislabelledDialog(groups).ShowDialog<bool>(owner);
    }

    private void OpenCollection(CollectionsViewModel from, CollectionCard card)
    {
        var page = CurrentPage;
        GlobalSearchQuery = "";
        CurrentPage = "Library";
        Library.ShowCollection(from.IsAlbums, card.Source.Key, card.Name, card.Source.ArtPath);
        Nav?.SetActivePage(page);
    }

    private LibraryViewModel ActiveLibraryVM => CurrentPage switch
    {
        "Radio" => RadioLibrary,
        "Audiobooks" => AudiobookLibrary,
        _ => Library
    };

    public int ActiveTrackCount => ActiveLibraryVM.Tracks.Count;
    public Array ToolbarSortOptions => SortFieldCatalog.ForPage(CurrentPage);

    public SortField ToolbarCurrentSort
    {
        get => ActiveCollections?.CurrentSort ?? (CurrentPage == "Playlists" ? Playlist.CurrentSort : ActiveLibraryVM.CurrentSort);
        set
        {
            if (_isChangingPage) return; // Protect against ComboBox reset hijacking the sort
            
            var clamped = SortFieldCatalog.Clamp(CurrentPage, value);
            if (ActiveCollections is { } cards) cards.CurrentSort = clamped;
            else if (CurrentPage == "Playlists") Playlist.CurrentSort = clamped;
            else ActiveLibraryVM.CurrentSort = clamped;

            if (clamped != value) OnPropertyChanged(nameof(ToolbarCurrentSort));
        }
    }

    // Column headers and the arrow change the page's own sort; the toolbar shows it.
    private void OnPageSortChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(LibraryViewModel.CurrentSort)) OnPropertyChanged(nameof(ToolbarCurrentSort));
        else if (e.PropertyName == nameof(LibraryViewModel.SortAscending)) OnPropertyChanged(nameof(ToolbarSortAscending));
    }

    public bool ToolbarSortAscending => ActiveCollections?.SortAscending ?? (CurrentPage == "Playlists" ? Playlist.SortAscending : ActiveLibraryVM.SortAscending);

    public ICommand ToolbarToggleSortDirectionCommand =>
        ActiveCollections?.ToggleSortDirectionCommand ?? (CurrentPage == "Playlists" ? Playlist.ToggleSortDirectionCommand : ActiveLibraryVM.ToggleSortDirectionCommand);

    public EffectsTier CurrentEffectsTier => _effectsTier.Current;
    public bool CanAnimateSeekWave => true; // Always animate, but at different frame rates
    public int WaveFrameIntervalMs => CurrentEffectsTier == EffectsTier.Minimal ? 66 : 33; // 15fps on Minimal, 30fps on Standard

    // --- Child ViewModels ---
    public TrackInputViewModel Input { get; private set; } = null!;
    public LibraryViewModel Library { get; private set; } = null!;
    public LibraryViewModel RadioLibrary { get; private set; } = null!;
    public LibraryViewModel AudiobookLibrary { get; private set; } = null!;
    public DownloadManagerViewModel DownloadManager { get; private set; } = null!;
    public PlaylistViewModel Playlist { get; private set; } = null!;
    public ExportViewModel Export { get; private set; } = null!;
    public SettingsViewModel Settings { get; private set; } = null!;
    public TrackDetailViewModel Detail { get; private set; } = null!;
    public ImportViewModel Import { get; private set; } = null!;
    public PlayerViewModel Player { get; private set; } = null!;
    public UserProfileViewModel Profile { get; private set; } = null!;
    public NavigationViewModel Nav { get; private set; } = null!;
    public QueueViewModel Queue { get; private set; } = null!;
    public LyricsViewModel Lyrics { get; private set; } = null!;

    private Action? _nowPlayingChanged;
    private bool _isNowPlayingOpen;

    /// <summary>The full-screen player is open: it needs the lyrics, and the screen stays on while music plays.</summary>
    public bool IsNowPlayingOpen
    {
        get => _isNowPlayingOpen;
        set
        {
            if (_isNowPlayingOpen == value) return;
            _isNowPlayingOpen = Lyrics.IsShownElsewhere = value;
            _nowPlayingChanged?.Invoke();
        }
    }

    private bool _isWindowHidden;

    /// <summary>Minimized or in the tray: the screen does not need to stay on.</summary>
    public bool IsWindowHidden
    {
        set
        {
            if (_isWindowHidden == value) return;
            _isWindowHidden = value;
            _nowPlayingChanged?.Invoke();
        }
    }
    public FileBrowserViewModel FileBrowser { get; private set; } = null!;
    public LibraryService LibraryService => _library;
    internal (int Downloads, bool Backfill) BackgroundWork => (_downloadService?.ActiveDownloads ?? 0, _enrichment?.IsBackfilling ?? false);

    public ObservableCollection<LiveNotification> ActiveToasts => ToastService.Instance.ActiveToasts;
    public const double RightPanelWidth = 320;
    public double ActiveRightPanelWidth => Detail.IsOpen || Queue.IsOpen || Lyrics.IsOpen ? RightPanelWidth : 0;

    // --- Commands ---
    public ICommand ToggleCustomizeSidebarCommand { get; private set; } = null!;
    public ICommand ToggleSidebarCollapsedCommand { get; private set; } = null!;
    public ICommand ClearGlobalSearchCommand { get; private set; } = null!;
    public ICommand PlayPlaylistCommand { get; private set; } = null!;
    public ICommand ChangePlaylistCoverCommand { get; private set; } = null!;
    public ICommand ClearPlaylistCoverCommand { get; private set; } = null!;
    public ICommand ToggleDetailCommand { get; private set; } = null!;
    public ICommand ExitCommand { get; private set; } = null!;
    public ICommand OpenSettingsCommand { get; private set; } = null!;
    public ICommand OpenProfileCommand { get; private set; } = null!;
    public ICommand AboutCommand { get; private set; } = null!;
    public ICommand OpenDataFolderCommand { get; private set; } = null!;
    public ICommand OpenLogsCommand { get; private set; } = null!;
    public ICommand NavigateLibraryCommand { get; private set; } = null!;
    public ICommand NavigatePlaylistsCommand { get; private set; } = null!;
    public ICommand NavigateRadioCommand { get; private set; } = null!;
    public ICommand NavigateAlbumsCommand { get; private set; } = null!;
    public ICommand NavigateArtistsCommand { get; private set; } = null!;
    public ICommand NavigateAudiobooksCommand { get; private set; } = null!;
    public ICommand NavigateToFileBrowserCommand { get; private set; } = null!;
    public ICommand NavigateToPlaylistCommand { get; private set; } = null!;
    public ICommand ImportM3uCommand { get; private set; } = null!;
    public ICommand ImportSpotifyCommand { get; private set; } = null!;
    public ICommand ToggleQueueCommand { get; private set; } = null!;
    public ICommand ToggleLyricsCommand { get; private set; } = null!;
    public ICommand OpenLyricsSourcesCommand { get; private set; } = null!;
    public ICommand AddTrackToPlaylistCommand { get; private set; } = null!;
    public ICommand SaveQueueCommand { get; private set; } = null!;
    public ICommand MovePlaylistToFolderCommand { get; private set; } = null!;

    // --- Constructor ---
    public MainViewModel()
    {
        InitializeCriticalServices();
        StartupTimeline.Mark("Services built");
        InitializeChildViewModels();
        StartupTimeline.Mark("Child view models built");
        InitializeCommands();
        WireCoreEvents();
        WireMaintenanceEvents();
        WireIntegrationEvents();
        WireAIAndPowerEvents();
        WirePlayerEvents();
        Nav.SetActivePage(CurrentPage);
        CurrentPage = "Library";
        StartupTimeline.Mark("ViewModel constructed");
    }

    /// <summary>Runs once after the first frame is drawn: warms up the player, runs start-up diagnostics and starts the slower services, so the window appears first.</summary>
    internal void OnFirstFrame()
    {
        if (_deferredInitializationStarted) return;
        _deferredInitializationStarted = true;

        _ = _playbackService.WarmUpAsync();
        _ = Task.Run(RunStartupDiagnosticsAsync);
        _ = InitializeDeferredServicesAsync();
        ShowSeasonalGreeting();
        _ = Settings?.RunScheduledUpdateCheckAsync();
    }

    /// <summary>Once per season (Christmas, New Year) shows a short greeting toast, after onboarding is done.</summary>
    private void ShowSeasonalGreeting()
    {
        if (!_prefsService.Current.HasCompletedOnboarding || !_prefsService.Current.SeasonalGreetingEnabled) return;
        if (SeasonalGreeting.For(DateOnly.FromDateTime(TimeProvider.System.GetLocalNow().DateTime)) is not { } greeting) return;
        if (_prefsService.Current.SeasonalGreetingShown == greeting.Id) return;
        _prefsService.Update(p => p.SeasonalGreetingShown = greeting.Id);
        ToastService.Instance.Show(LocalizationService.Instance[greeting.Key], ToastType.Info);
    }

    /// <summary>
    /// Cleans up root-level resources. 
    /// Note: We do not manually unsubscribe from Singleton service events here because 
    /// MainViewModel lives for the entire application lifecycle. The OS reclaims memory on exit.
    /// </summary>
    public void Dispose()
    {
        _discoveredPlugins?.UnloadAll();
        _powerState?.Dispose();
        if (Player is IDisposable disposablePlayer)
            disposablePlayer.Dispose();
    }

    /// <summary>At quit: saves the audiobook position and the last listening segment, then writes queued changes and the profile to disk.</summary>
    public void SaveOnExit()
    {
        _songKeysStop.Cancel();
        _follow.Dispose();
        _phoneFolder.Dispose();
        _swap.Dispose();
        _games.Dispose();
        _artistWatch?.Dispose();
        _ducker?.Dispose();
        _systemNotifications?.Dispose();
        Profile.SaveNow();
        Player.Dispose();
        // Flushes the queued position write. Bounded: a backup holding the database must not hang the quit.
        Task.Run(_library.Dispose).Wait(TimeSpan.FromSeconds(2));
    }

    /// <summary>Immediate-eval player subscriptions.</summary>
    private void WirePlayerEvents()
    {
        Library.PlayTrackRequested += Player.PlayFromLibrary;
        Library.PlayListRequested += Player.PlayPlaylist;
        RadioLibrary.PlayTrackRequested += Player.PlayTrack;
        AudiobookLibrary.PlayTrackRequested += Player.PlayTrack;
        Queue.PlayTrackRequested = t => { Player.PlayTrack(t); return Player.CurrentTrack?.Id == t.Id; };

        Player.PlaySelectedTrackRequested += () =>
        {
            var pick = Library.SelectedTrack ?? (Library.Tracks.Count > 0 ? Library.Tracks[0] : null);
            Library.PlayTrackCommand.Execute(pick); // same list rules as a double-click
        };

        var backlog = new ScrobbleBacklog(System.IO.Path.Combine(NullWavePaths.DataDir, "scrobble-backlog.json"));
        Player.TrackScrobbleRequested += async (title, artist, playedAt) =>
        {
            if (!Settings.ScrobbleToLastFm) return;
            var track = new TrackInfo(title, artist);
            foreach (var scrobbler in _providerRegistry.GetAllActive(ProviderKind.Scrobble).OfType<IScrobbleProvider>().Where(s => s.IsConnected))
            {
                if (!await backlog.SendAsync(scrobbler, track, playedAt.ToUniversalTime()))
                    ToastService.Instance.Show(
                        string.Format(LocalizationService.Instance["Main_ScrobbleFailed"], title),
                        ToastType.Warning, scope: "scrobble");
            }
        };

        WirePlaybackEventsForPlugins();

        WireVoiceDucking();
        var awake = new KeepAwake();
        void UpdateAwake() => awake.Update(_prefsService.Current.KeepAwakeWhilePlaying, Player.State, screen: IsNowPlayingOpen && !_isWindowHidden);
        _nowPlayingChanged = UpdateAwake;
        Player.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(PlayerViewModel.State)) UpdateAwake(); };
        _prefsService.Changed += changed =>
        {
            if (changed.Contains(nameof(Preferences.KeepAwakeWhilePlaying))) Dispatcher.UIThread.Post(UpdateAwake);
            if (changed.Contains(nameof(Preferences.SkipPenaltyCap))) Dispatcher.UIThread.Post(() => Player.UpdateSkipPenaltyCap(Settings.SkipPenaltyCap));
        };

        Player.UpdateSkipPenaltyCap(Settings.SkipPenaltyCap);
        _playbackService.PlaybackFailed += OnRadioPlaybackFailed;
    }

    // Feeds PlaybackEventHub (IPluginHost.Events) from the player's CurrentTrack and State changes.
    private void WirePlaybackEventsForPlugins()
    {
        var hub = PlaybackEventHub.Shared;
        Track? current = null;
        var state = Player.State;

        Lyrics.SeekRequested += time =>
        {
            if (Player.TrackDuration > TimeSpan.Zero) Player.SeekTo((float)Math.Min(1, time / Player.TrackDuration));
        };
        Player.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(PlayerViewModel.AlbumArtPath))
            {
                WallpaperService.Instance.SetNowPlayingArt(Player.AlbumArtPath); // W1
                UpdateMusicAccent();                                              // W2
            }
            if (e.PropertyName == nameof(PlayerViewModel.CurrentTrack)) { Lyrics.SetTrack(Player.CurrentTrack); UpdateLevelEnvelope(); }
            if (e.PropertyName == nameof(PlayerViewModel.Position)) Lyrics.SetPosition(Player.TrackDuration * Player.Position);
            if (e.PropertyName == nameof(PlayerViewModel.State) && Player.State == PlaybackState.Stopped && _prefsService.Current.AccentFollowsMusic)
                RestoreSavedAccentIfStillStopped();
            // Changing tracks stops the old one first, after the new cover is already set.
            if (e.PropertyName == nameof(PlayerViewModel.State) && Player.State == PlaybackState.Playing)
                UpdateMusicAccent();
            if (e.PropertyName == nameof(PlayerViewModel.CurrentTrack) && !ReferenceEquals(Player.CurrentTrack, current))
            {
                if (current != null) hub.RaiseTrackFinished(current.ToInfo());
                current = Player.CurrentTrack;
                if (current != null)
                {
                    hub.RaiseTrackStarted(current.ToInfo());
                    if (HiddenBadges.IsAfterMidnight(DateTime.UtcNow.ToLocalTime()))
                    {
                        HiddenBadges.Unlock(_prefsService, HiddenBadges.NightOwl);
                        ThemeService.Instance.ShowMoon();
                    }
                    WallpaperService.Instance.OnTrackChanged();
                }
            }
            else if (e.PropertyName == nameof(PlayerViewModel.State) && Player.State != state)
            {
                var previous = state;
                state = Player.State;
                if (current == null) return;
                if (previous == PlaybackState.Playing && state == PlaybackState.Paused) hub.RaisePaused(current.ToInfo());
                else if (previous == PlaybackState.Paused && state == PlaybackState.Playing) hub.RaiseResumed(current.ToInfo());
            }
        };
    }

    /// <summary>Stops the power-state polling on exit.</summary>
    public void DisposePowerState() => _powerState.Dispose();

    /// <summary>On exit, asks the local AI app to unload the model it is holding. A failure is only logged.</summary>
    public async Task UnloadAIModelAsync()
    {
        try { await _localAI.UnloadCurrentModelAsync(); }
        catch (Exception ex) { Log.Warning(ex, "[MainViewModel] Failed to unload AI model on exit"); }
    }

    /// <summary>Shuts every plugin down.</summary>
    public Task ShutdownPluginsAsync() => _plugins.ShutdownAllAsync();

    private async Task InitializeDeferredServicesAsync()
    {
        var pluginLoadTask = Task.Run(() =>
        {
            // Uninstalled plugins are deleted before discovery, while none of their DLLs are loaded.
            PluginTrust.SweepUninstalled(NullWavePaths.PluginsDir);
            return _discoveredPlugins!.DiscoverAndLoadAsync(
                _pluginHosts.For,
                CancellationToken.None,
                manifest => _prefsService.Read(p => PluginEnabledState.Resolve(p, manifest.Id, manifest.EnabledByDefault)),
                (manifest, dir) => _prefsService.Read(p => PluginTrust.IsTrusted(p, manifest, dir)));
        });

        try
        {
            await HardwareDetector.GetCachedInfoAsync();
            StartupTimeline.Mark("Hardware detection complete");
        }
        catch (Exception ex)
        {
            NullActionLogger.Error(nameof(MainViewModel), ex, "Hardware detection failed");
        }

        try
        {
            var loadedPlugins = await pluginLoadTask;

            foreach (var (manifest, plugin) in loadedPlugins)
            {
                _plugins.Register(plugin, manifest);

                if (plugin is IProvider provider)
                    _providerRegistry.Register(provider);

                Log.Debug("[MainViewModel] Registered external plugin: {Name} v{Version}",
                    manifest.Name, manifest.Version);
            }

            await _plugins.InitializeAllAsync(plugin =>
                _pluginHosts.For(_plugins.GetManifest(plugin) ?? BuiltInPluginManifest.FromBuiltIn(plugin)));
            StartupTimeline.Mark("Plugins initialized");
            StartPluginDependentWork();
            Dispatcher.UIThread.Post(() => WallpaperService.Instance.ApplyFrom(_prefsService.Current)); // Auto: weather is available now

            foreach (var refused in _discoveredPlugins!.UsesBuiltInName)
                Dispatcher.UIThread.Post(() => ToastService.Instance.Show(
                    string.Format(LocalizationService.Instance["Plugin_Refused_BuiltInName"], refused.Name), ToastType.Warning, 10000));

            // New or modified plugins were not loaded: ask the user, one at a time, before they ever run.
            var failures = _discoveredPlugins!.Failures.ToList();
            Dispatcher.UIThread.Post(() => Settings.ShowPluginProblems(failures)); // shown while the prompts wait
            foreach (var (manifest, dir) in _discoveredPlugins!.NeedsApproval.ToList())
                await Dispatcher.UIThread.InvokeAsync(async () =>
                {
                    if (await PluginInstallFlow.ReviewAsync(_prefsService, _pluginRuntime!, manifest, dir))
                        Settings.ShowPluginProblems(_discoveredPlugins!.Failures);
                });
            StartupTimeline.LogSummary();
            _ = ResumeDownloadsAsync();
        }
        catch (Exception ex)
        {
            NullActionLogger.Error(nameof(MainViewModel), ex, "Deferred plugin initialization failed");
        }
    }

    private async Task RunStartupDiagnosticsAsync()
    {
        try
        {
            var diag = new StartupDiagnosticsService(_keyStore, _library);
            await diag.RunAsync();
        }
        catch (Exception ex) { NullActionLogger.Error(nameof(MainViewModel), ex, "Startup diagnostics failed"); }
    }
}