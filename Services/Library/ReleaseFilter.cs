using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NullWave.Helpers;
using NullWave.Plugins.Contracts;

namespace NullWave.Services;

/// <summary>Keeps what is really new of an artist's releases.</summary>
public static partial class ReleaseFilter
{
    /// <summary>Older releases are no news any more.</summary>
    public const int MaxDays = 60;

    [GeneratedRegex(@"\b(?:remaster\w*|anniversary|deluxe|edition|live|karaoke|instrumentals?|outtakes|remix(?:es|ed)?|sped[\s-]*up|slowed)\b", RegexOptions.IgnoreCase)]
    private static partial Regex EditionWord();

    /// <param name="inLibrary">Is there a song with this title by the artist? Asked for singles only: having the title song does not mean having the album.</param>
    public static IReadOnlyList<ReleaseInfo> Fresh(IEnumerable<ReleaseInfo> releases, DateOnly followedSince, DateOnly today, IReadOnlySet<string> seenIds, Func<string, bool> inLibrary) =>
        releases.Select(r => r with { Kind = r.Kind.ToLowerInvariant() })
            .Where(r => r.Kind is "album" or "ep" or "single" && r.Date <= today && r.Date >= followedSince && today.DayNumber - r.Date.DayNumber <= MaxDays && !seenIds.Contains(r.Id)
                && !VersionPicker.Additions(r.Title).Any(EditionWord().IsMatch) && !(r.Kind == "single" && inLibrary(r.Title)))
            .GroupBy(r => TrackNormalizer.NormalizeForCompare(r.Title))
            .Select(same => same.OrderByDescending(r => r.Kind == "album").ThenByDescending(r => r.Date).First())
            .OrderByDescending(r => r.Date).ToList();
}
