using System;
using System.Collections.Generic;
using System.Linq;
using NullWave.Models;

namespace NullWave.Services;

/// <summary>How well songs are tagged (FUTURE-DESIGN 19b): the numbers that decide whether more metadata work is needed. Songs only; radio and audiobooks are left out.</summary>
public sealed record TagCoverage(int Total, int Tagged, int NoAlbum, double AverageTags, IReadOnlyList<(string Tag, int Count)> TopTags)
{
    public int TaggedPercent => Total == 0 ? 0 : (int)Math.Round(100.0 * Tagged / Total);

    /// <summary>Counts how many songs have tags and albums, and which tags are used most. Radio and audiobooks do not count.</summary>
    public static TagCoverage Compute(IEnumerable<Track> tracks, int top = 5)
    {
        var songs = tracks.Where(t => t.IsMusic).ToList();
        var tags = songs.Select(t => t.Tags.Select(g => g.Trim().ToLowerInvariant()).Where(g => g.Length > 0).Distinct().ToList()).ToList();
        var counts = tags.SelectMany(g => g).Where(g => !Integration.TagNames.IsYear(g)).GroupBy(g => g).Select(g => (Tag: g.Key, Count: g.Count()))
            .OrderByDescending(x => x.Count).ThenBy(x => x.Tag, StringComparer.Ordinal).Take(top).ToList();
        return new TagCoverage(
            songs.Count,
            tags.Count(g => g.Count > 0),
            songs.Count(t => string.IsNullOrWhiteSpace(t.Album)),
            songs.Count == 0 ? 0 : Math.Round(tags.Average(g => g.Count), 1),
            counts);
    }
}
