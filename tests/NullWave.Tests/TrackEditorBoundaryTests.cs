using System.Globalization;
using NullWave.Helpers;
using NullWave.Services;

namespace NullWave.Tests;

/// <summary>
/// Split planning checked by boundary values (just under, on, just over each edge) and by an invariant over many seeded random inputs.
/// </summary>
public class TrackEditorBoundaryTests
{
    private static readonly TimeSpan Length = TimeSpan.FromMinutes(60);
    private static readonly TimeSpan Tick = TimeSpan.FromTicks(1);

    [Theory]
    [InlineData(-1, false)]   // before the start
    [InlineData(0, false)]    // at the start: a part of length zero
    [InlineData(1, true)]     // one tick in
    [InlineData(2, true)]
    public void The_first_cut_is_valid_from_one_tick_after_the_start(long ticks, bool valid) =>
        Assert.Equal(valid, TrackEditor.PlanParts([TimeSpan.FromTicks(ticks)], Length) != null);

    [Theory]
    [InlineData(-2, true)]    // one tick before the end
    [InlineData(-1, true)]
    [InlineData(0, false)]    // at the end: a part of length zero
    [InlineData(1, false)]    // past the end
    public void The_last_cut_is_valid_up_to_one_tick_before_the_end(long ticksFromEnd, bool valid) =>
        Assert.Equal(valid, TrackEditor.PlanParts([Length + TimeSpan.FromTicks(ticksFromEnd)], Length) != null);

    [Theory]
    [InlineData(1, true)]                         // the fewest cuts
    [InlineData(TrackEditor.MaxParts - 2, true)]
    [InlineData(TrackEditor.MaxParts - 1, true)]  // the most: MaxParts parts
    [InlineData(TrackEditor.MaxParts, false)]     // one part too many
    [InlineData(TrackEditor.MaxParts + 1, false)]
    public void The_number_of_parts_is_limited_at_exactly_MaxParts(int cuts, bool valid) =>
        Assert.Equal(valid, TrackEditor.PlanParts(Enumerable.Range(1, cuts).Select(i => TimeSpan.FromSeconds(i)).ToList(), Length) != null);

    [Theory]
    [InlineData(10, 11, true)]   // rising by one tick
    [InlineData(10, 10, false)]  // equal
    [InlineData(10, 9, false)]   // falling by one tick
    public void Cuts_must_rise_strictly(long first, long second, bool valid) =>
        Assert.Equal(valid, TrackEditor.PlanParts([TimeSpan.FromTicks(first), TimeSpan.FromTicks(second)], Length) != null);

    [Fact]
    public void A_zero_length_track_cannot_be_split() =>
        Assert.Null(TrackEditor.PlanParts([Tick], TimeSpan.Zero));

    [Fact]
    public void Any_valid_set_of_cuts_gives_touching_positive_parts_that_cover_the_whole_track()
    {
        var random = new Random(20261214);   // fixed seed: the same 500 cases every run
        for (var round = 0; round < 500; round++)
        {
            var duration = TimeSpan.FromTicks(random.NextInt64(TrackEditor.MaxParts * 2L, TimeSpan.FromHours(10).Ticks));
            var count = random.Next(1, TrackEditor.MaxParts);
            var cuts = Enumerable.Range(0, count).Select(_ => random.NextInt64(1, duration.Ticks)).Distinct().Order().Select(TimeSpan.FromTicks).ToList();

            var parts = TrackEditor.PlanParts(cuts, duration)!;

            Assert.Equal(cuts.Count + 1, parts.Count);
            Assert.Equal(TimeSpan.Zero, parts[0].Start);
            Assert.Equal(duration, parts[^1].End);
            Assert.All(parts, p => Assert.True(p.End > p.Start));
            for (var i = 1; i < parts.Count; i++) Assert.Equal(parts[i - 1].End, parts[i].Start);
            Assert.Equal(duration, parts.Aggregate(TimeSpan.Zero, (sum, p) => sum + (p.End - p.Start)));
        }
    }

    // --- typed times: the limit, and the notation back ---

    [Fact]
    public void Times_are_accepted_up_to_exactly_half_of_the_largest_span_and_refused_above()
    {
        var limit = TimeSpan.MaxValue.TotalSeconds / 2;
        Assert.True(TrackEditor.TryParseTime(limit.ToString("R", CultureInfo.InvariantCulture), out _));       // on the edge
        Assert.False(TrackEditor.TryParseTime("1000000000000", out _));                                         // 1e12 s: above it
        Assert.True(TrackEditor.TryParseTime("100000000000", out _));                                           // 1e11 s: below it
    }

    [Theory]
    [InlineData(0, "0:00")]
    [InlineData(59, "0:59")]
    [InlineData(3599, "59:59")]     // the last second before an hour
    [InlineData(3600, "1:00:00")]   // exactly an hour
    [InlineData(3601, "1:00:01")]
    [InlineData(3661, "1:01:01")]
    [InlineData(36000, "10:00:00")]
    public void Times_are_written_as_m_ss_until_an_hour_then_h_mm_ss(int seconds, string text) =>
        Assert.Equal(text, TrackEditor.FormatTime(TimeSpan.FromSeconds(seconds)));

    [Theory]
    [InlineData("10:00, 25:30", 2)]
    [InlineData("10:00;25:30", 2)]
    [InlineData("10:00 25:30", 2)]
    [InlineData("10:00,,  ;25:30", 2)]   // empty pieces are dropped
    [InlineData("", 0)]
    [InlineData(null, 0)]
    public void Cut_lists_split_on_comma_semicolon_or_space(string? text, int count) =>
        Assert.Equal(count, TrackEditor.ParseCuts(text)!.Count);

    [Fact]
    public void One_bad_piece_spoils_the_whole_cut_list() => Assert.Null(TrackEditor.ParseCuts("10:00, abc"));

    // --- chapters: an intro part only when the first chapter starts later than one second ---

    [Theory]
    [InlineData(0, false)]
    [InlineData(999, false)]
    [InlineData(1000, false)]   // exactly one second: no intro
    [InlineData(1001, true)]
    public void A_first_chapter_later_than_one_second_gets_an_intro(int startMs, bool intro)
    {
        var plan = TrackEditor.PlanChapterParts([new Chapter(TimeSpan.FromMilliseconds(startMs), "A"), new Chapter(TimeSpan.FromSeconds(30), "B")], TimeSpan.FromSeconds(60), "Intro")!.Value;
        Assert.Equal(intro, plan.Titles[0] == "Intro");
        Assert.Equal(intro ? 3 : 2, plan.Titles.Count);
    }

    // --- the exact ffmpeg arguments ---

    [Fact]
    public void A_cut_asks_ffmpeg_for_exactly_this()
    {
        Assert.Equal(["-hide_banner", "-nostdin", "-y", "-ss", "1.5", "-i", "in.mp3", "-t", "2.5", "-map", "0:a:0", "-map_metadata", "0", "-c", "copy", "-avoid_negative_ts", "make_zero", "out.mp3"],
            TrackEditor.CutArgs("in.mp3", "out.mp3", TimeSpan.FromSeconds(1.5), TimeSpan.FromSeconds(4)));
        Assert.DoesNotContain("-t", TrackEditor.CutArgs("in.mp3", "out.mp3", TimeSpan.Zero, null));   // no end: to the end of the file
    }

    [Fact]
    public void Seconds_are_written_with_at_most_three_decimals() =>
        Assert.Equal("1.235", TrackEditor.CutArgs("a", "b", TimeSpan.FromSeconds(1.23456), null)[4]);

    [Fact]
    public void A_join_asks_ffmpeg_for_exactly_this() =>
        Assert.Equal(["-hide_banner", "-nostdin", "-y", "-f", "concat", "-safe", "0", "-i", "list.txt", "-map", "0:a:0", "-map_metadata", "0", "-c", "copy", "out.mp3"],
            TrackEditor.MergeArgs("list.txt", "out.mp3"));

    // --- free file names ---

    [Fact]
    public void A_free_name_counts_up_from_two_and_cleans_and_shortens_the_stem()
    {
        var dir = Path.Combine(Path.GetTempPath(), "nw-free-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            Assert.Equal(Path.Combine(dir, "a.mp3"), TrackEditor.FreePath(dir, "a", ".mp3"));
            File.WriteAllText(Path.Combine(dir, "a.mp3"), "");
            Assert.Equal(Path.Combine(dir, "a (2).mp3"), TrackEditor.FreePath(dir, "a", ".mp3"));
            File.WriteAllText(Path.Combine(dir, "a (2).mp3"), "");
            Assert.Equal(Path.Combine(dir, "a (3).mp3"), TrackEditor.FreePath(dir, "a", ".mp3"));

            Assert.Equal(Path.Combine(dir, "track.mp3"), TrackEditor.FreePath(dir, "   ", ".mp3"));   // nothing left of the name
            Assert.Equal(Path.Combine(dir, "a_b.mp3"), TrackEditor.FreePath(dir, "a|b", ".mp3"));      // a character Windows forbids

            Assert.Equal(120, Path.GetFileNameWithoutExtension(TrackEditor.FreePath(dir, new string('x', 120), ".mp3")).Length);   // 120 stays
            Assert.Equal(120, Path.GetFileNameWithoutExtension(TrackEditor.FreePath(dir, new string('x', 121), ".mp3")).Length);   // 121 is cut to 120
        }
        finally { Directory.Delete(dir, true); }
    }

    // --- running ffmpeg for real (skipped where it is not installed) ---

    private static bool Ffmpeg => ProcessRunner.CheckExistsAsync("ffmpeg", ["-version"], 10000).GetAwaiter().GetResult();

    [Fact]
    public async Task Running_ffmpeg_says_true_for_a_made_file_and_false_and_leaves_nothing_for_a_failed_one()
    {
        if (!Ffmpeg) return;
        var dir = Path.Combine(Path.GetTempPath(), "nw-run-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var good = Path.Combine(dir, "good.wav");
            Assert.True(await TrackEditor.RunAsync(["-hide_banner", "-y", "-f", "lavfi", "-i", "sine=duration=1", good], good, CancellationToken.None));
            Assert.True(new FileInfo(good).Length > 0);

            var bad = Path.Combine(dir, "bad.wav");
            File.WriteAllText(bad, "half written");   // a leftover the failed run must clear away
            Assert.False(await TrackEditor.RunAsync(["-hide_banner", "-y", "-i", Path.Combine(dir, "no-such-input.wav"), bad], bad, CancellationToken.None));
            Assert.False(File.Exists(bad));

            var empty = Path.Combine(dir, "empty.wav");   // ffmpeg succeeds but writes nothing for a zero-length request
            Assert.False(await TrackEditor.RunAsync(["-version"], empty, CancellationToken.None));
        }
        finally { Directory.Delete(dir, true); }
    }
}
