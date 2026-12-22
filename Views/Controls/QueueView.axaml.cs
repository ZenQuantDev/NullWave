using System;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;
using NullWave.ViewModels;

namespace NullWave.Views.Controls;

public partial class QueueView : UserControl
{
    private static readonly DataFormat<QueueEntry> QueueEntryFormat =
        DataFormat.CreateInProcessFormat<QueueEntry>("QueueEntry");

    private Control? _dropRow;

    public QueueView()
    {
        InitializeComponent();
        // Enter plays the focused row, like double-click. Tunnel: the list consumes Enter for selection.
        AddHandler(KeyDownEvent, (_, e) =>
        {
            if (e is not { Key: Key.Enter, KeyModifiers: KeyModifiers.None, Source: ListBoxItem { DataContext: QueueEntry entry } }) return;
            (DataContext as MainViewModel)?.Queue.PlayNowCommand.Execute(entry);
            e.Handled = true;
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        QueueTrackList.AddHandler(KeyDownEvent, OnQueueTrackListKeyDown, RoutingStrategies.Tunnel);
    }

    private void OnTrackDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (!TrackListView.IsOnRow(e)) return;
        if (sender is Control control && control.Tag is QueueEntry entry)
        {
            if (DataContext is MainViewModel vm)
                vm.Queue.PlayNowCommand.Execute(entry);
        }
    }

    // Same menu look as everywhere else, with queue-specific actions.
    private void OnQueueContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        if (DataContext is not MainViewModel vm) return;
        QueueEntry? entry = null;
        for (var v = e.Source as Avalonia.Visual; v != null && entry == null; v = Avalonia.VisualTree.VisualExtensions.GetVisualParent(v))
            entry = (v as Control)?.DataContext as QueueEntry;
        if (entry == null) return;
        e.Handled = true;
        var L = LocalizationService.Instance;
        var t = entry.Track;
        Menus.AppMenu.Build(new object?[]
        {
            Menus.AppMenu.Item(L["ContextMenu_Play"], Material.Icons.MaterialIconKind.Play, vm.Queue.PlayNowCommand, entry),
            Menus.AppMenu.Item(L["ContextMenu_MoveUp"], Material.Icons.MaterialIconKind.ArrowUp, vm.Queue.MoveUpCommand, entry),
            Menus.AppMenu.Item(L["ContextMenu_MoveDown"], Material.Icons.MaterialIconKind.ArrowDown, vm.Queue.MoveDownCommand, entry),
            Menus.AppMenu.Sep(),
            Menus.AppMenu.Action(L["ContextMenu_ViewDetails"], Material.Icons.MaterialIconKind.InformationOutline, () => vm.Detail.OpenFor(t)),
            Menus.AppMenu.Item(L["ContextMenu_AddToPlaylist"], Material.Icons.MaterialIconKind.PlaylistMusicOutline, vm.AddTrackToPlaylistCommand, t),
            Menus.AppMenu.Item(L["Queue_Save"], Material.Icons.MaterialIconKind.PlaylistPlus, vm.SaveQueueCommand, null, "Ctrl+S"),
            Menus.AppMenu.Sep(),
            Menus.AppMenu.Danger(L["ContextMenu_RemoveFromQueue"], vm.Queue.RemoveFromQueueCommand, entry, "Del"),
        }).ShowAt(QueueTrackList, true);
    }

    // Tunnel, so Alt+Up/Down reach us before the ListBox moves its selection.
    private void OnQueueTrackListKeyDown(object? sender, KeyEventArgs e)
    {
        if (DataContext is not MainViewModel vm) return;
        var action = Keymap.Current.Match(KeyScope.Queue, e.Key, e.KeyModifiers,
            vm.Settings.SingleLetterShortcuts, TextInputFocus.IsWithin(e.Source));
        if (action == KeyAction.QueueSave)
        {
            vm.SaveQueueCommand.Execute(null);
            e.Handled = true;
            return;
        }
        if (QueueTrackList.SelectedItem is not QueueEntry entry) return;
        switch (action)
        {
            case KeyAction.QueueRemove: vm.Queue.RemoveFromQueueCommand.Execute(entry); break;
            case KeyAction.QueueMoveUp: vm.Queue.MoveUpCommand.Execute(entry); Reselect(vm, entry); break;
            case KeyAction.QueueMoveDown: vm.Queue.MoveDownCommand.Execute(entry); Reselect(vm, entry); break;
            default: return;
        }
        e.Handled = true;
    }

    // The queue list is rebuilt after a move; keep the moved entry selected and focused.
    private void Reselect(MainViewModel vm, QueueEntry entry) => Dispatcher.UIThread.Post(() =>
    {
        var moved = vm.Queue.Tracks.FirstOrDefault(x => ReferenceEquals(x, entry));
        if (moved == null) return;
        QueueTrackList.SelectedItem = moved;
        QueueTrackList.ContainerFromItem(moved)?.Focus();
    }, DispatcherPriority.Background);

    private async void OnQueueItemPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        // The handle lies over the art, so right clicks and double clicks must pass through to the row.
        if (e.ClickCount > 1 || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        if (sender is Control { Parent: Control row, Tag: QueueEntry entry })
        {
            var dataTransfer = new DataTransfer();
            dataTransfer.Add(DataTransferItem.Create(QueueEntryFormat, entry));

            QueueTrackList.Classes.Set("motion", EffectsTierResolver.Shared.Current != EffectsTier.Minimal);
            row.Classes.Add("dragging");
            try { await DragDrop.DoDragDropAsync(e, dataTransfer, DragDropEffects.Move); }
            finally
            {
                row.Classes.Remove("dragging");
                MarkDropRow(null, false);
            }
        }
    }

    private void OnQueueItemDragEnter(object? sender, DragEventArgs e)
    {
        var entry = e.DataTransfer.TryGetValue(QueueEntryFormat);
        e.DragEffects = entry != null ? DragDropEffects.Move : DragDropEffects.None;
        if (entry == null || sender is not Control { Tag: QueueEntry target } row || DataContext is not MainViewModel vm) return;
        var from = vm.Queue.Tracks.IndexOf(entry);
        var to = vm.Queue.Tracks.IndexOf(target);
        // Moving down lands after the row under the pointer, moving up lands before it.
        MarkDropRow(from == to ? null : row, from < to);
    }

    // Cleared on entering another row, not on DragLeave: that also fires between a row's own children.
    private void MarkDropRow(Control? row, bool below)
    {
        _dropRow?.Classes.Remove("drop-above");
        _dropRow?.Classes.Remove("drop-below");
        _dropRow = row;
        row?.Classes.Add(below ? "drop-below" : "drop-above");
    }

    private void OnQueueItemDrop(object? sender, DragEventArgs e)
    {
        if (e.DataTransfer.TryGetValue(QueueEntryFormat) is not { } entry) return;
        if (sender is not Control control || control.Tag is not QueueEntry targetEntry) return;
        if (DataContext is not MainViewModel vm) return;

        var current = vm.Queue.Tracks;
        var newIndex = current.IndexOf(targetEntry);
        vm.Queue.MoveTrackTo(entry, newIndex);
        MarkDropRow(null, false);

        Dispatcher.UIThread.Post(() =>
        {
            if (QueueTrackList.ContainerFromItem(entry)?.GetVisualDescendants().OfType<Grid>()
                    .FirstOrDefault(g => g.Classes.Contains("draggable-row")) is not { } moved) return;
            moved.Classes.Remove("landed");
            moved.Classes.Add("landed"); // adding the class again replays the animation
        }, DispatcherPriority.Background);
    }
}