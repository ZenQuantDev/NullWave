using Avalonia.Controls;
using Avalonia.Input;
using NullWave.ViewModels.Dialogs;

namespace NullWave.Views.Dialogs;

public partial class OnlineSearchDialog : Window
{
    public OnlineSearchDialog()
    {
        InitializeComponent();
        Opened += (_, _) => QueryBox.Focus();
        Closed += (_, _) => { Vm?.StopListening(); Vm?.Cancel(); };
        SearchButton.Click += (_, _) => Search();
        AddButton.Click += async (_, _) => { if (Vm is { } vm) await vm.AddSelectedAsync(download: false); };
        DownloadButton.Click += async (_, _) => { if (Vm is { } vm) await vm.AddSelectedAsync(download: true); };
        QueryBox.KeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; Search(); } };
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
    }

    private OnlineSearchViewModel? Vm => DataContext as OnlineSearchViewModel;

    private async void Search()
    {
        if (Vm is { } vm) await vm.SearchAsync();
    }
}
