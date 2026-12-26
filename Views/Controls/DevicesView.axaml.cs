using Avalonia.Controls;
using Avalonia;
using NullWave.Models;
using NullWave.ViewModels.Settings;

namespace NullWave.Views.Controls;

public partial class DevicesView : UserControl
{
    public DevicesView() => InitializeComponent();

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        (DataContext as DevicesViewModel)?.PageOpened();
    }

    private void OnKindLoaded(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (sender is ComboBox { DataContext: DeviceRow row } box) box.SelectedIndex = row.Device.IsMine ? 1 : 0;
    }

    private void OnKindChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (sender is ComboBox { DataContext: DeviceRow row, SelectedIndex: 0 or 1 } box && DataContext is DevicesViewModel vm)
            vm.SetMine(row.Device, box.SelectedIndex == 1);
    }

    private void OnRemote(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: DeviceRow row } || DataContext is not DevicesViewModel vm) return;
        var remote = new Dialogs.RemoteWindow(vm, row.Device);
        if (TopLevel.GetTopLevel(this) is Window owner) remote.Show(owner);
        else remote.Show();
    }

    private void OnSync(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (sender is Button { DataContext: DeviceRow row } && DataContext is DevicesViewModel vm) vm.OpenSync?.Invoke(row.Device);
    }

    private void OnAccessLoaded(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (sender is ComboBox { DataContext: DeviceRow row } box) box.SelectedIndex = (int)row.Device.Access;
    }

    private void OnAccessChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (sender is ComboBox { DataContext: DeviceRow row, SelectedIndex: >= 0 and <= 2 } box && DataContext is DevicesViewModel vm)
            vm.SetAccess(row.Device, (DeviceAccess)box.SelectedIndex);
    }
}
