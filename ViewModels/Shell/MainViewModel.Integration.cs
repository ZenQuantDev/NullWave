using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using NullWave.Helpers;
using NullWave.Helpers.Diagnostics;
using NullWave.Helpers.Logging;
using NullWave.Plugins.Contracts;
using NullWave.Models;
using NullWave.Services;
using NullWave.Services.Integration;
using NullWave.Services.Plugins;
using NullWave.Services.Radio;
using NullWave.Services.Security;
using NullWave.Services.SmartSorting;
using NullWave.Services.FileSystem;
using Serilog;

namespace NullWave.ViewModels;

public partial class MainViewModel
{
    private readonly object _libraryChangesLock = new();
    private List<(Guid Id, Track? Kept)> _libraryChanges = new();

    // Merges and removals share one queue, so a merge always runs before the removal of the merged song. Changes that
    // arrive while the UI thread is busy are handled together, so removing many songs does not save a playlist per song.
    private void QueueLibraryChange(Guid id, Track? kept)
    {
        lock (_libraryChangesLock)
        {
            _libraryChanges.Add((id, kept));
            if (_libraryChanges.Count > 1) return; // already posted
        }
        Dispatcher.UIThread.Post(() =>
        {
            List<(Guid Id, Track? Kept)> changes;
            lock (_libraryChangesLock) { changes = _libraryChanges; _libraryChanges = new(); }

            // The playlists first: the player may be playing one of them, and a song gone from it can no longer be replaced.
            if (_playlists.ApplyLibraryChanges(changes)) Playlist.Refresh();
            foreach (var (id, kept) in changes) Player?.ForgetTrack(id, kept);
            foreach (var (id, kept) in changes) if (kept == null) Detail?.CloseIfShowing(id);
        });
    }

    private void InitializeCriticalServices()
    {
        _identity = new IdentityService(_keyStore);
        _prefsService = PreferencesService.Shared;
        ProxyCredentials.Initialize(_keyStore, _prefsService);
        // Old secrets move into the OS store when there is one (above and in KeyStoreService); otherwise say so.
        var secretWarning = _keyStore.IsProtectorMissing ? "Toast_KeyStoreUnreadable"
            : (_keyStore.HasUserKeys && _keyStore.UsesWeakerFallback) || ProxyCredentials.HasPassword(_prefsService.Current.ProxyUrl)
                || ProxyCredentials.HasPassword(_prefsService.Current.YtDlpGeoProxy) ? "Toast_WeakSecretStorage" : null;
        if (secretWarning != null)
            Avalonia.Threading.Dispatcher.UIThread.Post(() => ToastService.Instance.Show(
                LocalizationService.Instance[secretWarning], ToastType.Warning, 10000));
        ApplyLiveAudioSettings();
        _prefsService.Changed += changed =>
        {
            if (changed.Any(k => k.StartsWith("Equalizer", StringComparison.Ordinal) || k is nameof(Preferences.AudioOutputDevice) or nameof(Preferences.MonoAudio) or nameof(Preferences.LoudnessLeveling)))
                ApplyLiveAudioSettings();
            if (changed.Contains(nameof(Preferences.ShowSidebarFilters))) OnPropertyChanged(nameof(ShowSidebarFilters));
            if (changed.Contains(nameof(Preferences.ShowSidebarSources))) OnPropertyChanged(nameof(ShowSidebarSources));
            if (changed.Contains(nameof(Preferences.ShowSidebarFolders))) OnPropertyChanged(nameof(ShowSidebarFolders));
            if (changed.Contains(nameof(Preferences.ShowSidebarUnpinned))) OnPropertyChanged(nameof(ShowSidebarUnpinned));
            if (changed.Contains(nameof(Preferences.SidebarSectionOrder))) OnPropertyChanged(nameof(SidebarSectionOrder));
            if ((changed.Contains(nameof(Preferences.SidebarItemOrder)) && _prefsService.Current.SidebarItemOrder.Count == 0)
                || (changed.Contains(nameof(Preferences.NavOrder)) && _prefsService.Current.NavOrder.Count == 0)) ResetSidebarRows();
            if (changed.Contains(nameof(Preferences.SidebarCollapsed))) IsSidebarCollapsed = _prefsService.Current.SidebarCollapsed; // a settings file
            if (changed.Contains(nameof(Preferences.LyricsLargeText))) Lyrics?.ShowTextSize();
            if (changed.Contains(nameof(Preferences.SidebarCollapsedSections)))
            {
                OnPropertyChanged(nameof(IsFiltersFolded)); OnPropertyChanged(nameof(IsSourcesFolded));
                OnPropertyChanged(nameof(ShowFiltersBody)); OnPropertyChanged(nameof(ShowSourcesBody));
            }
            if (changed.Contains(nameof(Preferences.StreakReminder))) CheckStreakReminder();
            if (changed.Contains(nameof(Preferences.WallpaperPlaylistArt))) UpdatePageWallpaper();
            if (changed.Contains(nameof(Preferences.AccentFollowsMusic)))
            {
                if (_prefsService.Current.AccentFollowsMusic) UpdateMusicAccent(); else RestoreSavedAccent();
            }
        };
        WallpaperService.Instance.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(WallpaperService.SceneId) or nameof(WallpaperService.Style) or nameof(WallpaperService.MinimalTier) or nameof(WallpaperService.SceneReactive))
                UpdateLevelEnvelope();
        };
        _effectsTier = EffectsTierResolver.Shared;
        _effectsTier.PropertyChanged += OnEffectsTierPropertyChanged;

        WallpaperService.Instance.MinimalTier = ThemeService.Instance.MinimalTier = CurrentEffectsTier == EffectsTier.Minimal;
        WatchHighContrast();
        _isSidebarCollapsed = _prefsService.Current.SidebarCollapsed;
        ThemeService.Instance.PropertyChanged += OnThemeServicePropertyChanged;

        _secureDelete = new SecureDeleteService(_keyStore);
        _config = new ConfigService(_keyStore);
        _providerRegistry = new ProviderRegistry(_prefsService);
        _metadataLookup = new MetadataLookup(_providerRegistry);
        _metadata = new MetadataService(_config, _metadataLookup);
        _spotifyBridge = new SpotifyBridgeService(_config);

        var dbService = new DatabaseService(_prefsService);
        if (dbService.FromNewerVersion)
            Avalonia.Threading.Dispatcher.UIThread.Post(() => ToastService.Instance.Show(
                LocalizationService.Instance["Toast_LibraryFromNewerVersion"], ToastType.Warning, 20000));
        if (dbService.Recovery is { } recovery)
        {
            var key = recovery.FromBackup ? "Toast_LibraryRecovered" : "Toast_LibraryReset";
            Avalonia.Threading.Dispatcher.UIThread.Post(() => ToastService.Instance.Show(
                LocalizationService.Instance[key], ToastType.Warning, 20000));
        }
        _library = new LibraryService(dbService, _metadata, _prefsService);
        _library.LibraryChanged += OnLibraryChanged;
        _playlists = new PlaylistService(dbService, _library);

        var albumArtService = new AlbumArtService(_metadataLookup, () => _prefsService.Current.AutoFetchMetadata);
        _downloadQueue = new DownloadQueueStore(System.IO.Path.Combine(NullWavePaths.DataDir, "download-queue.json"));
        _downloadService = new DownloadService(_library, _prefsService, albumArtService, _downloadQueue);
        _follow = new FollowService(_downloadService, _library, _playlists, dbService, TimeProvider.System);
        _transitions = new TransitionService(dbService, _library);
        if (DevMode.ShowFutureFeatures) _artistWatch = new ArtistWatchService(dbService, _library, () => _metadataLookup.ReleaseSource, TimeProvider.System);
        _downloadService.UpdateConcurrencyLimit(_prefsService.Current.MaxConcurrentDownloads);
        _downloadService.UpdatePerSiteLimit(_prefsService.Current.MaxDownloadsPerSite);

        // Enabled Mood provider whatever its state: LocalAIService's healing ping is what brings it back.
        _localAI = new LocalAIService(() =>
            _providerRegistry.GetActive<IMoodProvider>(ProviderKind.Mood)
            ?? _providerRegistry.List(ProviderKind.Mood).OfType<IMoodProvider>().FirstOrDefault(p => p.IsEnabled));
        _enrichment = new LastFmEnrichmentService(_metadataLookup, _library, _localAI, _prefsService);
        _weatherService = new WeatherService(() => _providerRegistry.GetActive<IWeatherProvider>(ProviderKind.Weather));
        WallpaperService.Instance.WeatherCondition = async () => // W6: cached weather for Auto scenes; null without a provider or location
        {
            var p = _prefsService.Current;
            if (!_weatherService.IsConfigured || (p.Latitude == 0 && p.Longitude == 0)) return null;
            return (await _weatherService.GetWeatherAsync(p.Latitude, p.Longitude))?.Condition;
        };
        _moodPlaylist = new MoodPlaylistService(_weatherService, _localAI, _library);
        _powerState = new PowerStateService();

        _plugins = new PluginManager();
        _plugins.Register(new YtDlpDownloadProvider(_downloadService, _prefsService));

        _discoveredPlugins = new PluginDiscovery(NullWavePaths.PluginRoots);
        _downloadService.DownloadsAllowed = () =>
            _providerRegistry.GetActive(ProviderKind.Download) is not { IsEnabled: false };
        _radioHealer = new RadioStreamHealer(_library, _providerRegistry, _prefsService);

        _fileBrowserService = new FileBrowserService();

        _pluginHosts = new PluginHostFactory(_prefsService, _keyStore, _library);
        Settings = new SettingsViewModel(_keyStore, _secureDelete, _prefsService, _localAI, _plugins, _providerRegistry, _pluginHosts);
        WireGames(dbService);
        WireSync(dbService);
        Settings.DownloadQueuePausedChanged += paused => { if (paused) _downloadService.PauseQueue(); else _downloadService.ResumeQueue(); };
        Settings.PluginRuntime = _pluginRuntime = new PluginRuntime(_plugins, _providerRegistry, _discoveredPlugins, _pluginHosts,
            manifest => PluginEnabledState.Resolve(_prefsService.Current, manifest.Id, manifest.EnabledByDefault),
            (manifest, dir) => PluginTrust.IsTrusted(_prefsService.Current, manifest, dir));
        Settings.ListAudioOutputs = _playbackService.OutputDevices;
        Settings.ClearYtDlpCacheRequested += OnClearYtDlpCacheRequested;
        Settings.DevEffectsTierOverrideChanged += tier => _effectsTier.SetDevOverride(tier);
        Settings.EffectsTierPreferencesChanged += () =>
        {
            ApplyBatteryEffectsTier(_powerState.Current);
            _effectsTier.NotifyPreferencesChanged();
        };
        Settings.LanguageChangedRequested += OnLanguageChanged;
        _ = Settings.Store.CheckUpdatesIfDueAsync(); // does nothing unless the user switched update hints on

        StartupTimeline.Mark("Critical services ready");
    }

    private readonly HashSet<string> _activePlaylistImports = new();
    private DownloadQueueStore _downloadQueue = null!;

    // --- Extracted Singleton Event Handlers ---
    private void OnLibraryChanged(object? sender, EventArgs e)
    {
        Dispatcher.UIThread.Post(() =>
        {
            var timer = _libRefreshTimer;
            if (timer == null)
            {
                timer = _libRefreshTimer = new DispatcherTimer();
                timer.Tick += (_, _) =>
                {
                    timer.Stop();
                    Library?.Refresh();
                    RadioLibrary?.Refresh();
                    AudiobookLibrary?.Refresh();
                    ActiveCollections?.Refresh(); // here, so an import regroups once and not per track
                    OnPropertyChanged(nameof(ActiveTrackCount));
                    Settings.SetHasSongs(_library.GetAll().Count > 0);
                };
            }
            var wait = _libRefreshPace.Next(Environment.TickCount64);
            if (timer.IsEnabled) return; // it is coming; starting again would put it off for the whole import
            timer.Interval = TimeSpan.FromMilliseconds(wait);
            timer.Start();
        });
    }

    private void OnThemeServicePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ThemeService.Instance.SidebarWidthPx))
            Dispatcher.UIThread.Post(() => OnPropertyChanged(nameof(SidebarWidth)));
    }

    private void OnEffectsTierPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(EffectsTierResolver.Current)) return;
        Dispatcher.UIThread.Post(() =>
        {
            OnPropertyChanged(nameof(CurrentEffectsTier));
            OnPropertyChanged(nameof(CanAnimateSeekWave));
            WallpaperService.Instance.MinimalTier = ThemeService.Instance.MinimalTier = CurrentEffectsTier == EffectsTier.Minimal;
        });
    }

    private void InitializeChildViewModels()
    {
        Input = new TrackInputViewModel(_library, _metadata, _urlParser, _downloadService, _spotifyBridge, Settings, new AlbumArtService(_metadataLookup, () => _prefsService.Current.AutoFetchMetadata));

        DownloadManager = new DownloadManagerViewModel();
        DownloadManager.AttachService(_downloadService, _downloadQueue);
        DownloadManager.Retry = f => f.IsPlaylist ? ImportPlaylistAsync(f.Url, f.MixLimit) : _downloadService.RetryAsync(f);

        Library = new LibraryViewModel(_library, _localAI, _prefsService, _identity);
        Library.IsAiPromptEnabled = true;
        Library.ExcludedMediaTypes.Add(MediaType.Radio);
        Library.ExcludedMediaTypes.Add(MediaType.Audiobook);
        Library.Refresh();
        Library.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(LibraryViewModel.IsCollectionView)) OnPropertyChanged(nameof(HasTrackSort)); };
        Albums = new CollectionsViewModel(true, _library, OpenCollection, _metadataLookup, ConfirmAlbumsAsync);
        Artists = new CollectionsViewModel(false, _library, OpenCollection);
        WireArtistWatch();
        foreach (var page in new[] { Albums, Artists })
        {
            page.Review = ReviewMislabelledAsync;
            page.TracksChanged = () => Library.Refresh();
        }
        
        RadioLibrary = new LibraryViewModel(_library, _localAI, _prefsService, _identity) { MediaTypeFilter = MediaType.Radio };
        AudiobookLibrary = new LibraryViewModel(_library, _localAI, _prefsService, _identity) { MediaTypeFilter = MediaType.Audiobook };
        foreach (var page in new System.ComponentModel.INotifyPropertyChanged[] { Library, RadioLibrary, AudiobookLibrary, Albums, Artists })
            page.PropertyChanged += OnPageSortChanged;
        
        Library.BulkAddToPlaylistRequested += tracks => _ = AddTracksToPlaylistAsync(tracks);
        RadioLibrary.BulkAddToPlaylistRequested += tracks => _ = AddTracksToPlaylistAsync(tracks);
        AudiobookLibrary.BulkAddToPlaylistRequested += tracks => _ = AddTracksToPlaylistAsync(tracks);

        _aiPlaylistsFolder = _playlists.GetAllFolders().FirstOrDefault(f => f.Name == "AI Playlists") ?? _playlists.CreateFolder("AI Playlists");
        Library.AiPlaylistRequested += OnAiPlaylistRequested;

        // FIX: Moved SmartPlaylistService creation up here so it can be passed to PlaylistViewModel
        var smartPlaylistService = new SmartPlaylistService(_library, TimeProvider.System, _library.CountPlays);

        Playlist = new PlaylistViewModel(_playlists, smartPlaylistService);
        Playlist.PropertyChanged += OnPageSortChanged;
        Playlist.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(PlaylistViewModel.ActivePlaylistId))
            {
                OnPropertyChanged(nameof(SidebarActivePlaylistId));
                UpdatePageWallpaper();
            }
        };

        // A track removed from the library leaves every playlist too; Undo puts it back.
        foreach (var libraryVm in new[] { Library, RadioLibrary, AudiobookLibrary })
        {
            libraryVm.GetPlaylistMemberships = _playlists.GetPlaces;
            libraryVm.RestorePlaylistMemberships = items => { _playlists.RestoreTracks(items); Playlist.Refresh(); };
        }
        _library.TrackMerged += (oldId, kept) => QueueLibraryChange(oldId, kept);
        _library.TrackRemovedFromLibrary += (_, id) => _downloadService.CancelTrack(id.ToString());
        _library.TrackRemovedFromLibrary += (_, id) => QueueLibraryChange(id, null);
        _playlists.TrackTakenOut += (list, id) => Player?.ForgetTrackFrom(list, id);
        _playlists.TrackPutIn += (list, track) => Player?.AddedToList(list, track);
        Playlist.RequestCreatePlaylistName = async () =>
        {
            var dialog = new Views.Dialogs.CreatePlaylistDialog();
            return await DialogService.Instance.ShowDialogAsync<string?>(dialog);
        };

        Playlist.RequestPlaylistLink = () => DialogService.Instance.ShowDialogAsync<string?>(Views.Dialogs.CreatePlaylistDialog.ForLink());
        _follow.FailedForLong += playlist => ToastService.Instance.Show(string.Format(LocalizationService.Instance["Follow_FailedLong"], playlist.Name), ToastType.Warning, important: true);
        _follow.SongAdded += track =>
        {
            if (_metadataLookup.IsAvailable) _enrichment.EnrichAsync(track);
            Library.Refresh();
        };
        Playlist.AttachFollow(_follow);

        Playlist.RequestCreateFolderName = async () =>
        {
            var dialog = new Views.Dialogs.CreateFolderDialog();
            return await DialogService.Instance.ShowDialogAsync<string?>(dialog);
        };
        _swap = new SongFileSwap(_library);
        _phoneFolder = new PhoneFolderSync(_library, _playlists, _export, _prefsService, OnPhoneFolderDone);
        Export = new ExportViewModel(_library, _export, _playlists, _prefsService) { PhoneSync = _phoneFolder };
        Detail = new TrackDetailViewModel(_library, _metadataLookup, _identity, _prefsService);
        Import = new ImportViewModel(_library, _metadata, _prefsService);
        Settings.ImportExistingLibraryRequested += () => Import.ImportFolderCommand.Execute(null);
        Settings.ClearSongHistoryRequested += () =>
        {
            var cleared = _library.ClearPlays();
            Nav.RefreshPlaylistLists(); // "A month ago" comes from the history
            ToastService.Instance.Show(LocalizationService.Instance[cleared ? "Toast_History_Cleared" : "Toast_History_ClearFailed"], cleared ? ToastType.Success : ToastType.Error);
        };
        Settings.OpenPageRequested += page => { Settings.CurrentSettingsPage = page; OpenSettings(); };
        Hints.OpenHelp = () => { Settings.CurrentSettingsPage = "Help"; OpenSettings(); };
        
        Player = new PlayerViewModel(_playbackService, _downloadService, _library, Settings, _metadata) { Transitions = _transitions };
        Playlist.AttachTransitions(_transitions);

        FileBrowser = new FileBrowserViewModel(_fileBrowserService, _library, _prefsService, Import);
        FileBrowser.PlayTrackRequested += track => Player.PlayTrack(track);

        Profile = new UserProfileViewModel(_library, _prefsService, _identity, _metadataLookup) { Recap = new RecapViewModel(_library, _playlists, TimeProvider.System) };
        Profile.Recap.PlaylistMade += playlist =>
        {
            Playlist.Refresh();
            Nav.RefreshPlaylistLists();
            ToastService.Instance.Show(string.Format(LocalizationService.Instance["Queue_Save_Done"], playlist.Name, playlist.Tracks.Count), ToastType.Success, scope: "playlist");
        };
        Settings.Devices.ProfileProvider = Profile.BuildSharePayload;
        Settings.Devices.RunCommand = command => Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(() =>
        {
            switch (command)
            {
                case "play" when !Player.IsPlaying: case "pause" when Player.IsPlaying: Player.PlayPauseCommand.Execute(null); break;
                case "next": Player.NextTrackCommand.Execute(null); break;
                case "previous": Player.PreviousTrackCommand.Execute(null); break;
            }
            return true;
        }).GetTask();
        WireDevices();
        Profile.Devices = Settings.Devices;
        Settings.Devices.StartIfReachable();
        Queue = new QueueViewModel(_library);
        Lyrics = new LyricsViewModel(new LyricsService(_providerRegistry, NullWavePaths.LyricsCacheDir));

        ToastService.Instance.IsTypeEnabled = t => t switch
        {
            ToastType.Info => _prefsService.Current.ShowInfoToasts,
            ToastType.Success => _prefsService.Current.ShowSuccessToasts,
            ToastType.Warning => _prefsService.Current.ShowWarningToasts,
            _ => true
        };
        WireSystemNotifications();

        Nav = new NavigationViewModel(
            _prefsService, _playlists, smartPlaylistService,
            () => NavigateLibraryCommand, 
            () => NavigatePlaylistsCommand, 
            () => NavigateRadioCommand, 
            () => NavigateAlbumsCommand,
            () => NavigateArtistsCommand,
            () => NavigateAudiobooksCommand,
            () => NavigateToFileBrowserCommand,
            navigateToPlaylist: playlistId =>
            {
                CurrentPage = "Playlists";
                Playlist.SelectById(playlistId);
                Nav.SetPlaylistActive(playlistId);
                LogNav($"PinnedPlaylist:{playlistId}");
            },
            navigateToSmartPlaylist: smartId =>
            {
                CurrentPage = "Playlists";
                Playlist.SelectSmartPlaylist(smartId);
                LogNav($"SmartPlaylist:{smartId}");
            },
            applySearch: query =>
            {
                NavigateLibraryCommand.Execute(null);
                GlobalSearchQuery = query;
            });

        var oldAiPlaylists = _playlists.GetAll().Where(p => p.Name.StartsWith("AI: ", StringComparison.OrdinalIgnoreCase)).ToList();
        if (oldAiPlaylists.Count > 0)
        {
            foreach (var pl in oldAiPlaylists)
            {
                var q = pl.Name.Substring(4).Trim();
                if (string.IsNullOrWhiteSpace(q)) continue;
                var humanName = GenerateHumanPlaylistName(q);
                if (!_playlists.NameExists(humanName) || pl.Name == humanName)
                {
                    _playlists.Rename(pl.Id, humanName);
                }
                else
                {
                    _playlists.Rename(pl.Id, _playlists.FreeName($"{humanName} (Migrated)"));
                }
            }
            Playlist.Refresh();
            Nav.Rebuild();
        }

        // Register providers with the new registry
        foreach (var plugin in _plugins.Plugins.OfType<IProvider>())
            _providerRegistry.Register(plugin);
    }

    // The Last.fm account flow in Settings → API Keys talks to the bundled Last.fm plugin by id.
    private IScrobbleProvider? LastFmScrobbler =>
        _providerRegistry.Get("lastfm") is IScrobbleProvider { IsEnabled: true, State: PluginState.Available } s ? s : null;

    /// <summary>W14: shows the open playlist's cover as the wallpaper (option off by default); other pages get the chosen wallpaper back.</summary>
    internal void UpdatePageWallpaper() => WallpaperService.Instance.SetPageArt(WallpaperRules.PageArt(
        _prefsService.Current.WallpaperPlaylistArt, CurrentPage, Playlist?.CurrentSmartPlaylistId != null, Playlist?.SelectedPlaylist?.ArtPath));

    private System.Threading.CancellationTokenSource? _envelopeCts;
    private string? _envelopePath;

    /// <summary>W13: when scenes react to music, analyses the playing file in the background and gives the scenes its level at the playing position.</summary>
    internal void UpdateLevelEnvelope()
    {
        var wallpaper = WallpaperService.Instance;
        // Only while the shown scene can use the level: ffmpeg decodes the whole file, which is wasted work otherwise.
        var path = wallpaper.WantsLevel ? Player.CurrentTrack?.FilePath : null;
        if (path != null && path == _envelopePath && _envelopeCts is { IsCancellationRequested: false }) return;   // already analysed or being analysed
        _envelopeCts?.Cancel();
        _envelopePath = null;
        wallpaper.LevelProvider = null;
        if (string.IsNullOrEmpty(path)) return;
        _envelopePath = path;
        var cts = _envelopeCts = new System.Threading.CancellationTokenSource();
        _ = Task.Run(async () =>
        {
            var envelope = await LevelEnvelope.ComputeAsync(path, cts.Token);
            if (envelope == null) return;
            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                if (cts.IsCancellationRequested) return;
                wallpaper.LevelProvider = () => Player.State == PlaybackState.Playing
                    ? envelope.At(Player.Position * Player.TrackDuration.TotalSeconds) : null;
            });
        });
    }

    private int _musicAccentGeneration;

    /// <summary>W2: tint the accent with the cover's main colour. Never saved: the chosen accent returns on stop or when
    /// the option is turned off. A grey cover (no clear colour) also brings back the saved accent.</summary>
    private void UpdateMusicAccent()
    {
        if (!_prefsService.Current.AccentFollowsMusic) return;
        var art = Player.AlbumArtPath;
        var generation = ++_musicAccentGeneration;
        if (string.IsNullOrEmpty(art) || !System.IO.File.Exists(art)) return; // keep the last tint, like the album-art background
        _ = Task.Run(() =>
        {
            var color = WallpaperService.SamplePixels(art) is { } px ? WallpaperRules.DominantColor(px) : null;
            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                if (generation != _musicAccentGeneration || !_prefsService.Current.AccentFollowsMusic) return;
                if (color is not { } c) { RestoreSavedAccent(); return; }
                var hex = $"#{c.R:X2}{c.G:X2}{c.B:X2}";
                ThemeService.Instance.ApplyAccent(new ThemeService.AccentDef("music:" + hex, hex, hex));
            });
        });
    }

    /// <summary>A change of track passes through Stopped; restoring at once flashed the saved accent between covers.</summary>
    private void RestoreSavedAccentIfStillStopped() => Avalonia.Threading.DispatcherTimer.RunOnce(() =>
    {
        if (Player.State == PlaybackState.Stopped && _prefsService.Current.AccentFollowsMusic) RestoreSavedAccent();
    }, TimeSpan.FromMilliseconds(1500)); // a crossfade's new track reports Playing later than a plain skip does

    private void RestoreSavedAccent()
    {
        _musicAccentGeneration++; // drops a sample still in flight
        ThemeService.Instance.ApplyAccent(_prefsService.Current.AccentColor);
    }

    /// <summary>W5: hide the wallpaper while the OS asks for high contrast, and follow it when it changes.</summary>
    private static void WatchHighContrast()
    {
        var platform = Avalonia.Application.Current?.PlatformSettings;
        if (platform == null) return;
        void Read() => WallpaperService.Instance.HighContrast =
            platform.GetColorValues().ContrastPreference == Avalonia.Platform.ColorContrastPreference.High;
        Read();
        platform.ColorValuesChanged += (_, _) => Avalonia.Threading.Dispatcher.UIThread.Post(Read);
        if (Avalonia.Application.Current is { } app) // W7: light/dark changes the readable scrim
            app.ActualThemeVariantChanged += (_, _) => WallpaperService.Instance.RefreshReadability();
    }

    /// <summary>Equalizer and output device apply while playing; the engine keeps them for when it starts.</summary>
    private void ApplyLiveAudioSettings()
    {
        var p = _prefsService.Current;
        _playbackService.ApplyEqualizer(p.EqualizerEnabled, p.EqualizerPreamp,
             AudioSettings.BandsFor(p.EqualizerPreset, p.EqualizerBands));
        _playbackService.SetOutputDevice(p.AudioOutputDevice);
        _playbackService.SetMono(p.MonoAudio);
        _playbackService.TrackGainDb = p.LoudnessLeveling ? _loudness.TryGetGain : null;
        StartLoudnessScan(p.LoudnessLeveling);
    }

    private DispatcherTimer? _streakReminderTimer;

    /// <summary>Opt-in, in-app only: one message per streak day when the streak is alive and nothing valid was heard today.</summary>
    private void StartStreakReminder()
    {
        _streakReminderTimer ??= new DispatcherTimer { Interval = TimeSpan.FromMinutes(15) };
        _streakReminderTimer.Tick -= OnStreakReminderTick;
        _streakReminderTimer.Tick += OnStreakReminderTick;
        _streakReminderTimer.Start();
        CheckStreakReminder();
    }

    private NativeToastQueue? _systemNotifications;

    private void WireSystemNotifications()
    {
        // A click on a message brings the window back.
        Action show = () => Dispatcher.UIThread.Post(() =>
        {
            if (Avalonia.Application.Current?.ApplicationLifetime is Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime { MainWindow: Views.MainWindow window })
                window.ShowFromTray();
        });
        INativeToastSink? sink = OperatingSystem.IsWindows() ? new WindowsToastSink() : OperatingSystem.IsLinux() ? new LinuxToastSink(clicked: show) : null;
        if (!DevMode.ShowFutureFeatures || sink == null) return;
        // A refused message was allowed already, so it passes the switches with High.
        _systemNotifications = new NativeToastQueue(sink, TimeProvider.System, SystemSummary,
            (title, text) => ToastService.Instance.Show(text, ToastType.Info, title: title, priority: ToastPriority.High));
        WindowsToastSink.Clicked = show;
        ToastService.Instance.Native = _systemNotifications.Offer;
        ToastService.Instance.NativeEnabled = () => _prefsService.Current.SystemNotifications;
        ToastService.Instance.AppFocused = () =>
            Avalonia.Application.Current?.ApplicationLifetime is not Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime desktop
            || desktop.Windows.Any(w => w.IsActive);
    }

    /// <summary>"4 finished, 1 failed", without a part that is zero.</summary>
    internal static string SystemSummary(int finished, int failed) => string.Join(", ",
        new[] { ("Toast_Native_Summary", finished), ("Toast_Native_Failed", failed) }.Where(p => p.Item2 > 0)
            .Select(p => string.Format(LocalizationService.Instance[p.Item1], p.Item2)));

    private void OnStreakReminderTick(object? sender, EventArgs e) => CheckStreakReminder();

    private void CheckStreakReminder()
    {
        var p = _prefsService.Current;
        if (!p.StreakReminder || !p.ListeningStreakEnabled || _library == null) return;
        _ = Task.Run(() =>
        {
            var streak = _library.GetListeningStreak();
            if (!StreakReminder.ShouldRemind(streak, DateTime.UtcNow, TimeZoneInfo.Local, p.StreakReminderLastDay, out var day)) return;
            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                _prefsService.Update(x => x.StreakReminderLastDay = day);
                ToastService.Instance.Show(string.Format(LocalizationService.Instance["Toast_StreakReminder"], streak.Current), ToastType.Info, 12000, important: true);
            });
        });
    }

    private readonly LoudnessScanner _loudness = new();

    /// <summary>Measures the loudness of library files that were not scanned yet (not on battery). One run at a time.</summary>
    private void StartLoudnessScan(bool on)
    {
        if (!on || _library == null || PowerStateService.ReadPowerState() == PowerState.Battery) return;
        var paths = _library.GetAll().Where(t => !string.IsNullOrEmpty(t.FilePath)).Select(t => t.FilePath!).ToList();
        _ = Task.Run(() => _loudness.ScanAsync(paths));
    }

    private readonly CancellationTokenSource _songKeysStop = new();
    private PhoneFolderSync _phoneFolder = null!;
    private (bool Missing, int Waiting, bool Failed) _phoneTold; // each is said once, until it is over

    private void OnPhoneFolderDone(PhoneSyncResult r)
    {
        var (l, told) = (LocalizationService.Instance, _phoneTold);
        _phoneTold = (r.FolderMissing, r.FolderMissing ? told.Waiting : r.Waiting.Count, r.Failed > 0);
        if (r.FolderMissing && !told.Missing) ToastService.Instance.Show(l["Phone_FolderMissing"], ToastType.Warning, 8000, scope: "phone-folder");
        if (r.Failed > 0 && !told.Failed) ToastService.Instance.Show(string.Format(l["Phone_Auto_Failed"], r.Failed), ToastType.Warning, 8000, scope: "phone-folder", important: true);
        if (r.Waiting.Count > 0 && r.Waiting.Count != told.Waiting)
            ToastService.Instance.Show(string.Format(l["Phone_Waiting"], r.Waiting.Count), ToastType.Warning, 15000, actionText: l["Phone_Waiting_Show"], actionCallback: () => _ = AskPhoneRemovalAsync(r.Waiting), scope: "phone-waiting", important: true);
    }

    private async Task AskPhoneRemovalAsync(IReadOnlyList<string> waiting)
    {
        var l = LocalizationService.Instance;
        var names = string.Join('\n', waiting.Take(15)) + (waiting.Count > 15 ? "\n…" : "");
        try
        {
            if (await DialogService.Instance.ShowDialogAsync<bool>(new Views.ConfirmDialog(l["Phone_Title"], string.Format(l["Phone_Waiting"], waiting.Count) + "\n\n" + names, holdToConfirm: true)))
            {
                _phoneTold.Waiting = 0; // what is left is another question, even when it is as many
                await _phoneFolder.RunNowAsync(PhoneRemoval.All, only: waiting);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { ErrorReporter.Report(ex, l["Phone_Failed"], "phone-export"); }
    }

    private FollowService _follow = null!;
    private TransitionService _transitions = null!;

    /// <summary>Gives songs without a lasting key one, slowly and not on battery. What is left waits for the next start.</summary>
    private void StartSongKeys() => _ = Task.Run(async () =>
    {
        try
        {
            if (PowerStateService.ReadPowerState() == PowerState.Battery) return;
            if (!await ProcessRunner.CheckExistsAsync("ffmpeg", ["-version"])) { Log.Information("[SongKeys] FFmpeg is missing, no keys made"); return; }
            var saved = await SongKeys.FillAsync(_library, async (file, ct) =>
            {
                await Task.Delay(200, ct);
                if (PowerStateService.ReadPowerState() == PowerState.Battery) throw new OperationCanceledException();
                return await SongKeys.HashAudioAsync(file, ct);
            }, _songKeysStop.Token);
            if (saved > 0) Log.Information("[SongKeys] {Count} songs got a key", saved);
        }
        catch (Exception ex) { Log.Warning(ex, "[SongKeys] stopped"); }
    });

    private void WireCoreEvents()
    {
        // Favorites, Recently Added and the source filters narrow the track list: from another page (Playlists, Radio...) they showed nothing.
        Library.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(Library.CurrentView) or nameof(Library.ActiveSourceFilter) && CurrentPage != "Library"
                && (Library.IsFavoritesView || Library.IsRecentView || Library.ActiveSourceFilter != null))
                CurrentPage = "Library";
        };
        Profile.TagClickedRequested += tag =>
        {
            GlobalSearchQuery = "tag:" + tag;
            CurrentPage = "Library";
            if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime lt)
                foreach (var w in lt.Windows.OfType<Views.Windows.ProfileWindow>().ToList()) w.Close(); // Close() edits lt.Windows
        };
        Profile.PlayTrackByIdRequested += id =>
        {
            var t = _library.GetAll().FirstOrDefault(t => t.Id == id);
            if (t != null && Player != null) Player.PlayTrack(t);
        };

        Playlist.TrackDetailRequested += track => Detail.OpenFor(track);

        // The right side shows one panel at a time: opening Details, Queue or Lyrics closes the other two.
        void OnPanel(System.ComponentModel.INotifyPropertyChanged panel, Func<bool> isOpen)
        {
            panel.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName != "IsOpen") return;
                OnPropertyChanged(nameof(ActiveRightPanelWidth));
                if (!isOpen()) return;
                if (!ReferenceEquals(panel, Detail)) Detail.IsOpen = false;
                if (!ReferenceEquals(panel, Queue)) Queue.IsOpen = false;
                if (!ReferenceEquals(panel, Lyrics)) Lyrics.IsOpen = false;
            };
        }
        OnPanel(Detail, () => Detail.IsOpen);
        OnPanel(Queue, () => Queue.IsOpen);
        OnPanel(Lyrics, () => Lyrics.IsOpen);

        Playlist.PinRequested += p => Nav.PinPlaylist(p.Id, p.Name);
        Playlist.UnpinRequested += p => Nav.UnpinPlaylist(p.Id);
        Playlist.PlayAllRequested += playlist => { if (playlist?.Tracks.Count > 0 && Player != null) Player.PlayPlaylist(playlist); };
        Playlist.PlaylistsChanged += () => Nav.Rebuild();
        Playlist.OpenPlaylistGone += () => { if (CurrentPage == "Playlists") NavigateLibraryCommand.Execute(null); };
        Playlist.AttachNavigation(Nav);
        
        Playlist.BulkQueueRequested += tracks => 
        { 
            if (tracks == null) return;
            int count = 0;
            foreach (var t in tracks) 
            {
                _library.AddToQueue(t.Id); 
                count++;
            }
            if (count > 0) ToastService.Instance.Show(
                string.Format(LocalizationService.Instance["Main_AddedQueueFormat"], count),
                ToastType.Info, durationMs: 2500, scope: "queue-add");
        };

        Import.ImportCompleted += () => Library.Refresh();
        Input.TrackMetadataUpdated += Library.Refresh;

        Settings.SeedLibraryRequested += count =>
        {
            for (int i = 0; i < count; i++)
            {
                _library.Add(new Track
                {
                    Id = Guid.NewGuid(),
                    Title = $"Dev Seed {i + 1:D3}",
                    Artist = "DevSeeder",
                    Source = TrackSource.Local,
                    FilePath = null,
                    DateAdded = DateTime.UtcNow,
                    Tags = new List<string> { "dev-seed" },
                    MediaType = MediaType.Music
                });
            }
            ToastService.Instance.Show($"Seeded {count} synthetic tracks (tag: dev-seed).", ToastType.Success);
        };

        Settings.RemoveSeededRequested += () =>
        {
            var ids = _library.GetAll().Where(t => t.Tags != null && t.Tags.Contains("dev-seed")).Select(t => t.Id).ToList();
            _library.Remove(ids);
            ToastService.Instance.Show($"Removed {ids.Count} seeded tracks.", ToastType.Success);
        };
    }

    private void WireIntegrationEvents()
    {
        var pluginImport = new PluginImportService(_providerRegistry, _library, _playlists);
        Input.PluginTakesLink = async url => await pluginImport.FindProviderAsync(url) != null;
        Input.PluginImportRequested += async url =>
        {
            ToastService.Instance.Show(LocalizationService.Instance["Main_PluginImport_Started"], ToastType.Info);
            var result = await pluginImport.ImportAsync(url);
            Dispatcher.UIThread.Post(() => Library.Refresh());
            if (result == null) ToastService.Instance.Show(LocalizationService.Instance["Main_PluginImport_Failed"], ToastType.Warning);
            else ImportTally.Show(result.PlaylistName, result.Added, result.AlreadyHad, result.Missing);
        };
        Input.PluginInstallRequested += async id =>
        {
            Settings.CurrentSettingsPage = "Integrations";
            OpenSettings();
            var install = Settings.Store.InstallByIdAsync(id); // starts loading the list, so opening the tab does not load it a second time
            Settings.Hub.Tab = "Store";
            await install;
        };
        Input.PlaylistImportRequested += async (playlistUrl, mixCount) => await ImportPlaylistAsync(playlistUrl, mixCount);

        Input.RadioSiteRequested += async (stationName, channels) =>
        {
            var chosen = await DialogService.Instance.ShowDialogAsync<List<RadioChannel>>(new Views.Dialogs.RadioMoodDialog(channels));
            if (chosen == null || chosen.Count == 0) return;

            // Snapshot existing radio URLs to skip duplicates
            var existing = new HashSet<string>(
                _library.GetAll()
                    .Where(t => t.MediaType == MediaType.Radio && !string.IsNullOrEmpty(t.Url))
                    .Select(t => t.Url!),
                StringComparer.OrdinalIgnoreCase);

            // Resolve all channels in parallel instead of one-by-one
            var resolved = await Task.WhenAll(chosen.Select(async channel =>
            {
                var s = channel.StreamUrl;
                if (string.IsNullOrWhiteSpace(s))
                    s = await RadioBrowserProvider.ResolveStreamAsync($"{stationName} {channel.Name}");
                return (Channel: channel, Stream: s);
            }));

            int added = 0;
            foreach (var (channel, stream) in resolved)
            {
                if (string.IsNullOrWhiteSpace(stream))
                {
                    ToastService.Instance.Show(string.Format(LocalizationService.Instance["Radio_Resolved_Failed"], channel.Name), ToastType.Warning);
                    continue;
                }
                // Skip if this stream URL is already in the library
                if (!existing.Add(stream)) continue;

                _library.Add(new Track { Title = $"{stationName} - {channel.Name}", Artist = stationName, Url = stream, Source = TrackSource.Unknown, MediaType = MediaType.Radio });
                added++;
            }

            Library.Refresh(); RadioLibrary.Refresh();
            if (added > 0) ToastService.Instance.Show(string.Format(LocalizationService.Instance["Radio_StationAdded"], added), ToastType.Success);
        };

        Input.RadioCatalogRequested += async () =>
        {
            // Every radio plugin that is on, also one that could not reach its server when NullWave started. The large Radio Browser directory comes last, so stations of a plugin the user installed are not buried under it.
            var radioProviders = _providerRegistry.List(ProviderKind.Radio).Where(p => p.IsEnabled).OfType<IRadioProvider>()
                .OrderBy(p => p.Descriptor.Id == RadioStreamHealer.DirectoryId).ThenBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ToList();

            // Live check against the library: match by the station tag OR by stream URL.
            // URL matching also covers stations added before tags existed, and curated stations.
            bool IsAlreadyAdded(RadioStationInfo info, IRadioProvider? provider)
            {
                var tag = RadioStreamHealer.StationTag(provider, info.Id);
                var url = info.StreamUrl?.Trim();
                return _library.GetAll().Any(t =>
                    t.MediaType == MediaType.Radio &&
                    ((tag != null && (t.Tags?.Contains(tag) ?? false)) ||
                     (!string.IsNullOrWhiteSpace(url) &&
                      string.Equals(t.Url?.Trim(), url, StringComparison.OrdinalIgnoreCase))));
            }

            var dialog = new Views.Dialogs.RadioCatalogDialog(radioProviders, (stationInfo, provider) =>
            {
                var track = new Track
                {
                    Title = stationInfo.Name,
                    Artist = stationInfo.Genre ?? "Radio",
                    Url = stationInfo.StreamUrl,
                    Source = TrackSource.Unknown,
                    MediaType = MediaType.Radio,
                    Tags = RadioStreamHealer.StationTag(provider, stationInfo.Id) is { } stationTag ? [stationTag] : []
                };

                if (_library.IsDuplicate(track)) return false;

                _library.Add(track);
                Dispatcher.UIThread.Post(() => { Library.Refresh(); RadioLibrary.Refresh(); });
                return true;
            }, IsAlreadyAdded, stationInfo => Dispatcher.UIThread.Post(() => Player.PlayTrack(new Track
            {
                Title = stationInfo.Name,
                Artist = stationInfo.Genre ?? "Radio",
                Url = stationInfo.StreamUrl,
                Source = TrackSource.Unknown,
                MediaType = MediaType.Radio
            })));

            await DialogService.Instance.ShowDialogAsync<object?>(dialog);
        };

        Input.TrackAdded += () =>
        {
            var track = _library.GetAll().LastOrDefault();
            if (track == null) return;
            if (track.MediaType != MediaType.Radio && _metadataLookup.IsAvailable) _enrichment.EnrichAsync(track);
            Dispatcher.UIThread.Post(() => Library.Refresh());
        };

        _downloadService.DownloadCompleted += OnDownloadCompleted;
        _downloadService.DownloadFailed += OnDownloadFailed;
        _downloadService.PlaylistBatchStarted += OnPlaylistBatchStarted;
        _downloadService.PlaylistBatchProgress += OnPlaylistBatchProgress;
        _downloadService.PlaylistBatchCompleted += OnPlaylistBatchCompleted;
        _downloadService.PlaylistTrackStarted += OnPlaylistTrackStarted;

        Settings.LastFmConnectRequested += async () =>
        {
            if (LastFmScrobbler is not { } scrobbler) { Settings.ReportLastFmAuthFailed(LocalizationService.Instance["Settings_LastFm_NeedKey"]); return; }
            var start = await ProviderCaller.CallAsync(scrobbler, scrobbler.BeginConnectAsync);
            if (start == null) { Settings.ReportLastFmAuthFailed(LocalizationService.Instance["Settings_LastFm_NoAnswer"]); return; }

            ShellHelper.OpenUrl(start.AuthorizeUrl);
            Settings.ReportLastFmAwaitingAuth();
            _pendingScrobbleState = start.State;
        };

        Settings.LastFmConfirmAuthRequested += async () =>
        {
            if (LastFmScrobbler is not { } scrobbler || string.IsNullOrEmpty(_pendingScrobbleState)) { Settings.ReportLastFmAuthFailed(LocalizationService.Instance["Settings_LastFm_ConnectFirst"]); return; }
            var state = _pendingScrobbleState;
            var result = await ProviderCaller.CallAsync(scrobbler, t => scrobbler.CompleteConnectAsync(state, t),
                fallback: new ScrobbleConnectResult(false, Error: "Last.fm is temporarily unavailable"));
            if (!result.Success) { Settings.ReportLastFmAuthFailed(result.Error ?? LocalizationService.Instance["Settings_LastFm_ApproveFirst"]); return; }

            _pendingScrobbleState = null;
            Settings.ReportLastFmConnected(result.AccountName ?? "");
        };

        Settings.LastFmDisconnectRequested += async () =>
        {
            if (LastFmScrobbler is { } scrobbler
                && !await ProviderCaller.CallAsync(scrobbler, async t => { await scrobbler.DisconnectAsync(t); return true; }, fallback: false))
            {
                ToastService.Instance.Show(LocalizationService.Instance["Settings_Keys_RemoveFailed"], ToastType.Error, 10000); // the saved login is still there
                return;
            }
            Settings.ReportLastFmDisconnected();
        };

        Settings.GenerateMoodPlaylistRequested += () => _ = RunMoodPlaylistAsync(forceRefresh: true);
        Settings.GenerateTagMoodPlaylistRequested += () => _ = RunMoodPlaylistAsync(forceRefresh: true, forceTags: true);
        Settings.RefreshWeatherRequested += () => _ = RunMoodPlaylistAsync(forceRefresh: true);
        Settings.PreviewRadioHealRequested += PreviewRadioHealAsync;
        Settings.RepairRadioHealRequested += RepairRadioHealAsync;

        Settings.ExportUntaggedTracksRequested += async () =>
        {
            var untagged = _library.GetAll().Where(t => t.Tags == null || t.Tags.Count == 0).ToList();
            if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop && desktop.MainWindow != null)
                await Settings.ReportExportReadyAsync(untagged, desktop.MainWindow);
        };

        Settings.ImportAiTagsRequested += async () =>
        {
            var path = await DialogService.Instance.PickFileAsync(
                LocalizationService.Instance["Picker_AiTags"],
                "*.json", "*.txt", "*.md"
            );
            if (string.IsNullOrEmpty(path)) { Settings.ReportImportComplete(0, 0); return null; }
            string jsonContent;
            await using (var stream = System.IO.File.OpenRead(path))
            using (var reader = new System.IO.StreamReader(stream))
                jsonContent = await reader.ReadToEndAsync();
            var results = new ExternalAITagService().ParseImportedJson(jsonContent);
            if (results.Count == 0) { Settings.ReportImportFailed(LocalizationService.Instance["Settings_Import_NoEntries"]); return null; }
            int applied = 0;
            var byId = _library.GetAll().ToDictionary(t => t.Id);
            foreach (var result in results)
            {
                if (!byId.TryGetValue(result.Id, out var track) || result.Tags.Count == 0) continue;
                track.Tags ??= new List<string>();
                foreach (var tag in result.Tags) if (!track.Tags.Contains(tag, StringComparer.OrdinalIgnoreCase)) track.Tags.Add(tag);
                _library.Update(track); applied++;
            }
            Library.Refresh();
            Settings.ReportImportComplete(applied, results.Count);
            return null;
        };
    }

    /// <summary>Imports a playlist link and adds covers and tags as the tracks arrive.</summary>
    private async Task ImportPlaylistAsync(string playlistUrl, int? mixCount)
    {
        // Normalize URL for comparison (strip tracking params)
        var normalizedUrl = NormalizePlaylistUrl(playlistUrl);
        
        // Guard: prevent double imports
        lock (_activePlaylistImports)
        {
            if (_activePlaylistImports.Contains(normalizedUrl))
            {
                Log.Information("[MainViewModel] Playlist import already in progress: {Url}", normalizedUrl);
                ToastService.Instance.Show(LocalizationService.Instance["Main_AlreadyImporting"], ToastType.Info, scope: "import");
                return;
            }
            _activePlaylistImports.Add(normalizedUrl);
        }

        try
        {
            // A Mix link with no song in it: ask how many tracks here.
            if (mixCount is null && YouTubeListLink.IsMix(playlistUrl))
            {
                mixCount = await DialogService.Instance.ShowDialogAsync<int?>(new Views.Dialogs.MixImportDialog(offerSingleSong: false));
                if (mixCount is null) return;
            }

            if (_providerRegistry.GetActive<IDownloadProvider>(ProviderKind.Download) is not { } downloader || !downloader.SupportsUrl(playlistUrl))
            {
                ToastService.Instance.Show(LocalizationService.Instance["Main_DownloadsDisabled"], ToastType.Warning);
                return;
            }

            var wasRead = false;
            await _downloadService.DownloadPlaylistAsync(playlistUrl, mixLimit: mixCount ?? Views.Dialogs.MixImport.Default, onTrackReady: (downloadedTrack) =>
            {
                if (_metadataLookup.IsAvailable) _enrichment.EnrichAsync(downloadedTrack);
                Dispatcher.UIThread.Post(() => Library.Refresh());
            }, onTrackStarted: (_, _, _) => wasRead = true);
            if (wasRead && _follow.CanOffer(playlistUrl))
                ToastService.Instance.Show(LocalizationService.Instance["Follow_Offer"], ToastType.Info, durationMs: 10000, actionText: LocalizationService.Instance["Follow_AfterImport"],
                    actionCallback: () => _ = Playlist.FollowAsync(playlistUrl, null), scope: "playlist-follow");
        }
        finally
        {
            // Always remove from active set
            lock (_activePlaylistImports)
            {
                _activePlaylistImports.Remove(normalizedUrl);
            }
        }
    }

    /// <summary>Continues what was not finished when NullWave last closed, crashed or lost power.</summary>
    private async Task ResumeDownloadsAsync()
    {
        try
        {
            // A song that was removed, or that did arrive before the app ended, needs nothing more.
            var library = _library.GetAll().ToDictionary(t => t.Id.ToString());
            foreach (var t in _downloadQueue.Tracks)
                if (!library.TryGetValue(t.TrackId, out var track) || System.IO.File.Exists(track.FilePath)) _downloadQueue.RemoveTrack(t.Url);

            var (tracks, lists) = (_downloadQueue.Tracks, _downloadQueue.Playlists);
            if (tracks.Count + lists.Count == 0) return;
            if (!_downloadService.HasConsent() || !_downloadService.DownloadsEnabled) return; // stays saved
            while (!System.Net.NetworkInformation.NetworkInterface.GetIsNetworkAvailable()) await Task.Delay(TimeSpan.FromSeconds(15));

            Log.Information("[MainViewModel] Continuing {Tracks} unfinished downloads and {Lists} playlists", tracks.Count, lists.Count);
            ToastService.Instance.Show(LocalizationService.Instance["Toast_Download_Resumed"], ToastType.Info, scope: "download");
            foreach (var t in tracks)
                _ = Task.Run(() => _downloadService.DownloadAsync(t.TrackId, t.Url, _prefsService.Current.AudioFormat, _prefsService.Current.AudioQuality,
                    isInteractive: false, title: t.Title, artist: t.Artist));
            foreach (var p in lists)
                _ = Dispatcher.UIThread.InvokeAsync(() => ImportPlaylistAsync(p.Url, p.MixLimit));
        }
        catch (Exception ex) { Log.Error(ex, "[MainViewModel] Could not continue the unfinished downloads"); }
    }

    private static string NormalizePlaylistUrl(string url)
    {
        // Strip common tracking parameters for comparison
        var uri = new Uri(url);
        var query = System.Web.HttpUtility.ParseQueryString(uri.Query);
        
        // Remove tracking params
        query.Remove("si");
        query.Remove("pp");
        query.Remove("utm_source");
        query.Remove("utm_medium");
        query.Remove("utm_campaign");
        
        // Rebuild URL
        var builder = new UriBuilder(uri)
        {
            Query = query.ToString()
        };
        
        return builder.Uri.ToString();
    }

    // --- Extracted Download Event Handlers ---
    private void OnDownloadCompleted(string trackId, string filePath, bool isInteractive)
    {
        Dispatcher.UIThread.Post(() =>
        {
            Library.Refresh();
            if (isInteractive) ToastService.Instance.Show(LocalizationService.Instance["Main_TrackDownloadComplete"], ToastType.Success, scope: "download");
        });
    }

    private void OnDownloadFailed(string trackId, string error, bool isInteractive)
    {
        Dispatcher.UIThread.Post(() =>
        {
            Library.Refresh();
            if (isInteractive) ToastService.Instance.Show(LocalizationService.Instance["Main_TrackDownloadFailed"], ToastType.Error, scope: "download");
        });
    }

    private void OnPlaylistBatchStarted(PlaylistImport import, int totalTracks)
    {
        _playlistBatches[import] = ToastService.Instance.StartLiveActivity(LocalizationService.Instance["Toast_Batch_Title"], totalTracks > 0 ? $"0/{totalTracks}" : LocalizationService.Instance["Toast_Batch_Reading"], isIndeterminate: totalTracks == 0);
    }

    private void OnPlaylistBatchProgress(PlaylistImport import, int completed, int total, int skipped)
    {
        if (!_playlistBatches.TryGetValue(import, out var activity)) return;
        ToastService.Instance.UpdateLiveActivity(activity, string.Format(LocalizationService.Instance["Toast_Batch_Progress"], completed, total, skipped), total > 0 ? (completed + skipped) * 100.0 / total : 0, false);
    }

    private void OnPlaylistBatchCompleted(PlaylistImport import, int completed, int failed, int skipped)
    {
        _playlistBatches.TryRemove(import, out var activity);
        var counts = ImportTally.Counts(completed, skipped, failed, "Import_Tally_Failed");
        if (import.IsStopped)
            ToastService.Instance.CompleteLiveActivity(activity, string.Format(LocalizationService.Instance["Toast_Batch_Stopped"], counts), finalType: ToastType.Info);
        else
            ToastService.Instance.CompleteLiveActivity(activity, counts);
        Dispatcher.UIThread.Post(() => Library.Refresh());
    }

    private void WireAIAndPowerEvents()
    {
        _localAI.FallbackNotice += OnLocalAIFallbackNotice;
        
        Settings.AIFeaturesEnabledChanged += enabled =>
        {
            if (!enabled) { Settings.StopHealthCheck(); ToastService.Instance.Show(LocalizationService.Instance["Toast_AI_Offline"], ToastType.Info, scope: "ai"); }
            else
            {
                var activity = ToastService.Instance.StartLiveActivity(LocalizationService.Instance["Toast_Ai_LocalTitle"], LocalizationService.Instance["Toast_Ai_Checking"], isIndeterminate: true, scope: "ai");
                _ = Task.Run(async () =>
                {
                    bool running = await _localAI.PingAsync();
                    // No enabled Mood plugin means the plugin switch is off, not that Ollama is down.
                    bool pluginOff = !_providerRegistry.List(ProviderKind.Mood).Any(p => p.IsEnabled);
                    Dispatcher.UIThread.Post(() =>
                    {
                        var message = running ? LocalizationService.Instance["Toast_Ai_Connected"]
                            : pluginOff ? LocalizationService.Instance["Toast_AI_PluginOff"]
                            : LocalizationService.Instance["Toast_Ai_Unreachable"];
                        ToastService.Instance.Show(message, running ? ToastType.Success : ToastType.Warning, scope: "ai");
                        Settings.SetAIServiceState(running ? AIServiceState.Running : AIServiceState.Stopped);
                        Settings.StartAIHealthCheck();
                    });
                });
            }
        };

        _powerState.PowerStateChanged += OnPowerStateChanged;
        ApplyBatteryEffectsTier(_powerState.Current);
        void ApplyModels() => _localAI.ConfigureModels(Settings.SelectedModel, Settings.BatteryModel, Settings.AutoPowerModelSwitch);
        Settings.ModelChoiceChanged += ApplyModels;
        ApplyModels();
        _localAI.OnPowerStateChanged(_powerState.Current); // later calls only come on a change
        _powerState.StartPolling();

        Settings.MaxConcurrentDownloadsChanged += limit => _downloadService.UpdateConcurrencyLimit(limit);
        Settings.MaxDownloadsPerSiteChanged += limit => _downloadService.UpdatePerSiteLimit(limit);

        _enrichment.BackfillCompleted += OnBackfillCompleted;
        Settings.AutoFetchMetadataEnabled += () => _enrichment.BackfillAsync();
    }

    private bool _pluginsStarted, _setUpNow;
    /// <summary>Called when the plugins have started and when the setup window closes, in either order: the later call asks.</summary>
    public void OfferStarterPlugins(bool afterSetup = false)
    {
        _setUpNow |= afterSetup;
        if (_pluginsStarted && !ShouldShowOnboarding) _ = Settings.OfferStarterPluginsAsync(_setUpNow);
    }

    // Runs once the plugins are loaded: the AI probe, enrichment and weather all go through them.
    private void StartPluginDependentWork()
    {
        // Posted, so that it runs after their rows are added. Several AI apps could be on before 0.7.1.
        Dispatcher.UIThread.Post(() => { Settings.PluginsStarted(); _pluginsStarted = true; OfferStarterPlugins(); });
        _ = Settings.ProbeOllamaOnStartupAsync();
        Settings.SetHasSongs(_library.GetAll().Count > 0);
        _ = Settings.CheckSetupListAsync();
        StartLoudnessScan(_prefsService.Current.LoudnessLeveling);
        StartSongKeys();
        Dispatcher.UIThread.Post(_follow.Start); // it belongs to the UI thread, like the playlists
        Dispatcher.UIThread.Post(_phoneFolder.Start);
        if (DevMode.ShowFutureFeatures) _ = Task.Run(() => _swap.CleanUp(_downloadService.DownloadDirectory));
        StartStreakReminder();

        // A changed AI backend setting (e.g. its address) is checked at once, not on the next 5-minute retry.
        foreach (var backend in _providerRegistry.List(ProviderKind.Mood))
            if (_plugins.GetManifest(backend) is { } manifest)
                _pluginHosts.For(manifest).SettingChanged += key => _ = Settings.ProbeOllamaOnStartupAsync();

        _ = Task.Run(() =>
        {
            // With lookups off BackfillAsync completes at once, so OnBackfillCompleted still starts Mood Mix.
            if (PowerStateService.ReadPowerState() != PowerState.Battery) _enrichment.BackfillAsync();
            else if (_prefsService.Current.AutoGenerateMoodPlaylist) Dispatcher.UIThread.Post(() => { _initialMoodPlaylistRun = true; _ = RunMoodPlaylistAsync(forceRefresh: false); }); // it changes the sidebar's list
        });
    }

    // --- Extracted AI & Power Event Handlers ---
    private void OnLocalAIFallbackNotice(string message) => Dispatcher.UIThread.Post(() => ToastService.Instance.Show(message, ToastType.Warning));

    private void OnPowerStateChanged(PowerState state)
    {
        _localAI.OnPowerStateChanged(state);
        Dispatcher.UIThread.Post(() => Settings.OnPowerStateChanged());
        ApplyBatteryEffectsTier(state);
    }

    private void OnBackfillCompleted()
    {
        if (_initialMoodPlaylistRun) return;
        _initialMoodPlaylistRun = true;
        if (_prefsService.Current.AutoGenerateMoodPlaylist) _ = RunMoodPlaylistAsync(forceRefresh: false);
    }

    private void ApplyBatteryEffectsTier(PowerState state)
    {
        if (state == PowerState.Battery && _prefsService.Current.AutoEffectsTier)
            _effectsTier.SetBatteryOverride(EffectsTier.Minimal);
        else if (state == PowerState.AC)
            _effectsTier.ClearBatteryOverride();
    }

    private async void OnClearYtDlpCacheRequested()
    {
        try
        {
            // FIX: Pass raw name, let ProcessRunner handle the .exe resolution
            var result = await ProcessRunner.RunAsync("yt-dlp", new[] { "--rm-cache-dir" }, TimeSpan.FromSeconds(30));
            
            if (result.ExitCode == 0)
            {
                ToastService.Instance.Show(LocalizationService.Instance["Toast_YtDlpCache_Cleared"], ToastType.Success, 5000, scope: "maintenance");
            }
            else if (result.TimedOut)
            {
                ToastService.Instance.Show(LocalizationService.Instance["Toast_YtDlpCache_Timeout"], ToastType.Error, 5000, scope: "maintenance");
            }
            else
            {
                var errorOutput = string.IsNullOrWhiteSpace(result.StandardError) 
                    ? "Unknown error" 
                    : result.StandardError.Split('\n')[0].Trim();
                ToastService.Instance.Show(string.Format(LocalizationService.Instance["Toast_YtDlpCache_Failed"], errorOutput), ToastType.Error, 5000, scope: "maintenance");
            }
        }
        catch (Exception ex)
        {
            ToastService.Instance.Show(string.Format(LocalizationService.Instance["Toast_YtDlpCache_Failed"], ex.Message), ToastType.Error, 5000, scope: "maintenance");
        }
    }

    /// <summary>A playlist the generator made: "Mood Mix", or "Mood: Calm (Rain, 12°C)" from older versions. A list the user named "Mood: ..." is not one.</summary>
    internal static bool IsGeneratedMoodMix(Playlist p) =>
        p.Name == "Mood Mix" || (p.Name.StartsWith("Mood:", StringComparison.Ordinal) && p.Name.EndsWith("°C)", StringComparison.Ordinal));

    private async Task RunMoodPlaylistAsync(bool forceRefresh, bool forceTags = false)
    {
        var activity = ToastService.Instance.StartLiveActivity(LocalizationService.Instance["Toast_Mood_Title"], LocalizationService.Instance["Toast_Mood_Weather"], isIndeterminate: true, scope: "mood-gen");
        void Fail(string reason, ToastType type = ToastType.Error)
        {
            Settings.ReportMoodPlaylistFailed(reason); // else the page says "Generating..." forever
            ToastService.Instance.CompleteLiveActivity(activity, reason, finalType: type);
        }
        try
        {
            if (_plugins.Get<IWeatherProvider>() is not { }) { Fail(LocalizationService.Instance["Toast_Mood_NoService"], ToastType.Warning); return; }
            var lat = Settings.Latitude; var lon = Settings.Longitude;
            if (lat == 0 && lon == 0) { Fail(LocalizationService.Instance["Toast_Mood_NoLocation"], ToastType.Warning); return; }

            bool useAi = !forceTags && Settings.AIFeaturesEnabled && Settings.UseLocalAI;
            var result = await _moodPlaylist.GenerateAsync(lat, lon, useAi, forceRefresh);

            if (!result.Success) { Fail(result.FailureReason!); return; }

            var oldMoodPlaylists = _playlists.GetAll().Where(IsGeneratedMoodMix).ToList();
            bool wasPinned = oldMoodPlaylists.Any(p => Nav.IsPlaylistPinned(p.Id));
            foreach (var old in oldMoodPlaylists) _playlists.Remove(old.Id);

            var playlist = _playlists.CreateFrom("Mood Mix", result.Tracks, $"{result.Mood} · {result.WeatherCondition}, {result.TemperatureC:F0}°C · auto-generated");
            if (wasPinned) Nav.PinPlaylist(playlist.Id, playlist.Name, replacesPin: true);

            Playlist.Refresh(); Nav.RefreshPlaylistLists();
            Settings.ReportMoodPlaylistGenerated(result.Tracks.Count, result.Mood);
            ToastService.Instance.CompleteLiveActivity(activity, string.Format(LocalizationService.Instance["Toast_Mood_Done"], LocalizationService.Instance.TrackCount(result.Tracks.Count)));
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[MainViewModel] Mood mix failed");
            Fail(LocalizationService.Instance["Toast_Mood_Failed"]);
        }
    }

    private void OnAiPlaylistRequested(string query, List<Track> tracks)
    {
        if (tracks.Count == 0) return;
        
        var humanName = GenerateHumanPlaylistName(query);
        var playlistName = _playlists.NameExists(humanName) ? _playlists.FreeName($"{humanName} ({DateTime.UtcNow.ToLocalTime():HH:mm})") : humanName;
        
        var playlist = _playlists.CreateFrom(playlistName, tracks, $"Generated by AI prompt: {query}", _aiPlaylistsFolder?.Id);
        
        Playlist.Refresh(); Playlist.SelectById(playlist.Id); Nav.RefreshPlaylistLists(); CurrentPage = "Playlists";
        Dispatcher.UIThread.Post(() => GlobalSearchQuery = string.Empty);
    }

    private string GenerateHumanPlaylistName(string query)
    {
        if (string.IsNullOrWhiteSpace(query)) return "AI Mix";
        
        var words = query.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                         .Select(w => w.Length > 0 ? char.ToUpper(w[0]) + w.Substring(1).ToLower() : w);
        var cleanQuery = string.Join(" ", words);

        int seed = StableHash(cleanQuery.ToLowerInvariant());
        string[] flavors = { 
            $"{cleanQuery} Mix", 
            $"The {cleanQuery} Experience", 
            $"Essential {cleanQuery}", 
            $"{cleanQuery} Deep Cuts", 
            $"Late Night {cleanQuery}", 
            $"{cleanQuery} Essentials", 
            $"Vibe: {cleanQuery}" 
        };
        return flavors[seed % flavors.Length];
    }

    private static int StableHash(string s)
    {
        unchecked
        {
            uint h = 2166136261;
            foreach (var c in s) { h ^= c; h *= 16777619; }
            return (int)(h & 0x7FFFFFFF);
        }
    }

    private void OnPlaylistTrackStarted(PlaylistImport import, string title, int current, int total)
    {
        if (!_playlistBatches.TryGetValue(import, out var activity)) return;

        // Truncate long titles to prevent UI overflow
        var displayTitle = title.Length > 50 ? title[..47] + "..." : title;
        ToastService.Instance.UpdateLiveActivity(activity, string.Format(LocalizationService.Instance["Toast_Batch_Track"], current, total, displayTitle));
    }
}
