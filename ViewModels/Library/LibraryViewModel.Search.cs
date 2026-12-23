using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;
using Serilog;
using NullWave.Models;
using NullWave.Services;
using NullWave.Services.SmartSorting;
using NullWave.Helpers.Logging;

namespace NullWave.ViewModels;

public partial class LibraryViewModel
{
    partial void OnSearchQueryChanged(string value)
    {
        try { _aiPromptCts?.Cancel(); _aiPromptCts?.Dispose(); }
        catch (ObjectDisposedException) { Log.Verbose("[LibraryViewModel] CTS already disposed"); }

        if (IsAiPromptEnabled && value.StartsWith("ai:", StringComparison.OrdinalIgnoreCase))
        {
            // "ai:" is a command, not a filter: refresh now so stale filter results
            // never linger while the prompt is typed. The ai: prefix is treated as
            // "no constraint" below, so the list honestly shows the full library.
            TriggerRefresh(debounce: true);

            _aiPromptCts = new CancellationTokenSource();
            var token = _aiPromptCts.Token;
            _ = Task.Run(async () =>
            {
                try
                {
                    await Task.Delay(1500, token);
                    if (!token.IsCancellationRequested) await HandleAIPromptAsync(value);
                }
                catch (TaskCanceledException) { }
            });
        }
        else TriggerRefresh(debounce: true);
    }

    partial void OnCurrentSortChanged(SortField value) => TriggerRefresh(debounce: false);
    partial void OnSortAscendingChanged(bool value) => TriggerRefresh(debounce: false);
    partial void OnCurrentViewChanged(LibraryView value)
    {
        OnPropertyChanged(nameof(IsCollectionView));
        TriggerRefresh(debounce: false);
    }
    partial void OnActiveSourceFilterChanged(TrackSource? value) => TriggerRefresh(debounce: false);

    // Any other word with a colon ("Re:Zero") is text to search for.
    private static readonly HashSet<string> FilterKeys = new(StringComparer.OrdinalIgnoreCase)
        { "artist", "a", "title", "t", "source", "s", "tag", "genre", "is" };

    /// <summary>Filters by the search text. "artist:name" and similar look in one field, other words look everywhere; every part must match.</summary>
    internal IEnumerable<Track> ApplySmartSearch(IEnumerable<Track> tracks, string query)
    {
        if (string.IsNullOrWhiteSpace(query)) return tracks;
        var words = query.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var filters = new List<Func<Track, bool>>();
        var globalTerms = new List<string>();
        string? pendingKey = null;
        var pendingValueParts = new List<string>();

        void FlushPending()
        {
            if (pendingKey == null) return;
            var value = string.Join(' ', pendingValueParts).ToLowerInvariant();
            var negate = pendingKey.StartsWith('-');
            var key = (negate ? pendingKey[1..] : pendingKey).ToLowerInvariant();
            Func<Track, bool> filter = key switch
            {
                "artist" or "a" => t => t.Artist.ToLowerInvariant().Contains(value),
                "title" or "t"  => t => t.Title.ToLowerInvariant().Contains(value),
                "source" or "s" => t => t.Source.ToString().ToLowerInvariant().Contains(value),
                "tag" or "genre" => t => t.Tags.Any(tag => tag.ToLowerInvariant().Contains(value)),
                "is" => (value == "favorite" || value == "fav") ? (Func<Track, bool>)(t => t.IsFavorite) : t => true,
                _ => t => true
            };
            filters.Add(negate ? (t => !filter(t)) : filter);
            pendingKey = null;
            pendingValueParts.Clear();
        }

        foreach (var word in words)
        {
            if (word == "-") continue; // "Artist - Title"
            var colonIndex = word.IndexOf(':');
            if (colonIndex > 0 && FilterKeys.Contains(word[..colonIndex].TrimStart('-')))
            {
                FlushPending();
                pendingKey = word[..colonIndex];
                var firstValuePart = word[(colonIndex + 1)..];
                if (!string.IsNullOrEmpty(firstValuePart)) pendingValueParts.Add(firstValuePart);
            }
            else if (pendingKey != null) pendingValueParts.Add(word);
            else if (word.StartsWith('-'))
            {
                var excluded = word[1..].ToLowerInvariant();
                filters.Add(t => !t.Title.ToLowerInvariant().Contains(excluded) && !t.Artist.ToLowerInvariant().Contains(excluded));
            }
            else globalTerms.Add(word.ToLowerInvariant());
        }
        FlushPending();

        HashSet<Guid>? ftsMatches = null;
        var needles = globalTerms.Select(NullWave.Helpers.TrackNormalizer.SearchKey).Where(n => n.Length > 0).ToList();
        if (globalTerms.Count > 0)
            ftsMatches = _library.SearchFts(string.Join(' ', globalTerms));

        return tracks.Where(t =>
        {
            if (!filters.All(f => f(t))) return false;
            if (globalTerms.Count == 0) return true;
            if (ftsMatches != null && ftsMatches.Contains(t.Id)) return true;
            if (needles.Count == 0) return false;
            var hay = NullWave.Helpers.TrackNormalizer.SearchKey(t.Title) + " " + NullWave.Helpers.TrackNormalizer.SearchKey(t.Artist);
            return needles.All(n => hay.Contains(n, StringComparison.Ordinal));
        });
    }

    private (IEnumerable<Track> Results, bool WasSearchExecuted) FetchLibraryDataInternal(
        string? query, SortField sort, bool ascending, LibraryView view, TrackSource? filter, MediaType? mediaTypeFilter)
    {
        IEnumerable<Track> baseSet = view switch
        {
            LibraryView.Favorites => _library.GetFavorites(),
            LibraryView.Recent    => _library.GetRecentlyAdded(),
            LibraryView.Source    => filter.HasValue ? _library.FilterBySource(filter.Value) : _library.GetAll(),
            LibraryView.Album     => _library.GetAll().Where(t => TrackCollections.AlbumKey(t) == _collectionKey),
            LibraryView.Artist    => _library.GetAll().Where(t => TrackCollections.ArtistKey(t) == _collectionKey),
            _                     => _library.GetAll()
        };

        bool wasSearch = false;
        if (!string.IsNullOrWhiteSpace(query) && !query.StartsWith("ai:", StringComparison.OrdinalIgnoreCase))
        { baseSet = ApplySmartSearch(baseSet, query); wasSearch = true; }

        if (mediaTypeFilter.HasValue) baseSet = baseSet.Where(t => t.MediaType == mediaTypeFilter.Value);
        else if (ExcludedMediaTypes.Count > 0) baseSet = baseSet.Where(t => !ExcludedMediaTypes.Contains(t.MediaType));

        // An album reads in its own order.
        if (view == LibraryView.Album && !wasSearch)
            return (baseSet.OrderBy(t => t.TrackNumber <= 0).ThenBy(t => t.TrackNumber).ThenBy(t => t.Title).ToList(), wasSearch);

        // Unknown lengths stay last in both directions, so this sort cannot be reversed like the others.
        if (sort == SortField.Length) return (LibraryService.SortTracks(baseSet, sort, ascending), wasSearch);

        IEnumerable<Track> sorted = sort switch
        {
            SortField.Title      => baseSet.OrderBy(t => t.Title).ThenBy(t => t.Artist),
            SortField.Artist     => baseSet.OrderBy(t => t.Artist).ThenBy(t => t.Title),
            SortField.DateAdded  => baseSet.OrderBy(t => t.DateAdded).ThenBy(t => t.Title),
            SortField.Source     => baseSet.OrderBy(t => t.Source).ThenBy(t => t.Title),
            SortField.PlayCount  => baseSet.OrderBy(t => t.PlayCount).ThenBy(t => t.Title),
            SortField.LastPlayed => baseSet.OrderBy(t => t.LastPlayed).ThenBy(t => t.Title),
            _ => baseSet
        };

        return ((ascending ? sorted : sorted.Reverse()).ToList(), wasSearch);
    }

    private int _aiRequest;

    private async Task HandleAIPromptAsync(string prompt)
    {
        var request = Interlocked.Increment(ref _aiRequest);
        var query = prompt.Substring(3).Trim();
        if (string.IsNullOrWhiteSpace(query))
        {
            ToastService.Instance.Show(
                LocalizationService.Instance["AI_Prompt_Hint"],
                ToastType.Info, durationMs: 4000, scope: "ai-prompt");
            return;
        }

        LiveNotification? activity = null;
        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            activity = ToastService.Instance.StartLiveActivity(LocalizationService.Instance["Toast_Ai_Title"], LocalizationService.Instance["Toast_Ai_Analyzing"], isIndeterminate: true);
        });

        try
        {
            // ai: playlists are music playlists: never pull radio streams or audiobooks
            // into them (keyword matches like "pop" -> "Indie Pop Rocks" station).
            var allTracks = _library.GetAll().Where(t => t.MediaType == MediaType.Music).ToArray();
            const int PlaylistLength = 25;
            using var limit = new CancellationTokenSource(TimeSpan.FromMinutes(2)); // for both questions: when the AI app hangs, the search goes on by words
            var tags = await _localAI.SuggestTagsForRequestAsync(query, limit.Token);
            if (request != _aiRequest) { ToastService.Instance.Dismiss(activity!); return; } // a pause while typing started this one; only the last request makes a playlist
            Log.Information("[AI] Request \"{Query}\" means tags: {Tags}", query, string.Join(", ", tags));
            var finalCandidates = AiCandidates.ForSearch(allTracks, query, tags, PlaylistLength);

            if (finalCandidates.Length == 0)
            {
                await Dispatcher.UIThread.InvokeAsync(() => { if (activity != null) ToastService.Instance.CompleteLiveActivity(activity, LocalizationService.Instance["Toast_Ai_NoMatch"]); });
                return;
            }

            await Dispatcher.UIThread.InvokeAsync(() => { if (activity != null) ToastService.Instance.UpdateLiveActivity(activity, message: string.Format(LocalizationService.Instance["Toast_Ai_Ranking"], LocalizationService.Instance.TrackCount(finalCandidates.Length))); });

            var rankedIds = await _localAI.RankTracksForMoodAsync(tags.Length > 0 ? $"{query}, {string.Join(", ", tags)}" : query, "custom", 20.0, finalCandidates, maxResults: Math.Min(PlaylistLength, finalCandidates.Length), ct: limit.Token);
            if (request != _aiRequest) { ToastService.Instance.Dismiss(activity!); return; }
            var rankedTracks = rankedIds.Select(id => finalCandidates.FirstOrDefault(t => t.Id.ToString() == id)).Where(t => t != null).Cast<Track>().ToList();
            if (rankedTracks.Count == 0)
            {
                await Dispatcher.UIThread.InvokeAsync(() => { if (activity != null) ToastService.Instance.CompleteLiveActivity(activity, LocalizationService.Instance["Toast_Ai_NoMatch"]); });
                return;
            }

            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                AiPlaylistRequested?.Invoke(query, rankedTracks);
                if (activity != null)
                {
                    ToastService.Instance.CompleteLiveActivity(activity, string.Format(LocalizationService.Instance["Toast_AiPlaylist_Created"], query, rankedTracks.Count), lingerMs: 6000,
                        actionText: LocalizationService.Instance["Common_PlayNow"], actionCallback: () => { if (rankedTracks.Count > 0) PlayTrackRequested?.Invoke(rankedTracks[0]); });
                }
            });
        }
        catch (Exception ex)
        {
            Log.Error(ex, "AI playlist generation failed");
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                if (activity != null) ToastService.Instance.CompleteLiveActivity(activity, LocalizationService.Instance["Toast_Library_AiFailed"], finalType: ToastType.Error);
            });
        }
    }
}