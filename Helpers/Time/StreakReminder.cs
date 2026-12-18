using System;
using System.Globalization;

namespace NullWave.Helpers;

/// <summary>When to tell the user that a listening streak ends tonight: once per streak day, from the evening until the
/// day rolls over at 04:00, and only for a streak that is alive and has no valid listening yet today.</summary>
public static class StreakReminder
{
    public const int FromHour = 18;

    /// <summary>True in the evening (from 18:00 until the day rolls over) when there is a streak, today isn't valid yet, and today has not been reminded already. Also returns today's day key.</summary>
    public static bool ShouldRemind(ListeningStreaks.Result streak, DateTime nowUtc, TimeZoneInfo zone, string? lastRemindedDay, out string day)
    {
        var local = TimeZoneInfo.ConvertTimeFromUtc(UtcTime.AsUtc(nowUtc), zone);
        day = ListeningStreaks.DayKey(nowUtc, zone).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var evening = local.Hour >= FromHour || local.Hour < ListeningStreaks.RolloverHour;
        return evening && streak.Current > 0 && !streak.TodayValid && day != lastRemindedDay;
    }
}
