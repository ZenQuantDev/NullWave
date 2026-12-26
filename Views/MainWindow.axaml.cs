using NullWave.Views.Windows;
using System;
using System.Linq;
using System.Threading.Tasks;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NullWave.Helpers;
using NullWave.Helpers.Diagnostics;
using NullWave.Models;
using NullWave.Views.Controls;
using NullWave.Services;
using NullWave.ViewModels;
using Serilog;

namespace NullWave.Views;

public partial class MainWindow : Window
{
    // Hover tagging for the Perf log: which control class was under the cursor
    // during each measured second. Rebuilt only when the hovered target changes,
    // never per mouse-move, so the logger adds no GC pressure of its own.
    private string _lastHoverDescription = "none";
    private object? _lastHoverKey;
    private UiHangDetector? _hangDetector;
    private Transitions? _rightPanelTransitions;
    private readonly Dictionary<string, Control> _mainPages = new();
    private int _menuBarHideSequence;
    private InvalidationStormDetector? _stormDetector;

    public MainWindow()
    {
        InitializeComponent();
        _rightPanelTransitions = RightPanelBorder.Transitions;
        AcceptDroppedFiles(RootPanel, paths => { if (DataContext is MainViewModel main) _ = main.Import.ImportDroppedPathsAsync(paths); });
        AddHandler(KeyDownEvent, OnAnyKeyDown, RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(KeyDownEvent, OnKeyDownTunnel, RoutingStrategies.Tunnel);
        AddHandler(KeyUpEvent, OnAnyKeyUp, RoutingStrategies.Tunnel, handledEventsToo: true);
        Deactivated += (_, _) => _swallowSpaceUp = false; // the release may go to another window
        EffectsTierResolver.Shared.PropertyChanged += OnEffectsTierChanged;
        ApplyEffectsTier();
        WallpaperChromeSync.Attach(this);
        StartupTimeline.Mark("MainWindow components loaded");

        var vm = new MainViewModel();
        DataContext = vm;
        vm.Settings.HoverTaggingChanged += OnHoverTaggingChanged;
        vm.Settings.StormDetectorChanged += OnStormDetectorChanged;
        vm.Settings.TogglePerfOverlayRequested += OnTogglePerfOverlayRequested;
        vm.PropertyChanged += OnVmPropertyChanged;
        vm.DownloadManager.FindOtherRequested += failed => OpenOnlineSearch(vm, $"{failed.Artist} {failed.Title}", () => vm.DownloadManager.Dismiss(failed));
        vm.OnlineSearchRequested += (query, added) => OpenOnlineSearch(vm, query, added);
        AttachTray(vm);

        Closing += OnMainWindowClosing;
        Opened += OnMainWindowOpened;
        Closed += (_, _) => EffectsTierResolver.Shared.PropertyChanged -= OnEffectsTierChanged;

        PerfOverlayController.SetTagProvider(() =>
        {
            var mvm = DataContext as MainViewModel;
            var page = mvm?.CurrentPage ?? "unknown";
            var sidebar = mvm?.IsSidebarExpanded == true ? "expanded" : "rail";
            return "page=" + page + "|hover=" + _lastHoverDescription + "|sidebar=" + sidebar;
        });
    }

    private void OnEffectsTierChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(EffectsTierResolver.Current)) return;
        Dispatcher.UIThread.Post(ApplyEffectsTier, DispatcherPriority.Background);
    }

    private void ApplyEffectsTier()
    {
        var minimal = EffectsTierResolver.Shared.Current == EffectsTier.Minimal;
        if (minimal)
        {
            if (!Classes.Contains("effects-minimal")) Classes.Add("effects-minimal");
            PageHost.PageTransition = new CrossFade(TimeSpan.Zero); // null would strand a page that is mid-fade at opacity 0
            RightPanelBorder.Transitions = null;
        }
        else
        {
            Classes.Remove("effects-minimal");
            // Read the token so the code-set page transition converges with the XAML one
            // (and with panels/tabs) whenever Motion.axaml changes. Pattern-match keeps
            // startup safe if app resources aren't merged yet.
            var pageDur = this.FindResource("DurationPage") is TimeSpan tp ? tp : TimeSpan.FromMilliseconds(200);
            PageHost.PageTransition = new CrossFade(pageDur);
            RightPanelBorder.Transitions = _rightPanelTransitions;
        }
    }

    private void OnVmPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.CurrentPage))
        {
            UpdatePageContent();
        }
    }

    private void UpdatePageContent()
    {
        if (DataContext is not MainViewModel vm) return;

        var pageKey = vm.CurrentPage;

        if (!_mainPages.TryGetValue(pageKey, out var page))
        {
            page = pageKey switch
            {
                "Library" => new Controls.TrackListView(),
                "Radio" => new Controls.TrackListView(),
                "Albums" or "Artists" => new Controls.CollectionsView(),
                "Audiobooks" => new Controls.TrackListView(),
                "Playlists" => new Controls.PlaylistsView(),
                "FileBrowser" => new FileBrowserView(),
                _ => null
            };

            if (page != null)
            {
                _mainPages[pageKey] = page;
            }
        }

        if (page != null)
        {
            page.DataContext = pageKey switch
            {
                "Library" => vm.Library,
                "Radio" => vm.RadioLibrary,
                "Albums" => vm.Albums,
                "Artists" => vm.Artists,
                "Audiobooks" => vm.AudiobookLibrary,
                "Playlists" => vm, // PlaylistsView binds Playlist.* and root commands: x:DataType is MainViewModel
                "FileBrowser" => vm.FileBrowser,
                _ => page.DataContext
            };

            PageHost.Content = page;
        }
    }

    // async void is only acceptable for event handlers, and an exception escaping one ends the
    // process, so the whole body is guarded.
    private async void OnMainWindowOpened(object? sender, EventArgs e)
    {
        Opened -= OnMainWindowOpened;
        StartupTimeline.Mark("MainWindow opened");
        _hangDetector = new UiHangDetector();
        // The Appearance tab is the heaviest settings page: the first build pays for loading its XAML and compiling code.
        // Doing it once here, unseen, while the app is idle, makes the first real open cheap.
        DispatcherTimer.RunOnce(() => { try { _ = new Settings.AppearanceTab(); } catch { /* only a warm-up */ } }, TimeSpan.FromSeconds(4), DispatcherPriority.Background);
        Dispatcher.UIThread.Post(() =>
        {
            StartupTimeline.Mark("First frame");
            if (DataContext is MainViewModel vm)
                vm.OnFirstFrame();
        }, DispatcherPriority.Background);

        try
        {
            if (DataContext is not MainViewModel vm) return;

            // Initialize page content
            UpdatePageContent();

            // FIX (kept): force the visual tree to re-evaluate CurrentPage bindings.
            var currentPage = vm.CurrentPage;
            vm.CurrentPage = string.Empty;
            vm.CurrentPage = currentPage;

            if (vm.ShouldShowOnboarding)
            {
                try { await new OnboardingWindow(vm.Settings).ShowDialog(this); }
                catch (Exception ex) { Log.Warning(ex, "[MainWindow] Onboarding wizard failed to show"); }
                vm.OfferStarterPlugins(afterSetup: true);
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[MainWindow] Opened-handler failed");
        }
    }

    private void OnHoverTaggingChanged(bool enabled)
    {
        if (enabled)
            this.AddHandler(InputElement.PointerMovedEvent, OnGlobalPointerMoved,
                RoutingStrategies.Tunnel, handledEventsToo: true);
        else
            this.RemoveHandler(InputElement.PointerMovedEvent, OnGlobalPointerMoved);
    }

    private void OnStormDetectorChanged(bool enabled)
    {
        _stormDetector?.Dispose();
        _stormDetector = enabled ? new InvalidationStormDetector(this) : null;
    }

    private void OnTogglePerfOverlayRequested() => PerfOverlayController.Toggle();

    /// <summary>Calls <paramref name="dropped"/> with the files and folders that another program drops anywhere on <paramref name="root"/>.</summary>
    internal static void AcceptDroppedFiles(Control root, Action<string[]> dropped)
    {
        // Avalonia sends drag events only upwards (Bubble), and the sidebar marks every drop as handled.
        root.AddHandler(DragDrop.DragEnterEvent, Over, RoutingStrategies.Bubble, handledEventsToo: true);
        root.AddHandler(DragDrop.DragOverEvent, Over, RoutingStrategies.Bubble, handledEventsToo: true);
        root.AddHandler(DragDrop.DropEvent, Drop, RoutingStrategies.Bubble, handledEventsToo: true);

        static void Over(object? sender, DragEventArgs e)
        {
            if (e.DataTransfer.TryGetFiles() is null) return;
            e.DragEffects = DragDropEffects.Copy;
            e.Handled = true;
        }

        void Drop(object? sender, DragEventArgs e)
        {
            if (e.DataTransfer.TryGetFiles() is not { } files) return;
            e.Handled = true;
            var paths = files.Select(file => file.Path.LocalPath).Where(path => !string.IsNullOrWhiteSpace(path)).ToArray();
            if (paths.Length > 0) dropped(paths);
        }
    }

    private void OnGlobalPointerMoved(object? sender, PointerEventArgs e)
    {
        if (e.Source is not Visual start) return;

        Control? found = start as Control;
        if (found == null || found.Classes.Count == 0)
        {
            found = null;
            foreach (var ancestor in start.GetVisualAncestors())
            {
                if (ancestor is Control c && c.Classes.Count > 0) { found = c; break; }
            }
        }

        // Identity guard: skip all string work while the pointer stays on the same target.
        object key = found ?? (object)start.GetType();
        if (key.Equals(_lastHoverKey)) return;
        _lastHoverKey = key;

        // FILTER: pseudo-classes (":pointerover") live inside Classes in Avalonia and
        // were leaking into the perf tag, making logs harder to read.
        _lastHoverDescription = found != null
            ? $"{found.GetType().Name}.{string.Join('.', found.Classes.Where(c => !c.StartsWith(':')))}"
            : start.GetType().Name;
    }

    private void OnMainWindowClosing(object? sender, WindowClosingEventArgs e)
    {
        CloseNowPlaying(); // else the screen would stay on for a window that hides in the tray
        if (HoldClosing(e)) { e.Cancel = true; return; }
        (DataContext as MainViewModel)?.Downloads.StopNow();
        _hangDetector?.Dispose();
        try
        {
            // Flush the file-operation journal so the last import/export isn't lost.
            try { Services.FileOperationJournal.Instance.Flush(); }
            catch (Exception ex) { Log.Warning(ex, "[MainWindow] Failed to flush file-op journal on exit"); }

            if (DataContext is MainViewModel vm)
            {
                vm.Settings.StopHealthCheck();
                vm.DisposePowerState();
                vm.Settings.Devices.Dispose(); // stops the listener, removes the temporary TLS key container
                try
                {
                    var unloadTask = vm.UnloadAIModelAsync();
                    if (!unloadTask.Wait(TimeSpan.FromMilliseconds(700)))
                        Log.Warning("[MainWindow] AI unload still in flight at exit; Ollama keep_alive policy will evict the model automatically.");
                    else
                        Log.Debug("[MainWindow] AI model unload sequence completed during shutdown.");
                }
                catch (Exception ex) { Log.Warning(ex, "[MainWindow] Failed to unload AI model on exit"); }

                try
                {
                    var shutdown = vm.ShutdownPluginsAsync();
                    if (!shutdown.Wait(TimeSpan.FromMilliseconds(700)))
                        Log.Warning("[MainWindow] Plugin shutdown still in flight at exit.");
                }
                catch (Exception ex) { Log.Warning(ex, "[MainWindow] Plugin shutdown failed"); }
            }
        }
        catch (Exception ex) { Log.Warning(ex, "[MainWindow] Could not unload Ollama model on exit"); }
    }

    // Alt alone toggles the menu bar on release, so Alt+Up (queue) and Alt+Enter do not flash it.
    private Key? _pendingMenuKey;

    // Space and arrows are taken by focused lists (selection) and by arrow-key focus navigation before a
    // bubbling handler sees them, so those keys are matched on the way down (tunnel). Everything else stays
    // bubbling, so page handlers (e.g. Ctrl+L path edit in Files) still win as before.
    private static bool IsContestedKey(Key key) => key is Key.Space or Key.Left or Key.Right or Key.Up or Key.Down;

    // Space plays/pauses even on a focused button (D12); only an open dropdown or menu keeps it, where it selects.
    // Text inputs are excluded by the keymap itself. Sliders, combo boxes and menus keep their arrows.
    internal static bool ControlOwnsKey(object? source, Key key)
    {
        if (source is not Visual v) return false;
        return v.GetSelfAndVisualAncestors().Any(a => key == Key.Space
            ? a is ComboBoxItem or MenuItem or ComboBox { IsDropDownOpen: true }
            : a is Slider or ComboBox or MenuItem or Avalonia.Controls.Primitives.ScrollBar
              || a is NullWave.Views.Controls.WaveSeekBar bar && bar.Classes.Contains(":focus-visible"));
    }

    // A focused button clicks on Space release, so the release of a Space that ran a shortcut is swallowed too.
    private bool _swallowSpaceUp;

    private void OnKeyDownTunnel(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && IsNowPlayingOpen) { CloseNowPlaying(); e.Handled = true; return; } // before the search and the menus
        // A held key repeats KeyDown; one press of Space must toggle once (arrows keep repeating: seek, volume).
        if (e.Key == Key.Space && _swallowSpaceUp) { e.Handled = true; return; }
        if (IsContestedKey(e.Key) && !ControlOwnsKey(e.Source, e.Key)) HandleShortcut(e);
        if (e.Key == Key.Space) _swallowSpaceUp = e.Handled;
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (!IsContestedKey(e.Key)) HandleShortcut(e);
    }

    private void HandleShortcut(KeyEventArgs e)
    {
        if (DataContext is not MainViewModel vm) return;
        var action = Keymap.Current.Match(KeyScope.Main, e.Key, e.KeyModifiers,
            vm.Settings.SingleLetterShortcuts, TextInputFocus.IsWithin(e.Source));
        if (action is { } a && RunShortcut(vm, a, e.Key)) e.Handled = true;
    }

    private readonly KonamiCode _konami = new();

    // Easter egg (FUTURE-DESIGN 8): the seek bar spells NULL; with reduced motion a toast says it instead.
    private void OnKonami()
    {
        if (MotionScale.FromMode(PreferencesService.Shared.Current.MotionMode) == MotionScale.Reduced)
            ToastService.Instance.Show(LocalizationService.Instance["Toast_Konami"], ToastType.Info);
        else PlayerBar.SpellNull();
    }

    private void OnAnyKeyDown(object? sender, KeyEventArgs e)
    {
        if (!TextInputFocus.IsWithin(e.Source) && e.KeyModifiers == KeyModifiers.None && _konami.Feed(e.Key)) OnKonami();
        if (e.Key != _pendingMenuKey) _pendingMenuKey = null;
    }

    private void OnAnyKeyUp(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Space && _swallowSpaceUp) { _swallowSpaceUp = false; e.Handled = true; return; }
        if (e.Key != _pendingMenuKey || DataContext is not MainViewModel vm) return;
        _pendingMenuKey = null;
        vm.ToggleMenuBar();
        SetMenuBarVisible(vm.IsMenuBarVisible);
    }

    /// <summary>Runs a keymap action without a key press (controller input).</summary>
    internal bool RunShortcut(KeyAction action) => DataContext is MainViewModel vm && RunShortcut(vm, action, Key.None);

    private bool RunShortcut(MainViewModel vm, KeyAction action, Key key)
    {
        if (IsNowPlayingOpen && !WorksInNowPlaying(action)) return true; // nothing may move behind the page
        var player = vm.Player;
        switch (action)
        {
            case KeyAction.PlayPause: player.PlayPauseCommand.Execute(null); break;
            case KeyAction.NextTrack: player.NextTrackCommand.Execute(null); break;
            case KeyAction.PreviousTrack: player.PreviousTrackCommand.Execute(null); break;
            case KeyAction.SeekBack: player.SeekBackwardCommand.Execute(null); break;
            case KeyAction.SeekForward: player.SeekForwardCommand.Execute(null); break;
            case KeyAction.SeekBack30: player.SkipBack30Command.Execute(null); break;
            case KeyAction.SeekForward30: player.SkipForward30Command.Execute(null); break;
            // Same 5% step as the mouse wheel on the volume bar.
            case KeyAction.VolumeUp: player.Volume = Math.Clamp(player.Volume + 0.05f, 0f, 1f); break;
            case KeyAction.VolumeDown: player.Volume = Math.Clamp(player.Volume - 0.05f, 0f, 1f); break;
            case KeyAction.Mute: player.ToggleMuteCommand.Execute(null); break;
            case KeyAction.FocusSearch: GlobalSearchBox.Focus(); GlobalSearchBox.SelectAll(); break;
            case KeyAction.CommandPalette: OpenCommandPalette(vm); break;
            case KeyAction.ClearSearch:
                if (!GlobalSearchBox.IsFocused) return false;
                vm.GlobalSearchQuery = string.Empty;
                Focus();
                break;
            case KeyAction.ToggleSidebar: vm.ToggleSidebarCollapsedCommand.Execute(null); break;
            case KeyAction.ToggleMenuBar:
                if (key is Key.LeftAlt or Key.RightAlt or Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift)
                    _pendingMenuKey = key; // toggled on release if no other key came in between
                else
                {
                    vm.ToggleMenuBar();
                    SetMenuBarVisible(vm.IsMenuBarVisible);
                }
                break;
            case KeyAction.Fullscreen: if (IsNowPlayingOpen) CloseNowPlaying(); else ToggleFullscreen(); break;
            case KeyAction.PerfOverlay: OnTogglePerfOverlayRequested(); break;
            case KeyAction.OpenSettings: vm.OpenSettingsCommand.Execute(null); break;
            case KeyAction.ShowShortcuts:
                Settings.HelpTab.ScrollToShortcutsOnLoad = true;
                vm.Settings.NavigateSettingsCommand.Execute("Help");
                vm.OpenSettingsCommand.Execute(null);
                break;
            case KeyAction.ToggleQueue: vm.ToggleQueueCommand.Execute(null); break;
            case KeyAction.ShowLibrary: vm.NavigateLibraryCommand.Execute(null); break;
            case KeyAction.ShowPlaylists: vm.NavigatePlaylistsCommand.Execute(null); break;
            case KeyAction.ShowRadio: vm.NavigateRadioCommand.Execute(null); break;
            case KeyAction.ShowAudiobooks: vm.NavigateAudiobooksCommand.Execute(null); break;
            case KeyAction.ShowFileBrowser: vm.NavigateToFileBrowserCommand.Execute(null); break;
            default: return false;
        }
        return true;
    }

    private static readonly KeyAction[] PaletteActions =
    [
        KeyAction.PlayPause, KeyAction.NextTrack, KeyAction.PreviousTrack, KeyAction.Mute,
        KeyAction.FocusSearch, KeyAction.ShowLibrary, KeyAction.ShowPlaylists, KeyAction.ShowRadio, KeyAction.ShowAudiobooks, KeyAction.ShowFileBrowser,
        KeyAction.ToggleQueue, KeyAction.ToggleSidebar, KeyAction.Fullscreen, KeyAction.OpenSettings, KeyAction.ShowShortcuts,
    ];

    private static string PaletteGroup(KeyAction a) => a switch
    {
        KeyAction.PlayPause or KeyAction.NextTrack or KeyAction.PreviousTrack or KeyAction.Mute => "Palette_Group_Playback",
        KeyAction.FocusSearch or KeyAction.ShowLibrary or KeyAction.ShowPlaylists or KeyAction.ShowRadio or KeyAction.ShowAudiobooks or KeyAction.ShowFileBrowser => "Palette_Group_Go",
        _ => "Palette_Group_App",
    };

    /// <summary>Ctrl+K: the same actions the keys run, the library tracks that match what is typed, and a search on YouTube and SoundCloud for it.</summary>
    private async void OpenCommandPalette(MainViewModel vm)
    {
        var loc = LocalizationService.Instance;
        var keys = Keymap.Current.Rows().ToDictionary(r => r.Action, r => r.Keys);
        var commands = PaletteActions.Select(a => new NullWave.ViewModels.Dialogs.PaletteItem(
            loc["Shortcut_" + a], keys.GetValueOrDefault(a, ""), () => RunShortcut(vm, a, Key.None), Group: loc[PaletteGroup(a)])).ToList();
        // Typed text finds playlists and saved searches as well as songs.
        IEnumerable<NullWave.ViewModels.Dialogs.PaletteItem> Tracks(string q)
        {
            if (q.Equals("rose", StringComparison.OrdinalIgnoreCase)) // Easter egg (FUTURE-DESIGN 8): the flower of this release line
                yield return new NullWave.ViewModels.Dialogs.PaletteItem("NullWave 0.7 \u201CChristmas Rose\u201D", "", () =>
                {
                    vm.Settings.NavigateSettingsCommand.Execute("About");
                    vm.OpenSettingsCommand.Execute(null);
                }, Group: loc["Palette_Group_App"]);
            foreach (var p in vm.FindPlaylists(q).Take(5))
                yield return new NullWave.ViewModels.Dialogs.PaletteItem(p.Name, "", () => vm.NavigateToPlaylistCommand.Execute(p), Group: loc["Palette_Group_Playlists"]);
            foreach (var s in vm.SavedSearches.Where(s => s.Contains(q, StringComparison.CurrentCultureIgnoreCase)).Take(3))
                yield return new NullWave.ViewModels.Dialogs.PaletteItem(s, "", () => { vm.NavigateLibraryCommand.Execute(null); vm.ApplySavedSearchCommand.Execute(s); }, Group: loc["Palette_Group_Searches"]);
            foreach (var t in vm.LibraryService.Search(q).Take(15))
                yield return new NullWave.ViewModels.Dialogs.PaletteItem($"{t.Title} - {t.Artist}", "", () => vm.Player.PlayTrack(t), IsTrack: true, Group: loc["Palette_Group_Songs"]);
            // Last, so Enter on a match in the library never goes online by accident.
            yield return new NullWave.ViewModels.Dialogs.PaletteItem(string.Format(loc["Palette_SearchOnline"], q), "", () => OpenOnlineSearch(vm, q), Group: loc["Palette_Group_Online"]);
        }
        commands.Add(new NullWave.ViewModels.Dialogs.PaletteItem(loc["OnlineSearch_Title"], "", () => OpenOnlineSearch(vm), Group: loc["Palette_Group_App"]));
        if (DevMode.ShowFutureFeatures)
            commands.Add(new NullWave.ViewModels.Dialogs.PaletteItem(loc["Player_NowPlaying"], "", OpenNowPlaying, Group: loc["Palette_Group_Playback"]));
        var dialog = new NullWave.Views.Dialogs.CommandPaletteDialog { DataContext = new NullWave.ViewModels.Dialogs.CommandPaletteViewModel(commands, Tracks) };
        await dialog.ShowDialog(this);
    }

    /// <param name="query">Searched right away when given.</param>
    /// <param name="onAdded">Runs when a result was added to the library.</param>
    private async void OpenOnlineSearch(MainViewModel vm, string? query = null, Action? onAdded = null)
    {
        var search = new NullWave.ViewModels.Dialogs.OnlineSearchViewModel(vm.LibraryService, OnlineSearch.RunAsync,
            vm.Downloads.EnsureConsentAsync, (track, download) => { vm.Input.AfterSearchAdd(track, download); onAdded?.Invoke(); }, vm.Downloads.DownloadsEnabled)
        {
            Query = query ?? "",
            Play = vm.Player.PlayPreview,
            Stop = vm.Player.EndPreview
        };
        vm.Player.PreviewFinished += search.PreviewEnded;
        if (query != null) _ = search.SearchAsync();
        try { await new NullWave.Views.Dialogs.OnlineSearchDialog { DataContext = search }.ShowDialog(this); }
        finally { vm.Player.PreviewFinished -= search.PreviewEnded; }
    }

    private void SetMenuBarVisible(bool visible)
    {
        var sequence = ++_menuBarHideSequence;
        if (visible)
        {
            MenuBarContainer.IsVisible = true;
            MenuBarContainer.Opacity = 1;
            return;
        }

        MenuBarContainer.Opacity = 0;
        _ = CollapseMenuBarAfterFadeAsync(sequence);
    }

    private async Task CollapseMenuBarAfterFadeAsync(int sequence)
    {
        await Task.Delay(TimeSpan.FromMilliseconds(150));
        if (sequence == _menuBarHideSequence)
            MenuBarContainer.IsVisible = false;
    }

    private WindowState _lastNonFullscreenState = WindowState.Normal;

    private void ToggleFullscreen()
    {
        if (WindowState == WindowState.FullScreen)
        {
            WindowState = _lastNonFullscreenState;
            Log.Information("[MainWindow] Fullscreen exited -> {State}", WindowState);
            return;
        }
        if (WindowState == WindowState.Maximized) WindowState = WindowState.Normal;
        _lastNonFullscreenState = WindowState;
        WindowState = WindowState.FullScreen;
        Log.Information("[MainWindow] Fullscreen entered");
    }

    private void OnPaletteButtonClick(object? sender, RoutedEventArgs e) => RunShortcut(KeyAction.CommandPalette);

    private async void OnAddFlyoutOpening(object? sender, EventArgs e)
    {
        if (DataContext is not MainViewModel vm) return;
        
        // Only offered: a link in the box is looked up online, so that waits for a click.
        vm.Input.CopiedLink = null;
        if (vm.Settings.OfferCopiedText && string.IsNullOrWhiteSpace(vm.Input.InputUrl))
            vm.Input.CopiedLink = ClipboardHelper.WebLink(await ClipboardHelper.GetTextAsync());
    }
}