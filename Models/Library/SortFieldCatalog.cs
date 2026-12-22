using System;
using System.Linq;

namespace NullWave.Models;

/// <summary>
/// Single source of truth for which sort fields are valid on each page.
/// Stops the toolbar dropdown from offering no-op choices and stops a page from
/// inheriting an option it cannot handle (e.g. the Library receiving the
/// Playlist's manual "Custom" order after a page switch).
/// Phase 7.2 (shared sort factory) builds on this catalog.
/// </summary>
public static class SortFieldCatalog
{
    /// <summary>Library, Radio and Audiobooks. "Custom" is meaningless here.</summary>
    public static readonly SortField[] Library =
    {
        SortField.Title, SortField.Artist, SortField.DateAdded,
        SortField.Source, SortField.PlayCount, SortField.LastPlayed, SortField.Length
    };

    /// <summary>Playlist page. Custom first: it is the default and enables drag reorder.</summary>
    public static readonly SortField[] Playlist =
    {
        SortField.Custom, SortField.Title, SortField.Artist, SortField.DateAdded,
        SortField.Source, SortField.PlayCount, SortField.LastPlayed, SortField.Length
    };

    /// <summary>The cards on the Albums and Artists pages.</summary>
    public static readonly SortField[] Collections = { SortField.Name, SortField.TrackCount };

    /// <summary>The sort fields a page allows: the playlist list for "Playlists", the card list for "Albums" and "Artists", the library list otherwise.</summary>
    public static SortField[] ForPage(string? page) => page?.ToLowerInvariant() switch
    {
        "playlists" => Playlist,
        "albums" or "artists" => Collections,
        _ => Library
    };

    /// <summary>True when the page supports this sort field.</summary>
    public static bool IsAllowed(string? page, SortField field) => ForPage(page).Contains(field);

    /// <summary>Returns <paramref name="field"/> when the page supports it, otherwise the page's first valid option.</summary>
    public static SortField Clamp(string? page, SortField field)
    {
        var allowed = ForPage(page);
        return allowed.Contains(field) ? field : allowed[0];
    }
}