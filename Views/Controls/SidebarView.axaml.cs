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
        UnpinnedList.ContainerPrepared += (_, e) =>
        {
            // The list guesses 25 px a row until it measures again with a real one: the scroll bar would be wrong, and the first scroll would jump.
            if (e.Index == 0) Dispatcher.UIThread.Post(() => UnpinnedList.ItemsPanelRoot?.InvalidateMeasure(), DispatcherPriority.Loaded);
            // The open playlist scrolled into sight.
            if (_mainViewModel is { } vm && e.Index < vm.Nav.UnpinnedPlaylists.Count && vm.Nav.UnpinnedPlaylists[e.Index].Id == vm.SidebarActivePlaylistId) ScheduleBead();
        };
        ResourcesChanged += (_, _) => ScheduleBead();   // a density change moves the rows
        SetUpDragging();
    }

    private void AttachToViewModel()
    {
        if (_mainViewModel != null)
        {
            _mainViewModel.Nav.Items.CollectionChanged -= OnNavItemsChanged;
            _mainViewModel.Nav.RowsChanged -= ScheduleBead;
            _mainViewModel.Playlist.PropertyChanged -= OnPlaylistPropertyChanged;
            _mainViewModel.Library.PropertyChanged -= OnLibraryPropertyChanged;
            _mainViewModel.Library.SourceFilters.CollectionChanged -= OnSourceFiltersChanged;
            _mainViewModel.SidebarFilterRows.CollectionChanged -= OnFilterRowsChanged;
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
            _mainViewModel.Nav.RowsChanged += ScheduleBead;
            _mainViewModel.Playlist.PropertyChanged += OnPlaylistPropertyChanged;
            _mainViewModel.Library.PropertyChanged += OnLibraryPropertyChanged;
            _mainViewModel.Library.SourceFilters.CollectionChanged += OnSourceFiltersChanged;
            _mainViewModel.SidebarFilterRows.CollectionChanged += OnFilterRowsChanged;
            _mainViewModel.PropertyChanged += OnMainViewModelPropertyChanged;
            ObserveNavItems();
            ObserveSourceFilters();
        }

        ApplyEffectsTier();
        ApplySectionOrder();
        SortByTag(FilterHost, _mainViewModel?.SidebarFilterRows);
        ScheduleBead();
    }

    private void OnFilterRowsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        SortByTag(FilterHost, _mainViewModel?.SidebarFilterRows);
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
    private void ApplySectionOrder() =>
        SortByTag(SectionHost, _mainViewModel?.SidebarSectionOrder ?? SidebarSections.DefaultOrder);

    private static void SortByTag(Panel host, IEnumerable<string>? order)
    {
        if (order == null) return;
        var ids = order.ToList();
        var sorted = host.Children.OrderBy(c => ids.IndexOf(c.Tag as string ?? "")).ToList();
        if (sorted.SequenceEqual(host.Children)) return;
        host.Children.Clear();
        host.Children.AddRange(sorted);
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
                .FirstOrDefault(border => border.Classes.Contains("playlist-row") && border.Classes.Contains("active") && border.IsEffectivelyVisible);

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
