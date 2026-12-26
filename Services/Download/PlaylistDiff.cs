using System;
using System.Collections.Generic;
using System.Linq;
using NullWave.Models;

namespace NullWave.Services;

/// <summary>One entry of a playlist as the site lists it.</summary>
/// <param name="Named">False when the site listed only a link.</param>
/// <param name="Gone">YouTube lists it, but it is private or deleted.</param>
public sealed record PlaylistEntry(string Title, string Artist, string Url, TrackSource Source, string? Thumbnail, bool Named, bool Gone = false);

/// <param name="Error">Why the list could not be read; null when it was.</param>
/// <param name="Title">The name of the list, when the site gives one.</param>
public sealed record PlaylistReading(IReadOnlyList<PlaylistEntry> Entries, string? Error = null, bool Canceled = false, string? Title = null);

/// <summary>Saved as a number: do not change the order.</summary>
public enum FollowedState { There, NotInList, Gone }

public sealed record FollowedEntry(string Url, FollowedState State);

/// <param name="Missing">Was there, is not listed now: YouTube is asked about each one before anything is said.</param>
/// <param name="Rejected">Too much is gone at once to be true; nothing may be changed.</param>
public sealed record PlaylistChanges(IReadOnlyList<PlaylistEntry> New, IReadOnlyList<string> Gone, IReadOnlyList<string> Missing, IReadOnlyList<string> Back, bool Rejected);

/// <summary>What changed in a followed playlist: the saved entries against a new reading. No network, no database.</summary>
public static class PlaylistDiff
{
    /// <summary>A short list that stays the same this many days is believed: the user really shortened it.</summary>
    public const int BelievedAfterShortDays = 3;

    public static PlaylistChanges Compare(IReadOnlyList<FollowedEntry> before, IReadOnlyList<PlaylistEntry> now, int shortDays)
    {
        var listed = new Dictionary<string, PlaylistEntry>(StringComparer.Ordinal); // video ids are case sensitive
        foreach (var entry in now) listed.TryAdd(entry.Url, entry);

        var there = before.Where(e => e.State == FollowedState.There).ToList();
        var kept = there.Count(e => listed.TryGetValue(e.Url, out var entry) && !entry.Gone);
        if (there.Count > 0 && (now.Count == 0 || (kept * 2 < there.Count && shortDays < BelievedAfterShortDays)))
            return new([], [], [], [], Rejected: true);

        var known = before.Select(e => e.Url).ToHashSet(StringComparer.Ordinal);
        return new(
            New: listed.Values.Where(e => !e.Gone && !known.Contains(e.Url)).ToList(),
            Gone: before.Where(e => e.State != FollowedState.Gone && listed.TryGetValue(e.Url, out var entry) && entry.Gone).Select(e => e.Url).ToList(),
            Missing: there.Where(e => !listed.ContainsKey(e.Url)).Select(e => e.Url).ToList(),
            Back: before.Where(e => e.State != FollowedState.There && listed.TryGetValue(e.Url, out var entry) && !entry.Gone).Select(e => e.Url).ToList(),
            Rejected: false);
    }
}
