using Avalonia.Controls;
using Avalonia.Interactivity;
using NullWave.Helpers;
using NullWave.ViewModels.Dialogs;

namespace NullWave.Views.Settings;

public partial class GeneralTab : UserControl
{
    public GeneralTab() => InitializeComponent();

    private async void OnEditShortcutsClick(object? sender, RoutedEventArgs e)
    {
        var dialog = new Dialogs.KeymapEditorWindow { DataContext = new KeymapEditorViewModel(NullWavePaths.KeymapPath) };
        if (TopLevel.GetTopLevel(this) is Window owner) await dialog.ShowDialog(owner);
        else dialog.Show();
    }
}
