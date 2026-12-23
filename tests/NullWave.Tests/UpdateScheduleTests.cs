using System;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

public class UpdateScheduleTests
{
    private static readonly DateTime Now = new(2026, 12, 18, 12, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData("Never", null, false)]
    [InlineData("Never", "2020-01-01", false)]
    [InlineData("Startup", "2026-12-18", true)]
    [InlineData("Daily", null, true)]
    [InlineData("Daily", "2026-12-18", false)]    // 12 hours ago
    [InlineData("Daily", "2026-12-17", true)]      // 36 hours ago
    [InlineData("Weekly", "2026-12-14", false)]
    [InlineData("Weekly", "2026-12-10", true)]
    [InlineData("Daily", "2026-12-19", true)]      // checked "tomorrow": the clock was wrong then
    [InlineData("Weekly", "2027-12-18", true)]
    [InlineData("junk", null, false)]
    public void A_scheduled_check_is_due_by_its_interval(string schedule, string? last, bool due)
    {
        DateTime? lastUtc = last == null ? null : DateTime.SpecifyKind(DateTime.Parse(last), DateTimeKind.Utc);
        Assert.Equal(due, UpdateVersioning.IsCheckDue(schedule, lastUtc, Now));
    }
}
