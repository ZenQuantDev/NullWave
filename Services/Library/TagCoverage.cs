using System;
using System.Collections.Generic;
using System.Linq;
using NullWave.Models;

namespace NullWave.Services;

/// <summary>How well songs are tagged (FUTURE-DESIGN 19b): the numbers that decide whether more metadata work is needed. Songs only; radio and audiobooks are left out.</summary>
public sealed record TagCoverage(int Total, int Tagged, int NoAlbum, double AverageTags, IReadOnlyList<(string Tag, int Count)> TopTags)
{
    public int TaggedPercent => Total == 0 ? 0 : (int)Math.Round(100.0 * Tagged / Total);

    public static TagCoverage Compute(IEnumerable<Track> tracks, int top = 5)
    {
        var songs = tracks.Where(t => t.IsMusic).ToList();
        var counts = songs.SelectMany(t => t.Tags.Select(g => g.Trim().ToLowerInvariant()).Where(g => g.Length > 0).Distinct())
            .GroupBy(g => g).Select(g => (Tag: g.Key, Count: g.Count()))
            .OrderByDescending(x => x.Count).ThenBy(x => x.Tag, StringComparer.Ordinal).Take(top).ToList();
        return new TagCoverage(
            songs.Count,
            songs.Count(t => t.Tags.Any(g => !string.IsNullOrWhiteSpace(g))),
            songs.Count(t => string.IsNullOrWhiteSpace(t.Album)),
            songs.Count == 0 ? 0 : Math.Round(songs.Average(t => t.Tags.Count(g => !string.IsNullOrWhiteSpace(g))), 1),
            counts);
    }
}
