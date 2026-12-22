using System;
using System.IO;
using TagLib;
using NullWave.Models;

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

    internal static (string? Album, int TrackNumber) AlbumOf(Tag tag) =>
        (string.IsNullOrWhiteSpace(tag.Album) ? null : tag.Album, (int)tag.Track);

    private static bool IsAudiobookFile(string filePath) => filePath.EndsWith(".m4b", StringComparison.OrdinalIgnoreCase);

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
