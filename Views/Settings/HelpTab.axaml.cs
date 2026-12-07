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

public partial class HelpTab : UserControl
{
    /// <summary>Set by the F1 shortcut: scroll to the shortcut list the next time the Help tab loads.</summary>
    internal static bool ScrollToShortcutsOnLoad;

    public HelpTab()
    {
        InitializeComponent();
        ShortcutsList.ItemsSource = Keymap.Current.Rows()
            .Select(r => new ShortcutRow(r.Keys, LocalizationService.Instance["Shortcut_" + r.Action]))
            .ToList();
        Loaded += (_, _) =>
        {
            if (!ScrollToShortcutsOnLoad) return;
            ScrollToShortcutsOnLoad = false;
            Dispatcher.UIThread.Post(() => ShortcutsLabel.BringIntoView(new Avalonia.Rect(0, 0, ShortcutsLabel.Bounds.Width, 560)), DispatcherPriority.Background); // a tall target rect puts the heading near the top
        };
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