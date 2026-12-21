using System.Linq;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NullWave.ViewModels;

namespace NullWave.Views.Settings;

public partial class AppearanceTab : UserControl
{
    public AppearanceTab() => InitializeComponent();

    /// <summary>Alt+Up and Alt+Down move the section the focus is in. The rows are made again after a move, so the focus follows to the same section.</summary>
    private void OnSectionKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyModifiers != KeyModifiers.Alt || e.Key is not (Key.Up or Key.Down)) return;
        if (sender is not Control { DataContext: SidebarSectionRow row } || DataContext is not SettingsViewModel vm) return;
        e.Handled = true;
        if (e.Key == Key.Up ? !row.CanMoveUp : !row.CanMoveDown) return;
        (e.Key == Key.Up ? vm.MoveSidebarSectionUpCommand : vm.MoveSidebarSectionDownCommand).Execute(row.Id);
        Dispatcher.UIThread.Post(() => SectionRows.GetVisualDescendants().OfType<ToggleSwitch>()
            .FirstOrDefault(t => t.DataContext is SidebarSectionRow r && r.Id == row.Id)?.Focus(NavigationMethod.Directional), DispatcherPriority.Loaded);
    }
}
