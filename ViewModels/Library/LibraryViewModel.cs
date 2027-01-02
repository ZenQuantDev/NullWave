using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Serilog;
using NullWave.Helpers.Localization;
using NullWave.Models;
using NullWave.Services;
using NullWave.Services.SmartSorting;
using NullWave.Helpers;
using NullWave.Helpers.Logging;
using NullWave.Services.Security;
using RelayCommand = CommunityToolkit.Mvvm.Input.RelayCommand;

namespace NullWave.ViewModels;

public partial class LibraryViewModel : ObservableObject
{
    private readonly LibraryService _library;
    private readonly LocalAIService _localAI;
    private readonly PreferencesService _prefs;
    private readonly IdentityService _identity;  
    private CancellationTokenSource? _stateCts;
    private CancellationTokenSource? _aiPromptCts;
    private MediaType? _mediaTypeFilter;
    private List<Track> _currentSelection = new();

    // last values used by the previous TriggerRefresh, so we can tell a filter/view/source
    // SWITCH (fade the list) from a SEARCH keystroke or a SORT change (stay instant).
    private string _lastQuery = string.Empty;
    private LibraryView _lastView = LibraryView.All;
    private TrackSource? _lastSourceFilter;
    private MediaType? _lastMediaTypeFilter;
    private bool _listSwitchPending;

    public HashSet<MediaType> ExcludedMediaTypes { get; } = new();

    public MediaType? MediaTypeFilter
    {
        get => _mediaTypeFilter;
        set { _mediaTypeFilter = value; Refresh(); }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSearchQuery))]
    [NotifyPropertyChangedFor(nameof(IsSortedByTitle))]
    [NotifyPropertyChangedFor(nameof(IsSortedByArtist))]
    [NotifyPropertyChangedFor(nameof(IsSortedBySource))]
    [NotifyPropertyChangedFor(nameof(IsSortedByPlayCount))]
    [NotifyPropertyChangedFor(nameof(IsSortedByDate))]
    private string _searchQuery = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSortedByTitle))]
    [NotifyPropertyChangedFor(nameof(IsSortedByArtist))]
    [NotifyPropertyChangedFor(nameof(IsSortedBySource))]
    [NotifyPropertyChangedFor(nameof(IsSortedByPlayCount))]
    [NotifyPropertyChangedFor(nameof(IsSortedByDate))]
    private Track? _selectedTrack;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSortedByTitle))]
    [NotifyPropertyChangedFor(nameof(IsSortedByArtist))]
    [NotifyPropertyChangedFor(nameof(IsSortedBySource))]
    [NotifyPropertyChangedFor(nameof(IsSortedByPlayCount))]
    [NotifyPropertyChangedFor(nameof(IsSortedByDate))]
    [NotifyPropertyChangedFor(nameof(IsSortedByLength))]
    private SortField _currentSort = SortField.DateAdded;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSortedByTitle))]
    [NotifyPropertyChangedFor(nameof(IsSortedByArtist))]
    [NotifyPropertyChangedFor(nameof(IsSortedBySource))]
    [NotifyPropertyChangedFor(nameof(IsSortedByPlayCount))]
    [NotifyPropertyChangedFor(nameof(IsSortedByDate))]
    [NotifyPropertyChangedFor(nameof(IsSortedByLength))]
    private bool _sortAscending = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsFavoritesView))]
    [NotifyPropertyChangedFor(nameof(IsRecentView))]
    private LibraryView _currentView = LibraryView.All;

    [ObservableProperty]
    private TrackSource? _activeSourceFilter = null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMultiSelection))]
    [NotifyPropertyChangedFor(nameof(SelectionCountLabel))]
    private int _selectionCount;

    // ---- MATCH dip-dissolve state. The view drives the two legs; the VM defers the
    // data swap to the trough so OLD fades out (visible) before NEW fades in (no blink).
    // Invariant: a SWITCH bumps _switchSeq; an INSTANT refresh does NOT bump it, it only
    // clears flags+pending. The view's scheduled callbacks compare their captured seq to
    // the current seq to tell "superseded by a newer fade" (bail silently) from
    // "aborted by an instant refresh" (snap visible). ----
    public int ListSwitchSeq => _switchSeq;
    private int _switchSeq;
    private IList<Track>? _pendingSwitchList;
    private Guid? _pendingPreviousSelectedId;
    private bool _pendingWasSearch;
    private string? _pendingSearchLog;

    [ObservableProperty] private bool _isListFadingOut; // rising edge -> view fades CURRENT list 1->0
    [ObservableProperty] private bool _isListFadingIn;  // rising edge -> view fades NEW list 0->1

    public bool HasMultiSelection => SelectionCount > 1;
    public string SelectionCountLabel =>
        string.Format(LocalizationService.Instance["Common_SelectedCount"], SelectionCount);

    public enum LibraryView { All, Favorites, Recent, Source, Album, Artist }

    private string _collectionKey = "";
    public string CollectionName { get; private set; } = "";
    public string? CollectionArt { get; private set; }
    public bool IsCollectionView => CurrentView is LibraryView.Album or LibraryView.Artist;

    /// <summary>"Artist · 12 tracks · 41 min" under the title of an opened album or artist.</summary>
    public string CollectionMeta => TrackCollections.Summary(Tracks, ResultCountLabel,
        CurrentView == LibraryView.Album && Tracks.Count > 0 ? TrackCollections.MainArtist(Tracks[0].Artist) : null);
    /// <summary>"Tell me about new songs" of the open artist; null while the feature is hidden.</summary>
    [ObservableProperty] private ArtistWatchViewModel? _watch;
    public bool IsAlbumView => CurrentView == LibraryView.Album;
    public bool IsArtistView => CurrentView == LibraryView.Artist;
    public Avalonia.CornerRadius CollectionCorner => new(IsArtistView ? 100 : 8);

    /// <summary>Switches to the album or artist view for one collection: sets its name and cover, clears the source filter and reloads the list.</summary>
    public void ShowCollection(bool album, string key, string name, string? art)
    {
        _collectionKey = key;
        CollectionName = name;
        CollectionArt = art;
        ActiveSourceFilter = null;
        foreach (var filter in SourceFilters) filter.IsActive = false;
        CurrentView = album ? LibraryView.Album : LibraryView.Artist;
        if (!album) Watch?.Show(key, name);
        OnPropertyChanged(nameof(IsCollectionView));
        OnPropertyChanged(nameof(CollectionName));
        OnPropertyChanged(nameof(CollectionArt));
        OnPropertyChanged(nameof(IsAlbumView));
        OnPropertyChanged(nameof(IsArtistView));
        OnPropertyChanged(nameof(CollectionCorner));
        TriggerRefresh(debounce: false);
    }

    [RelayCommand] private void PlayCollection()
    {
        if (Tracks.Count > 0) PlayTrack(Tracks[0]);
    }



    public BulkObservableCollection<Track> Tracks { get; } = new();
    public ObservableCollection<SourceFilterViewModel> SourceFilters { get; } = new();

    public bool IsFavoritesView => CurrentView == LibraryView.Favorites;
    public bool IsRecentView => CurrentView == LibraryView.Recent;

    public bool HasSearchQuery => !string.IsNullOrEmpty(SearchQuery);

    /// <summary>What to do when the list is empty; depends on the page.</summary>
    public string EmptyHint => LocalizationService.Instance[this switch
    {
        { HasSearchQuery: true } or { ActiveSourceFilter: not null } => "Library_Empty_NoMatch",
        { IsFavoritesView: true } => "Library_Empty_Favorites",
        { MediaTypeFilter: MediaType.Radio } => "Library_Empty_Radio",
        { MediaTypeFilter: MediaType.Audiobook } => "Library_Empty_Audiobooks",
        _ => "Library_Empty_Desc",
    }];

    public Material.Icons.MaterialIconKind EmptyIcon => this switch
    {
        { HasSearchQuery: true } or { ActiveSourceFilter: not null } => Material.Icons.MaterialIconKind.Magnify,
        { IsFavoritesView: true } => Material.Icons.MaterialIconKind.StarOutline,
        { MediaTypeFilter: MediaType.Radio } => Material.Icons.MaterialIconKind.Radio,
        { MediaTypeFilter: MediaType.Audiobook } => Material.Icons.MaterialIconKind.BookOpenPageVariantOutline,
        _ => Material.Icons.MaterialIconKind.MusicNote,
    };

    public bool IsSortedByTitle => CurrentSort == SortField.Title;
    public bool IsSortedByArtist => CurrentSort == SortField.Artist;
    public bool IsSortedBySource => CurrentSort == SortField.Source;
    public bool IsSortedByPlayCount => CurrentSort == SortField.PlayCount;
    public bool IsSortedByDate => CurrentSort == SortField.DateAdded;
    public bool IsSortedByLength => CurrentSort == SortField.Length;

    private bool _showsWholeLibrary;
    /// <summary>True away from the Library page: the track list is hidden, so its filter says nothing about what is shown.</summary>
    public bool ShowsWholeLibrary
    {
        set { _showsWholeLibrary = value; OnPropertyChanged(nameof(SidebarCount)); }
        get => _showsWholeLibrary;
    }

    /// <summary>The sidebar's track count; "50 of 343" while the page lists only part of the music.</summary>
    public string SidebarCount
    {
        get
        {
            var total = _library.GetAll().Count(t => t.MediaType is not (MediaType.Radio or MediaType.Audiobook));
            return ShowsWholeLibrary || Tracks.Count >= total ? total.ToString()
                : string.Format(LocalizationService.Instance["Sidebar_CountOf"], Tracks.Count, total);
        }
    }

    public string ResultCountLabel => LocalizationService.Instance.TrackCount(Tracks.Count);
    /// <summary>Only the main Library VM should trigger the AI playlist generation prompt.</summary>
    public bool IsAiPromptEnabled { get; set; }

    /// <summary>2.5: Callback to capture which playlists a track belongs to before deletion.</summary>
    public Func<IReadOnlyCollection<Guid>, Dictionary<Guid, List<PlaylistService.Place>>>? GetPlaylistMemberships { get; set; }
    
    /// <summary>2.5: Callback to restore a track to its playlists after an Undo.</summary>
    public Action<List<(Track Track, List<PlaylistService.Place> Places)>>? RestorePlaylistMemberships { get; set; }


    public event Action<Track>? PlayTrackRequested;
    public event Action<Playlist, Track>? PlayListRequested;
    public event Action<string, System.Collections.Generic.List<Track>>? AiPlaylistRequested;
    public event Action<List<Track>>? BulkAddToPlaylistRequested;

    public LibraryViewModel(LibraryService library, LocalAIService localAI, PreferencesService prefs, IdentityService identity)
    {
        _library = library;
        _localAI = localAI;
        _prefs = prefs;
        _identity = identity; 
        TriggerRefresh(debounce: false);
        Tracks.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(CollectionMeta));
            OnPropertyChanged(nameof(SidebarCount));
        };
        BuildSourceFilters();
        UpdateSourceCounts();
    }

    private void BuildSourceFilters()
    {
        SourceFilters.Clear();

        // Every source NullWave can download from, plus Local: an empty source still shows (count 0) so users see what is supported.
        var alwaysShow = SupportedSites.All.Where(site => site.IsYtDlpNative).Select(site => site.Source).Append(TrackSource.Local).ToArray();

        foreach (var source in alwaysShow)
        {
            var site = SupportedSites.FindBySource(source);
            if (site == null) continue;

            SourceFilters.Add(new SourceFilterViewModel(
                site.Source,
                site.IconKind,
                site.IconColorHex,
                new RelayCommand(() => SetSourceFilter(source))
            ));
        }
    }

    /// <summary>Puts the source filters back in their default order.</summary>
    public void ResetSourceOrder()
    {
        BuildSourceFilters();
        UpdateSourceCounts();
        foreach (var filter in SourceFilters) filter.IsActive = filter.Source == ActiveSourceFilter;
    }

    /// <summary>Refreshes the track count on every source filter and adds a filter for any source that has tracks but none yet.</summary>
    public void UpdateSourceCounts()
    {
        var counts = _library.GetSourceCounts();

        foreach (var filter in SourceFilters)
        {
            filter.TrackCount = counts.GetValueOrDefault(filter.Source, 0);
        }

        foreach (var (source, count) in counts)
        {
            if (count == 0) continue;
            if (SourceFilters.Any(filter => filter.Source == source)) continue;

            var site = SupportedSites.FindBySource(source);
            if (site == null) continue;

            SourceFilters.Add(new SourceFilterViewModel(
                site.Source,
                site.IconKind,
                site.IconColorHex,
                new RelayCommand(() => SetSourceFilter(source))
            ) { TrackCount = count });
        }
        SidebarRows.Sort(SourceFilters, _prefs.Current.SidebarItemOrder.GetValueOrDefault(SidebarSections.Sources));
    }

    /// <summary>Stores the current selection and its size.</summary>
    public void UpdateSelection(IEnumerable<Track> selected)
    {
        _currentSelection = selected?.ToList() ?? new List<Track>();
        SelectionCount = _currentSelection.Count;
    }

    /// <summary>Reloads the track list now, without waiting for the debounce.</summary>
    public void Refresh() => TriggerRefresh(debounce: false);

    /// <summary>The list changes and puts its selection back: not a choice of the user, so the detail panel stays as it is.</summary>
    public bool IsRestoringSelection { get; private set; }

    /// <summary>A new list with the same song selected as before, if it is still there. Null first: choosing the same song again would tell nobody.</summary>
    private void ReplaceTracks(IEnumerable<Track> list, Guid? selectedId)
    {
        IsRestoringSelection = true;
        try
        {
            Tracks.ReplaceAll(list);
            if (selectedId is { } id && Tracks.FirstOrDefault(t => t.Id == id) is { } selected) { SelectedTrack = null; SelectedTrack = selected; }
        }
        finally { IsRestoringSelection = false; }
    }

    /// <summary>Called by TrackListView when the OLD list has finished fading out (the trough).
    /// Applies the deferred swap here — while opacity is 0 — then raises the fade-IN leg.</summary>
    public void CompleteListFadeOut(int seq)
    {
        if (seq != _switchSeq || _pendingSwitchList is null) return; // superseded or already drained
        var list = _pendingSwitchList;
        _pendingSwitchList = null;
        ReplaceTracks(list, _pendingPreviousSelectedId);
        UpdateSourceCounts();
        OnPropertyChanged(nameof(ResultCountLabel));
        if (_pendingWasSearch) NullActionLogger.SearchPerformed(_pendingSearchLog ?? string.Empty, Tracks.Count, "LibraryViewModel");
        _pendingPreviousSelectedId = null; _pendingWasSearch = false; _pendingSearchLog = null;
        IsListFadingOut = false;
        IsListFadingIn = true;   // view fades NEW in
    }

    /// <summary>Called by TrackListView when the NEW list has finished fading in. Clears the flag
    /// so the next switch re-arms. Data was already applied at the trough.</summary>
    public void CompleteListFadeIn(int seq)
    {
        if (seq != _switchSeq) return; // superseded by a newer dip
        IsListFadingIn = false;
    }

    /// <summary>An instant refresh (search keystroke / sort / programmatic) that lands while a dip
    /// is in flight must discard the pending swap and clear the flags WITHOUT bumping the seq,
    /// so the view's scheduled callback can tell "aborted" (snap visible) from "superseded" (bail).</summary>
    private void AbortInFlightFadeIfNeeded()
    {
        if (!IsListFadingOut && !IsListFadingIn && _pendingSwitchList is null) return;
        _pendingSwitchList = null;
        _pendingPreviousSelectedId = null; _pendingWasSearch = false; _pendingSearchLog = null;
        IsListFadingOut = false;
        IsListFadingIn = false;
        // deliberately no _switchSeq++ : the in-flight view callback sees seq==current + flags cleared -> snaps.
    }

    /// <summary>Heal a dip that was orphaned because the view detached mid-animation (e.g. the user
    /// navigated Library->Radio during a fade). Applies any pending swap instantly, bumps the seq so
    /// the orphaned view's scheduled callbacks bail, and clears the flags. Called on (re)attach.</summary>
    public void ForceResolvePendingFade()
    {
        if (_pendingSwitchList != null)
        {
            var list = _pendingSwitchList; _pendingSwitchList = null;
            Tracks.ReplaceAll(list);
            UpdateSourceCounts();
            OnPropertyChanged(nameof(ResultCountLabel));
        }
        _pendingPreviousSelectedId = null; _pendingWasSearch = false; _pendingSearchLog = null;
        _switchSeq++;            // invalidate any in-flight view callbacks
        IsListFadingOut = false;
        IsListFadingIn = false;
    }

    private void TriggerRefresh(bool debounce = false)
    {
        try
        {
            _stateCts?.Cancel();
            _stateCts?.Dispose();
        }
        catch (ObjectDisposedException)
        {
            Log.Verbose("[LibraryViewModel] _stateCts already disposed, race condition handled gracefully");
        }

        _stateCts = new CancellationTokenSource();
        var token = _stateCts.Token;

        string query = SearchQuery;
        SortField sort = CurrentSort;
        bool ascending = SortAscending;
        LibraryView view = CurrentView;
        TrackSource? filter = ActiveSourceFilter;
        MediaType? mediaTypeFilter = MediaTypeFilter;

        // A "switch" = view/source/mediatype changed. Search text and sort direction
        // deliberately do NOT count, so typing and re‑sorting stay instant.
        _listSwitchPending =
            view != _lastView ||
            filter != _lastSourceFilter ||
            mediaTypeFilter != _lastMediaTypeFilter;

        OnPropertyChanged(nameof(EmptyHint));
        OnPropertyChanged(nameof(EmptyIcon));
        _lastQuery = query;
        _lastView = view;
        _lastSourceFilter = filter;
        _lastMediaTypeFilter = mediaTypeFilter;

        _ = Task.Run(async () =>
        {
            try
            {
                if (debounce) await Task.Delay(300, token);

                var (results, wasSearch) = FetchLibraryDataInternal(query, sort, ascending, view, filter, mediaTypeFilter);
                if (token.IsCancellationRequested) return;

                Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                {
                    if (token.IsCancellationRequested) return;

                    var list = results as IList<Track> ?? results.ToList();
                    bool same = Tracks.Count == list.Count;
                    for (int i = 0; same && i < list.Count; i++)
                        same = ReferenceEquals(Tracks[i], list[i]);
                    if (same)
                    {
                        AbortInFlightFadeIfNeeded(); // back again before the other list was shown: it must not come any more
                        OnPropertyChanged(nameof(ResultCountLabel));
                        return;
                    }

                    if (_listSwitchPending)
                    {
                        // Defer the swap to the trough: keep OLD rendered so it can fade out.
                        _listSwitchPending = false;
                        _switchSeq++;
                        _pendingSwitchList = list as IList<Track> ?? list?.ToList();
                        _pendingPreviousSelectedId = SelectedTrack?.Id;
                        _pendingWasSearch = wasSearch;
                        _pendingSearchLog = wasSearch ? (query ?? string.Empty) : null;
                        IsListFadingOut = true;   // view fades OLD out, then calls CompleteListFadeOut
                        OnPropertyChanged(nameof(ListSwitchSeq)); // supersede signal: fires even when IsListFadingOut was already true
                        return;                  // do NOT touch Tracks here
                    }

                    AbortInFlightFadeIfNeeded();  // a search/sort landing mid-dip must not leave opacity < 1

                    ReplaceTracks(list, SelectedTrack?.Id);
                    UpdateSourceCounts();
                    OnPropertyChanged(nameof(ResultCountLabel));

                    if (wasSearch) NullActionLogger.SearchPerformed(query ?? string.Empty, Tracks.Count, "LibraryViewModel");
                });
            }
            catch (TaskCanceledException) { }
            catch (Exception ex) { Log.Error(ex, "Failed background state synchronization inside LibraryViewModel."); }
        });
    }
}