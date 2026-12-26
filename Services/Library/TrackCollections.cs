using System;
using System.Collections.Generic;
using System.Linq;
using NullWave.Models;
using NullWave.Helpers;

namespace NullWave.Services;

/// <summary>One card on the Albums or Artists page. An empty key is "no album tag".</summary>
public sealed record TrackCollection(string Key, string Name, string Artist, string? ArtPath, int Count);

public static class TrackCollections
{
    /// <summary>The first credited artist, so "A, B" and "A feat. B" sit with A.</summary>
    public static string MainArtist(string? artist) =>
        TrackNormalizer.IsPlaceholderArtist(artist) ? "" : TrackNormalizer.SplitArtistCredits(artist!).FirstOrDefault()?.Trim() ?? "";

    // shortcut: there is no album-artist tag, so a compilation shows once per artist.
    /// <summary>Grouping key for an album: its lower-case name plus the main artist; empty if the track has no album.</summary>
    public static string AlbumKey(Track t) =>
        string.IsNullOrWhiteSpace(t.Album) ? "" : $"{t.Album.Trim().ToLowerInvariant()}\u001f{ArtistKey(t)}";

    /// <summary>Grouping key for an artist: the normalised main artist (guests are ignored).</summary>
    public static string ArtistKey(Track t)
    {
        var artist = t.Artist ?? "";
        if (Keys.TryGetValue(artist, out var known)) return known;
        if (Keys.Count >= 50_000) Keys.Clear(); // simple bound, as in TrackNormalizer.NormalizeForCompare
        return Keys[artist] = TrackNormalizer.NormalizeArtistKey(MainArtist(artist));
    }

    // Every page asks for the key of every song.
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> Keys = new(StringComparer.Ordinal);

    /// <summary>Real albums only: a track with no album tag is on no card.</summary>
    public static List<TrackCollection> Albums(IEnumerable<Track> tracks) =>
        Group(tracks.Where(t => !string.IsNullOrWhiteSpace(t.Album)), AlbumKey, t => t.Album!.Trim());

    /// <summary>One card per main artist.</summary>
    public static List<TrackCollection> Artists(IEnumerable<Track> tracks) => Group(tracks, ArtistKey, t => MainArtist(t.Artist));

    /// <summary>One summary line: artist (optional), the given count text and the total length, joined with " · ". The length is left out under a minute.</summary>
    public static string Summary(IReadOnlyCollection<Track> tracks, string count, string? artist = null)
    {
        var total = TimeSpan.FromTicks(tracks.Sum(t => t.Duration.Ticks));
        var loc = LocalizationService.Instance;
        var length = total.TotalMinutes < 1 ? null
            : total.TotalHours >= 1 ? string.Format(loc["Collections_Hours"], (int)total.TotalHours, total.Minutes)
            : string.Format(loc["Collections_Minutes"], total.Minutes);
        return string.Join("  ·  ", new[] { artist, count, length }.Where(s => !string.IsNullOrEmpty(s)));
    }

    // Sorted by name; the group with no name goes last.
    private static List<TrackCollection> Group(IEnumerable<Track> tracks, Func<Track, string> key, Func<Track, string> name) =>
        tracks.GroupBy(key)
            .Select(g =>
            {
                var first = g.First();
                return new TrackCollection(g.Key, g.Key.Length == 0 ? "" : name(first), MainArtist(first.Artist),
                    g.Select(t => t.AlbumArtPath).FirstOrDefault(p => !string.IsNullOrEmpty(p)), g.Count());
            })
            .OrderBy(c => c.Key.Length == 0)
            .ThenBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
}
