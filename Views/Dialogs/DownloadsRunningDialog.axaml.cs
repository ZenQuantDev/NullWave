using Avalonia.Controls;
using Avalonia.Interactivity;

namespace NullWave.Views.Dialogs;

public enum CloseChoice { StayOpen, Stop, Background }

/// <summary>Asked when the window is closed while songs are still downloading.</summary>
public partial class DownloadsRunningDialog : Window
{
    public DownloadsRunningDialog() => InitializeComponent();

    private void OnCancel(object? sender, RoutedEventArgs e) => Close(CloseChoice.StayOpen);
    private void OnStop(object? sender, RoutedEventArgs e) => Close(CloseChoice.Stop);
    private void OnBackground(object? sender, RoutedEventArgs e) => Close(CloseChoice.Background);
}
