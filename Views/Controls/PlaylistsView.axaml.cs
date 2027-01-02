using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;
using NullWave.ViewModels;
using NullWave.ViewModels.Base;

namespace NullWave.Views.Controls;

public partial class PlaylistsView : DockPanel
{
    private static readonly DataFormat<Track> TrackFormat = DataFormat.CreateInProcessFormat<Track>("nullwave-playlist-track");
    private readonly RowDrag _drag;

    public PlaylistsView()
    {
        InitializeComponent();
        _drag = new RowDrag(TrackList);
        // Tunnel, so Alt+Up/Down reach us before the list moves its selection.
        TrackList.AddHandler(KeyDownEvent, OnTrackListKeyDown, RoutingStrategies.Tunnel);
        // Enter plays the focused row, like double-click. Tunnel: the list consumes Enter for selection.
        AddHandler(KeyDownEvent, (_, e) =>
        {
            if (e is not { Key: Key.Enter, KeyModifiers: KeyModifiers.None, Source: ListBoxItem { DataContext: Track track } }) return;
            if (DataContext is MainViewModel vm) vm.Player.PlayPlaylist(vm.Playlist.Listed(), track);
            e.Handled = true;
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
    }

    // --- Lazy row menus (parity with TrackListView) ---

    private void OnListContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        if (sender is not ListBox list) return;
        var track = Menus.TrackMenu.SongAt(e.Source as Visual);
        if (track == null) return;
        e.Handled = true;
        BuildRowMenu(track).ShowAt(list, true);
    }

    private void OnRowMenuClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button btn) return;
        var track = Menus.TrackMenu.SongAt(btn);
        if (track == null) return;
        BuildRowMenu(track).ShowAt(btn);
    }

    private void OnTransitionMarkClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel root && Menus.TrackMenu.SongAt(sender as Visual) is { } song && root.Playlist.BeforeTransition(song) is { } before)
            _ = Menus.TrackMenu.TransitionAsync(root, before, song);
    }

    private MenuFlyout BuildRowMenu(Track track)
    {
        if (DataContext is not MainViewModel root) return new MenuFlyout();
        return Menus.TrackMenu.Build(root, root.Library, track, root.Playlist.SelectedTracks.ToList(), Menus.TrackMenuSurface.Playlist);
    }

    private void OnTrackSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (sender is not ListBox list) return;
        if (list.SelectedItems?.Count != 1) return;
        if (list.SelectedItem is not Track track) return;
        if (DataContext is not MainViewModel vm || vm.Playlist.IsRestoringSelection) return;
        vm.Playlist.OpenTrackDetail(track);
    }

    private void OnTrackDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (!TrackListView.IsOnRow(e)) return;
        var track = (e.Source as Control)?.DataContext as Track
                    ?? (sender as ListBox)?.SelectedItem as Track;
        if (track != null && DataContext is not null && DataContext is MainViewModel vm)
            vm.Player.PlayPlaylist(vm.Playlist.Listed(), track);
    }

    // A handle on a selected row moves the whole selection, any other handle only its own row.
    private IReadOnlyList<Track> WithSelection(MainViewModel vm, Track track) =>
        vm.Playlist.SelectedTracks.Contains(track) ? vm.Playlist.SelectedTracks.ToList() : [track];

    private async void OnDragHandlePressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        if (sender is not Control { DataContext: Track track } || DataContext is not MainViewModel vm) return;
        e.Handled = true; // or the press would reduce the selection to this row
        var data = new DataTransfer();
        data.Add(DataTransferItem.Create(TrackFormat, track));
        await _drag.RunAsync(e, data, WithSelection(vm, track));
    }

    /// <summary>Moving down lands after the row under the pointer, moving up lands before it.</summary>
    private static bool LandsBelow(MainViewModel vm, Track dragged, Track target) =>
        vm.Playlist.FilteredTracks.IndexOf(dragged) < vm.Playlist.FilteredTracks.IndexOf(target);

    private void OnRowDragEnter(object? sender, DragEventArgs e)
    {
        var dragged = e.DataTransfer.TryGetValue(TrackFormat);
        e.DragEffects = dragged != null ? DragDropEffects.Move : DragDropEffects.None;
        if (dragged == null || sender is not Border { DataContext: Track target, Child: Control row } || DataContext is not MainViewModel vm) return;
        _drag.Mark(_drag.Items.Contains(target) ? null : row, LandsBelow(vm, dragged, target));
    }

    private void OnRowDrop(object? sender, DragEventArgs e)
    {
        if (e.DataTransfer.TryGetValue(TrackFormat) is not { } dragged) return;
        if (sender is not Control { DataContext: Track target } || DataContext is not MainViewModel vm) return;
        var moved = _drag.Items.OfType<Track>().ToList();
        _drag.Mark(null, false);
        if (moved.Contains(target) || !vm.Playlist.MoveTracks(moved, target, LandsBelow(vm, dragged, target))) return;
        foreach (var track in moved) _drag.Land(track);
    }

    private void OnTrackListKeyDown(object? sender, KeyEventArgs e)
    {
        if (DataContext is not MainViewModel vm || !vm.Playlist.IsDragReorderEnabled) return;
        var direction = Keymap.Current.Match(KeyScope.Queue, e.Key, e.KeyModifiers, vm.Settings.SingleLetterShortcuts, TextInputFocus.IsWithin(e.Source)) switch
        {
            KeyAction.QueueMoveUp => -1,
            KeyAction.QueueMoveDown => 1,
            _ => 0,
        };
        var moved = vm.Playlist.SelectedTracks.ToList();
        if (direction == 0 || moved.Count == 0) return;
        e.Handled = true;
        if (!vm.Playlist.MoveTracks(moved, direction)) return;
        // The list was filled again: keep the moved rows selected and focused.
        Dispatcher.UIThread.Post(() =>
        {
            foreach (var track in moved.Where(t => !vm.Playlist.SelectedTracks.Contains(t))) vm.Playlist.SelectedTracks.Add(track);
            TrackList.ScrollIntoView(direction < 0 ? moved[0] : moved[^1]);
            TrackList.ContainerFromItem(moved[0])?.Focus();
        }, DispatcherPriority.Background);
    }
}