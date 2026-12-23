using NullWave.Helpers;
using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NullWave.Helpers.Logging;
using NullWave.Models;
using NullWave.Services;
using NullWave.ViewModels;
using Serilog;

namespace NullWave.Views.Controls;

public partial class SidebarView : Border
{
    private static readonly DataFormat<Playlist> PlaylistFormat =
        DataFormat.CreateInProcessFormat<Playlist>("nullwave-playlist");
    private static readonly DataFormat<NavItem> NavItemFormat =
        DataFormat.CreateInProcessFormat<NavItem>("nullwave-navitem");

    private PointerPressedEventArgs? _pendingDragArgs;
    private Playlist? _pendingDragPlaylist;
    private NavItem? _pendingDragNavItem;
    private Point _dragStart;
    private readonly HashSet<NavItem> _observedNavItems = new();
    private readonly HashSet<SourceFilterViewModel> _observedSourceFilters = new();
    private MainViewModel? _mainViewModel;
    private Transitions? _beadTransitions;
    private Transitions? _sidebarTransitions;
    private bool _beadPlaced;

    public SidebarView()
    {
        InitializeComponent();
        _beadTransitions = SidebarBead.Transitions;
        _sidebarTransitions = Transitions;
        DataContextChanged += (_, _) => AttachToViewModel();
        AttachedToVisualTree += (_, _) => ScheduleBead();
        ResourcesChanged += (_, _) => ScheduleBead();   // a density change moves the rows
        // handledEventsToo: inner Buttons swallow PointerPressed; we must still see it.
        this.AddHandler(InputElement.PointerPressedEvent, OnRowDragPointerPressed,
            RoutingStrategies.Bubble, handledEventsToo: true);
        this.AddHandler(InputElement.PointerCaptureLostEvent, OnPointerCaptureLost,
            RoutingStrategies.Bubble, handledEventsToo: true);
    }

    private void AttachToViewModel()
    {
        if (_mainViewModel != null)
        {
            _mainViewModel.Nav.Items.CollectionChanged -= OnNavItemsChanged;
            _mainViewModel.Playlist.PropertyChanged -= OnPlaylistPropertyChanged;
            _mainViewModel.Library.PropertyChanged -= OnLibraryPropertyChanged;
            _mainViewModel.Library.SourceFilters.CollectionChanged -= OnSourceFiltersChanged;
            _mainViewModel.PropertyChanged -= OnMainViewModelPropertyChanged;
        }

        foreach (var item in _observedNavItems)
            item.PropertyChanged -= OnNavItemPropertyChanged;
        _observedNavItems.Clear();
        foreach (var filter in _observedSourceFilters)
            filter.PropertyChanged -= OnSourceFilterPropertyChanged;
        _observedSourceFilters.Clear();

        _mainViewModel = DataContext as MainViewModel;
        if (_mainViewModel != null)
        {
            _mainViewModel.Nav.Items.CollectionChanged += OnNavItemsChanged;
            _mainViewModel.Playlist.PropertyChanged += OnPlaylistPropertyChanged;
            _mainViewModel.Library.PropertyChanged += OnLibraryPropertyChanged;
            _mainViewModel.Library.SourceFilters.CollectionChanged += OnSourceFiltersChanged;
            _mainViewModel.PropertyChanged += OnMainViewModelPropertyChanged;
            ObserveNavItems();
            ObserveSourceFilters();
        }

        ApplyEffectsTier();
        ApplySectionOrder();
        ScheduleBead();
    }

    private void OnNavItemsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        ObserveNavItems();
        ScheduleBead();
    }

    private void ObserveNavItems()
    {
        if (_mainViewModel == null) return;
        var currentItems = _mainViewModel.Nav.Items.ToHashSet();
        foreach (var item in _observedNavItems.Where(item => !currentItems.Contains(item)).ToArray())
        {
            item.PropertyChanged -= OnNavItemPropertyChanged;
            _observedNavItems.Remove(item);
        }

        foreach (var item in currentItems)
        {
            if (_observedNavItems.Add(item))
                item.PropertyChanged += OnNavItemPropertyChanged;
        }
    }

    private void OnNavItemPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(NavItem.IsActive)) ScheduleBead();
    }

    private void OnPlaylistPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PlaylistViewModel.SelectedPlaylist)) ScheduleBead();
    }

    private void OnLibraryPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(LibraryViewModel.IsFavoritesView)
            or nameof(LibraryViewModel.IsRecentView)
            or nameof(LibraryViewModel.CurrentView)
            or nameof(LibraryViewModel.ActiveSourceFilter))
            ScheduleBead();
    }

    private void OnSourceFiltersChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        ObserveSourceFilters();
        ScheduleBead();
    }

    private void ObserveSourceFilters()
    {
        if (_mainViewModel == null) return;
        var currentFilters = _mainViewModel.Library.SourceFilters.ToHashSet();
        foreach (var filter in _observedSourceFilters.Where(filter => !currentFilters.Contains(filter)).ToArray())
        {
            filter.PropertyChanged -= OnSourceFilterPropertyChanged;
            _observedSourceFilters.Remove(filter);
        }

        foreach (var filter in currentFilters)
        {
            if (_observedSourceFilters.Add(filter))
                filter.PropertyChanged += OnSourceFilterPropertyChanged;
        }
    }

    private void OnSourceFilterPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SourceFilterViewModel.IsActive)) ScheduleBead();
    }

    private void OnMainViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.CurrentEffectsTier)) ApplyEffectsTier();
        if (e.PropertyName == nameof(MainViewModel.IsSidebarExpanded)) ScheduleBead();
        if (e.PropertyName == nameof(MainViewModel.SidebarSectionOrder)) { ApplySectionOrder(); ScheduleBead(); }
    }

    /// <summary>Puts the Filters, Sources, Folders and Unpinned blocks in the saved order (each is tagged with its id).</summary>
    private void ApplySectionOrder()
    {
        var order = _mainViewModel?.SidebarSectionOrder ?? NullWave.Helpers.SidebarSections.DefaultOrder;
        var sorted = SectionHost.Children.OrderBy(c => order.ToList().IndexOf(c.Tag as string ?? "")).ToList();
        if (sorted.SequenceEqual(SectionHost.Children)) return;
        SectionHost.Children.Clear();
        SectionHost.Children.AddRange(sorted);
    }

    private void ApplyEffectsTier()
    {
        var minimal = (_mainViewModel?.CurrentEffectsTier ?? EffectsTierResolver.Shared.Current) == EffectsTier.Minimal;
        if (minimal)
        {
            if (!Classes.Contains("effects-minimal")) Classes.Add("effects-minimal");
            Transitions = null;
            SidebarBead.Transitions = null;
            SidebarBead.Opacity = 0;
        }
        else
        {
            Classes.Remove("effects-minimal");
            Transitions = _sidebarTransitions;
            SidebarBead.Transitions = _beadTransitions;
            ScheduleBead();
        }
    }

    private void ScheduleBead()
    {
        Dispatcher.UIThread.Post(UpdateBead, DispatcherPriority.Loaded);
        DispatcherTimer.RunOnce(UpdateBead, TimeSpan.FromMilliseconds(230));
    }

    private void UpdateBead()
    {
        if (SidebarBeadCanvas == null) return;
        if ((_mainViewModel?.CurrentEffectsTier ?? EffectsTierResolver.Shared.Current) == EffectsTier.Minimal)
        {
            SidebarBead.Opacity = 0;
            return;
        }

        var descendants = this.GetVisualDescendants().ToArray();
        Control? active = (Control?)descendants.OfType<Button>()
            .FirstOrDefault(button => button.Classes.Contains("sidebar_nav") && button.Classes.Contains("active"))
            ?? descendants.OfType<Border>()
                .FirstOrDefault(border => border.Classes.Contains("playlist-row") && border.Classes.Contains("active"));

        if (active == null)
        {
            SidebarBead.Opacity = 0;
            return;
        }

        if (active.TranslatePoint(new Point(0, active.Bounds.Height / 2), SidebarBeadCanvas) is not { } point)
            return;
        var y = point.Y - 12;

        if (!_beadPlaced || SidebarBead.Opacity == 0)
        {
            // Reappear at the target row without sliding across the rail
            SidebarBead.Transitions = null;
            Canvas.SetTop(SidebarBead, y);
            SidebarBead.Transitions = _beadTransitions;
            SidebarBead.Opacity = 1;
            _beadPlaced = true;
        }
        else
        {
            Canvas.SetTop(SidebarBead, y);
        }
    }

    private void OnPointerCaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        _pendingDragArgs = null;
        _pendingDragPlaylist = null;
        _pendingDragNavItem = null;
        if (DataContext is MainViewModel vm) vm.Nav.IsReorderDragging = false;
    }

    // FIX (Bug 1b): Helper to check if the pointer press originated inside a Button
    private static bool IsInsideButton(Visual source)
    {
        Visual? v = source;
        while (v != null)
        {
            if (v is Button) return true;
            // Stop searching if we hit the row boundary
            if (v is Border b && b.Classes.Contains("playlist-row")) return false;
            v = v.GetVisualParent();
        }
        return false;
    }

    // Unified drag start: playlist rows always draggable; pinned NavItem rows only in customize mode.
    /// <summary>Remembers which playlist or sidebar item the left button went down on, so a drag can start once the pointer moves far enough.</summary>
    public void OnRowDragPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        _pendingDragArgs = null;
        _pendingDragPlaylist = null;
        _pendingDragNavItem = null;
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        if (e.Source is not Visual source) return;

        // FIX (Bug 1b): Do not arm a drag if the click originated on a Button 
        // (e.g., Move Up/Down, Play, Unpin). This prevents drag-arming from 
        // swallowing clicks on those buttons.
        if (IsInsideButton(source)) return;

        // Playlist rows (unpinned list + folder children)
        var playlistRow = FindPlaylistRow(source);
        if (playlistRow != null)
        {
            _pendingDragArgs = e;
            _pendingDragPlaylist = playlistRow.Tag as Playlist;
            _dragStart = e.GetPosition(this);
            return;
        }

        // Nav rows (core + pinned) - only while customize mode is active.
        // Must pass through handledEventsToo handler because inner Buttons swallow PointerPressed.
        var navRow = FindNavItemRow(source);
        if (navRow != null && DataContext is MainViewModel vm && vm.IsCustomizingSidebar)
        {
            _pendingDragArgs = e;
            _pendingDragNavItem = navRow.Tag as NavItem;
            _dragStart = e.GetPosition(this);
        }
    }

    // Forwarding alias so XAML bindings referencing OnNavItemPointerPressed compile cleanly
    /// <summary>Same as pressing on a playlist row, for sidebar items.</summary>
    public void OnNavItemPointerPressed(object? sender, PointerPressedEventArgs e)
        => OnRowDragPointerPressed(sender, e);

    // Easter egg (FUTURE-DESIGN 18f): no animation, so reduced motion needs nothing different.
    // Of two quick clicks Avalonia reports the second only as DoubleTapped, so both events count.
    private void OnLogoTapped(object? sender, TappedEventArgs e)
    {
        if (ThemeService.Instance.OnLogoClicked())
        {
            ToastService.Instance.Show(LocalizationService.Instance["Toast_ChristmasLogo"], ToastType.Info);
            HiddenBadges.Unlock(PreferencesService.Shared, HiddenBadges.ChristmasRose);
        }
    }

    /// <summary>Starts the drag after the pointer moved 8 pixels. While a sidebar item is dragged it is marked so the list shows the reorder; the marks are cleared when the drag ends.</summary>
    public async void OnRowDragPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_pendingDragArgs == null || (_pendingDragPlaylist == null && _pendingDragNavItem == null)) return;

        var delta = e.GetPosition(this) - _dragStart;
        if (delta.X * delta.X + delta.Y * delta.Y < 64) return; // 8px drag threshold

        var args = _pendingDragArgs;
        var playlist = _pendingDragPlaylist;
        var navItem = _pendingDragNavItem;
        _pendingDragArgs = null;
        _pendingDragPlaylist = null;
        _pendingDragNavItem = null;

        var item = new DataTransferItem();
        if (playlist != null)
        {
            item.Set(PlaylistFormat, playlist);
        }
        else if (navItem != null)
        {
            item.Set(NavItemFormat, navItem);
        }
        else
        {
            return;
        }

        var data = new DataTransfer();
        data.Add(item);

        if (navItem != null && DataContext is MainViewModel vmStart)
        {
            navItem.IsDragging = true;
            vmStart.Nav.IsReorderDragging = true;
        }

        try
        {
            await DragDrop.DoDragDropAsync(args, data, DragDropEffects.Move);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[SidebarView] Sidebar drag operation failed");
        }
        finally
        {
            if (navItem != null && DataContext is MainViewModel vmEnd)
            {
                navItem.IsDragging = false;
                vmEnd.Nav.IsReorderDragging = false;
                foreach (var n in vmEnd.Nav.Items) n.IsDropTarget = false;
            }
        }
    }

    /// <summary>Forgets the pending drag when the button is released without dragging.</summary>
    public void OnRowDragPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        _pendingDragArgs = null;
        _pendingDragPlaylist = null;
        _pendingDragNavItem = null;
    }

    private static Border? FindPlaylistRow(Visual source)
    {
        Visual? v = source;
        while (v != null)
        {
            if (v is Border b && b.Classes.Contains("playlist-row") && b.Tag is Playlist)
                return b;
            v = v.GetVisualParent();
        }
        return null;
    }

    private static Border? FindNavItemRow(Visual source)
    {
        Visual? v = source;
        while (v != null)
        {
            if (v is Border b && b.Classes.Contains("playlist-row") && b.Tag is NavItem)
                return b;
            v = v.GetVisualParent();
        }
        return null;
    }

    // Folder drop targets
    /// <summary>Highlights a folder as a drop target.</summary>
    public void OnFolderDragEnter(object? sender, DragEventArgs e)
    {
        if (sender is Border b) b.Classes.Add("drop-target");
    }

    /// <summary>Removes the folder highlight.</summary>
    public void OnFolderDragLeave(object? sender, DragEventArgs e)
    {
        if (sender is Border b) b.Classes.Remove("drop-target");
    }

    /// <summary>Moves the dropped playlist (or the pinned playlist behind a sidebar item) into this folder.</summary>
    public void OnFolderDrop(object? sender, DragEventArgs e)
    {
        e.Handled = true; // FIX (Bug 1a): Prevent event bubbling
        if (DataContext is not MainViewModel vm) return;
        if (sender is not Border b || b.Tag is not SidebarFolderNode node) return;
        b.Classes.Remove("drop-target");

        if (e.DataTransfer.TryGetValue(PlaylistFormat) is { } pl)
            vm.Nav.MovePlaylistToFolder(pl.Id, node.Folder.Id);
        else if (e.DataTransfer.TryGetValue(NavItemFormat) is { } nav && nav.Playlist != null)
            vm.Nav.MovePlaylistToFolder(nav.Playlist.Id, node.Folder.Id);
    }

    // Top-level drop zone (unpin target)
    /// <summary>Highlights the top-level area as a drop target.</summary>
    public void OnTopLevelDragEnter(object? sender, DragEventArgs e)
    {
        if (sender is Border b) b.Classes.Add("drop-target");
    }

    /// <summary>Removes the top-level highlight.</summary>
    public void OnTopLevelDragLeave(object? sender, DragEventArgs e)
    {
        if (sender is Border b) b.Classes.Remove("drop-target");
    }

    /// <summary>Moves the dropped playlist out of its folder to the top level.</summary>
    public void OnTopLevelDrop(object? sender, DragEventArgs e)
    {
        e.Handled = true; // FIX (Bug 1a): Prevent event bubbling
        if (DataContext is not MainViewModel vm) return;
        if (sender is not Border b) return;
        b.Classes.Remove("drop-target");

        if (e.DataTransfer.TryGetValue(PlaylistFormat) is { } pl)
            vm.Nav.MovePlaylistToFolder(pl.Id, null);
        else if (e.DataTransfer.TryGetValue(NavItemFormat) is { } nav && nav.Playlist != null)
            vm.Nav.UnpinPlaylist(nav.Playlist.Id);
    }

    // Pinned reorder drop targets (customize mode)
    /// <summary>Marks a sidebar item as the place the dragged item would land.</summary>
    public void OnNavItemDragEnter(object? sender, DragEventArgs e)
    {
        if (sender is Border targetBorder && targetBorder.Tag is NavItem targetItem)
            targetItem.IsDropTarget = true;
    }

    /// <summary>Removes that mark.</summary>
    public void OnNavItemDragLeave(object? sender, DragEventArgs e)
    {
        if (sender is Border targetBorder && targetBorder.Tag is NavItem targetItem)
            targetItem.IsDropTarget = false;
    }

    /// <summary>Moves the dragged sidebar item to the dropped-on item's position.</summary>
    public void OnNavItemDrop(object? sender, DragEventArgs e)
    {
        e.Handled = true; // FIX (Bug 1a): Prevent event bubbling
        if (DataContext is not MainViewModel vm) return;
        if (sender is not Border targetBorder || targetBorder.Tag is not NavItem targetItem) return;

        targetItem.IsDropTarget = false;
        var draggedItem = e.DataTransfer.TryGetValue(NavItemFormat);
        if (draggedItem is null) return;

        var draggedKey = NavigationViewModel.NavKey(draggedItem);
        var targetKey = NavigationViewModel.NavKey(targetItem);
        
        var actualDragged = vm.Nav.Items.FirstOrDefault(i => NavigationViewModel.NavKey(i) == draggedKey);
        var actualTarget = vm.Nav.Items.FirstOrDefault(i => NavigationViewModel.NavKey(i) == targetKey);
        
        if (actualDragged == null || actualTarget == null || actualDragged == actualTarget) return;

        var newIndex = vm.Nav.Items.IndexOf(actualTarget);
        vm.Nav.MoveItem(actualDragged, newIndex);
    }

    // Context menus: one handler builds the menu for whatever row was right-clicked
    // (playlist, smart playlist, pinned item or folder) with the shared AppMenu look.
    /// <summary>Right-click: finds the row under the pointer (playlist, smart playlist, pinned item or folder) and shows its menu.</summary>
    public void OnSidebarContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        if (DataContext is not MainViewModel vm || e.Source is not Visual source) return;
        Border? row = null;
        for (Visual? v = source; v != null; v = v.GetVisualParent())
            if (v is Border b && b.Classes.Contains("playlist-row") && b.Tag != null) { row = b; break; }
        if (row == null) return;

        var menu = row.Tag switch
        {
            Playlist pl => PlaylistMenu(vm, pl),
            NavItem { Playlist: { } pl } => PlaylistMenu(vm, pl),
            SidebarFolderNode node => FolderMenu(vm, node),
            _ => null,
        };
        if (menu == null) return;
        e.Handled = true;
        menu.ShowAt(row, true);
    }

    private MenuFlyout PlaylistMenu(MainViewModel vm, Playlist pl)
    {
        var L = LocalizationService.Instance;
        var isSmart = SmartPlaylistIds.ToDefId(pl.Id) != null;
        var pinned = !isSmart && vm.Nav.IsPlaylistPinned(pl.Id);
        return Menus.AppMenu.Build(
        [
            Menus.AppMenu.Title(pl.Name),
            Menus.AppMenu.Sep(),
            Menus.AppMenu.Item(L["ContextMenu_Open"], Material.Icons.MaterialIconKind.OpenInApp, vm.NavigateToPlaylistCommand, pl),
            Menus.AppMenu.Item(L["ContextMenu_Play"], Material.Icons.MaterialIconKind.Play, vm.PlayPlaylistCommand, pl),
            pl.Tracks.Count > 0 ? Menus.AppMenu.Item(L["ContextMenu_AddToQueue"], Material.Icons.MaterialIconKind.PlaylistPlus, vm.Library.BulkAddToQueueCommand, pl.Tracks.ToList()) : null,
            Menus.AppMenu.Sep(),
            isSmart ? null : pinned
                ? Menus.AppMenu.Action(L["ContextMenu_Unpin"], Material.Icons.MaterialIconKind.PinOffOutline, () => vm.Nav.UnpinPlaylist(pl.Id))
                : Menus.AppMenu.Action(L["ContextMenu_PinToSidebar"], Material.Icons.MaterialIconKind.PinOutline, () => vm.Nav.PinPlaylist(pl.Id, pl.Name)),
            isSmart ? null : Menus.AppMenu.Item(L["ContextMenu_MoveToFolder"], Material.Icons.MaterialIconKind.FolderMoveOutline, vm.MovePlaylistToFolderCommand, pl),
            Menus.AppMenu.Action(L["ExportPlaylist_M3U"], Material.Icons.MaterialIconKind.FileExportOutline, () => ExportM3u(pl)),
            Menus.AppMenu.Action(L["SharePlaylist_File"], Material.Icons.MaterialIconKind.ShareVariantOutline, () => ExportM3u(pl, share: true)),
            .. Menus.TrackMenu.SendTo(vm, pl.Name, pl.Description, pl.Tracks),
            Menus.AppMenu.Sep(),
            isSmart ? null : Menus.AppMenu.Action(L["Playlist_Tooltip_Rename"], Material.Icons.MaterialIconKind.PencilOutline, () =>
            {
                vm.NavigateToPlaylistCommand.Execute(pl);
                vm.Playlist.StartRenameCommand.Execute(null);
            }),
            isSmart ? null : Menus.AppMenu.DangerAction(L["Playlist_Tooltip_Delete"], Material.Icons.MaterialIconKind.TrashCanOutline, () =>
            {
                vm.NavigateToPlaylistCommand.Execute(pl);
                vm.Playlist.RemovePlaylistCommand.Execute(null);
            }),
        ]);
    }

    private static MenuFlyout FolderMenu(MainViewModel vm, SidebarFolderNode node)
    {
        var L = LocalizationService.Instance;
        return Menus.AppMenu.Build(new object?[]
        {
            Menus.AppMenu.Title(node.Folder.Name),
            Menus.AppMenu.Sep(),
            Menus.AppMenu.Item(L["ContextMenu_RenameFolder"], Material.Icons.MaterialIconKind.PencilOutline, vm.Nav.RenameFolderCommand, node),
            Menus.AppMenu.Sep(),
            Menus.AppMenu.Item(L["ContextMenu_DeleteFolder"], Material.Icons.MaterialIconKind.FolderRemoveOutline, vm.Nav.DeleteFolderCommand, node),
        });
    }

    private async void ExportM3u(Playlist playlist, bool share = false)
    {
        var loc = LocalizationService.Instance;
        var window = DialogService.Instance.MainWindow;
        if (window == null)
        {
            Log.Warning("[SidebarView] Cannot export playlist because the main window is unavailable");
            ToastService.Instance.Show(loc["ExportPlaylist_Failed"], ToastType.Error, scope: "playlist-export");
            return;
        }

        try
        {
            var file = await window.StorageProvider.SaveFileAsync(new Avalonia.Platform.Storage.FilePickerSaveOptions
            {
                Title = loc[share ? "SharePlaylist_Title" : "ExportPlaylist_Title"],
                DefaultExtension = "m3u8",
                SuggestedFileName = $"{SafeFileName(playlist.Name, loc["ExportPlaylist_DefaultName"])}.m3u8",
                FileTypeChoices = new[]
                {
                    new Avalonia.Platform.Storage.FilePickerFileType(loc["ExportPlaylist_FileType"])
                    {
                        Patterns = new[] { "*.m3u", "*.m3u8" }
                    }
                }
            });
            if (file == null) return;

            var path = file.Path.LocalPath;
            if (string.IsNullOrWhiteSpace(path))
            {
                Log.Warning("[SidebarView] Playlist export picker returned an empty path");
                ToastService.Instance.Show(loc["ExportPlaylist_Failed"], ToastType.Error, scope: "playlist-export");
                return;
            }

            var result = M3uWriter.Build(
                playlist.Tracks,
                path,
                new M3uWriteOptions(RelativePaths: true, PlaylistName: playlist.Name, Share: share));
            M3uWriter.WriteFile(path, result.Text);
            NullActionLogger.User(
                "PlaylistM3uExported",
                $"playlist={playlist.Id} written={result.Written} skipped={result.SkippedMissing}",
                nameof(SidebarView));
            ToastService.Instance.Show(
                share ? string.Format(loc["SharePlaylist_Success"], result.Written) : string.Format(loc["ExportPlaylist_Success"], result.Written, result.SkippedMissing),
                ToastType.Success,
                durationMs: 4000,
                scope: "playlist-export");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[SidebarView] Failed to export playlist {PlaylistId} as M3U", playlist.Id);
            ToastService.Instance.Show(loc["ExportPlaylist_Failed"], ToastType.Error, scope: "playlist-export");
        }
    }

    private static string SafeFileName(string name, string fallbackName)
    {
        var safeName = NullWave.Helpers.FileNamer.ReplaceInvalid(name).Trim().TrimEnd('.');
        return string.IsNullOrWhiteSpace(safeName) ? fallbackName : safeName;
    }
}
