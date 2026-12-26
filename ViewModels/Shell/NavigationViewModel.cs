using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Material.Icons;
using NullWave.Helpers;
using NullWave.Helpers.Localization;
using NullWave.Models;
using NullWave.Services;
using NullWave.ViewModels.Base;

namespace NullWave.ViewModels;

public enum SidebarPill { Playlists, Artists }

public class NavigationViewModel : ViewModelBase
{
    private readonly PreferencesService _prefs;
    private readonly PlaylistService _playlists;
    private readonly SmartPlaylistService _smartPlaylists;
    private readonly Action<Guid> _navigateToPlaylist;
    private readonly Action<string>? _navigateToSmartPlaylist;
    private readonly Action<string>? _applySearch;

    private readonly Func<ICommand> _navigateLibrary;
    private readonly Func<ICommand> _navigateRadio;
    private readonly Func<ICommand> _navigateAudiobooks;
    private readonly Func<ICommand> _navigateAlbums;
    private readonly Func<ICommand> _navigateArtists;
    private readonly Func<ICommand> _navigateFiles;

    private SidebarPill _currentPill = SidebarPill.Playlists;
    public SidebarPill CurrentPill
    {
        get => _currentPill;
        set { _currentPill = value; OnPropertyChanged(); }
    }

    public ObservableCollection<NavItem> Items { get; } = new();
    public ObservableCollection<Playlist> UnpinnedPlaylists { get; } = new();
    public ObservableCollection<SidebarFolderNode> FolderNodes { get; } = new();

    private bool _isReorderDragging;
    public bool IsReorderDragging
    {
        get => _isReorderDragging;
        set { _isReorderDragging = value; OnPropertyChanged(); }
    }

    public ICommand UnpinCommand { get; }
    public ICommand SelectPillCommand { get; }
    public ICommand ToggleFolderCommand { get; }
    public ICommand PinPlaylistCommand { get; }
    public ICommand RenameFolderCommand { get; }
    public ICommand DeleteFolderCommand { get; }

    public NavigationViewModel(
        PreferencesService prefs,
        PlaylistService playlists,
        SmartPlaylistService smartPlaylists,
        Func<ICommand> navigateLibrary,
        Func<ICommand> navigatePlaylists,
        Func<ICommand> navigateRadio,
        Func<ICommand> navigateAlbums,
        Func<ICommand> navigateArtists,
        Func<ICommand> navigateAudiobooks,
        Func<ICommand> navigateFiles,
        Action<Guid> navigateToPlaylist,
        Action<string> navigateToSmartPlaylist,
        Action<string>? applySearch = null)
    {
        _applySearch = applySearch;
        _navigateAlbums = navigateAlbums;
        _navigateArtists = navigateArtists;
        _prefs = prefs;
        _playlists = playlists;
        _smartPlaylists = smartPlaylists;
        _navigateToPlaylist = navigateToPlaylist;
        _navigateToSmartPlaylist = navigateToSmartPlaylist;

        _navigateLibrary = navigateLibrary;
        _navigateRadio = navigateRadio;
        _navigateAudiobooks = navigateAudiobooks;
        _navigateFiles = navigateFiles;

        UnpinCommand = new RelayCommand<NavItem>(Unpin);
        SelectPillCommand = new RelayCommand<SidebarPill>(p => CurrentPill = p);
        ToggleFolderCommand = new RelayCommand<SidebarFolderNode>(node =>
        {
            if (node == null) return;
            node.IsExpanded = !node.IsExpanded;
            node.Folder.IsExpanded = node.IsExpanded;
            _playlists.UpdateFolder(node.Folder);
        });
        PinPlaylistCommand = new RelayCommand<Playlist>(p => { if (p != null) PinPlaylist(p.Id, p.Name); });
        RenameFolderCommand = new SafeRelayCommand<SidebarFolderNode>(async n => await RenameFolderAsync(n), errorScope: "folder");
        DeleteFolderCommand = new SafeRelayCommand<SidebarFolderNode>(async n => await DeleteFolderAsync(n), errorScope: "folder");

        Rebuild();
    }

    /// <summary>The key that identifies a sidebar item: "pin:<id>" for a pinned playlist, otherwise the item's own key.</summary>
    internal static string NavKey(NavItem item) =>
        item.Type == NavItemType.PinnedPlaylist && item.TargetPlaylistId.HasValue
            ? $"pin:{item.TargetPlaylistId.Value}"
            : item.Key;

    /// <summary>The rows or their places may have changed.</summary>
    public event Action? RowsChanged;

    /// <summary>Brings the sidebar in line with the saved pins and playlists. Rows that stay are kept, with their highlight.</summary>
    public void Rebuild()
    {
        var pinnedData = _prefs.Current.PinnedItems;
        var pinnedItems = pinnedData.Select(ToNavItem).Where(i => i != null).Cast<NavItem>().ToList();

        if (!pinnedItems.Any(i => i.Type == NavItemType.PinnedPlaylist) && _prefs.Current.AutoSuggestPinEnabled)
        {
            var suggestion = BuildAutoSuggestion();
            if (suggestion != null) pinnedItems.Add(suggestion);
        }

        // Core + pinned only. Smart playlists live inside the AI Playlists folder (see RefreshPlaylistLists).
        var all = BuildCoreItems().Concat(pinnedItems).Append(BuildFilesItem());
        SidebarRows.Sync(Items, SidebarRows.Sorted(all.DistinctBy(NavKey).Select(Kept), _prefs.Current.NavOrder));

        RefreshPlaylistLists();
    }

    /// <summary>The row that already shows this item, with the new texts; the item itself when there is none.</summary>
    private NavItem Kept(NavItem item)
    {
        if (Items.FirstOrDefault(i => NavKey(i) == NavKey(item) && i.TargetQuery == item.TargetQuery) is not { } row) return item;
        (row.Label, row.IconKind, row.IsAutoSuggested) = (item.Label, item.IconKind, item.IsAutoSuggested);
        return row; // RefreshPlaylistLists sets what comes from the playlist
    }

    /// <summary>Rebuilds the sidebar so labels follow the new language.</summary>
    protected override void OnLocaleChanged()
    {
        Rebuild();
    }

    private void Decorate(NavItem item, Playlist? playlist)
    {
        item.Playlist = playlist;
        item.ArtPath = playlist?.ArtPath;
        if (playlist != null && item.Type == NavItemType.PinnedPlaylist) item.IconKind = playlist.IsNullCover ? MaterialIconKind.CircleOffOutline : MaterialIconKind.PlaylistMusic;
        item.Subtitle = playlist == null ? null : string.Format(L("Nav_Subtitle_PlaylistTracks"), LocalizationService.Instance.TrackCount(playlist.Tracks.Count));
        if (playlist != null && item.Type == NavItemType.PinnedPlaylist && item.Label != playlist.Name)
            item.Label = playlist.Name;
    }

    private NavItem? ToNavItem(PinnedItemData data)
    {
        if (data.Type == NavItemType.PinnedPlaylist && data.TargetPlaylistId.HasValue)
        {
            var id = data.TargetPlaylistId.Value;
            var playlist = _playlists.GetById(id);
            if (playlist == null) return null;

            var item = new NavItem(data.Key, data.Label, MaterialIconKind.PlaylistMusic, NavItemType.PinnedPlaylist, id);
            item.Command = new RelayCommand(() => _navigateToPlaylist(id));
            Decorate(item, playlist);
            return item;
        }
        if (data.Type == NavItemType.SavedSearch && !string.IsNullOrWhiteSpace(data.TargetQuery) && _applySearch != null)
        {
            var query = data.TargetQuery;
            return new NavItem(data.Key, data.Label, MaterialIconKind.TextSearch, NavItemType.SavedSearch, targetQuery: query)
            {
                Command = new RelayCommand(() => _applySearch(query))
            };
        }
        return null;
    }

    private static string L(string key) => LocalizationService.Instance[key];

    private List<NavItem> BuildCoreItems()
    {
        return new List<NavItem>
        {
            new("Library", L("Nav_Library"), MaterialIconKind.Bookshelf, NavItemType.Core)
            {
                Command = new RelayCommand(() =>
                {
                    _navigateLibrary()?.Execute(null);
                    SetActivePage("Library");
                })
            },
            new("Albums", L("Nav_Albums"), MaterialIconKind.Album, NavItemType.Core)
            {
                Command = new RelayCommand(() =>
                {
                    _navigateAlbums()?.Execute(null);
                    SetActivePage("Albums");
                })
            },
            new("Artists", L("Nav_Artists"), MaterialIconKind.AccountMusic, NavItemType.Core)
            {
                Command = new RelayCommand(() =>
                {
                    _navigateArtists()?.Execute(null);
                    SetActivePage("Artists");
                })
            },
            new("Radio", L("Nav_Radio"), MaterialIconKind.Radio, NavItemType.Core)
            {
                Command = new RelayCommand(() =>
                {
                    _navigateRadio()?.Execute(null);
                    SetActivePage("Radio");
                })
            },
            new("Audiobooks", L("Nav_Audiobooks"), MaterialIconKind.BookOpenPageVariant, NavItemType.Core)
            {
                Command = new RelayCommand(() =>
                {
                    _navigateAudiobooks()?.Execute(null);
                    SetActivePage("Audiobooks");
                })
            },
        };
    }

    private NavItem BuildFilesItem() => new("FileBrowser", L("Files_NavTitle"), MaterialIconKind.FolderSearch, NavItemType.Core)
    {
        Command = new RelayCommand(() =>
        {
            _navigateFiles()?.Execute(null);
            SetActivePage("FileBrowser");
        })
    };

    private NavItem? BuildAutoSuggestion()
    {
        var top = _playlists.GetAll().OrderByDescending(p => p.Tracks.Count).FirstOrDefault();
        if (top == null) return null;

        var item = new NavItem($"pin:{top.Id}", top.Name, MaterialIconKind.PlaylistMusic, NavItemType.PinnedPlaylist, top.Id)
        {
            IsAutoSuggested = true
        };
        item.Command = new RelayCommand(() => _navigateToPlaylist(top.Id));
        Decorate(item, top);
        return item;
    }

    // Always the same id, so the order inside this folder is found again after a restart.
    private static readonly Guid SmartFolderId = new("5b0d6f0e-3c1a-4f0e-9d0b-61a1f5c0a171");

    /// <summary>The most pins the sidebar accepts (FUTURE-DESIGN 6). Users who already have more keep them but cannot add.</summary>
    public const int MaxPins = 6;

    /// <summary>True while another pin fits; otherwise tells the user how many to unpin first and names one.</summary>
    private bool HasRoomForPin()
    {
        var pins = _prefs.Current.PinnedItems;
        if (pins.Count < MaxPins) return true;
        ToastService.Instance.Show(string.Format(LocalizationService.Instance["Toast_PinLimit"], MaxPins, pins[^1].Label, pins.Count - MaxPins + 1), ToastType.Info);
        return false;
    }

    /// <summary>Pins a saved playlist to the sidebar (smart/virtual playlists and repeats are ignored) and stores it in the preferences. <paramref name="replacesPin"/> skips the limit when the playlist takes the place of one that was just unpinned.</summary>
    public void PinPlaylist(Guid playlistId, string label, bool replacesPin = false)
    {
        if (_playlists.GetById(playlistId) == null) return; // guard: virtual/smart playlists can't be pinned
        var key = $"pin:{playlistId}";
        if (_prefs.Current.PinnedItems.Any(p => p.Key == key)) return;
        if (!replacesPin && !HasRoomForPin()) return;

        _prefs.Update(p => p.PinnedItems.Add(new PinnedItemData
        {
            Key = key,
            Type = NavItemType.PinnedPlaylist,
            Label = label,
            TargetPlaylistId = playlistId
        }));
        Rebuild();
    }

    /// <summary>Puts a saved search in the sidebar; clicking it runs the search in the Library.</summary>
    public void PinSearch(string query)
    {
        var q = query.Trim();
        var key = SearchKey(q);
        if (q.Length == 0 || _prefs.Current.PinnedItems.Any(p => p.Key == key) || !HasRoomForPin()) return;
        _prefs.Update(p => p.PinnedItems.Add(new PinnedItemData { Key = key, Type = NavItemType.SavedSearch, Label = q, TargetQuery = q }));
        Rebuild();
    }

    /// <summary>Removes a pinned search from the sidebar.</summary>
    public void UnpinSearch(string query)
    {
        var key = SearchKey(query.Trim());
        _prefs.Update(p => p.PinnedItems.RemoveAll(x => x.Key == key));
        Rebuild();
    }

    /// <summary>True if this search text is already pinned (case-insensitive).</summary>
    public bool IsSearchPinned(string query) => _prefs.Current.PinnedItems.Any(p => p.Key == SearchKey(query.Trim()));

    private static string SearchKey(string query) => "search:" + query.ToLowerInvariant();

    /// <summary>Removes a pinned playlist from the sidebar.</summary>
    public void UnpinPlaylist(Guid playlistId)
    {
        var key = $"pin:{playlistId}";
        _prefs.Update(p => p.PinnedItems.RemoveAll(x => x.Key == key));
        Rebuild();
    }

    /// <summary>True if this playlist is pinned in the sidebar.</summary>
    public bool IsPlaylistPinned(Guid playlistId) =>
        _prefs.Current.PinnedItems.Any(p => p.Key == $"pin:{playlistId}");

    private void Unpin(NavItem? item)
    {
        if (item == null || !item.CanUnpin) return;
        if (item.Type == NavItemType.PinnedPlaylist && item.TargetPlaylistId.HasValue)
            UnpinPlaylist(item.TargetPlaylistId.Value);
        else if (item.Type == NavItemType.SavedSearch && item.TargetQuery != null)
            UnpinSearch(item.TargetQuery);
    }

    /// <summary>Highlights the core page with this key and clears the highlight on all other items.</summary>
    public void SetActivePage(string page)
    {
        foreach (var item in Items)
            item.IsActive = item.Type == NavItemType.Core && item.Key == page;
    }

    /// <summary>Highlights the pinned playlist with this id (or none when null).</summary>
    public void SetPlaylistActive(Guid? playlistId)
    {
        foreach (var item in Items)
            item.IsActive = item.Type == NavItemType.PinnedPlaylist && item.TargetPlaylistId == playlistId;
    }

    /// <summary>Refills the sidebar lists: top-level playlists that are not pinned, and the folder nodes with their playlists.</summary>
    public void RefreshPlaylistLists()
    {
        var pinnedIds = _prefs.Current.PinnedItems
            .Where(p => p.TargetPlaylistId.HasValue)
            .Select(p => p.TargetPlaylistId!.Value)
            .ToHashSet();

        foreach (var item in Items)
        {
            if (item.Type == NavItemType.PinnedPlaylist && item.TargetPlaylistId.HasValue)
                pinnedIds.Add(item.TargetPlaylistId.Value);
        }

        var order = _prefs.Current.SidebarItemOrder;
        var all = _playlists.GetAll();
        SidebarRows.Sync(UnpinnedPlaylists, SidebarRows.Sorted(
            all.Where(p => (p.FolderId is not { } f || _playlists.GetFolderById(f) == null) && !pinnedIds.Contains(p.Id)),
            order.GetValueOrDefault(SidebarSections.Unpinned)));

        var nodes = _playlists.GetAllFolders().Select(f => FolderNodes.FirstOrDefault(n => n.Folder == f) ?? new SidebarFolderNode(f)).ToList();
        var smart = SmartFolder(nodes);
        foreach (var node in nodes)
        {
            var rows = all.Where(p => p.FolderId == node.Folder.Id);
            if (node == smart) rows = rows.Concat(SmartPlaylists(node));
            SidebarRows.Sync(node.Playlists, SidebarRows.Sorted(rows, order.GetValueOrDefault(SidebarRows.FolderBox(node.Folder))));
        }
        SidebarRows.Sync(FolderNodes, SidebarRows.Sorted(nodes, order.GetValueOrDefault(SidebarSections.Folders)));
        foreach (var playlist in all) playlist.CoverChanged(); // worked out from the songs

        foreach (var item in Items)
        {
            if (item.Type == NavItemType.PinnedPlaylist && item.TargetPlaylistId.HasValue)
                Decorate(item, _playlists.GetById(item.TargetPlaylistId!.Value));
        }

        bool pinsDirty = false;
        foreach (var pin in _prefs.Current.PinnedItems)
        {
            if (!pin.TargetPlaylistId.HasValue) continue;
            var pl = _playlists.GetById(pin.TargetPlaylistId.Value);
            if (pl != null && pin.Label != pl.Name)
            {
                pin.Label = pl.Name;
                pinsDirty = true;
            }
        }

        if (pinsDirty)
        {
            var updatedPins = _prefs.Current.PinnedItems.ToList();
            _prefs.Update(p => p.PinnedItems = updatedPins);
        }
        RowsChanged?.Invoke();
    }

    /// <summary>The folder that shows the smart playlists, added when there are no folders at all. Null (other folders, but none for them): they stay hidden rather than misfiled.</summary>
    private SidebarFolderNode? SmartFolder(List<SidebarFolderNode> nodes)
    {
        if (nodes.Count == 0)
            nodes.Add(FolderNodes.FirstOrDefault(n => n.Folder.Id == SmartFolderId) ?? new SidebarFolderNode(new PlaylistFolder { Id = SmartFolderId, Name = "AI Playlists" }));
        return nodes.FirstOrDefault(n => string.Equals(n.Folder.Name, "AI Playlists", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Smart playlists are virtual (no DB rows). We surface them as read-only placeholder
    /// Playlist objects inside the "AI Playlists" folder so they collapse/expand like
    /// normal playlists and are never pinned to the top level.
    /// </summary>
    private IEnumerable<Playlist> SmartPlaylists(SidebarFolderNode node)
    {
        foreach (var def in _smartPlaylists.All)
        {
            var virtualId = SmartPlaylistIds.ToGuid(def.Id);
            if (virtualId == Guid.Empty) continue;
            var tracks = _smartPlaylists.Resolve(def);
            if (tracks.Count < def.MinimumSongs) continue;
            if (node.Playlists.FirstOrDefault(p => p.Id == virtualId) is { } shown && shown.Name == GetSmartDisplayName(def) && shown.Tracks.SequenceEqual(tracks))
            {
                yield return shown;
                continue;
            }

            var placeholder = new Playlist
            {
                Id = virtualId,
                Name = GetSmartDisplayName(def),
                Description = L("Playlist_Smart_Description")
            };

            foreach (var track in tracks)
                placeholder.Tracks.Add(track);

            yield return placeholder;
        }
    }

    private static string GetSmartDisplayName(SmartPlaylistDefinition def)
        => LocalizationService.Instance[def.NameKey];

    /// <summary>Moves a playlist into a folder (null = top level). A playlist moved into a folder is unpinned first, then the lists refresh.</summary>
    public void MovePlaylistToFolder(Guid playlistId, Guid? folderId)
    {
        if (folderId.HasValue && IsPlaylistPinned(playlistId))
            UnpinPlaylist(playlistId);

        _playlists.MovePlaylistToFolder(playlistId, folderId);
        RefreshPlaylistLists();
    }

    private async Task RenameFolderAsync(SidebarFolderNode? node)
    {
        if (node == null) return;

        var dialog = new Views.Dialogs.CreateFolderDialog(node.Folder.Name);
        var name = await DialogService.Instance.ShowDialogAsync<string?>(dialog);

        if (string.IsNullOrWhiteSpace(name)) return;

        _playlists.RenameFolder(node.Folder.Id, name);
        RefreshPlaylistLists();
    }

    private async Task DeleteFolderAsync(SidebarFolderNode? node)
    {
        if (node == null) return;

        var dialog = new Views.ConfirmDialog(
            L("Dialog_DeleteFolder_Title"),
            string.Format(L("Dialog_DeleteFolder_Message"), node.Folder.Name),
            holdToConfirm: true
        );
        var ok = await DialogService.Instance.ShowDialogAsync<bool>(dialog);

        if (!ok) return;

        var folderSnapshot = node.Folder;
        var memberIds = _playlists.GetAll()
            .Where(p => p.FolderId == folderSnapshot.Id)
            .Select(p => p.Id)
            .ToList();

        _playlists.RemoveFolder(folderSnapshot.Id);
        RefreshPlaylistLists();

        ToastService.Instance.Show(
            message: string.Format(L("Toast_FolderDeleted"), folderSnapshot.Name),
            type: ToastType.Warning,
            durationMs: 8000,
            actionText: L("Common_Undo"),
            actionCallback: () =>
            {
                _playlists.RestoreFolder(folderSnapshot, memberIds);
                RefreshPlaylistLists();
            },
            scope: "folder-delete");
    }
}