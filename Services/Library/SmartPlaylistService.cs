using System;
using System.Collections.Generic;
using System.Linq;
using NullWave.Helpers;
using NullWave.Models;

namespace NullWave.Services;

public record SmartPlaylistDefinition(
    string Id,
    string NameKey,
    Func<IReadOnlyList<Track>, IEnumerable<Track>> Filter,
    Func<Track, object?> PrimarySort,
    Func<Track, object?> SecondarySort,
    bool SecondaryDescending,
    int Limit,
    int MinimumSongs = 0 // the sidebar leaves the list out below this
);

public class SmartPlaylistService
{
    private readonly LibraryService _library;
    private readonly TimeProvider _clock;

    private readonly Func<DateTime, DateTime, IReadOnlyDictionary<Guid, (int Plays, int Days)>>? _plays;

    /// <param name="plays">Counts the song history between two moments (LibraryService.CountPlays); without it there is no "A month ago".</param>
    public SmartPlaylistService(LibraryService library, TimeProvider clock, Func<DateTime, DateTime, IReadOnlyDictionary<Guid, (int Plays, int Days)>>? plays = null)
    {
        _library = library;
        _clock = clock;
        _plays = plays;
    }

    // Instance property (not static) because the recency window must read _clock,
    // exactly like ForgottenFavorites. 30 days is the conventional "recently added"
    // horizon; tune via a preference later if you want it user-configurable.
    public SmartPlaylistDefinition RecentlyAdded => new(
        Id: "smart.recently-added",
        NameKey: "Playlist_Smart_RecentlyAdded",
        Filter: tracks =>
        {
            var cutoff = _clock.GetUtcNow().AddDays(-30).UtcDateTime;
            return tracks.Where(t =>
                t.MediaType != MediaType.Radio &&
                t.MediaType != MediaType.Audiobook &&
                t.DateAdded >= cutoff);
        },
        PrimarySort: t => t.DateAdded,
        SecondarySort: t => t.Title,
        SecondaryDescending: false,
        Limit: 100
    );

    public static readonly SmartPlaylistDefinition MostPlayed = new(
        Id: "smart.most-played",
       NameKey: "Playlist_Smart_MostPlayed",
        Filter: tracks => tracks.Where(t => t.PlayCount >= 1 && t.MediaType != MediaType.Radio && t.MediaType != MediaType.Audiobook),
        PrimarySort: t => t.PlayCount,
        SecondarySort: t => t.LastPlayed,
        SecondaryDescending: true,
        Limit: 100
    );

    public SmartPlaylistDefinition ForgottenFavorites => new(
        Id: "smart.forgotten-favorites",
        NameKey: "Playlist_Smart_ForgottenFavorites",
        Filter: tracks =>
        {
            var cutoff = _clock.GetUtcNow().AddDays(-90).UtcDateTime;
            return tracks.Where(t => 
                t.PlayCount >= 2 && 
                t.LastPlayed.HasValue && 
                t.LastPlayed.Value < cutoff &&
                t.MediaType != MediaType.Radio && 
                t.MediaType != MediaType.Audiobook);
        },
        PrimarySort: t => t.PlayCount,
        SecondarySort: t => t.LastPlayed,
        SecondaryDescending: false,
        Limit: 100
    );

    /// <summary>Songs played at least 3 times on 2 days between 120 and 30 days ago, and not since.</summary>
    public SmartPlaylistDefinition MonthAgo
    {
        get
        {
            IReadOnlyDictionary<Guid, (int Plays, int Days)> then = new Dictionary<Guid, (int, int)>();
            return new(
                Id: "smart.month-ago",
                NameKey: "Playlist_Smart_MonthAgo",
                Filter: tracks =>
                {
                    if (_plays == null) return [];
                    var now = _clock.GetUtcNow().UtcDateTime;
                    var quietSince = now.AddDays(-30);
                    then = _plays(now.AddDays(-120), quietSince);
                    var since = _plays(quietSince, now.AddDays(1));
                    return tracks.Where(t => t.MediaType == MediaType.Music
                        && then.TryGetValue(t.Id, out var c) && c.Plays >= 3 && c.Days >= 2 && !since.ContainsKey(t.Id)
                        && (t.LastPlayed is not { } last || last < quietSince)); // played while the history was off
                },
                PrimarySort: t => then[t.Id].Plays,
                SecondarySort: t => t.Title,
                SecondaryDescending: false,
                Limit: 50,
                MinimumSongs: 10);
        }
    }

    public IReadOnlyList<SmartPlaylistDefinition> All => _plays != null && DevMode.ShowFutureFeatures
        ? [RecentlyAdded, MostPlayed, ForgottenFavorites, MonthAgo]
        : [RecentlyAdded, MostPlayed, ForgottenFavorites];

    /// <summary>The tracks of a smart playlist, taken from the current library.</summary>
    public IReadOnlyList<Track> Resolve(SmartPlaylistDefinition definition)
    {
        var all = _library.GetAll();
        return ResolveInternal(definition, all);
    }

    // Exposed for unit testing without needing a real database
    /// <summary>Applies the definition's filter, sorts by its primary and secondary field and keeps the first Limit tracks.</summary>
    internal IReadOnlyList<Track> ResolveInternal(SmartPlaylistDefinition definition, IEnumerable<Track> library)
    {
        var filtered = definition.Filter(library.ToList());
        
        return definition.SecondaryDescending
            ? filtered.OrderByDescending(definition.PrimarySort)
                      .ThenByDescending(definition.SecondarySort)
                      .Take(definition.Limit)
                      .ToList()
            : filtered.OrderByDescending(definition.PrimarySort)
                      .ThenBy(definition.SecondarySort)
                      .Take(definition.Limit)
                      .ToList();
    }
}