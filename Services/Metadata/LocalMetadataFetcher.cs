using System;
using System.Collections.Generic;
using System.IO;
using TagLib;
using NullWave.Models;
using NullWave.Services.Integration;

namespace NullWave.Services.Metadata;

public class LocalMetadataFetcher
{
    /// <summary>Decides whether a local file is music, an audiobook or something else (.m4b files are audiobooks; otherwise by its tags).</summary>
    public MediaType DetectMediaType(string filePath)
    {
        try
        {
            if (IsAudiobookFile(filePath)) return MediaType.Audiobook;
            if (LocalTagCache.Details(filePath) is { } known) return known.MediaType;

            using var file = TagLib.File.Create(filePath);
            return MediaTypeOf(filePath, file.Tag);
        }
        catch { }
        return MediaType.Music;
    }

    /// <summary>Music, audiobook or podcast, judged by the file type first and the genre tag second.</summary>
    internal static MediaType MediaTypeOf(string filePath, Tag tag)
    {
        if (IsAudiobookFile(filePath)) return MediaType.Audiobook;
        foreach (var genre in tag.Genres ?? Array.Empty<string>())
        {
            var g = genre.ToLowerInvariant();
            if (g.Contains("audiobook") || g.Contains("spoken word") || g.Contains("speech"))
                return MediaType.Audiobook;
            if (g.Contains("podcast"))
                return MediaType.Podcast;
        }
        return MediaType.Music;
    }

    /// <summary>Album and track number from a tag; an empty album becomes null.</summary>
    internal static (string? Album, int TrackNumber) AlbumOf(Tag tag) =>
        (string.IsNullOrWhiteSpace(tag.Album) ? null : tag.Album, (int)tag.Track);

    /// <summary>Genre and year of a file as tags, from the cache when it is known; empty for audiobooks, podcasts and unreadable files.</summary>
    public List<string> FetchTags(string filePath)
    {
        try
        {
            if (LocalTagCache.Details(filePath) is { } known) return [.. known.Tags]; // a copy: a track's list can be edited
            using var file = TagLib.File.Create(filePath);
            return TagsOf(filePath, file.Tag);
        }
        catch { return []; }
    }

    internal static List<string> TagsOf(string filePath, Tag tag) =>
        MediaTypeOf(filePath, tag) == MediaType.Music ? TagNames.FromFile(tag.Genres, tag.Year) : [];

    private static bool IsAudiobookFile(string filePath) => filePath.EndsWith(".m4b", StringComparison.OrdinalIgnoreCase);

    /// <summary>Album and track number of a file, from the cache when it is known. An unreadable file gives (null, 0).</summary>
    public (string? Album, int TrackNumber) FetchAlbumAndTrackNumber(string filePath)
    {
        try
        {
            if (LocalTagCache.Details(filePath) is { } known) return (known.Album, known.TrackNumber);
            using var file = TagLib.File.Create(filePath);
            return AlbumOf(file.Tag);
        }
        catch { return (null, 0); }
    }
}
