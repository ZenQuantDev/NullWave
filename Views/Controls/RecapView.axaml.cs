using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;
using NullWave.ViewModels;

namespace NullWave.Views.Controls;

public partial class RecapView : UserControl
{
    public RecapView() => InitializeComponent();

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsVisibleProperty && IsVisible) Dispatcher.UIThread.Post(() => CloseButton.Focus(), DispatcherPriority.Loaded);
    }

    private async void OnSaveClicked(object? sender, RoutedEventArgs e)
    {
        if (DataContext is RecapViewModel vm && TopLevel.GetTopLevel(this) is Window owner
            && await ControlPicture.SaveWithPicker(owner, Picture, "Recap_Save", $"NullWave-{vm.Year}", scale: 1))
            ToastService.Instance.Show(LocalizationService.Instance["Toast_Recap_Saved"], ToastType.Success);
    }
}
