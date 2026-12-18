using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace NullWave.Helpers;

/// <summary>
/// Pure listening-streak rules (docs/RESEARCH.md). Input is measured seconds per
/// immutable day key; the clock and zone are arguments, so nothing here reads the machine state.
/// </summary>
public static class ListeningStreaks
{
    public const int RolloverHour = 4;
    public const double ValidDaySeconds = 600;
    public const int ShieldEveryDays = 30;
    public static readonly int[] StreakMilestones = [7, 30, 100, 365];
    public static readonly int[] HourMilestones = [10, 50, 100, 500];

    /// <param name="Shields">Protections held now: an earned shield plus this ISO week's freeze (0 to 2).</param>
    /// <param name="FreezesUsed">Missed days covered by a shield or freeze inside the current streak.</param>
    public sealed record Result(int Current, int Longest, int Shields, int FreezesUsed, double TodaySeconds)
    {
        public bool TodayValid => TodaySeconds >= ValidDaySeconds;
    }

    /// <summary>The local date of <paramref name="utc"/>, where a day starts at 04:00 local.</summary>
    public static DateOnly DayKey(DateTime utc, TimeZoneInfo zone) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(UtcTime.AsUtc(utc), zone).AddHours(-RolloverHour));

    /// <summary>Works out the current and longest streak from seconds listened per day. It replays the history from the first valid day, so shields and freezes need no saved state. Future days are ignored.</summary>
    public static Result Compute(IReadOnlyDictionary<DateOnly, double> secondsByDay, DateTime nowUtc, TimeZoneInfo? zone = null)
    {
        var today = DayKey(nowUtc, zone ?? TimeZoneInfo.Local);
        var todaySeconds = secondsByDay.GetValueOrDefault(today);
        var valid = secondsByDay.Where(d => d.Value >= ValidDaySeconds && d.Key <= today).Select(d => d.Key).ToHashSet();
        if (valid.Count == 0) return new Result(0, 0, 0, 0, todaySeconds);

        // Replay history from the first valid day, so shields and freezes need no stored state.
        int run = 0, longest = 0, consecutive = 0, used = 0;
        bool shield = false;
        var frozenWeeks = new HashSet<(int, int)>();

        for (var day = valid.Min(); day <= today; day = day.AddDays(1))
        {
            if (valid.Contains(day))
            {
                longest = Math.Max(longest, ++run);
                if (++consecutive % ShieldEveryDays == 0) shield = true;
                continue;
            }
            if (day == today) break; // today is not missed until it is over

            consecutive = 0;
            if (run == 0) continue;
            if (shield) { shield = false; used++; }
            else if (frozenWeeks.Add(Week(day))) used++;
            else { run = 0; used = 0; } // no freeze left: the streak is over
        }

        var held = run == 0 ? 0 : (shield ? 1 : 0) + (frozenWeeks.Contains(Week(today)) ? 0 : 1);
        return new Result(run, longest, held, used, todaySeconds);
    }

    private static (int, int) Week(DateOnly day)
    {
        var d = day.ToDateTime(TimeOnly.MinValue);
        return (ISOWeek.GetYear(d), ISOWeek.GetWeekOfYear(d));
    }
}
