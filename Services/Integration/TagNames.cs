using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace NullWave.Services.Integration;

/// <summary>One spelling per tag, so "Hip Hop", "hip-hop" and "HipHop" count as the same one, and the genre of a song file as tags.</summary>
public static class TagNames
{
    // Compared by letters and digits only. The spellings on the right are ones TagTaxonomy knows.
    private static readonly Dictionary<string, string> Spellings = new(StringComparer.Ordinal)
    {
        ["hiphop"] = "hip-hop",
        ["rnb"] = "r&b", ["rb"] = "r&b", ["randb"] = "r&b", ["rhythmandblues"] = "r&b",
        ["drumandbass"] = "drum and bass", ["drumnbass"] = "drum and bass", ["drumbass"] = "drum and bass", ["dnb"] = "drum and bass",
        ["rockandroll"] = "rock and roll", ["rocknroll"] = "rock and roll", ["rockroll"] = "rock and roll",
        ["lofi"] = "lo-fi", ["synthpop"] = "synthpop", ["synthwave"] = "synthwave", ["kpop"] = "k-pop", ["jpop"] = "j-pop"
    };

    // Says nothing about the song. Most are YouTube categories, which yt-dlp writes into the genre of every download.
    private static readonly HashSet<string> NoGenre = new(StringComparer.OrdinalIgnoreCase)
    {
        "Music", "Other", "Unknown", "Genre", "Misc", "Miscellaneous", "None", "Entertainment", "People & Blogs", "Film & Animation", "Gaming",
        "Education", "News & Politics", "Howto & Style", "Science & Technology", "Sports", "Autos & Vehicles", "Pets & Animals", "Travel & Events",
        "Nonprofits & Activism"
    };

    /// <summary>Tags in one spelling, without blocked, empty and repeated ones, at most <paramref name="max"/>.</summary>
    public static List<string> Clean(IEnumerable<string> tags, int max = MetadataLookup.MaxTags) => tags
        .Where(t => !TagDenylist.IsBlocked(t))
        .Select(One)
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .Take(max).ToList();

    /// <summary>The genres of a song file as tags ("Hip-Hop/Rap" are two), then the year. A year alone is left out: a song with
    /// only that would count as tagged, and for a download it is often the day of the upload.</summary>
    public static List<string> FromFile(IEnumerable<string>? genres, uint year)
    {
        var tags = Clean((genres ?? []).Where(g => g != null && !NoGenre.Contains(g.Trim()))
            .SelectMany(g => g.Split([';', '/', ',', '|'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            .Where(g => g.Length <= 40 && !NoGenre.Contains(g)), MetadataLookup.MaxTags - 1);
        if (tags.Count > 0 && year is >= 1900 and < 2100) tags.Add(year.ToString(CultureInfo.InvariantCulture));
        return tags;
    }

    /// <summary>True for a tag that is a year: useful to search for, but two songs of one year are not alike.</summary>
    public static bool IsYear(string tag) => tag.Length == 4 && int.TryParse(tag, NumberStyles.None, CultureInfo.InvariantCulture, out var y) && y is >= 1900 and < 2100;

    private static string One(string tag) =>
        Spellings.TryGetValue(string.Concat(tag.Where(char.IsLetterOrDigit)).ToLowerInvariant(), out var known) ? known : tag.Trim();
}
