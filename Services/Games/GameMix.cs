using System;
using System.Collections.Generic;
using System.Linq;
using NullWave.Models;

namespace NullWave.Services;

/// <summary>The music somebody plays with a game, made from the song history.</summary>
public static class GameMix
{
    /// <summary>Learned after this many plays on this many different days.</summary>
    public const int MinPlays = 20, MinDays = 3;
    public const int Size = 30;

    /// <summary>The songs played most with the game, shuffled. Null: not learned yet, or nothing of it is left in the library.</summary>
    /// <param name="days">On how many different days something was played with the game.</param>
    public static IReadOnlyList<Track>? Make(IReadOnlyList<(Guid TrackId, int Plays)> plays, int days, Func<Guid, Track?> find, int seed)
    {
        if (days < MinDays || plays.Sum(p => p.Plays) < MinPlays) return null;
        var mix = plays.OrderByDescending(p => p.Plays).ThenBy(p => p.TrackId)
            .Select(p => find(p.TrackId)).OfType<Track>()
            .Where(t => t.IsMusic && t.SkipCount <= t.PlayCount)
            .Take(Size).ToArray();
        new Random(seed).Shuffle(mix); // not the same order every evening
        return mix.Length > 0 ? mix : null;
    }
}
