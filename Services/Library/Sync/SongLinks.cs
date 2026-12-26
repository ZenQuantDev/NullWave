using System;
using System.Collections.Generic;
using System.Linq;
using NullWave.Helpers;

namespace NullWave.Services.Sync;

/// <summary>What another own device needs to find the same song there. Never a path.</summary>
public sealed record SongCard(Guid Id, string Title, string Artist, double Seconds)
{
    /// <summary>The sound without tags (<c>Track.ContentHash</c>).</summary>
    public string? Hash { get; init; }
    public string? Recording { get; init; }
    public string? Acoust { get; init; }
    public string? Url { get; init; }
    /// <summary>Last played, in ms since 1970; 0 = never.</summary>
    public long Last { get; init; }
}

public sealed record SongPair(Guid Ours, Guid Theirs, string How);

/// <summary>Which song here is which song there. A pair must be the only one on both sides; everything else is only suggested.</summary>
public static class SongLinks
{
    private const double MaxSecondsApart = 10;

    private static readonly (string How, Func<SongCard, string?> Key)[] Signs =
    [
        ("id", c => c.Id.ToString("N")),
        ("sound", c => c.Hash),
        ("recording", c => c.Recording),
        ("acoustid", c => c.Acoust),
        ("link", c => c.Url),
    ];

    private static string? NameKey(SongCard card)
    {
        var (title, artist) = (TrackNormalizer.NormalizeForCompare(card.Title), TrackNormalizer.NormalizeForCompare(card.Artist));
        return title.Length > 0 && artist.Length > 0 ? artist + "|" + title : null;
    }

    /// <param name="known">Pairs that are settled already: their id → our id.</param>
    public static (List<SongPair> Sure, List<SongPair> Unsure) Match(IReadOnlyList<SongCard> ours, IReadOnlyList<SongCard> theirs, IReadOnlyDictionary<Guid, Guid> known)
    {
        var (sure, unsure) = (new List<SongPair>(), new List<SongPair>());
        var taken = known.Values.ToHashSet();
        var a = ours.Where(c => !taken.Contains(c.Id)).ToList();
        var b = theirs.Where(c => !known.ContainsKey(c.Id)).ToList();

        void Join(string how, Func<SongCard, string?> key, Func<SongCard, SongCard, bool>? fits)
        {
            var there = b.Where(c => !string.IsNullOrWhiteSpace(key(c))).ToLookup(c => key(c)!, StringComparer.Ordinal);
            var (usedA, usedB) = (new HashSet<Guid>(), new HashSet<Guid>());
            foreach (var group in a.Where(c => !string.IsNullOrWhiteSpace(key(c))).GroupBy(c => key(c)!, StringComparer.Ordinal))
            {
                var same = there[group.Key].ToList();
                if (same.Count == 0) continue;
                if (group.Count() == 1 && same.Count == 1 && fits?.Invoke(group.First(), same[0]) != false)
                {
                    sure.Add(new SongPair(group.First().Id, same[0].Id, how));
                    usedA.Add(group.First().Id);
                    usedB.Add(same[0].Id);
                }
                else if (fits != null) // by name, but not sure: the user may join them
                {
                    foreach (var (x, y) in group.OrderBy(c => c.Seconds).Zip(same.OrderBy(c => c.Seconds))) unsure.Add(new SongPair(x.Id, y.Id, how));
                }
            }
            a.RemoveAll(c => usedA.Contains(c.Id));
            b.RemoveAll(c => usedB.Contains(c.Id));
        }

        foreach (var (how, key) in Signs) Join(how, key, null);
        Join("name", NameKey, (x, y) => x.Seconds > 0 && y.Seconds > 0 && Math.Abs(x.Seconds - y.Seconds) <= MaxSecondsApart);
        return (sure, unsure);
    }
}
