using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using NullWave.Helpers;
using Avalonia.Input.Platform;
using NullWave.Services;
using NullWave.ViewModels;
using NullWave.Models; 
using NullWave.Helpers.Diagnostics;

namespace NullWave.Views.Settings;

public sealed record ShortcutGroup(string Title, System.Collections.Generic.IReadOnlyList<HelpKeyRow> Rows);

/// <summary>One shortcut in Help: each key binding is its own pill.</summary>
public sealed record HelpKeyRow(System.Collections.Generic.IReadOnlyList<string> Keys, string Label)
{
    public static HelpKeyRow From(string keys, string label) =>
        new(keys.Split("  /  ", System.StringSplitOptions.TrimEntries | System.StringSplitOptions.RemoveEmptyEntries), label); // Keymap.Rows joins with "  /  "
}

public partial class HelpTab : UserControl
{
    /// <summary>Set by the F1 shortcut: scroll to the shortcut list the next time the Help tab loads.</summary>
    internal static bool ScrollToShortcutsOnLoad;

    public HelpTab()
    {
        InitializeComponent();
        // The rows are built in code, so they follow a language switch by hand while the tab is shown.
        Unloaded += (_, _) => LocalizationService.Instance.PropertyChanged -= OnLanguageChanged;
        Loaded += (_, _) =>
        {
            LocalizationService.Instance.PropertyChanged -= OnLanguageChanged;
            LocalizationService.Instance.PropertyChanged += OnLanguageChanged;
            FillShortcuts();
            if (!ScrollToShortcutsOnLoad) return;
            ScrollToShortcutsOnLoad = false;
            Dispatcher.UIThread.Post(() => ShortcutsLabel.BringIntoView(new Avalonia.Rect(0, 0, ShortcutsLabel.Bounds.Width, 560)), DispatcherPriority.Background); // a tall target rect puts the heading near the top
        };
    }

    private void OnLanguageChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(LocalizationService.Version)) FillShortcuts();
    }

    // Controller buttons, in the order people look for them; matches GamepadMapper.
    private static readonly (string Keys, string Label)[] PadRows =
    [
        ("D-pad · L-stick", "Help_Pad_Move"), ("A", "Help_Pad_Select"), ("B", "Help_Pad_Back"), ("LB · RB", "Help_Pad_Shoulders"),
        ("LT · RT", "Help_Pad_Triggers"), ("R-stick", "Help_Pad_RightStick"), ("X", "Help_Pad_X"), ("Y", "Help_Pad_Y"),
        ("View", "Help_Pad_View"), ("Start", "Help_Pad_Start"),
    ];

    /// <summary>The heading a shortcut is listed under. It relies on the order of KeyAction.</summary>
    internal static string GroupOf(KeyAction action) => action switch
    {
        <= KeyAction.Mute => "Help_Keys_Playback",
        <= KeyAction.ShowShortcuts => "Help_Keys_Window",
        <= KeyAction.ShowFileBrowser => "Help_Keys_GoTo",
        _ => "Help_Keys_QueueSettings",
    };

    private void FillShortcuts()
    {
        var loc = LocalizationService.Instance;
        ShortcutsList.ItemsSource = Keymap.Current.Rows()
            .GroupBy(r => GroupOf(r.Action))
            .Select(g => new ShortcutGroup(loc[g.Key], g.Select(r => HelpKeyRow.From(r.Keys, loc["Shortcut_" + r.Action])).ToList()))
            .ToList();
        PadList.ItemsSource = PadRows.Select(p => new ShortcutRow(p.Keys, loc[p.Label])).ToList();
    }

    // Nothing is reset: the window shows the current choices. "Setup done" stays saved, so closing it half way is fine.
    private async void OnRunSetupClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is SettingsViewModel vm && TopLevel.GetTopLevel(this) is Window owner)
            await new NullWave.Views.Windows.OnboardingWindow(vm).ShowDialog(owner);
    }

    private async void OnCopyLogClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is SettingsViewModel vm)
            // Redact paths from the filtered log view
            await CopyAsync(DiagnosticsRedactor.RedactText(vm.LogViewer.FilteredLog));
    }

    private async void OnCopyDiagnosticsClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is SettingsViewModel vm)
            // Redact paths from the full diagnostics dump
            await CopyAsync(DiagnosticsRedactor.RedactText(vm.BuildDiagnosticsText()));
    }

    private async Task CopyAsync(string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
        if (clipboard == null) return;
        await clipboard.SetTextAsync(text);
        ToastService.Instance.Show(LocalizationService.Instance["Help_CopiedRedacted"], ToastType.Success);
    }
}