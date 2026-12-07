using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;
using NullWave.Services.DevControl;
using SQLite;
using Xunit;

namespace NullWave.Tests;

public class ListeningStreakTests
{
    private static readonly TimeZoneInfo Utc = TimeZoneInfo.Utc;
    // Monday of ISO week 24.
    private static readonly DateOnly Mon = new(2026, 6, 8);

    private static TimeZoneInfo Offset(int hours) =>
        TimeZoneInfo.CreateCustomTimeZone($"T{hours}", TimeSpan.FromHours(hours), "T", "T");

    // Central-European style DST, built in code so the tests do not depend on the OS zone database.
    private static readonly TimeZoneInfo Dst = TimeZoneInfo.CreateCustomTimeZone(
        "TestDst", TimeSpan.FromHours(1), "TestDst", "TestDst", "TestDstS",
        [TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(DateTime.MinValue.Date, DateTime.MaxValue.Date, TimeSpan.FromHours(1),
            TimeZoneInfo.TransitionTime.CreateFixedDateRule(new DateTime(1, 1, 1, 2, 0, 0), 3, 29),
            TimeZoneInfo.TransitionTime.CreateFixedDateRule(new DateTime(1, 1, 1, 3, 0, 0), 10, 25))]);

    private static DateTime At(DateOnly day, int hour, int minute = 0) => day.ToDateTime(new TimeOnly(hour, minute), DateTimeKind.Utc);

    private static Dictionary<DateOnly, double> Days(DateOnly start, params int[] offsets) =>
        offsets.ToDictionary(o => start.AddDays(o), _ => 600.0);

    private static ListeningStreaks.Result On(Dictionary<DateOnly, double> days, int dayOffset) =>
        ListeningStreaks.Compute(days, At(Mon.AddDays(dayOffset), 12), Utc);

    [Fact]
    public void Day_starts_at_four_local()
    {
        Assert.Equal(Mon.AddDays(-1), ListeningStreaks.DayKey(At(Mon, 2, 30), Utc));
        Assert.Equal(Mon.AddDays(-1), ListeningStreaks.DayKey(At(Mon, 3, 59), Utc));
        Assert.Equal(Mon, ListeningStreaks.DayKey(At(Mon, 4), Utc));
        Assert.Equal(Mon, ListeningStreaks.DayKey(At(Mon, 1), Offset(3)));
    }

    [Fact]
    public void Dst_changes_do_not_lose_or_double_a_day()
    {
        // Spring: 01:30 UTC on the gap day is 03:30 local (02:30 does not exist), still the previous day.
        var spring = new DateTime(2026, 3, 29, 1, 30, 0, DateTimeKind.Utc);
        Assert.Equal(new DateOnly(2026, 3, 28), ListeningStreaks.DayKey(spring, Dst));
        // Fall: both passes through 02:30 local give one key.
        var first = new DateTime(2026, 10, 25, 0, 30, 0, DateTimeKind.Utc);
        Assert.Equal(ListeningStreaks.DayKey(first, Dst), ListeningStreaks.DayKey(first.AddHours(1), Dst));
    }

    [Fact]
    public void Ten_minutes_make_a_valid_day()
    {
        var days = new Dictionary<DateOnly, double> { [Mon] = 599 };
        Assert.Equal(0, On(days, 0).Current);
        days[Mon] = 600;
        Assert.Equal(1, On(days, 0).Current);
    }

    [Fact]
    public void Streak_stays_alive_until_the_day_after_is_over()
    {
        var days = Days(Mon, 0, 1);
        Assert.Equal(2, ListeningStreaks.Compute(days, At(Mon.AddDays(2), 1), Utc).Current); // 01:00 is still day 1
        Assert.Equal(2, On(days, 2).Current);
    }

    [Fact]
    public void Weekly_freeze_covers_one_miss_per_iso_week()
    {
        var one = On(Days(Mon, 0, 2), 2);
        Assert.Equal((2, 1), (one.Current, one.FreezesUsed));

        // Misses Tue (frozen), Thu and Fri: Thu cannot be repaired, so the streak is gone.
        var broken = On(Days(Mon, 0, 2, 5), 5);
        Assert.Equal((1, 2), (broken.Current, broken.Longest));

        // A new ISO week brings a new freeze.
        Assert.Equal(11, On(Days(Mon, 0, 2, 3, 4, 5, 6, 7, 9, 10, 11, 12), 12).Current);
    }

    [Fact]
    public void Shield_is_earned_at_fourteen_days_used_first_and_the_pool_stops_at_two()
    {
        var fourteen = Enumerable.Range(0, 14).ToArray();
        Assert.Equal(1, On(Days(Mon, Enumerable.Range(0, 13).ToArray()), 12).Shields);
        Assert.Equal(2, On(Days(Mon, fourteen), 13).Shields);
        Assert.Equal(2, On(Days(Mon, Enumerable.Range(0, 42).ToArray()), 41).Shields);

        // Two misses in a row in one week: shield first, then the weekly freeze.
        var result = On(Days(Mon, fourteen.Append(16).ToArray()), 16);
        Assert.Equal((15, 0, 2), (result.Current, result.Shields, result.FreezesUsed));
    }

    [Fact]
    public void Repair_window_lasts_one_day_and_works_once_per_streak()
    {
        // Mon, Wed valid (Tue frozen); Thu missed with no protection left.
        var days = Days(Mon, 0, 2);
        var open = On(days, 4); // Friday, nothing yet
        Assert.Equal((0, 2), (open.Current, open.RepairableStreak));
        Assert.True(open.RepairAvailable);
        Assert.False(On(days, 5).RepairAvailable); // Saturday: too late

        days[Mon.AddDays(4)] = 600;
        Assert.Equal(3, On(days, 4).Current); // repaired by listening on Friday

        days[Mon.AddDays(6)] = 600; // misses Saturday too: no second repair
        Assert.Equal(1, On(days, 6).Current);
        Assert.False(On(days, 6).RepairAvailable);
    }

    [Fact]
    public void Travel_does_not_rewrite_stored_days()
    {
        var days = Days(Mon, 0, 1, 2);
        var now = At(Mon.AddDays(2), 20);
        Assert.Equal(3, ListeningStreaks.Compute(days, now, Offset(1)).Current);
        Assert.Equal(3, ListeningStreaks.Compute(days, now, Offset(-8)).Current);
    }

    [Fact]
    public void Days_after_today_are_ignored()
    {
        var result = On(Days(Mon, 0, 30), 0);
        Assert.Equal((1, 1), (result.Current, result.Longest));
    }

    private static (ListeningRecorder Recorder, List<ListeningSegmentRecord> Saved, Action<DateTime> SetClock) Recorder()
    {
        var saved = new Dictionary<string, ListeningSegmentRecord>();
        var list = new List<ListeningSegmentRecord>();
        var now = At(Mon, 12);
        var recorder = new ListeningRecorder(s =>
        {
            if (!saved.ContainsKey(s.Id)) list.Add(s);
            saved[s.Id] = s;
        }, () => now, () => Utc);
        return (recorder, list, t => now = t);
    }

    private static void Play(ListeningRecorder recorder, int seconds, string? kind = "Music")
    {
        for (var i = 0; i < seconds; i++) recorder.Tick(kind, TimeSpan.FromSeconds(1));
    }

    [Fact]
    public void Only_audible_time_counts_so_seeking_pausing_and_gaps_add_nothing()
    {
        var (recorder, saved, _) = Recorder();
        Play(recorder, 5);           // a seek changes the position only; the recorder never sees it
        Play(recorder, 30, kind: null); // paused, muted, buffering or stopped
        Play(recorder, 3, "Radio");
        recorder.Tick("Radio", TimeSpan.FromHours(8)); // machine slept
        recorder.Flush();

        Assert.Equal([("Music", 5.0), ("Radio", 8.0)], saved.Select(s => (s.Kind, s.Seconds)));
    }

    [Fact]
    public void Heartbeat_saves_every_minute_so_a_crash_loses_little()
    {
        var saves = new List<double>();
        var recorder = new ListeningRecorder(s => saves.Add(s.Seconds), () => At(Mon, 12), () => Utc);
        Play(recorder, 150);
        Assert.Equal([60.0, 120.0], saves);
    }

    [Fact]
    public void Segment_splits_at_rollover_and_keeps_its_day_key()
    {
        var (recorder, saved, setClock) = Recorder();
        setClock(At(Mon, 3, 59));
        Play(recorder, 2);
        setClock(At(Mon, 4));
        Play(recorder, 2);
        setClock(At(Mon.AddDays(2), 12)); // written late, still counted where it was heard
        recorder.Flush();

        Assert.Equal(["2026-06-07", "2026-06-08"], saved.Select(s => s.DayKey));
    }

    [Fact]
    public void Dev_stats_report_the_daily_distribution()
    {
        var stats = JsonSerializer.SerializeToElement(DevControlCommands.ListeningStats(
            new Dictionary<DateOnly, double> { [Mon] = 120, [Mon.AddDays(1)] = 700 }, At(Mon.AddDays(1), 12)));

        Assert.Equal(820, stats.GetProperty("totalSeconds").GetDouble());
        Assert.Equal(1, stats.GetProperty("distribution")[0].GetProperty("days").GetInt32());
        Assert.Equal(2, stats.GetProperty("days").GetArrayLength());
    }
}

[Collection("Database")]
public class ListeningStorageTests : IDisposable
{
    public ListeningStorageTests() => Cleanup();
    public void Dispose() => Cleanup();

    private static void Cleanup()
    {
        if (!NullWavePaths.DataDir.StartsWith(Path.GetTempPath(), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Refusing to run: data folder is not a temp folder.");
        var dir = Path.GetDirectoryName(NullWavePaths.DatabasePath)!;
        if (!Directory.Exists(dir)) return;
        foreach (var file in Directory.GetFiles(dir, "library.db*"))
            try { File.Delete(file); } catch { }
    }

    private static ListeningSegmentRecord Segment(DateTime start, double seconds, string day) => new()
    {
        Id = Guid.NewGuid().ToString(), DayKey = day, Seconds = seconds, Kind = "Music",
        StartUtcMs = new DateTimeOffset(start).ToUnixTimeMilliseconds()
    };

    [Fact]
    public void Existing_database_keeps_its_data_and_old_plays_are_not_backfilled()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(NullWavePaths.DatabasePath)!);
        using (var old = new SQLiteConnection(NullWavePaths.DatabasePath))
        {
            old.CreateTable<TrackRecord>();
            old.Insert(new TrackRecord { Id = Guid.NewGuid().ToString(), Title = "Kept", Artist = "A", PlayCount = 7, LastPlayed = DateTime.UtcNow });
        }

        using (var db = new DatabaseService())
            Assert.Empty(db.GetListeningDays(DateTime.UtcNow));

        using var check = new SQLiteConnection(NullWavePaths.DatabasePath);
        var track = Assert.Single(check.Table<TrackRecord>().ToList());
        Assert.Equal(("Kept", 7), (track.Title, track.PlayCount));
    }

    [Fact]
    public void Stored_days_sum_segments_and_hold_back_future_ones()
    {
        var now = new DateTime(2026, 6, 8, 12, 0, 0, DateTimeKind.Utc);
        using var db = new DatabaseService();
        var first = Segment(now.AddHours(-1), 300, "2026-06-08");
        db.SaveListeningSegment(first);
        first.Seconds = 360; // heartbeat rewrites the same row
        db.SaveListeningSegment(first);
        db.SaveListeningSegment(Segment(now.AddDays(-2), 240, "2026-06-08")); // clock set back: same key, one day
        db.SaveListeningSegment(Segment(now.AddMinutes(10), 900, "2026-06-09"));

        var days = db.GetListeningDays(now);
        Assert.Equal(600, Assert.Single(days).Value);
        Assert.Equal(2, db.GetListeningDays(now.AddMinutes(10)).Count);
    }
}
