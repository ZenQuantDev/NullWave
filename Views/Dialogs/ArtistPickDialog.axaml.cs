using System.Threading;
using Avalonia.Controls;
using Avalonia.Interactivity;
using NullWave.Plugins.Contracts;
using NullWave.ViewModels;

namespace NullWave.Views.Dialogs;

/// <summary>"Which one do you mean?" The result is the chosen artist, or null.</summary>
public partial class ArtistPickDialog : Window
{
    private readonly CancellationTokenSource _closed = new();

    public ArtistPickDialog() => InitializeComponent();

    public ArtistPickDialog(ArtistPickViewModel vm) : this()
    {
        DataContext = vm;
        Opened += (_, _) => _ = vm.StartAsync(_closed.Token);
        Closed += (_, _) => _closed.Cancel();
    }

    private void OnPick(object? sender, RoutedEventArgs e) => Close((sender as Control)?.DataContext as ArtistHit);
    private void OnNone(object? sender, RoutedEventArgs e) => Close(null);
}
