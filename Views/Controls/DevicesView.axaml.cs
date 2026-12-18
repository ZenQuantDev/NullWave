using Avalonia.Controls;
using NullWave.Models;
using NullWave.ViewModels.Settings;

namespace NullWave.Views.Controls;

public partial class DevicesView : UserControl
{
    public DevicesView() => InitializeComponent();

    private void OnAccessLoaded(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (sender is ComboBox { DataContext: PairedDevice d } box) box.SelectedIndex = (int)d.Access;
    }

    private void OnAccessChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (sender is ComboBox { DataContext: PairedDevice d, SelectedIndex: >= 0 and <= 2 } box && DataContext is DevicesViewModel vm)
            vm.SetAccess(d, (DeviceAccess)box.SelectedIndex);
    }
}
