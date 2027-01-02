using System.ComponentModel;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NullWave.Helpers;
using NullWave.Helpers.Diagnostics;
using NullWave.Models;
using NullWave.Services;
using NullWave.ViewModels;
using NullWave.Views.Settings;

namespace NullWave.Views.Windows;

public partial class SettingsWindow : Window
{
    private readonly Dictionary<string, Control> _pages = new();
    private SettingsViewModel? _vm;
    private Transitions? _beadTransitions;
    private Transitions? _navRailTransitions;
    private bool _beadPlaced;

    public SettingsWindow()
    {
        InitializeComponent();
        WallpaperChromeSync.Attach(this);

        _beadTransitions = SpineBead.Transitions;
        _navRailTransitions = SettingsNavRail.Transitions;
        EffectsTierResolver.Shared.PropertyChanged += OnEffectsTierChanged;
        ApplyEffectsTier();

        Opened += (_, _) => ToastService.Instance.SetActiveHost(true);
        Closed += (_, _) =>
        {
            ToastService.Instance.SetActiveHost(false);
            Detach();
            EffectsTierResolver.Shared.PropertyChanged -= OnEffectsTierChanged;
        };

        KeyDown += (_, e) =>
        {
            if (e.Key == Key.F3) { PerfOverlayController.Toggle(); e.Handled = true; }
        };
        // Tunnel: the window's Tab navigation would take Ctrl+Tab first.
        AddHandler(KeyDownEvent, OnTabSwitchKeyDown, Avalonia.Interactivity.RoutingStrategies.Tunnel);

        DataContextChanged += (_, _) =>
        {
            Detach();
            _vm = DataContext as SettingsViewModel;
            if (_vm == null) return;
            _vm.PropertyChanged += OnVmChanged;
            _vm.Hub.RefreshAll();
            ShowPage(_vm.CurrentSettingsPage);
        };
    }

    private void OnTabSwitchKeyDown(object? sender, KeyEventArgs e)
    {
        if (_vm == null) return;
        var action = Keymap.Current.Match(KeyScope.Settings, e.Key, e.KeyModifiers,
            _vm.SingleLetterShortcuts, TextInputFocus.IsWithin(e.Source));
        if (action is not (KeyAction.SettingsNextTab or KeyAction.SettingsPrevTab)) return;
        if (SwitchTab(action == KeyAction.SettingsNextTab ? 1 : -1)) e.Handled = true;
    }

    /// <summary>Goes to the next (1) or previous (-1) page and starts over at the ends.</summary>
    internal bool SwitchTab(int step)
    {
        if (_vm == null) return false;
        // The visible nav rail buttons, in order (the Developer tab is hidden outside dev mode).
        var tabs = SettingsNavRail.GetVisualDescendants().OfType<Button>()
            .Where(b => b.Classes.Contains("nav") && b.IsEffectivelyVisible && b.CommandParameter is string)
            .Select(b => (string)b.CommandParameter!).Distinct().ToList();
        if (tabs.Count == 0) return false;
        var index = System.Math.Max(0, tabs.IndexOf(_vm.CurrentSettingsPage));
        _vm.NavigateSettingsCommand.Execute(tabs[(index + step + tabs.Count) % tabs.Count]);
        return true;
    }

    private void Detach()
    { 
        if (_vm != null) _vm.PropertyChanged -= OnVmChanged; 
        _vm = null; 
    }

    private void OnVmChanged(object? s, PropertyChangedEventArgs e)
    {
        if (_vm == null) return;
        if (e.PropertyName == nameof(SettingsViewModel.CurrentSettingsPage)) 
            ShowPage(_vm.CurrentSettingsPage);
        else if (e.PropertyName == nameof(SettingsViewModel.IsSettingsSidebarCollapsed))
            ScheduleBead();
    }

    private void OnEffectsTierChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(EffectsTierResolver.Current)) return;
        Dispatcher.UIThread.Post(() =>
        {
            ApplyEffectsTier();
            ScheduleBead();
        }, DispatcherPriority.Background);
    }

    private void ApplyEffectsTier()
    {
        var minimal = EffectsTierResolver.Shared.Current == EffectsTier.Minimal;
        if (minimal)
        {
            if (!Classes.Contains("effects-minimal")) Classes.Add("effects-minimal");
            SettingsNavRail.Transitions = null;
            SpineBead.Transitions = null;
            SpineBead.Opacity = 0;
        }
        else
        {
            Classes.Remove("effects-minimal");
            SettingsNavRail.Transitions = _navRailTransitions;
            SpineBead.Transitions = _beadTransitions;
        }
    }

    private static Control Build(string k) => k switch
    {
        "General" => new GeneralTab(), 
        "Appearance" => new AppearanceTab(), 
        "Desktop" => new DesktopTab(),
        "Audio" => new AudioTab(),
        "Downloads" => new DownloadsTab(), 
        "Integrations" => new IntegrationsTab(), 
        "ApiKeys" => new ApiKeysTab(),
        "SmartFeatures" => new SmartSortingTab(), 
        "Maintenance" => new MaintenanceTab(), 
        "Updates" => new UpdatesTab(),
        "About" => new AboutTab(), 
        "Help" => new HelpTab(), 
        _ => new DevTab()
    };

    private void ShowPage(string key)
    {
        if (!_pages.TryGetValue(key, out var page))
        {
            page = Build(key);
            page.DataContext = DataContext;
            _pages[key] = page;
        }
        PageHost.PageTransition = EffectsTierResolver.Shared.Current == EffectsTier.Minimal
            ? new CrossFade(System.TimeSpan.Zero) // null would strand a page that is mid-fade at opacity 0 (blank tab)
            : new CrossFade(System.TimeSpan.FromMilliseconds(200));
        PageHost.Show(page);
        // A cached page keeps its old scroll offset (or scrolls to a focused control); open every tab at the top.
        if ((page as ContentControl)?.Content is ScrollViewer sv)
        {
            void Top() => sv.Offset = default;
            Top();
            Dispatcher.UIThread.Post(Top, DispatcherPriority.Background);
            DispatcherTimer.RunOnce(Top, System.TimeSpan.FromMilliseconds(300)); // a focused control can scroll itself into view after layout
        }

        if (key == "Integrations" && _vm != null)
            _vm.Hub.RefreshAll();
        
        ScheduleBead();
    }

    private void ScheduleBead()
    {
        if (EffectsTierResolver.Shared.Current == EffectsTier.Minimal)
        {
            SpineBead.Opacity = 0;
            return;
        }
        Dispatcher.UIThread.Post(UpdateBead, DispatcherPriority.Loaded);
        DispatcherTimer.RunOnce(UpdateBead, System.TimeSpan.FromMilliseconds(230));
    }

    private void UpdateBead()
    {
        if (EffectsTierResolver.Shared.Current == EffectsTier.Minimal)
        {
            SpineBead.Opacity = 0;
            return;
        }

        var active = this.GetVisualDescendants().OfType<Button>()
            .FirstOrDefault(b => b.Classes.Contains("nav") && b.Classes.Contains("active"));
        if (active == null)
        {
            SpineBead.Opacity = 0;
            return;
        }
        if (active.TranslatePoint(new Point(0, active.Bounds.Height / 2), SpineCanvas) is not { } p) return;
        var y = p.Y - 12;

        if (!_beadPlaced || SpineBead.Opacity == 0)
        {
            // Reappear at the target row without sliding across the rail
            SpineBead.Transitions = null;
            Canvas.SetTop(SpineBead, y);
            SpineBead.Transitions = _beadTransitions;
            SpineBead.Opacity = 1;
            _beadPlaced = true;
        }
        else
        {
            Canvas.SetTop(SpineBead, y);
        }
    }
}