using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using NullWave.Helpers;
using NullWave.Helpers.Localization;
using NullWave.Helpers.Logging;
using NullWave.Models;
using NullWave.Services;
using NullWave.ViewModels.Base;
using Serilog;

namespace NullWave.ViewModels;

public partial class PlaylistViewModel : ViewModelBase
{
    private readonly PlaylistService _playlists;
    private readonly SmartPlaylistService _smartPlaylists;
    private Playlist? _selectedPlaylist;
    private string _renameText = string.Empty;
    private bool _isRenaming;
    private string _searchQuery = string.Empty;

    public Func<Task<string?>>? RequestCreatePlaylistName;
    public Func<Task<string?>>? RequestCreateFolderName;

    private bool _isSmartPlaylistActive;
    public bool IsSmartPlaylistActive
    {
        get => _isSmartPlaylistActive;
        set
        {
            if (value) IsRenaming = false; // a virtual playlist can never be renamed
            _isSmartPlaylistActive = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasActivePlaylist));
            OnPropertyChanged(nameof(HeaderTitle));
        }
    }

    private string? _currentSmartPlaylistId;
    public string? CurrentSmartPlaylistId
    {
        get => _currentSmartPlaylistId;
        set { _currentSmartPlaylistId = value; OnPropertyChanged(); OnPropertyChanged(nameof(SmartPlaylistTitle)); OnPropertyChanged(nameof(HeaderTitle)); OnPropertyChanged(nameof(ActivePlaylistId)); OnPropertyChanged(nameof(HeroIconKind)); }
    }

    /// <summary>The big glyph on the page header when there is no cover: the smart playlist's own icon, or the playlist one.</summary>
    public Material.Icons.MaterialIconKind HeroIconKind => CurrentSmartPlaylistId == null && SelectedPlaylist is { } p ? p.IconKind : SmartPlaylistIds.IconFor(CurrentSmartPlaylistId);

    /// <summary>Id of what the page shows; smart playlists use their reserved sidebar Guid.</summary>
    public Guid? ActivePlaylistId =>
        CurrentSmartPlaylistId != null ? SmartPlaylistIds.ToGuid(CurrentSmartPlaylistId) : SelectedPlaylist?.Id;

    public string SmartPlaylistTitle => CurrentSmartPlaylistId switch
    {
        "smart.recently-added"      => LocalizationService.Instance["Playlist_Smart_RecentlyAdded"],
        "smart.most-played"         => LocalizationService.Instance["Playlist_Smart_MostPlayed"],
        "smart.forgotten-favorites" => LocalizationService.Instance["Playlist_Smart_ForgottenFavorites"],
        "smart.month-ago"           => LocalizationService.Instance["Playlist_Smart_MonthAgo"],
        _ => LocalizationService.Instance["Playlist_Smart_Generic"]
    };

    public string HeaderTitle => IsSmartPlaylistActive ? SmartPlaylistTitle : SelectedPlaylist?.Name ?? string.Empty;
    public string HeaderMeta => TrackCollections.Summary(FilteredTracks, LocalizationService.Instance.TrackCount(FilteredTracks.Count));

    /// <summary>Creates a playlist from an M3U preview and adds every matched track. Unmatched entries are skipped. Selects the new playlist and toasts the count.</summary>
    public async Task ImportM3uPlaylistAsync(M3uImportPreview preview, string playlistName, string? description = null, int added = 0)
    {
        playlistName = _playlists.FreeName(playlistName);
        var playlist = _playlists.CreateFrom(playlistName, preview.Matches.Select(m => m.MatchedTrack).OfType<Track>(), description);
        NullActionLogger.PlaylistCreated(playlist.Id.ToString(), playlist.Name, nameof(PlaylistViewModel));
        foreach (var track in playlist.Tracks)
            NullActionLogger.PlaylistTrackAdded(playlist.Id.ToString(), track.Id.ToString(), nameof(PlaylistViewModel));

        Playlists.Add(playlist);
        SelectedPlaylist = playlist;
        PlaylistsChanged?.Invoke();
        
        ImportTally.Show(playlistName, added, preview.MatchedCount - added, preview.Matches.Where(m => m.MatchedTrack == null)
            .Select(m => ImportTally.Line(m.Entry.Artist, m.Entry.Title, m.Entry.Target)).ToList());
    }

    /// <summary>Makes several playlists at once and stays on the page that is open.</summary>
    public void AddLists(IReadOnlyList<(string Name, IReadOnlyList<Track> Songs)> lists)
    {
        foreach (var (name, songs) in lists) Playlists.Add(_playlists.CreateFrom(_playlists.FreeName(name), songs));
        PlaylistsChanged?.Invoke();
    }

    public bool HasActivePlaylist => SelectedPlaylist != null || IsSmartPlaylistActive;

    public string SearchQuery
    {
        get => _searchQuery;
        set { _searchQuery = value; OnPropertyChanged(); OnPropertyChanged(nameof(HasSearchQuery)); RefreshFilteredTracks(); }
    }
    public bool HasSearchQuery => !string.IsNullOrEmpty(SearchQuery);

    private SortField _currentSort = SortField.Custom;
    public SortField CurrentSort
    {
        get => _currentSort;
        set { _currentSort = value; OnPropertyChanged(); RefreshSortIndicators(); RefreshFilteredTracks(); }
    }

    private bool _sortAscending = true;
    public bool SortAscending
    {
        get => _sortAscending;
        set { _sortAscending = value; OnPropertyChanged(); RefreshFilteredTracks(); }
    }

    public bool IsSortedByTitle => CurrentSort == SortField.Title;
    public bool IsSortedByArtist => CurrentSort == SortField.Artist;
    public bool IsSortedBySource => CurrentSort == SortField.Source;
    public bool IsSortedByDate => CurrentSort == SortField.DateAdded;
    public bool IsSortedByPlayCount => CurrentSort == SortField.PlayCount;
    public bool IsSortedByLastPlayed => CurrentSort == SortField.LastPlayed;
    public bool IsSortedByLength => CurrentSort == SortField.Length;
    public bool IsSortedByCustom => CurrentSort == SortField.Custom;
    public bool IsDragReorderEnabled => CurrentSort == SortField.Custom && string.IsNullOrEmpty(SearchQuery) && !IsSmartPlaylistActive;

    public BulkObservableCollection<Track> FilteredTracks { get; } = new();
    public ObservableCollection<Playlist> Playlists { get; } = new();
    private ObservableCollection<Track> _selectedTracks = new();
    public ObservableCollection<Track> SelectedTracks
    {
        get => _selectedTracks;
        set
        {
            if (_selectedTracks != null) _selectedTracks.CollectionChanged -= SelectedTracks_CollectionChanged;
            _selectedTracks = value;
            OnPropertyChanged();
            if (_selectedTracks != null) _selectedTracks.CollectionChanged += SelectedTracks_CollectionChanged;
            OnPropertyChanged(nameof(HasMultiSelection));
            OnPropertyChanged(nameof(SelectionCountLabel));
        }
    }

    private void SelectedTracks_CollectionChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
    {
        OnPropertyChanged(nameof(HasMultiSelection));
        OnPropertyChanged(nameof(SelectionCountLabel));
    }

    public bool HasMultiSelection => SelectedTracks?.Count > 1;
    public string SelectionCountLabel =>
        string.Format(LocalizationService.Instance["Common_SelectedCount"], SelectedTracks?.Count ?? 0);

    public ICommand CreatePlaylistCommand { get; }
    public ICommand CreateFolderCommand { get; }
    public ICommand RemovePlaylistCommand { get; }
    public ICommand AddToPlaylistCommand { get; }
    public ICommand RemoveFromPlaylistCommand { get; }
    public ICommand StartRenameCommand { get; }
    public ICommand ConfirmRenameCommand { get; }
    public ICommand CancelRenameCommand { get; }
    public ICommand PinCommand { get; }
    public ICommand UnpinCommand { get; }
    public ICommand ClearSearchTextCommand { get; }
    public ICommand ClearSearchCommand { get; }
    public ICommand SortByTitleCommand { get; }
    public ICommand SortByArtistCommand { get; }
    public ICommand SortBySourceCommand { get; }
    public ICommand SortByDateCommand { get; }
    public ICommand SortByLengthCommand { get; }
    public ICommand SortByPlayCountCommand { get; }
    public ICommand ToggleSortDirectionCommand { get; }
    public ICommand PlayAllCommand { get; }
    public ICommand BulkQueueCommand { get; }
    public ICommand BulkRemoveCommand { get; }

    public event Action<Playlist>? PinRequested;
    public event Action<Playlist>? UnpinRequested;
    public event Action? PlaylistsChanged;
    /// <summary>The playlist that was open has been deleted, here or by a sync.</summary>
    public event Action? OpenPlaylistGone;
    public event Action<Playlist>? PlayAllRequested;
    public event Action<Track>? TrackDetailRequested;
    public event Action<IEnumerable<Track>>? BulkQueueRequested;

    public Playlist? SelectedPlaylist
    {
        get => _selectedPlaylist;
        set
        {
            if (!ReferenceEquals(_selectedPlaylist, value)) IsRenaming = false; // never rename the wrong playlist
            _selectedPlaylist = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HeaderTitle));
            OnPropertyChanged(nameof(HeroIconKind));
                // The page is hidden while this is false; without it the first click showed an empty page.
            OnPropertyChanged(nameof(HasActivePlaylist));
            OnPropertyChanged(nameof(ActivePlaylistId));
            RefreshFollow();
            RefreshFilteredTracks();
        }
    }

    public string RenameText
    {
        get => _renameText;
        set { _renameText = value; OnPropertyChanged(); }
    }

    public bool IsRenaming
    {
        get => _isRenaming;
        set { _isRenaming = value; OnPropertyChanged(); }
    }

    private NavigationViewModel? _nav;

    /// <summary>Connects the sidebar view-model so playlists can show whether they are pinned.</summary>
    public void AttachNavigation(NavigationViewModel nav)
    {
        _nav = nav;
        RefreshPinnedState();
    }

    private void RefreshPinnedState()
    {
        if (_nav == null) return;
        foreach (var p in Playlists)
            p.IsPinned = _nav.IsPlaylistPinned(p.Id);
    }

    private static string L(string key) => LocalizationService.Instance[key];

    public PlaylistViewModel(PlaylistService playlists, SmartPlaylistService smartPlaylists)
    {
        _playlists = playlists;
        _smartPlaylists = smartPlaylists;
        _selectedTracks.CollectionChanged += SelectedTracks_CollectionChanged;
        CreateFollowCommands();

        CreatePlaylistCommand = new SafeRelayCommand(async () => await CreatePlaylistAsync(), errorScope: "playlist");
        CreateFolderCommand = new SafeRelayCommand(async () => await CreateFolderAsync(), errorScope: "folder");
        RemovePlaylistCommand = new SafeRelayCommand(async () => await RemovePlaylistAsync_Safe(), errorScope: "playlist");

        AddToPlaylistCommand = new RelayCommand<Track>(AddToPlaylist);
        RemoveFromPlaylistCommand = new RelayCommand<Track>(RemoveFromPlaylist);
        StartRenameCommand = new RelayCommand(StartRename);
        ConfirmRenameCommand = new RelayCommand(ConfirmRename);
        CancelRenameCommand = new RelayCommand(() => IsRenaming = false);
        PinCommand = new RelayCommand(() => { if (SelectedPlaylist != null) PinRequested?.Invoke(SelectedPlaylist); });
        UnpinCommand = new RelayCommand(() => { if (SelectedPlaylist != null) UnpinRequested?.Invoke(SelectedPlaylist); });

        ClearSearchTextCommand = new RelayCommand(() => SearchQuery = string.Empty);
        ClearSearchCommand = new RelayCommand(() => SearchQuery = string.Empty);

        SortByTitleCommand = new RelayCommand(() => SetSort(SortField.Title));
        SortByArtistCommand = new RelayCommand(() => SetSort(SortField.Artist));
        SortBySourceCommand = new RelayCommand(() => SetSort(SortField.Source));
        SortByDateCommand = new RelayCommand(() => SetSort(SortField.DateAdded));
        SortByLengthCommand = new RelayCommand(() => SetSort(SortField.Length));
        SortByPlayCountCommand = new RelayCommand(() => SetSort(SortField.PlayCount));
        ToggleSortDirectionCommand = new RelayCommand(() => SortAscending = !SortAscending);
        PlayAllCommand = new RelayCommand(() => { if (FilteredTracks.Count > 0) PlayAllRequested?.Invoke(Listed()); });

        BulkQueueCommand = new RelayCommand(() => BulkQueueRequested?.Invoke(SelectedTracks.ToList()));
        BulkRemoveCommand = new SafeRelayCommand(async () =>
        {
            if (SelectedPlaylist == null || SelectedTracks.Count == 0) return;
            var tracksToRemove = SelectedTracks.ToList();
            _playlists.RemoveTracks(SelectedPlaylist.Id, tracksToRemove.Select(t => t.Id));
            NullActionLogger.User("PlaylistTracksRemoved", $"playlist={SelectedPlaylist.Id} count={tracksToRemove.Count}", nameof(PlaylistViewModel));
            RefreshFilteredTracks();
            SelectedTracks.Clear();
            await Task.CompletedTask;
        }, errorScope: "playlist");

        Refresh();
    }

    private async Task RemovePlaylistAsync_Safe()
    {
        if (SelectedPlaylist == null) return;
        try { await RemovePlaylistAsync(SelectedPlaylist); }
        catch (Exception ex)
        {
            Log.Error(ex, "[Playlist] Failed to remove playlist");
            ToastService.Instance.Show(L("Playlist_Toast_DeleteFailed"), ToastType.Error);
        }
    }

    /// <summary>Reloads the playlists from the service and keeps the current selection if it still exists.</summary>
    public void Refresh()
    {
        var selectedId = SelectedPlaylist?.Id;
        Playlists.Clear();
        foreach (var playlist in _playlists.GetAll())
            Playlists.Add(playlist);
        SelectedPlaylist = selectedId.HasValue ? Playlists.FirstOrDefault(p => p.Id == selectedId.Value) : null;
        RefreshPinnedState();
        if (selectedId.HasValue && SelectedPlaylist == null) OpenPlaylistGone?.Invoke();
    }

    private async Task CreatePlaylistAsync()
    {
        if (RequestCreatePlaylistName == null) return;
        var name = await RequestCreatePlaylistName();
        if (string.IsNullOrWhiteSpace(name)) return;
        name = _playlists.FreeName(name);
        var playlist = _playlists.Create(name);
        NullActionLogger.PlaylistCreated(playlist.Id.ToString(), playlist.Name, nameof(PlaylistViewModel));
        Playlists.Add(playlist);
        SelectedPlaylist = playlist;
        Log.Information("[Playlist] Created: {Name}", name);
        ToastService.Instance.Show(string.Format(L("Playlist_Toast_Created"), playlist.Name), ToastType.Success, scope: "playlist-create");
        PlaylistsChanged?.Invoke();
    }

    private async Task RemovePlaylistAsync(Playlist target)
    {
        var snapshot = target;
        _playlists.Remove(target.Id);
        NullActionLogger.PlaylistDeleted(target.Id.ToString(), nameof(PlaylistViewModel));
        Playlists.Remove(target);
        var wasOpen = SelectedPlaylist?.Id == target.Id;
        if (wasOpen) SelectedPlaylist = null;
        PlaylistsChanged?.Invoke();
        if (wasOpen) OpenPlaylistGone?.Invoke();
        Log.Information("[Playlist] Removed: {Name}", target.Name);
        ToastService.Instance.Show(
            message: string.Format(L("Playlist_Toast_Deleted"), target.Name),
            type: ToastType.Warning,
            durationMs: 8000,
            actionText: L("Common_Undo"),
            actionCallback: () => { _playlists.Restore(snapshot); Refresh(); PlaylistsChanged?.Invoke(); },
            scope: "playlist-delete");
        await Task.CompletedTask;
    }

    private void AddToPlaylist(Track? track)
    {
        if (track == null || SelectedPlaylist == null) return;
        var playlist = SelectedPlaylist;
        var added = _playlists.AddTrack(playlist.Id, track);
        if (added)
        {
            NullActionLogger.PlaylistTrackAdded(
                playlist.Id.ToString(),
                track.Id.ToString(),
                nameof(PlaylistViewModel));
            ToastService.Instance.Show(string.Format(L("Playlist_Toast_Added"), track.Title, playlist.Name), ToastType.Success, durationMs: 5000,
                actionText: L("Common_Undo"),
                actionCallback: () =>
                {
                    if (_playlists.RemoveTrack(playlist.Id, track.Id))
                    {
                        NullActionLogger.User(
                            "PlaylistTrackRemoved",
                            $"playlist={playlist.Id} track={track.Id}",
                            nameof(PlaylistViewModel));
                    }
                    RefreshFilteredTracks();
                },
                scope: "playlist-add");
        }
        else
            ToastService.Instance.Show(string.Format(L("Playlist_Toast_AlreadyIn"), track.Title, playlist.Name), ToastType.Info, scope: "playlist-add");
        RefreshFilteredTracks();
    }

    private async Task CreateFolderAsync()
    {
        if (RequestCreateFolderName == null) return;
        var name = await RequestCreateFolderName();
        if (string.IsNullOrWhiteSpace(name)) return;
        var folder = _playlists.CreateFolder(name);
        Log.Information("[PlaylistFolder] Created: {Name}", name);
        PlaylistsChanged?.Invoke();
    }

    private void StartRename()
    {
        if (SelectedPlaylist == null) return;
        RenameText = SelectedPlaylist.Name;
        IsRenaming = true;
    }

    private void ConfirmRename()
    {
        if (SelectedPlaylist == null) return;
        var trimmed = RenameText.Trim();
        if (string.IsNullOrWhiteSpace(trimmed)) { ToastService.Instance.Show(L("Playlist_Toast_NameEmpty"), ToastType.Warning); return; }
        var existing = Playlists.FirstOrDefault(p => p.Id != SelectedPlaylist.Id && p.Name.Equals(trimmed, StringComparison.OrdinalIgnoreCase));
        if (existing != null) { ToastService.Instance.Show(string.Format(L("Playlist_Toast_NameTaken"), trimmed), ToastType.Warning); return; }
        var oldName = SelectedPlaylist.Name;
        var renamed = _playlists.Rename(SelectedPlaylist.Id, trimmed);
        if (renamed)
        {
            NullActionLogger.User(
                "PlaylistRenamed",
                SelectedPlaylist.Id.ToString(),
                nameof(PlaylistViewModel),
                oldName,
                trimmed);
        }
        Refresh(); // keeps the selection
        ToastService.Instance.Show(string.Format(L("Playlist_Toast_Renamed"), oldName, trimmed), ToastType.Success);
        IsRenaming = false;
        PlaylistsChanged?.Invoke();
    }

    private void RemoveFromPlaylist(Track? track)
    {
        if (track == null || SelectedPlaylist == null) return;
        var playlist = SelectedPlaylist;
        var removed = _playlists.RemoveTrack(playlist.Id, track.Id);
        if (removed)
        {
            NullActionLogger.User(
                "PlaylistTrackRemoved",
                $"playlist={playlist.Id} track={track.Id}",
                nameof(PlaylistViewModel));
            ToastService.Instance.Show(string.Format(L("Playlist_Toast_Removed"), track.Title, playlist.Name), ToastType.Info);
        }
        RefreshFilteredTracks();
    }

    /// <summary>Selects a playlist by id. Reserved ids stand for smart playlists and open those instead.</summary>
    public void SelectById(Guid playlistId)
    {
        // Reserved GUIDs = virtual smart playlists clicked from the sidebar folder.
        var defId = SmartPlaylistIds.ToDefId(playlistId);
        if (defId != null) { SelectSmartPlaylist(defId); return; }

        IsSmartPlaylistActive = false;
        CurrentSmartPlaylistId = null;
        SelectedPlaylist = Playlists.FirstOrDefault(p => p.Id == playlistId);
    }

    /// <summary>Shows a smart (rule-based) playlist by its definition id instead of a saved playlist.</summary>
    public void SelectSmartPlaylist(string smartId)
    {
        SelectedPlaylist = null;
        IsSmartPlaylistActive = true;
        CurrentSmartPlaylistId = smartId;
        RefreshFilteredTracks();
    }

    /// <summary>Selects the first playlist when nothing is selected yet.</summary>
    public void SelectFirst() { if (SelectedPlaylist == null && Playlists.Count > 0) SelectById(Playlists[0].Id); }
    /// <summary>Asks the window to open the detail view for this track.</summary>
    public void OpenTrackDetail(Track track) => TrackDetailRequested?.Invoke(track);

    /// <summary>Moves tracks next to another one inside the selected playlist, when it is shown in its own order. False when nothing changed.</summary>
    public bool MoveTracks(IReadOnlyCollection<Track> moved, Track target, bool below)
    {
        if (SelectedPlaylist == null || !IsDragReorderEnabled || !_playlists.MoveTracks(SelectedPlaylist.Id, moved, target, below)) return false;
        RefreshFilteredTracks();
        return true;
    }

    /// <summary>Moves tracks one place up (-1) or down (1).</summary>
    public bool MoveTracks(IReadOnlyCollection<Track> moved, int direction)
    {
        var places = moved.Select(t => FilteredTracks.IndexOf(t)).Where(i => i >= 0).ToList();
        if (places.Count == 0) return false;
        var next = direction < 0 ? places.Min() - 1 : places.Max() + 1;
        return next >= 0 && next < FilteredTracks.Count && MoveTracks(moved, FilteredTracks[next], below: direction > 0);
    }

    private void SetSort(SortField field)
    {
        if (CurrentSort == field) SortAscending = !SortAscending;
        else { CurrentSort = field; SortAscending = true; }
    }

    private void RefreshSortIndicators()
    {
        OnPropertyChanged(nameof(IsSortedByTitle)); OnPropertyChanged(nameof(IsSortedByArtist));
        OnPropertyChanged(nameof(IsSortedBySource)); OnPropertyChanged(nameof(IsSortedByDate));
        OnPropertyChanged(nameof(IsSortedByPlayCount)); OnPropertyChanged(nameof(IsSortedByLastPlayed));
        OnPropertyChanged(nameof(IsSortedByLength)); OnPropertyChanged(nameof(IsSortedByCustom));
        OnPropertyChanged(nameof(IsDragReorderEnabled));
    }

    /// <summary>What the page lists, in the order shown. A smart playlist has no playlist object of its own.</summary>
    public Playlist Listed() =>
        !IsSmartPlaylistActive && SelectedPlaylist is { } own && FilteredTracks.SequenceEqual(own.Tracks)
            ? own
            : new Playlist { Id = !IsSmartPlaylistActive && SelectedPlaylist is { } sorted ? sorted.Id : Guid.NewGuid(), Name = HeaderTitle, Tracks = new(FilteredTracks) };

    /// <summary>Rebuilds the visible track list from the selected playlist (or smart playlist): applies the search text (title or artist; "ai:" queries are ignored here) and the current sort.</summary>
    public void RefreshFilteredTracks()
    {
        if (SelectedPlaylist == null && !IsSmartPlaylistActive)
        {
            FilteredTracks.Clear();
            OnPropertyChanged(nameof(HeaderMeta));
            return;
        }

        IEnumerable<Track> tracks;
        if (IsSmartPlaylistActive && CurrentSmartPlaylistId != null)
        {
            var def = _smartPlaylists.All.FirstOrDefault(d => d.Id == CurrentSmartPlaylistId);
            tracks = def != null ? _smartPlaylists.Resolve(def) : Enumerable.Empty<Track>();
        }
        else
        {
            tracks = SelectedPlaylist!.Tracks;
        }

        var query = (SearchQuery ?? string.Empty).Trim();
        if (query.StartsWith("ai:", StringComparison.OrdinalIgnoreCase)) query = string.Empty;

        if (!string.IsNullOrWhiteSpace(query))
        {
            var q = query.ToLowerInvariant();
            tracks = tracks.Where(t => t.Title.ToLowerInvariant().Contains(q) || t.Artist.ToLowerInvariant().Contains(q));
        }

        var sorted = SortTracks(tracks, SelectedPlaylist, CurrentSort, SortAscending);
        FilteredTracks.ReplaceAll(sorted);
        OnPropertyChanged(nameof(HeaderMeta));
        OnPropertyChanged(nameof(IsDragReorderEnabled));
        RefreshTransitions();
    }

    /// <summary>Sorts tracks by the chosen field, with a second key to break ties (usually the title). Custom keeps the playlist order, and for Length tracks with no duration always go last.</summary>
    internal static IEnumerable<Track> SortTracks(IEnumerable<Track> tracks, Playlist? playlist, SortField sort, bool ascending)
        => (sort, ascending) switch
        {
            (SortField.Custom, _)         => tracks,
            (SortField.Title, true)       => tracks.OrderBy(t => t.Title).ThenBy(t => t.Artist),
            (SortField.Title, false)      => tracks.OrderByDescending(t => t.Title).ThenByDescending(t => t.Artist),
            (SortField.Artist, true)      => tracks.OrderBy(t => t.Artist).ThenBy(t => t.Title),
            (SortField.Artist, false)     => tracks.OrderByDescending(t => t.Artist).ThenByDescending(t => t.Title),
            (SortField.Source, true)      => tracks.OrderBy(t => t.Source).ThenBy(t => t.Title),
            (SortField.Source, false)     => tracks.OrderByDescending(t => t.Source).ThenByDescending(t => t.Title),
            (SortField.DateAdded, true)   => tracks.OrderBy(t => playlist?.GetDateAdded(t.Id) ?? t.DateAdded).ThenBy(t => t.Title),
            (SortField.DateAdded, false)  => tracks.OrderByDescending(t => playlist?.GetDateAdded(t.Id) ?? t.DateAdded).ThenByDescending(t => t.Title),
            (SortField.PlayCount, true)   => tracks.OrderBy(t => t.PlayCount).ThenBy(t => t.Title),
            (SortField.PlayCount, false)  => tracks.OrderByDescending(t => t.PlayCount).ThenByDescending(t => t.Title),
            (SortField.LastPlayed, true)  => tracks.OrderBy(t => t.LastPlayed).ThenBy(t => t.Title),
            (SortField.LastPlayed, false) => tracks.OrderByDescending(t => t.LastPlayed).ThenByDescending(t => t.Title),
            (SortField.Length, true)      => tracks.OrderBy(t => t.Duration == TimeSpan.Zero ? 1 : 0).ThenBy(t => t.Duration).ThenBy(t => t.Title),
            (SortField.Length, false)     => tracks.OrderBy(t => t.Duration == TimeSpan.Zero ? 1 : 0).ThenByDescending(t => t.Duration).ThenByDescending(t => t.Title),
            (_, true)                     => tracks.OrderBy(t => t.DateAdded).ThenBy(t => t.Title),
            (_, false)                    => tracks.OrderByDescending(t => t.DateAdded).ThenByDescending(t => t.Title)
        };
}