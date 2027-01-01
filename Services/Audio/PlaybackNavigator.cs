using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using NullWave.Models;
using NullWave.Services;
using Serilog;

namespace NullWave.Services;

public enum RepeatMode { None, One, All }

public partial class PlaybackNavigator : ObservableObject
{
    private readonly Func<IReadOnlyList<Track>> _getAllTracks;
    private readonly Func<int> _getStateVersion;
    private readonly Random _rng;

    private List<Guid> _shuffleDeck = new();
    private int _shuffleIndex = -1;

    private readonly List<Guid> _history = new();
    private const int MaxHistoryDepth = 50;
    private const int MinEligiblePoolSize = 20;

    private int _cachedLibraryVersion = -1;
    private IReadOnlyList<Track> _cachedQueue = new List<Track>();
    private Dictionary<Guid, int> _trackIndexMap = new();

    // Patch C: pool cache.
    private int _poolVersion = -1;
    private string? _poolKey;
    private IReadOnlyList<Track> _pool = Array.Empty<Track>();

    [ObservableProperty] private bool _isShuffle;
    [ObservableProperty] private bool _isSmartShuffle;
    [ObservableProperty] private RepeatMode _repeatMode = RepeatMode.None;
    [ObservableProperty] private Track? _currentTrack;

    public int SkipPenaltyCap { get; set; } = 3;

    public PlaybackNavigator(LibraryService library)
        : this(() => library.GetAll(), () => library.StateVersion) { }

    public PlaybackNavigator(
        Func<IReadOnlyList<Track>> getAllTracks,
        Func<int> getStateVersion,
        Random? rng = null)
    {
        _getAllTracks = getAllTracks;
        _getStateVersion = getStateVersion;
        _rng = rng ?? new Random();
    }

    /// <summary>The skip count today: it halves every day. A last skip dated in the future (the clock was wrong then) does not raise it.</summary>
    internal static int EffectiveSkips(Track t, DateTime? now = null) =>
        t.LastSkipped is { } last && last != DateTime.MinValue && t.SkipCount > 0
            ? (int)Math.Round(t.SkipCount * Math.Pow(0.5, Math.Max(0, ((now ?? DateTime.UtcNow) - last).TotalDays)))
            : t.SkipCount;

    /// <summary>Remembers that this track was played (newest first, up to a fixed depth) so Previous can go back through what was actually heard.</summary>
    public void RecordPlay(Track track)
    {
        if (track != null)
        {
            _history.Insert(0, track.Id);
            if (_history.Count > MaxHistoryDepth)
                _history.RemoveAt(_history.Count - 1);
        }
    }

    /// <summary>Throws away the shuffle order so the next track starts a fresh shuffle. Call when the list being played changes.</summary>
    public void InvalidateDeck()
    {
        _shuffleDeck.Clear();
        _shuffleIndex = -1;
    }

    // Patch C: cache by StateVersion and pool key.
    private IReadOnlyList<Track> NavigationPool(Track? context = null)
    {
        var current = context ?? CurrentTrack;
        var mediaType = current?.MediaType ?? MediaType.Music;

        var key = mediaType == MediaType.Audiobook && current != null
            ? $"A:{current.Id}"
            : mediaType.ToString();

        var version = _getStateVersion();

        if (version != _poolVersion || key != _poolKey)
        {
            _pool = BuildPool(current, mediaType);
            _poolVersion = version;
            _poolKey = key;
        }

        return _pool;
    }

    private IReadOnlyList<Track> BuildPool(Track? current, MediaType mediaType)
    {
        var all = _getAllTracks();

        if (mediaType == MediaType.Audiobook && current != null)
        {
            if (!string.IsNullOrWhiteSpace(current.Album) && !string.IsNullOrWhiteSpace(current.Artist))
            {
                return all.Where(t =>
                    t.MediaType == MediaType.Audiobook &&
                    string.Equals(t.Album, current.Album, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(t.Artist, current.Artist, StringComparison.OrdinalIgnoreCase))
                    .ToList();
            }

            var currentDirectory = string.IsNullOrWhiteSpace(current.FilePath)
                ? null
                : Path.GetDirectoryName(current.FilePath);

            if (!string.IsNullOrWhiteSpace(currentDirectory))
            {
                return all.Where(t =>
                    t.MediaType == MediaType.Audiobook &&
                    !string.IsNullOrWhiteSpace(t.FilePath) &&
                    string.Equals(Path.GetDirectoryName(t.FilePath), currentDirectory, StringComparison.OrdinalIgnoreCase))
                    .ToList();
            }

            return new[] { current };
        }

        return all.Where(t => t.MediaType == mediaType).ToList();
    }

    private void EnsureIndexMap(IReadOnlyList<Track> queue)
    {
        if (_cachedLibraryVersion != _getStateVersion() || !ReferenceEquals(_cachedQueue, queue))
        {
            _cachedLibraryVersion = _getStateVersion();
            _cachedQueue = queue;

            _trackIndexMap.Clear();
            for (int i = 0; i < queue.Count; i++)
                _trackIndexMap[queue[i].Id] = i;
        }
    }

    /// <summary>Switches repeat mode: off, all, one, off...</summary>
    public void CycleRepeat()
    {
        RepeatMode = RepeatMode switch
        {
            RepeatMode.None => RepeatMode.All,
            RepeatMode.All => RepeatMode.One,
            RepeatMode.One => RepeatMode.None,
            _ => RepeatMode.None
        };
    }

    private void BuildShuffleDeck()
    {
        var allTracks = NavigationPool();
        var filtered = allTracks.Where(t => EffectiveSkips(t) < SkipPenaltyCap).ToList();

        _shuffleDeck = (SkipPenaltyCap > 0 && filtered.Count >= MinEligiblePoolSize ? filtered : allTracks)
            .Select(t => t.Id)
            .ToList();

        for (int i = _shuffleDeck.Count - 1; i > 0; i--)
        {
            int j = _rng.Next(i + 1);
            (_shuffleDeck[i], _shuffleDeck[j]) = (_shuffleDeck[j], _shuffleDeck[i]);
        }

        _shuffleIndex = -1;

        if (CurrentTrack != null && _shuffleDeck.Count > 1)
            _shuffleDeck.Remove(CurrentTrack.Id);
    }

    /// <summary>The next tracks that will play, for the queue display. Follows shuffle if it is on.
    /// In list order they follow <paramref name="after"/> when the list has it, else the current song.</summary>
    public List<Track> GenerateUpcoming(int count, Track? after = null)
    {
        var queue = NavigationPool();
        if (queue.Count == 0) return new List<Track>();

        EnsureIndexMap(queue);

        if (!IsShuffle)
        {
            var from = after != null && _trackIndexMap.ContainsKey(after.Id) ? after : CurrentTrack;
            var startIdx = from != null && _trackIndexMap.TryGetValue(from.Id, out var idx)
                ? idx + 1
                : 0;

            var result = new List<Track>();

            for (int i = 0; i < count; i++)
            {
                var pos = startIdx + i;

                if (pos >= queue.Count)
                {
                    if (RepeatMode != RepeatMode.All) break;
                    pos %= queue.Count;
                }

                result.Add(queue[pos]);
            }

            return result;
        }

        var shuffleResult = new List<Track>();

        for (int i = 0; i < count; i++)
        {
            if (_shuffleDeck.Count == 0 || _shuffleIndex >= _shuffleDeck.Count - 1)
                BuildShuffleDeck();

            _shuffleIndex++;
            var nextId = _shuffleDeck[_shuffleIndex];

            Track? track = _trackIndexMap.TryGetValue(nextId, out var qIdx)
                ? queue[qIdx]
                : queue.FirstOrDefault(t => t.Id == nextId);

            if (track != null) shuffleResult.Add(track);
        }

        return shuffleResult;
    }

    /// <summary>The track that should play after this one (shuffle, repeat and the pool of the current page are respected); null at the end of the list.</summary>
    public Track? GetNextTrack(Track? currentTrack)
    {
        var queue = NavigationPool(currentTrack);
        if (queue.Count == 0) return null;

        EnsureIndexMap(queue);

        if (IsShuffle)
        {
            if (IsSmartShuffle && currentTrack != null && _rng.NextDouble() < 0.3)
            {
                var smart = GetSmartRecommendation(currentTrack, queue);
                if (smart != null)
                {
                    CurrentTrack = smart;
                    return smart;
                }
            }

            // A track deleted after the deck was dealt is passed over; the old deck plus one new one is enough to find a live one.
            Track? nextTrack = null;
            for (var tries = _shuffleDeck.Count + queue.Count; nextTrack == null && tries > 0; tries--)
            {
                if (_shuffleDeck.Count == 0 || _shuffleIndex >= _shuffleDeck.Count - 1)
                    BuildShuffleDeck();

                _shuffleIndex++;
                if (_trackIndexMap.TryGetValue(_shuffleDeck[_shuffleIndex], out var idx)) nextTrack = queue[idx];
            }

            CurrentTrack = nextTrack;
            return nextTrack;
        }

        if (currentTrack == null)
        {
            CurrentTrack = queue[0];
            return queue[0];
        }

        if (_trackIndexMap.TryGetValue(currentTrack.Id, out var currentIdx) &&
            currentIdx >= 0 &&
            currentIdx < queue.Count - 1)
        {
            CurrentTrack = queue[currentIdx + 1];
            return queue[currentIdx + 1];
        }

        if (RepeatMode == RepeatMode.All)
        {
            CurrentTrack = queue[0];
            return queue[0];
        }

        CurrentTrack = null;
        return null;
    }

    /// <summary>A track from <see cref="GetNextTrack"/> that did not start after all: it comes first again.</summary>
    public void PutBack(Track track)
    {
        if (_shuffleIndex >= 0 && _shuffleIndex < _shuffleDeck.Count && _shuffleDeck[_shuffleIndex] == track.Id) _shuffleIndex--;
    }

    /// <summary>The next library track in list order, without moving on. Null while shuffling and at the end of the list.</summary>
    public Track? PeekNext(Track current)
    {
        if (IsShuffle) return null; // drawn only when it is needed
        var queue = NavigationPool(current);
        EnsureIndexMap(queue);
        return _trackIndexMap.TryGetValue(current.Id, out var i) && i < queue.Count - 1 ? queue[i + 1] : null;
    }

    private Track? GetSmartRecommendation(Track current, IReadOnlyList<Track> queue)
    {
        var scored = RankSimilar(current, queue, _history.ToHashSet());
        var top = scored.Take(Math.Max(5, scored.Count / 10)).ToList();
        return top.Any() ? top[_rng.Next(top.Count)] : null;
    }

    /// <summary>"Keep playing similar": the <paramref name="count"/> library tracks most like the current one,
    /// leaving out <paramref name="alsoSkip"/> (already queued), recent plays last. Same scoring as Smart Shuffle.</summary>
    public List<Track> GenerateSimilar(int count, IEnumerable<Guid> alsoSkip)
    {
        if (CurrentTrack is not { } current || count <= 0) return new List<Track>();
        var recent = _history.ToHashSet();
        // Just-played tracks go last instead of being dropped, so a small library never runs dry.
        return RankSimilar(current, NavigationPool(), alsoSkip.ToHashSet())
            .OrderBy(t => recent.Contains(t.Id)) // stable: keeps the similarity order
            .Take(count)
            .ToList();
    }

    /// <summary>Same artist +5, each shared tag +2, favourite +1, each recent skip −1; ties in random order.</summary>
    private List<Track> RankSimilar(Track current, IReadOnlyList<Track> pool, HashSet<Guid> skip)
    {
        var currentTags = current.Tags.Where(t => !Integration.TagNames.IsYear(t)).ToHashSet(StringComparer.OrdinalIgnoreCase);

        return pool
            .Where(t =>
                t.Id != current.Id &&
                !skip.Contains(t.Id) &&
                (SkipPenaltyCap <= 0 || EffectiveSkips(t) < SkipPenaltyCap))
            .Select(t =>
            {
                int matchingTags = t.Tags.Count(tag => currentTags.Contains(tag));

                int score =
                    (t.Artist == current.Artist && t.Artist != "Unknown" ? 5 : 0) +
                    (matchingTags * 2) +
                    (t.IsFavorite ? 1 : 0) -
                    EffectiveSkips(t);

                return (Track: t, Score: score);
            })
            .OrderByDescending(x => x.Score)
            .ThenBy(_ => _rng.Next())
            .Select(x => x.Track)
            .ToList();
    }

    /// <summary>The track played before this one, from the play history if there is one, else the one before it in the list.</summary>
    public Track? GetPreviousTrack(Track? currentTrack)
    {
        var queue = NavigationPool(currentTrack);
        if (queue.Count == 0) return null;

        EnsureIndexMap(queue);

        // Prevent Previous from returning the track that is already playing
        while (_history.Count > 0 && currentTrack != null && _history[0] == currentTrack.Id)
            _history.RemoveAt(0);

        if (_history.Count > 0 && currentTrack != null)
        {
            var lastHistoryId = _history[0];

            if (_trackIndexMap.TryGetValue(currentTrack.Id, out var currentIdx))
            {
                var sequentialPrevIdx = currentIdx > 0 ? currentIdx - 1 : -1;
                var sequentialPrevId = sequentialPrevIdx >= 0 ? queue[sequentialPrevIdx].Id : (Guid?)null;

                if (sequentialPrevId != lastHistoryId)
                {
                    _history.RemoveAt(0);
                    Track? prevTrack = queue.FirstOrDefault(t => t.Id == lastHistoryId);
                    CurrentTrack = prevTrack;
                    return prevTrack;
                }
            }
            else
            {
                _history.RemoveAt(0);
                Track? prevTrack = queue.FirstOrDefault(t => t.Id == lastHistoryId);
                CurrentTrack = prevTrack;
                return prevTrack;
            }
        }

        if (currentTrack == null) return null;

        if (_trackIndexMap.TryGetValue(currentTrack.Id, out var idx) && idx > 0)
        {
            CurrentTrack = queue[idx - 1];
            return queue[idx - 1];
        }

        if (RepeatMode == RepeatMode.All)
        {
            CurrentTrack = queue[^1];
            return queue[^1];
        }

        CurrentTrack = null;
        return null;
    }

    /// <summary>Takes the last song heard before <paramref name="current"/> off the history, as long as <paramref name="list"/> has it. Null when there is none.</summary>
    public Track? TakeLastPlayed(Track current, IReadOnlyList<Track> list)
    {
        while (_history.Count > 0)
        {
            var id = _history[0];
            _history.RemoveAt(0);
            if (id != current.Id && list.FirstOrDefault(t => t.Id == id) is { } track) return track;
        }
        return null;
    }

    /// <summary>The next part of the same audiobook or album, or null at the end.</summary>
    public Track? GetNextChapter(Track current)
    {
        if (current == null) return null;
        var chapters = Chapters(current);
        var idx = chapters.FindIndex(t => t.Id == current.Id);
        return (idx >= 0 && idx < chapters.Count - 1) ? chapters[idx + 1] : null;
    }

    /// <summary>The previous part of the same audiobook or album, or null at the start.</summary>
    public Track? GetPreviousChapter(Track current)
    {
        if (current == null) return null;
        var chapters = Chapters(current);
        var idx = chapters.FindIndex(t => t.Id == current.Id);
        return idx > 0 ? chapters[idx - 1] : null;
    }

    // The same grouping as next/previous: album and author, or the folder for files without those tags.
    private List<Track> Chapters(Track current) =>
        BuildPool(current, MediaType.Audiobook).OrderBy(t => t.TrackNumber).ThenBy(t => t.Title).ToList();

    /// <summary>True when repeat-one is on, so the same track plays again.</summary>
    public bool ShouldRepeatCurrent() => RepeatMode == RepeatMode.One;
}