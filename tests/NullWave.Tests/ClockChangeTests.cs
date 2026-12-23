using System;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

/// <summary>Saved dates may lie in the future when the computer's clock was wrong at the time.</summary>
public class ClockChangeTests
{
    private static readonly DateTime Now = new(2026, 12, 23, 12, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(0, true)]
    [InlineData(23, true)]
    [InlineData(24, false)]
    [InlineData(-4, false)] // from the future
    public void Only_a_date_in_the_past_can_be_recent(int hoursAgo, bool recent) =>
        Assert.Equal(recent, UtcTime.IsRecent(Now.AddHours(-hoursAgo), TimeSpan.FromHours(24), Now));

    [Fact]
    public void No_date_is_not_recent() => Assert.False(UtcTime.IsRecent(null, TimeSpan.FromDays(7), Now));

    [Theory]
    [InlineData(0, 8)]
    [InlineData(1, 4)]
    [InlineData(2, 2)]
    [InlineData(-10, 8)] // from the future: no decay, and above all no growth (8 would become 8192)
    public void Skips_halve_every_day_and_never_grow(int daysAgo, int expected) =>
        Assert.Equal(expected, PlaybackNavigator.EffectiveSkips(new Track { SkipCount = 8, LastSkipped = Now.AddDays(-daysAgo) }, Now));

    [Fact]
    public void Skips_without_a_date_count_in_full()
    {
        Assert.Equal(3, PlaybackNavigator.EffectiveSkips(new Track { SkipCount = 3 }, Now));
        Assert.Equal(3, PlaybackNavigator.EffectiveSkips(new Track { SkipCount = 3, LastSkipped = DateTime.MinValue }, Now));
    }
}
