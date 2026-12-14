using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

public class GaplessTests
{
    [Theory]
    [InlineData(true, 5, false, 5)]     // crossfade wins
    [InlineData(true, 5, true, 5)]      // crossfade on: gapless is ignored
    [InlineData(false, 5, true, AudioSettings.GaplessSeconds)]
    [InlineData(false, 5, false, 0)]    // both off: no transition
    public void Transition_is_the_crossfade_else_the_short_overlap_else_none(bool crossfade, int seconds, bool gapless, double expected)
        => Assert.Equal(expected, AudioSettings.TransitionSeconds(crossfade, seconds, gapless));
}

public class ExportPlaylistFileNameTests
{
    [Fact]
    public void Names_are_made_safe_and_repeats_get_a_number()
    {
        var files = NullWave.ViewModels.ExportViewModel.PlaylistFileNames(["Road trip", "road TRIP", "a/b:c", "  ", "Dots..."]);

        Assert.Equal(["Road trip.m3u8", "road TRIP (2).m3u8", "a_b_c.m3u8", "Playlist.m3u8", "Dots.m3u8"], files);
    }
}
