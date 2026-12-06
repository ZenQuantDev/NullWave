using NullWave.Services.Integration;
using Xunit;

namespace NullWave.Tests;

public class ScrobbleRuleTests
{
    [Theory]
    // 3-minute song, 50% threshold: counts from 90 s on, even if skipped right after.
    [InlineData(89, 180, 0.5, false)]
    [InlineData(90, 180, 0.5, true)]
    [InlineData(162, 180, 0.5, true)]   // skipped at 90%: still a scrobble
    // The threshold setting matters.
    [InlineData(100, 180, 0.75, false)]
    [InlineData(135, 180, 0.75, true)]
    // Long tracks: 4 minutes is always enough (Last.fm rule).
    [InlineData(240, 1200, 0.5, true)]
    [InlineData(239, 1200, 0.5, false)]
    // Tracks of 30 seconds or less never scrobble.
    [InlineData(30, 30, 0.5, false)]
    // Radio streams report no duration.
    [InlineData(500, 0, 0.5, false)]
    public void Scrobbles_after_the_threshold_or_four_minutes(double played, double duration, double threshold, bool expected)
        => Assert.Equal(expected, ScrobbleRule.ShouldScrobble(played, duration, threshold));

    [Fact]
    public void Out_of_range_thresholds_are_clamped()
    {
        Assert.True(ScrobbleRule.ShouldScrobble(180, 180, 5.0));   // treated as 100%
        Assert.False(ScrobbleRule.ShouldScrobble(0, 180, -1.0));   // treated as 1%, still needs some play
    }
}
