using Avalonia.Controls;
using Avalonia.Input;
using NullWave.ViewModels.Dialogs;

namespace NullWave.Views.Dialogs;

public partial class KeymapEditorWindow : Window
{
    public KeymapEditorWindow()
    {
        InitializeComponent();
        // Tunnel: while a row waits for a key, the press must not reach buttons or the window's own shortcuts.
        AddHandler(KeyDownEvent, (_, e) =>
        {
            if (DataContext is KeymapEditorViewModel vm && vm.Capture(e.Key, e.KeyModifiers)) e.Handled = true;
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
    }
}
