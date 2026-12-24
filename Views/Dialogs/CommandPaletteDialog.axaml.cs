using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using NullWave.ViewModels.Dialogs;

namespace NullWave.Views.Dialogs;

public partial class CommandPaletteDialog : Window
{
    public CommandPaletteDialog()
    {
        InitializeComponent();
        Opened += (_, _) => QueryBox.Focus();
        Deactivated += (_, _) => { if (IsVisible) Close(); };   // clicking elsewhere dismisses it, like a menu
        AddHandler(KeyDownEvent, OnKeyDown, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        Rows.Tapped += (_, e) => { if ((e.Source as Visual)?.FindAncestorOfType<ListBoxItem>(includeSelf: true) != null) Run(); };   // a row, not the scroll bar
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (DataContext is not CommandPaletteViewModel vm) return;
        switch (e.Key)
        {
            case Key.Down: vm.Move(1); Rows.ScrollIntoView(vm.Selected!); break;
            case Key.Up: vm.Move(-1); Rows.ScrollIntoView(vm.Selected!); break;
            case Key.Enter: Run(); break;
            case Key.Escape: Close(); break;
            default: return;
        }
        e.Handled = true;
    }

    private void Run()
    {
        if (DataContext is not CommandPaletteViewModel { Selected: { } item }) return;
        var owner = Owner as Window;
        var run = item.Run;
        Close();
        // Run once the dialog is gone: a command that opens a window or moves focus while it still closes can leave the main window minimized.
        Avalonia.Threading.Dispatcher.UIThread.Post(() => { owner?.Activate(); run(); }, Avalonia.Threading.DispatcherPriority.Background);
    }
}
