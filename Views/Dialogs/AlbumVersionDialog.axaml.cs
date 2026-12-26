using Avalonia.Controls;
using Avalonia.Interactivity;
using NullWave.ViewModels.Dialogs;

namespace NullWave.Views.Dialogs;

/// <summary>"Find the album version": shows the results of <see cref="AlbumVersionViewModel"/>. The result is true when the song has another file.</summary>
public partial class AlbumVersionDialog : Window
{
    public AlbumVersionDialog() => InitializeComponent();

    public AlbumVersionDialog(AlbumVersionViewModel vm) : this()
    {
        DataContext = vm;
        vm.Finished += () => Close(true);
        Opened += (_, _) => _ = vm.StartAsync();
        Closing += (_, e) => e.Cancel = vm.IsSwapping; // a moment
        Closed += (_, _) => _ = vm.CloseAsync();
    }

    private void OnClose(object? sender, RoutedEventArgs e) => Close(false);
}
