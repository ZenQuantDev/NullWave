using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullWave.Helpers;
using NullWave.Models;

namespace NullWave.Services;

/// <summary>
/// Files named "Song - Album" that were read as "Artist - Title": the album sits in the title, the song name in the
/// artist, and the real artist is in neither.
/// </summary>
public sealed record MislabelledAlbum(string Album, List<Track> Tracks, string SuggestedArtist);

public static class SwappedTags
{
    // shortcut: needs three songs from one folder, so a lone file or a two-song group is left alone.
    /// <summary>Finds folders where the same "title" appears on 3 or more tracks whose "artists" are used nowhere else, which usually means the song name went into the artist field and the album name into the title. Each is returned with a suggested fix.</summary>
    public static List<MislabelledAlbum> Find(IReadOnlyCollection<Track> tracks)
    {
        var uses = tracks.GroupBy(t => Key(t.Artist)).ToDictionary(g => g.Key, g => g.Count());

        return tracks
            .Where(t => !string.IsNullOrWhiteSpace(t.Title) && !TrackNormalizer.IsPlaceholderArtist(t.Artist))
            .GroupBy(t => (Title: Key(t.Title), Folder: Path.GetDirectoryName(t.FilePath) ?? ""))
            .Where(g => g.Key.Folder.Length > 0)
            .Where(g =>
            {
                var artists = g.GroupBy(t => Key(t.Artist)).ToList();
                // Each "artist" exists nowhere else: a real artist with a song called "Intro" usually does.
                return artists.Count >= 3 && artists.All(a => a.Count() == uses[a.Key]);
            })
            .Select(g => new MislabelledAlbum(g.First().Title.Trim(), g.OrderBy(t => t.Artist).ToList(), Suggest(tracks, g.ToList())))
            .ToList();
    }

    // Another copy of one of these songs, correctly labelled, names the artist.
    private static string Suggest(IEnumerable<Track> all, List<Track> group)
    {
        var songs = group.Select(t => Key(t.Artist)).ToHashSet();
        return all.Where(t => songs.Contains(Key(t.Title)) && !TrackNormalizer.IsPlaceholderArtist(t.Artist))
            .GroupBy(t => t.Artist.Trim())
            .OrderByDescending(a => a.Count())
            .Select(a => a.Key)
            .FirstOrDefault() ?? "";
    }

    private static string Key(string? s) => (s ?? "").Trim().ToLowerInvariant();
}
