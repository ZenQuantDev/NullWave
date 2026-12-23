using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace NullWave.Helpers;

public sealed record MixChapter(int Number, string Title, TimeSpan Start);

/// <summary>Chapters of a long video (a DJ mix, a full album upload) and when splitting it into tracks is worth offering.</summary>
public static class MixChapters
{
    public const int MinChapters = 3;
    public static readonly TimeSpan MinLength = TimeSpan.FromMinutes(20);

    /// <summary>True when a video is long enough and has enough chapters to be split into songs.</summary>
    public static bool ShouldOffer(TimeSpan length, int chapterCount) => chapterCount >= MinChapters && length >= MinLength;

    /// <summary>Reads the "chapters" list of yt-dlp's JSON. Anything unreadable gives an empty list.</summary>
    public static List<MixChapter> Parse(string json)
    {
        var list = new List<MixChapter>();
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("chapters", out var arr) || arr.ValueKind != JsonValueKind.Array) return list;
            foreach (var c in arr.EnumerateArray())
            {
                var start = c.TryGetProperty("start_time", out var s) && s.ValueKind == JsonValueKind.Number ? s.GetDouble() : 0;
                var title = c.TryGetProperty("title", out var t) && t.ValueKind == JsonValueKind.String ? t.GetString() ?? "" : "";
                list.Add(new MixChapter(list.Count + 1, title.Trim(), TimeSpan.FromSeconds(start)));
            }
        }
        catch (JsonException) { list.Clear(); }
        return list;
    }

    /// <summary>The artist and title of one chapter: "Artist - Title" is split, a bare title keeps the uploader as artist.</summary>
    public static (string Artist, string Title) TrackInfo(MixChapter chapter, string uploader, IReadOnlySet<string>? libraryArtists = null)
    {
        var title = string.IsNullOrWhiteSpace(chapter.Title) ? $"Track {chapter.Number:00}" : WithoutNumber(chapter);
        return TrackNormalizer.ResolveArtistTitle(title, uploader, libraryArtists);
    }

    // "3. Song" as the third chapter is a list number, not part of the title. "7 Rings" has no dot or bracket and stays.
    private static string WithoutNumber(MixChapter chapter)
    {
        var rest = Regex.Replace(chapter.Title, $@"^[#(\[]?0*{chapter.Number}\s*[.):\]\-–—]\s*(?=\D)", "");
        return rest.Length > 0 ? rest : chapter.Title;
    }

    /// <summary>yt-dlp names chapter files "001 title.ext" (our template); the number picks the chapter.</summary>
    public static int NumberFromFileName(string path)
    {
        var name = System.IO.Path.GetFileName(path);
        var i = 0;
        while (i < name.Length && char.IsDigit(name[i])) i++;
        return i > 0 && int.TryParse(name.AsSpan(0, i), out var n) ? n : 0;
    }
}
