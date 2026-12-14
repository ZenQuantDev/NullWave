using System;
using NullWave.Helpers;
using Xunit;

namespace NullWave.Tests;

public class StreakReminderTests
{
    private static readonly TimeZoneInfo Zone = TimeZoneInfo.Utc;
    private static ListeningStreaks.Result Streak(int current, double today) => new(current, current, 0, 0, 0, today);
    private static DateTime At(int hour, int day = 10) => new(2026, 12, day, hour, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Reminds_in_the_evening_when_a_live_streak_has_no_valid_day_yet()
    {
        Assert.True(StreakReminder.ShouldRemind(Streak(5, 120), At(19), Zone, "", out var day));
        Assert.Equal("2026-12-10", day);
    }

    [Theory]
    [InlineData(12)]   // too early
    [InlineData(17)]
    public void Stays_quiet_before_the_evening(int hour)
        => Assert.False(StreakReminder.ShouldRemind(Streak(5, 0), At(hour), Zone, "", out _));

    [Fact]
    public void Night_before_the_04_00_rollover_still_belongs_to_the_evening_before()
    {
        Assert.True(StreakReminder.ShouldRemind(Streak(5, 0), At(2, day: 11), Zone, "", out var day));
        Assert.Equal("2026-12-10", day);   // the streak day that is about to end
        Assert.False(StreakReminder.ShouldRemind(Streak(5, 0), At(2, day: 11), Zone, "2026-12-10", out _));
    }

    [Fact]
    public void Stays_quiet_with_no_streak_a_valid_day_or_a_reminder_already_shown()
    {
        Assert.False(StreakReminder.ShouldRemind(Streak(0, 0), At(20), Zone, "", out _));
        Assert.False(StreakReminder.ShouldRemind(Streak(5, 700), At(20), Zone, "", out _));
        Assert.False(StreakReminder.ShouldRemind(Streak(5, 0), At(20), Zone, "2026-12-10", out _));
    }
}
