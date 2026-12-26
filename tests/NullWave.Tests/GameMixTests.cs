using System;
using System.Collections.Generic;
using System.Linq;
using NullWave.Models;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

public class GameMixTests
{
    private readonly Dictionary<Guid, Track> _songs = [];

    private (Guid TrackId, int Plays) Song(int plays, Action<Track>? change = null)
    {
        var track = new Track { Title = "Song " + _songs.Count, Artist = "A", PlayCount = plays };
        change?.Invoke(track);
        _songs[track.Id] = track;
        return (track.Id, plays);
    }

    private IReadOnlyList<Track>? Make(IReadOnlyList<(Guid, int)> plays, int days = 3, int seed = 1) => GameMix.Make(plays, days, id => _songs.GetValueOrDefault(id), seed);

    [Fact]
    public void Nineteen_plays_are_not_enough() => Assert.Null(Make([Song(10), Song(9)]));

    [Fact]
    public void Two_days_are_not_enough() => Assert.Null(Make([Song(20)], days: 2));

    [Fact]
    public void Twenty_plays_on_three_days_give_a_list() => Assert.Equal(2, Make([Song(10), Song(10)])!.Count);

    [Fact]
    public void The_thirty_most_played_are_taken()
    {
        var plays = Enumerable.Range(1, 40).Select(i => Song(i)).ToList();
        var mix = Make(plays)!;
        Assert.Equal(30, mix.Count);
        Assert.All(mix, t => Assert.True(t.PlayCount > 10));
    }

    [Fact]
    public void Removed_skipped_and_spoken_ones_are_left_out()
    {
        var good = Song(20);
        var mix = Make([good, (Guid.NewGuid(), 50), Song(5, t => t.SkipCount = 6), Song(9, t => t.MediaType = MediaType.Radio), Song(9, t => t.MediaType = MediaType.Audiobook)])!;
        Assert.Equal(good.TrackId, Assert.Single(mix).Id);
    }

    [Fact]
    public void Nothing_left_is_not_a_mix() => Assert.Null(Make([(Guid.NewGuid(), 50)]));

    [Fact]
    public void The_same_seed_gives_the_same_order_and_another_seed_another_one()
    {
        var plays = Enumerable.Range(1, 20).Select(i => Song(i)).ToList();
        Assert.Equal(Make(plays, seed: 5)!, Make(plays, seed: 5)!);
        Assert.NotEqual(Make(plays, seed: 5)!, Make(plays, seed: 6)!);
    }
}
