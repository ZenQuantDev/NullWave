using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using NullWave.Models;
using NullWave.Services;
using NullWave.Helpers;
using NullWave.Helpers.Logging;
using NullWave.Helpers.Localization;
using NullWave.Services.Security;

namespace NullWave.ViewModels;

public partial class LibraryViewModel
{
    private void SetSort(SortField field)
    {
        if (CurrentView == LibraryView.Album) return; // an album reads in its own order
        if (CurrentSort == field) SortAscending = !SortAscending;
        else { CurrentSort = field; SortAscending = true; }
    }

    private void SetSourceFilter(TrackSource source)
    {
        if (ActiveSourceFilter == source) 
        { 
            CurrentView = LibraryView.All; 
            ActiveSourceFilter = null; 
        }
        else 
        { 
            CurrentView = LibraryView.Source; 
            ActiveSourceFilter = source; 
        }
        
        // Update IsActive on all source filters
        foreach (var filter in SourceFilters)
        {
            filter.IsActive = filter.Source == ActiveSourceFilter;
        }
    }

    /// <summary>Shows the whole library: no page and no source filter.</summary>
    public void ShowAll() 
    { 
        CurrentView = LibraryView.All; 
        ActiveSourceFilter = null;
        foreach (var filter in SourceFilters)
        {
            filter.IsActive = false;
        }
    }

    [RelayCommand]
    private async Task RemoveTrackAsync(Track? t)
    {
        var target = t ?? SelectedTrack;
        if (target == null) return;
        Guid targetId = target.Id;
        if (SelectedTrack?.Id == targetId) SelectedTrack = null;
        var undoTrack = target;

        bool recycleFile = false;
        if (!string.IsNullOrEmpty(target.FilePath) && File.Exists(target.FilePath))
        {
            var msg = string.Format(LocalizationService.Instance["Dialog_RemoveTrack_Message"], target.Title);
            recycleFile = await DialogService.Instance.ShowDialogAsync<bool>(new Views.ConfirmDialog(LocalizationService.Instance["Dialog_RemoveTrack_Title"], msg, holdToConfirm: true));
        }

        var memberships = GetPlaylistMemberships?.Invoke([targetId]).GetValueOrDefault(targetId) ?? [];

        bool shouldRecycle = recycleFile;
        await Task.Run(() => _library.Remove(targetId, shouldRecycle));
        NullActionLogger.TrackRemoved(targetId.ToString(), "LibraryViewModel");
        TriggerRefresh(debounce: false);

        ToastService.Instance.Show(message: string.Format(LocalizationService.Instance["Toast_Library_Removed"], undoTrack.Title), type: ToastType.Warning, durationMs: 6000, actionText: LocalizationService.Instance["Common_Undo"],
            actionCallback: () => 
            { 
                // Its file went to the Recycle Bin: the playlists must not get the song back either.
                if (shouldRecycle && !File.Exists(undoTrack.FilePath))
                {
                    ToastService.Instance.Show(LocalizationService.Instance["Library_Undo_RestoreFailed"], ToastType.Warning, durationMs: 4000, scope: "library-delete");
                    return;
                }
                _library.Restore(undoTrack);
                RestorePlaylistMemberships?.Invoke([(undoTrack, memberships)]);
                TriggerRefresh(debounce: false);
                ToastService.Instance.Show(LocalizationService.Instance["Toast_Library_Restored"], ToastType.Success, durationMs: 2000, scope: "library-delete");
            },
            scope: "library-delete");
    }

    [RelayCommand]
    private async Task BulkRemoveAsync(object? scope)
    {
        var targets = Targets(scope);
        if (targets.Count == 0) return;

        if (targets.Count > 1)
        {
            var strings = LocalizationService.Instance;
            if (!await DialogService.Instance.ShowDialogAsync<bool>(new Views.ConfirmDialog(strings["Dialog_RemoveMany_Title"],
                    string.Format(strings["Dialog_RemoveMany_Message"], targets.Count))))
                return;
        }

        // 2.5 FIX: Capture memberships for all targets BEFORE removing
        var membershipsMap = GetPlaylistMemberships?.Invoke(targets.Select(t => t.Id).ToList()) ?? [];

        await Task.Run(() => _library.Remove(targets.Select(t => t.Id).ToList()));
        NullActionLogger.User("BulkRemove", $"count={targets.Count}", "LibraryViewModel");
        TriggerRefresh(debounce: false);

        ToastService.Instance.Show(message: string.Format(LocalizationService.Instance["Toast_Library_RemovedMany"], targets.Count), type: ToastType.Warning, durationMs: 6000, actionText: LocalizationService.Instance["Common_Undo"],
            actionCallback: () => _ = UndoBulkRemoveAsync(targets, membershipsMap),
            scope: "library-delete");
    }

    private async Task UndoBulkRemoveAsync(List<Track> targets, Dictionary<Guid, List<PlaylistService.Place>> places)
    {
        await Task.Run(() => _library.Restore(targets)); // thousands of songs take a moment: not on the window's thread
        RestorePlaylistMemberships?.Invoke(targets.Select(t => (t, places.GetValueOrDefault(t.Id) ?? [])).ToList());
        TriggerRefresh(debounce: false);
        ToastService.Instance.Show(LocalizationService.Instance["Toast_Library_RestoredMany"], ToastType.Success, durationMs: 2000, scope: "library-delete");
    }

    // Right-clicked row inside a multi-selection acts on the whole selection, like Explorer.
    // Context menus pass an explicit list, so they work from any page; toolbar buttons pass nothing
    // (this page's selection); a clicked track inside a multi-selection means the whole selection.
    internal List<Track> Targets(object? scope) => ResolveTargets(scope, _currentSelection, SelectedTrack);

    /// <summary>A list stays itself; a clicked track inside a multi-selection means the selection; no scope means the selection.</summary>
    internal static List<Track> ResolveTargets(object? scope, IReadOnlyList<Track> selection, Track? selected) => scope switch
    {
        IEnumerable<Track> list => list.ToList(),
        Track t when selection.Count > 1 && selection.Contains(t) => selection.ToList(),
        Track t => new List<Track> { t },
        _ => selection.Count > 0 ? selection.ToList()
            : selected != null ? new List<Track> { selected } : new List<Track>(),
    };

    [RelayCommand]
    private async Task ChangeCoverAsync(object? scope)
    {
        var targets = Targets(scope);
        if (targets.Count == 0) return;
        var image = await DialogService.Instance.PickFileAsync(
            LocalizationService.Instance["Cover_Picker_Title"], "*.jpg", "*.jpeg", "*.png", "*.webp", "*.bmp");
        if (string.IsNullOrEmpty(image)) return;
        await ApplyCoverAsync(_library, targets, image);
        TriggerRefresh(debounce: false);
    }

    /// <summary>Shared by the track menu and the detail panel.</summary>
    internal static async Task ApplyCoverAsync(LibraryService library, IReadOnlyList<Track> targets, string image)
    {
        try
        {
            var count = await Task.Run(() => library.SetCustomArt(targets, image));
            NullActionLogger.User("ChangeCover", $"count={count}", "LibraryViewModel");
            ToastService.Instance.Show(string.Format(LocalizationService.Instance["Cover_Updated"], count), ToastType.Success, scope: "cover");
        }
        catch (Exception ex)
        {
            NullActionLogger.Error("LibraryViewModel", ex, "ChangeCover failed");
            ToastService.Instance.Show(string.Format(LocalizationService.Instance["Cover_Failed"], ex.Message), ToastType.Error, scope: "cover");
        }
    }

    [RelayCommand]
    private async Task ResetCoverAsync(object? scope)
    {
        var targets = Targets(scope);
        var count = await Task.Run(() => _library.ResetArt(targets));
        if (count == 0) return;
        NullActionLogger.User("ResetCover", $"count={count}", "LibraryViewModel");
        TriggerRefresh(debounce: false);
        ToastService.Instance.Show(string.Format(LocalizationService.Instance["Cover_Reset"], count), ToastType.Info, scope: "cover");
    }

    [RelayCommand]
    private async Task EditCoverAsync(object? scope)
    {
        if (Targets(scope) is [var track] && await EditCoverAsync(_library, track)) TriggerRefresh(debounce: false);
    }

    /// <summary>Shared by the track menu and the detail panel; true when a new cover was saved.</summary>
    internal static async Task<bool> EditCoverAsync(LibraryService library, Track track)
    {
        var saved = await DialogService.Instance.ShowDialogAsync<bool?>(() => new Views.Dialogs.CoverEditorDialog(track, library)) == true;
        if (!saved) return false;
        NullActionLogger.User("EditCover", "saved", "LibraryViewModel");
        ToastService.Instance.Show(string.Format(LocalizationService.Instance["Cover_Updated"], 1), ToastType.Success, scope: "cover");
        return true;
    }

    [RelayCommand]
    private async Task RemoveCoverBordersAsync(object? scope)
    {
        var targets = Targets(scope);
        var count = await Task.Run(() => _library.RemoveCoverBorders(targets));
        NullActionLogger.User("RemoveCoverBorders", $"count={count}", "LibraryViewModel");
        if (count > 0) TriggerRefresh(debounce: false);
        ToastService.Instance.Show(count > 0 ? string.Format(LocalizationService.Instance["Cover_BordersRemoved"], count)
            : LocalizationService.Instance["CoverEdit_NoBorders"], ToastType.Info, scope: "cover");
    }

    [RelayCommand]
    private async Task ConvertAsync(object? scope)
    {
        var targets = Targets(scope);
        if (targets.Count == 0) return;
        var done = await DialogService.Instance.ShowDialogAsync<string?>(() => new Views.Dialogs.ConvertDialog(targets, _library));
        TriggerRefresh(debounce: false); // also after Cancel: songs finished before it may play the new file
        if (done != null) ToastService.Instance.Show(done, ToastType.Success, scope: "convert");
    }

    [RelayCommand]
    private void BulkAddToQueue(object? scope)
    {
        var targets = Targets(scope);
        if (targets.Count == 0) return;
        foreach (var t in targets) _library.AddToQueue(t.Id);
        NullActionLogger.User("BulkAddToQueue", $"count={targets.Count}", "LibraryViewModel");
        ToastService.Instance.Show(message: string.Format(LocalizationService.Instance["Toast_Queue_AddedMany"], targets.Count), type: ToastType.Info, durationMs: 2500, scope: "queue-add");
    }

    [RelayCommand]
    private async Task BulkToggleFavoriteAsync(object? scope)
    {
        var targets = Targets(scope);
        if (targets.Count == 0) return;
        bool desired = targets.Any(t => !t.IsFavorite);
        await Task.Run(() => { foreach (var t in targets) { if (t.IsFavorite != desired) _library.ToggleFavorite(t.Id); } });
        NullActionLogger.User("BulkToggleFavorite", $"count={targets.Count} fav={desired}", "LibraryViewModel");
        TriggerRefresh(debounce: false);
        ToastService.Instance.Show(
            LocalizationService.Instance[desired ? "Library_Bulk_Favorite_Added" : "Library_Bulk_Favorite_Removed"],
            desired ? ToastType.Success : ToastType.Info,
            durationMs: 2500,
            scope: "favorite");
    }

    [RelayCommand] private void BulkAddToPlaylist(object? scope) { var targets = Targets(scope); if (targets.Count > 0) BulkAddToPlaylistRequested?.Invoke(targets); }

    [RelayCommand]
    private void MarkAsAudiobook(object? scope)
    {
        var targets = Targets(scope);
        if (!targets.Any()) return;
        foreach (var t in targets) { t.MediaType = MediaType.Audiobook; _library.Update(t); }
        TriggerRefresh(debounce: false);
        ToastService.Instance.Show(string.Format(LocalizationService.Instance["Toast_Library_MarkedAudiobook"], targets.Count), ToastType.Success, 2000);
    }

    [RelayCommand]
    private void MarkAsMusic(object? scope)
    {
        var targets = Targets(scope);
        if (!targets.Any()) return;
        foreach (var t in targets) { t.MediaType = MediaType.Music; _library.Update(t); }
        TriggerRefresh(debounce: false);
        ToastService.Instance.Show(string.Format(LocalizationService.Instance["Toast_Library_MarkedMusic"], targets.Count), ToastType.Success, 2000);
    }

    [RelayCommand]
    private async Task ToggleFavoriteAsync(Track? t)
    {
        var target = t ?? SelectedTrack;
        if (target == null) return;
        Guid targetId = target.Id;
        bool expectedNewState = !target.IsFavorite;
        await Task.Run(() => _library.ToggleFavorite(targetId));
        NullActionLogger.FavoriteToggled(targetId.ToString(), expectedNewState, "LibraryViewModel");
        TriggerRefresh(debounce: false);
    }

    [RelayCommand]
    private void AddToQueue(Track? t)
    {
        var target = t ?? SelectedTrack;
        if (target == null) return;
        _library.AddToQueue(target.Id);
        NullActionLogger.User("AddToQueue", target.Id.ToString(), "LibraryViewModel");
        ToastService.Instance.Show(message: string.Format(LocalizationService.Instance["Toast_Queue_Added"], target.Title), type: ToastType.Info, durationMs: 2500, scope: "queue-add");
    }

    [RelayCommand] private void SortByTitle() => SetSort(SortField.Title);
    [RelayCommand] private void SortByArtist() => SetSort(SortField.Artist);
    [RelayCommand] private void SortByDate() => SetSort(SortField.DateAdded);
    [RelayCommand] private void SortByPlayCount() => SetSort(SortField.PlayCount);
    [RelayCommand] private void SortBySource() => SetSort(SortField.Source);
    [RelayCommand] private void SortByLength() => SetSort(SortField.Length); // Phase 1.4 Length Sort
    [RelayCommand] private void ClearSearchText() => SearchQuery = string.Empty;
    [RelayCommand] private void ToggleSortDirection() => SortAscending = !SortAscending;
    [RelayCommand] private void ClearSearch() { SearchQuery = string.Empty; CurrentView = LibraryView.All; ActiveSourceFilter = null; }
    [RelayCommand] private void ShowFavorites() { CurrentView = LibraryView.Favorites; ActiveSourceFilter = null; }
    [RelayCommand] private void ShowRecent() { CurrentView = LibraryView.Recent; ActiveSourceFilter = null; }

    [RelayCommand]
    private void PlayTrack(Track? t)
    {
        if (t != null)
        {
            // Don't log TrackPlayed here. PlayerViewModel.PlayTrack logs
            // it after the track actually starts playing in LibVLC. Logging in
            // both places was double-counting every play in the DB.
            // Artist, album, favorites, recent and source pages are lists of their own.
            if (CurrentView != LibraryView.All && PlayListRequested != null && Tracks.Contains(t))
                PlayListRequested.Invoke(new Playlist { Name = CollectionName, Tracks = new(Tracks) }, t);
            else
                PlayTrackRequested?.Invoke(t);
        }
    }

    [RelayCommand]
    private async Task CopyUrlAsync(Track? track)
    {
        var target = track ?? SelectedTrack;
        if (target == null) return;
        if (await ClipboardHelper.CopyTrackLinkAsync(target, _prefs, _identity))
            ToastService.Instance.Show(LocalizationService.Instance["Toast_Library_UrlCopied"], ToastType.Success, durationMs: 2000);
    }
}