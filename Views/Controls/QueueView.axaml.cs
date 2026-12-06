using System;
using Avalonia.Controls;
using Avalonia.Input;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;
using NullWave.ViewModels;

namespace NullWave.Views.Controls;

public partial class QueueView : UserControl
{
    private static readonly DataFormat<QueueEntry> QueueEntryFormat =
        DataFormat.CreateInProcessFormat<QueueEntry>("QueueEntry");

    public QueueView()
    {
        InitializeComponent();
    }

    private void OnTrackDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (sender is Control control && control.Tag is QueueEntry entry)
        {
            if (DataContext is MainViewModel vm)
                vm.Queue.PlayNowCommand.Execute(entry.Track);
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
            Menus.AppMenu.Item(L["ContextMenu_Play"], Material.Icons.MaterialIconKind.Play, vm.Queue.PlayNowCommand, t),
            Menus.AppMenu.Item(L["ContextMenu_MoveUp"], Material.Icons.MaterialIconKind.ArrowUp, vm.Queue.MoveUpCommand, t),
            Menus.AppMenu.Item(L["ContextMenu_MoveDown"], Material.Icons.MaterialIconKind.ArrowDown, vm.Queue.MoveDownCommand, t),
            Menus.AppMenu.Sep(),
            Menus.AppMenu.Action(L["ContextMenu_ViewDetails"], Material.Icons.MaterialIconKind.InformationOutline, () => vm.Detail.OpenFor(t)),
            Menus.AppMenu.Item(L["ContextMenu_AddToPlaylist"], Material.Icons.MaterialIconKind.PlaylistMusicOutline, vm.AddTrackToPlaylistCommand, t),
            Menus.AppMenu.Sep(),
            Menus.AppMenu.Danger(L["ContextMenu_RemoveFromQueue"], vm.Queue.RemoveFromQueueCommand, entry, "Del"),
        }).ShowAt(QueueTrackList, true);
    }

    private void OnQueueTrackListKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Delete || TextInputFocus.IsWithin(e.Source)) return;
        if (DataContext is not MainViewModel vm || QueueTrackList.SelectedItem is not QueueEntry entry) return;

        vm.Queue.RemoveFromQueueCommand.Execute(entry);
        e.Handled = true;
    }

    private async void OnQueueItemPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is Control control && control.Tag is QueueEntry entry)
        {
            var dataTransfer = new DataTransfer();
            dataTransfer.Add(DataTransferItem.Create(QueueEntryFormat, entry));

            await DragDrop.DoDragDropAsync(e, dataTransfer, DragDropEffects.Move);
        }
    }

    private void OnQueueItemDragEnter(object? sender, DragEventArgs e)
    {
        e.DragEffects = e.DataTransfer.Contains(QueueEntryFormat)
            ? DragDropEffects.Move
            : DragDropEffects.None;
    }

    private void OnQueueItemDragLeave(object? sender, DragEventArgs e)
    {
        e.DragEffects = DragDropEffects.None;
    }

    private void OnQueueItemDrop(object? sender, DragEventArgs e)
    {
        if (e.DataTransfer.TryGetValue(QueueEntryFormat) is not { } entry) return;
        if (sender is not Control control || control.Tag is not QueueEntry targetEntry) return;
        if (DataContext is not MainViewModel vm) return;

        var current = vm.Queue.Tracks;
        var newIndex = current.IndexOf(targetEntry);
        vm.Queue.MoveTrackTo(entry.Track, newIndex);
    }
}