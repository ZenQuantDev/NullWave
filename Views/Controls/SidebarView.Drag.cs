using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;
using NullWave.ViewModels;
using Serilog;

namespace NullWave.Views.Controls;

// Dragging sidebar rows. Every row is a Border.playlist-row whose Tag is the item. A row can be dropped on another
// row of its own box to change the order; a playlist also on a folder (move into it) or on the free area (out of it).
public partial class SidebarView
{
    private static readonly DataFormat<string> RowFormat = DataFormat.CreateInProcessFormat<string>("nullwave-sidebar-row");

    private RowDrag _drag = null!;
    private PointerPressedEventArgs? _press;
    private object? _pressedRow;
    private Point _pressPoint;
    private Border? _into;

    private void SetUpDragging()
    {
        _drag = new RowDrag(this);
        // handledEventsToo: the button inside a row swallows these.
        AddHandler(PointerPressedEvent, OnRowPressed, RoutingStrategies.Bubble, handledEventsToo: true);
        AddHandler(PointerMovedEvent, OnRowPointerMoved, RoutingStrategies.Bubble, handledEventsToo: true);
        AddHandler(PointerReleasedEvent, (_, _) => _press = null, RoutingStrategies.Bubble, handledEventsToo: true);
        AddHandler(DragDrop.DragOverEvent, OnRowDragOver);
        AddHandler(DragDrop.DropEvent, OnRowDrop);
    }

    private static Border? RowAt(object? source) =>
        (source as Visual)?.GetSelfAndVisualAncestors().OfType<Border>().FirstOrDefault(b => b.Tag != null && b.Classes.Contains("playlist-row"));

    // Playlists can always be dragged (into a folder); the other rows only while the pencil button is on.
    private void OnRowPressed(object? sender, PointerPressedEventArgs e)
    {
        _press = null;
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed || DataContext is not MainViewModel vm) return;
        if ((e.Source as Visual)?.FindAncestorOfType<Button>(includeSelf: true)?.Classes.Contains("sidebar-action") == true) return;
        if (RowAt(e.Source)?.Tag is not { } row || (row is not Playlist && !vm.IsCustomizingSidebar)) return;
        (_press, _pressedRow, _pressPoint) = (e, row, e.GetPosition(this));
    }

    private async void OnRowPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_press is not { } press || _pressedRow is not { } row || DataContext is not MainViewModel vm) return;
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) { _press = null; return; }
        var moved = e.GetPosition(this) - _pressPoint;
        if (moved.X * moved.X + moved.Y * moved.Y < 64) return; // 8 pixels: less is a click
        _press = null;
        e.Pointer.Capture(null); // the button under the pointer lets go, so the drop is not also a click

        var item = new DataTransferItem();
        item.Set(RowFormat, SidebarRows.Key(row));
        var data = new DataTransfer();
        data.Add(item);
        vm.Nav.IsReorderDragging = row is NavItem { Type: NavItemType.PinnedPlaylist };
        try { await _drag.RunAsync(press, data, [row]); }
        catch (Exception ex) { Log.Warning(ex, "[SidebarView] Dragging a sidebar row failed"); }
        finally
        {
            vm.Nav.IsReorderDragging = false;
            MarkInto(null);
        }
    }

    private void OnRowDragOver(object? sender, DragEventArgs e)
    {
        if (_drag.Items.FirstOrDefault() is not { } dragged || DataContext is not MainViewModel vm) return;
        var row = RowAt(e.Source);
        var distance = vm.SidebarRowDistance(dragged, row?.Tag);
        var into = distance == 0 && !Equals(row?.Tag, dragged) ? DropArea(dragged, e.Source) : null;
        _drag.Mark(distance == 0 ? null : row, distance > 0);
        MarkInto(into);
        e.DragEffects = distance != 0 || into != null ? DragDropEffects.Move : DragDropEffects.None;
        e.Handled = true;
    }

    private void OnRowDrop(object? sender, DragEventArgs e)
    {
        if (_drag.Items.FirstOrDefault() is not { } dragged || DataContext is not MainViewModel vm) return;
        e.Handled = true;
        var row = RowAt(e.Source);
        if (vm.MoveSidebarRow(dragged, vm.SidebarRowDistance(dragged, row?.Tag))) { _drag.Land(dragged); return; }
        if (Equals(row?.Tag, dragged) || DropArea(dragged, e.Source) is not { } area || MovablePlaylist(dragged) is not { } playlist) return;

        if (area.Tag is SidebarFolderNode node) vm.Nav.MovePlaylistToFolder(playlist.Id, node.Folder.Id);
        else if (dragged is NavItem) vm.Nav.UnpinPlaylist(playlist.Id);
        else vm.Nav.MovePlaylistToFolder(playlist.Id, null);
    }

    /// <summary>The playlist behind a row; null for a row that is none and for smart playlists, which stay where they are.</summary>
    private static Playlist? MovablePlaylist(object row) =>
        (row as Playlist ?? (row as NavItem)?.Playlist) is { } p && SmartPlaylistIds.ToDefId(p.Id) == null ? p : null;

    /// <summary>The folder row or the free area under the pointer that this row could move into; null when there is none.</summary>
    private static Border? DropArea(object dragged, object? source)
    {
        if (MovablePlaylist(dragged) == null) return null;
        if (RowAt(source) is { Tag: SidebarFolderNode } folder) return folder;
        return (source as Visual)?.GetSelfAndVisualAncestors().OfType<Border>().FirstOrDefault(b => b.Tag as string == SidebarSections.Unpinned);
    }

    private void MarkInto(Border? area)
    {
        if (_into == area) return;
        _into?.Classes.Remove("drop-target");
        _into = area;
        area?.Classes.Add("drop-target");
    }
}
