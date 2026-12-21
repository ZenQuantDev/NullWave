using System;
using System.Linq;
using NullWave.Models;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

public class SoundMatcherTests
{
    private static uint[] Sound(int seed, int length = 1500)
    {
        var random = new Random(seed);
        return Enumerable.Range(0, length).Select(_ => (uint)random.NextInt64(0, 1L << 32)).ToArray();
    }

    // Flips one bit in twenty, as another encoding of the same recording does.
    private static uint[] Reencoded(uint[] print)
    {
        var random = new Random(99);
        return print.Select(v => Enumerable.Range(0, 32).Where(_ => random.Next(20) == 0).Aggregate(v, (x, bit) => x ^ (1u << bit))).ToArray();
    }

    private static Track Song(string title, int seconds = 180, int plays = 0) =>
        new() { Title = title, Artist = "A", Duration = TimeSpan.FromSeconds(seconds), PlayCount = plays };

    [Fact]
    public void The_same_recording_is_found_even_with_a_longer_start()
    {
        var song = Sound(1);
        Assert.True(SoundMatcher.Similarity(song, Reencoded(Sound(2, 60).Concat(song).ToArray())) >= SoundMatcher.SameRecording);
        Assert.True(SoundMatcher.Similarity(song, Sound(3)) < SoundMatcher.SameRecording);
        Assert.Equal(0, SoundMatcher.Similarity([], song));
    }

    [Fact]
    public void Groups_put_the_most_played_song_first_and_leave_others_out()
    {
        var song = Sound(1);
        var often = Song("Stan (Long Version)", plays: 5);
        var groups = SoundMatcher.Group([(Song("Stan"), song), (often, Reencoded(song)), (Song("Other"), Sound(4)), (Song("Far longer", 400), song)]);
        Assert.Equal(["Stan (Long Version)", "Stan"], Assert.Single(groups).Select(t => t.Title));
    }
}
