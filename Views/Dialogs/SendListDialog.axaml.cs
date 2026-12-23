using System.Collections.Generic;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Interactivity;
using NullWave.Models;
using NullWave.Services;
using NullWave.Services.P2P;

namespace NullWave.Views.Dialogs;

/// <summary>Shows exactly what another device will get before anything is sent. Result: the list, or null for Cancel.</summary>
public partial class SendListDialog : Window
{
    private readonly string _name;
    private readonly string? _description;
    private readonly IReadOnlyList<Track> _tracks;

    public SendListDialog() : this("", "", null, []) { }   // the designer

    public SendListDialog(string device, string name, string? description, IReadOnlyList<Track> tracks)
    {
        InitializeComponent();
        (_name, _description, _tracks) = (name, description, tracks);
        Heading.Text = string.Format(LocalizationService.Instance["Share_Heading"], name, LocalizationService.Instance.TrackCount(tracks.Count), device);
        NotesBox.IsVisible = tracks.Any(t => !string.IsNullOrWhiteSpace(t.Notes));
        FavoritesBox.IsVisible = tracks.Any(t => t.IsFavorite);
        Songs.ItemsSource = Build(covers: false).Songs;
    }

    private SharedList Build(bool covers) =>
        SharedList.From(_name, _description, _tracks, NotesBox.IsChecked == true, FavoritesBox.IsChecked == true, covers);

    private void OnChoice(object? sender, RoutedEventArgs e) => Songs.ItemsSource = Build(covers: false).Songs;
    private void OnCancel(object? sender, RoutedEventArgs e) => Close(null);
    private void OnSend(object? sender, RoutedEventArgs e) => Close(Build(CoversBox.IsChecked == true));
}
