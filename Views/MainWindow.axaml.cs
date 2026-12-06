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
        RootPanel.AddHandler(DragDrop.DragEnterEvent, OnGlobalDragOver, RoutingStrategies.Tunnel);
        RootPanel.AddHandler(DragDrop.DragOverEvent, OnGlobalDragOver, RoutingStrategies.Tunnel);
        RootPanel.AddHandler(DragDrop.DropEvent, OnGlobalDrop, RoutingStrategies.Tunnel);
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
            PageHost.PageTransition = null;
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

    private static bool HasFileNames(DragEventArgs e) =>
        e.DataTransfer.TryGetFiles() is not null;

    private void OnGlobalDragOver(object? sender, DragEventArgs e)
    {
        if (!HasFileNames(e)) return;
        e.DragEffects = DragDropEffects.Copy;
        e.Handled = true;
    }

    private void OnGlobalDrop(object? sender, DragEventArgs e)
    {
        if (!HasFileNames(e)) return;

        e.Handled = true;
        var paths = e.DataTransfer.TryGetFiles()?
            .Select(file => file.Path.LocalPath)
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .ToArray();
        if (paths is { Length: > 0 } && DataContext is MainViewModel vm)
            _ = vm.Import.ImportDroppedPathsAsync(paths);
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

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (DataContext is not MainViewModel vm) return;

        if (e.Key == Key.Escape && GlobalSearchBox.IsFocused)
        {
            vm.GlobalSearchQuery = string.Empty;
            Focus();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.L && (e.KeyModifiers & KeyModifiers.Control) != 0)
        { GlobalSearchBox.Focus(); GlobalSearchBox.SelectAll(); e.Handled = true; return; }

        if (e.Key == Key.LeftAlt || e.Key == Key.RightAlt || (e.KeyModifiers & KeyModifiers.Alt) != 0)
        {
            if (e.Key == Key.LeftAlt || e.Key == Key.RightAlt || e.Key == Key.F10)
            {
                vm.ToggleMenuBar();
                SetMenuBarVisible(vm.IsMenuBarVisible);
                e.Handled = true;
                return;
            }
        }
        if (e.Key == Key.B && (e.KeyModifiers & KeyModifiers.Control) != 0)
        { vm.ToggleSidebarCollapsedCommand.Execute(null); e.Handled = true; return; }

        if (e.Key == Key.F11 || (e.Key == Key.Return && (e.KeyModifiers & KeyModifiers.Alt) != 0))
        { ToggleFullscreen(); e.Handled = true; return; }
        if (e.Key == Key.F3) { OnTogglePerfOverlayRequested(); e.Handled = true; return; }

        if (IsWithinTextInput(e.Source)) return;

        switch (e.Key)
        {
            case Key.Space: vm.Player.PlayPauseCommand.Execute(null); e.Handled = true; break;
            case Key.Left: vm.Player.SeekBackwardCommand.Execute(null); e.Handled = true; break;
            case Key.Right: vm.Player.SeekForwardCommand.Execute(null); e.Handled = true; break;
            case Key.M: vm.Player.ToggleMuteCommand.Execute(null); e.Handled = true; break;
            case Key.N: vm.Player.NextTrackCommand.Execute(null); e.Handled = true; break;
            case Key.P: vm.Player.PreviousTrackCommand.Execute(null); e.Handled = true; break;
        }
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

    private static bool IsWithinTextInput(object? source)
    {
        if (source is not Visual visual) return false;
        foreach (var ancestor in visual.GetVisualAncestors())
        {
            if (ancestor is TextBox or AutoCompleteBox) return true;
        }
        return source is TextBox or AutoCompleteBox;
    }

    private async void OnAddFlyoutOpening(object? sender, EventArgs e)
    {
        if (DataContext is not MainViewModel vm) return;
        
        // Only pre-fill if the user hasn't already started typing
        if (!string.IsNullOrWhiteSpace(vm.Input.InputUrl)) return;

        try
        {
            var text = await ClipboardHelper.GetTextAsync();
            
            if (!string.IsNullOrWhiteSpace(text) && Uri.TryCreate(text, UriKind.Absolute, out var uri))
            {
                // Only pre-fill HTTP/HTTPS URLs (ignore file paths or random text)
                if (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
                {
                    vm.Input.InputUrl = text.Trim();
                }
            }
        }
        catch (Exception ex)
        {
            Log.Debug(ex, "[MainWindow] Clipboard pre-fill failed or was blocked by OS");
        }
    }
}