using Avalonia.Controls;
using Avalonia.Input;
using NullWave.ViewModels;

namespace NullWave.Views.Settings;

public partial class SmartSortingTab : UserControl
{
    public SmartSortingTab()
    {
        InitializeComponent();
    }

    private void OnCityKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || DataContext is not SettingsViewModel vm || !vm.FindCityCommand.CanExecute(null)) return;
        vm.FindCityCommand.Execute(null);
        e.Handled = true;
    }
}
