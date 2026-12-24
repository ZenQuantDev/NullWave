using System;
using System.Collections.ObjectModel;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Interactivity;
using NullWave.Models;
using NullWave.Services;

namespace NullWave.Views.Dialogs;

public partial class AddToPlaylistDialog : Window
{
    private readonly PlaylistService? _playlists;
    private readonly ObservableCollection<Playlist> _filtered = new();

    public AddToPlaylistDialog() { InitializeComponent(); }

    public AddToPlaylistDialog(PlaylistService playlists) : this()
    {
        _playlists = playlists;
        PlaylistList.ItemsSource = _filtered;
        Refresh("");
    }

    private void Refresh(string query)
    {
        if (_playlists == null) return;
        var chosen = PlaylistList.SelectedItem; // the list forgets it when it is filled again
        _filtered.Clear();
        foreach (var p in _playlists.GetAll()
                     .Where(p => string.IsNullOrWhiteSpace(query) || p.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
                     .OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase))
            _filtered.Add(p);
        PlaylistList.SelectedItem = chosen;
    }

    private void OnSearchChanged(object? sender, TextChangedEventArgs e) => Refresh(SearchBox.Text ?? "");

    private async void OnNewPlaylist(object? sender, RoutedEventArgs e)
    {
        var name = await new CreatePlaylistDialog().ShowDialog<string?>(this);
        if (string.IsNullOrWhiteSpace(name) || _playlists == null) return;
        var created = _playlists.Create(_playlists.FreeName(name));
        SearchBox.Text = ""; // the search could hide the new playlist, and OK would then add nothing
        Refresh("");
        PlaylistList.SelectedItem = created;
    }

    private void OnOk(object? sender, RoutedEventArgs e) => Close(PlaylistList.SelectedItem as Playlist);
    private void OnCancel(object? sender, RoutedEventArgs e) => Close(null);
}