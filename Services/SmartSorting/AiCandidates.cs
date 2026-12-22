using System;
using System.Collections.Generic;
using System.Linq;
using NullWave.Helpers;
using NullWave.Models;

namespace NullWave.Services.SmartSorting;

/// <summary>Chooses which songs the AI gets to rank; it can only read a limited number at once.</summary>
internal static class AiCandidates
{
    internal const int Max = 150;

    /// <summary>True when a song tag is one of the wanted tags, directly or by its common name ("rock" is "Rock/Metal").</summary>
    internal static bool HasTag(Track track, IReadOnlyCollection<string> wanted) =>
        track.Tags.Any(tag => wanted.Contains(tag, StringComparer.OrdinalIgnoreCase)
            || (TagTaxonomy.Normalize(tag) is { } name && wanted.Contains(name, StringComparer.OrdinalIgnoreCase)));

    /// <summary>Half favourites of the listener, half random, so a mix is not the same songs every time.</summary>
    internal static Track[] ForMood(IReadOnlyCollection<Track> matches, IEnumerable<Track> library, int wanted)
    {
        var known = matches.OrderByDescending(t => t.PlayCount).ThenByDescending(t => t.IsFavorite).Take(Max / 2).ToList();
        var pool = known.Concat(Shuffle(matches.Except(known))).ToList();
        if (matches.Count < wanted) pool.AddRange(Untagged(library.Except(matches)));
        return pool.Take(Max).ToArray();
    }

    /// <summary>Songs that match the words or the suggested tags, best match first; songs without tags fill up a short list.</summary>
    internal static Track[] ForSearch(IReadOnlyCollection<Track> library, string query, IReadOnlyCollection<string> tags, int wanted)
    {
        var words = LocalAIService.SearchWords(query);
        var names = TagTaxonomy.NormalizeAll(tags);
        var byArtist = false;

        int Score(Track t)
        {
            var artistHits = words.Count(w => t.Artist.Contains(w, StringComparison.OrdinalIgnoreCase));
            // The whole name: "weekend songs" does not ask for Vampire Weekend.
            byArtist |= artistHits > 0 && LocalAIService.SearchWords(t.Artist) is { Length: > 0 } name && name.All(words.Contains);
            return (2 * artistHits)
                + (2 * words.Count(w => t.Title.Contains(w, StringComparison.OrdinalIgnoreCase)))
                + (2 * t.Tags.Count(tag => tags.Contains(tag, StringComparer.OrdinalIgnoreCase) || words.Any(w => tag.Contains(w, StringComparison.OrdinalIgnoreCase))))
                + (HasTag(t, names) ? 1 : 0);
        }

        var scored = Shuffle(library).Select(t => (Track: t, Score: Score(t))).Where(x => x.Score > 0).OrderByDescending(x => x.Score).Select(x => x.Track).ToList();
        // A request that names an artist is about those songs, not about a mood the AI could hear in other titles.
        if (scored.Count < wanted && !byArtist) scored.AddRange(Untagged(library.Except(scored)));
        return scored.Take(Max).ToArray();
    }

    private static IEnumerable<Track> Untagged(IEnumerable<Track> tracks) => Shuffle(tracks.Where(t => t.Tags.Count == 0));

    private static IEnumerable<Track> Shuffle(IEnumerable<Track> tracks) => tracks.OrderBy(_ => Random.Shared.Next());
}
