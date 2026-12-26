using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using NullWave.Models;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

public sealed class RecapBuilderTests
{
    private static readonly Dictionary<DateOnly, double> NoStreak = new();
    private readonly Dictionary<Guid, Track> _library = new();

    private static PlayRecord P(string title, string artist, string day, double seconds = 180, Guid? id = null, string kind = "Music") => new()
    {
        Id = Guid.NewGuid().ToString(), TrackId = (id ?? Guid.NewGuid()).ToString(), Title = title, Artist = artist, Seconds = seconds, DayKey = day, Kind = kind,
        StartUtcMs = new DateTimeOffset(DateOnly.ParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture).ToDateTime(new TimeOnly(12, 0)), TimeSpan.Zero).ToUnixTimeMilliseconds()
    };

    private static IEnumerable<PlayRecord> Times(int count, string title, string artist, string day, double seconds = 180, Guid? id = null, string kind = "Music") =>
        Enumerable.Range(0, count).Select(_ => P(title, artist, day, seconds, id, kind));

    // Fifty plays of one song in the middle of the year, so that there is a recap at all.
    private static List<PlayRecord> Filler(int year = 2027) => Times(50, "Filler", "Nobody", $"{year}-06-15").ToList();

    private Guid Own(string title, string artist, DateTime? added = null)
    {
        var track = new Track { Title = title, Artist = artist, DateAdded = added ?? new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc) };
        _library[track.Id] = track;
        return track.Id;
    }

    private Recap? Build(IEnumerable<PlayRecord> plays, int year = 2027, IReadOnlyDictionary<DateOnly, double>? streak = null) =>
        RecapBuilder.Build(year, plays.OrderBy(p => p.StartUtcMs).ToList(), streak ?? NoStreak, id => _library.GetValueOrDefault(id));

    [Fact]
    public void Forty_nine_plays_are_too_few()
    {
        Assert.Null(Build(Filler().Skip(1)));
        Assert.NotNull(Build(Filler()));
    }

    [Fact]
    public void Radio_does_not_count_towards_fifty() =>
        Assert.Null(Build(Filler().Skip(1).Concat(Times(30, "Station", "", "2027-06-15", kind: "Radio"))));

    [Fact]
    public void The_saved_day_decides_the_year()
    {
        var night = P("Midnight", "A", "2027-12-31");
        night.StartUtcMs = new DateTimeOffset(2028, 1, 1, 2, 0, 0, TimeSpan.Zero).ToUnixTimeMilliseconds();

        var plays = Filler().Append(night).ToList();

        Assert.Contains(Build(plays)!.TopSongs, s => s.Title == "Midnight");
        Assert.Null(Build(plays, 2028));
    }

    [Fact]
    public void Plays_rank_and_seconds_decide_a_tie()
    {
        var recap = Build(Filler().Concat(Times(3, "Short", "A", "2027-02-01", 100)).Concat(Times(3, "Long", "B", "2027-02-01", 200)).Concat(Times(4, "Often", "C", "2027-02-01", 10)))!;

        Assert.Equal(["Filler", "Often", "Long", "Short"], recap.TopSongs.Select(s => s.Title));
        Assert.Equal(["Nobody", "C", "B", "A"], recap.TopArtists.Select(a => a.Name));
    }

    [Fact]
    public void A_removed_song_is_found_by_its_name()
    {
        var recap = Build(Filler().Append(P("Lost Song", "Someone", "2027-03-01")).Append(P("lost song", "SOMEONE", "2027-03-02")))!;

        var song = Assert.Single(recap.TopSongs, s => s.Title.Equals("Lost Song", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(2, song.Plays);
        Assert.Null(song.TrackId);
    }

    [Fact]
    public void A_song_and_its_removed_twin_are_one()
    {
        var id = Own("Twin", "Someone");
        var recap = Build(Filler().Append(P("Twin", "Someone", "2027-03-01", id: id)).Append(P("twin", "Someone", "2027-03-02")))!;

        var song = Assert.Single(recap.TopSongs, s => s.Title == "Twin");
        Assert.Equal((2, 360d, (Guid?)id), (song.Plays, song.Seconds, song.TrackId));
    }

    [Fact]
    public void A_renamed_song_goes_by_its_name_of_today()
    {
        var id = Own("Right name", "Right artist");
        var recap = Build(Filler().Append(P("Wrong name", "Wrong", "2027-03-01", id: id)).Append(P("Right name", "Right artist", "2027-03-02", id: id)))!;

        Assert.Equal(2, Assert.Single(recap.TopSongs, s => s.TrackId == id).Plays);
        Assert.Contains(recap.TopSongs, s => s.Title == "Right name");
        Assert.DoesNotContain(recap.TopArtists, a => a.Name == "Wrong");
    }

    [Fact]
    public void Guests_count_for_the_main_artist()
    {
        var recap = Build(Filler().Append(P("One", "Main, Guest", "2027-03-01")).Append(P("Two", "Main feat. Guest", "2027-03-01")).Append(P("Three", "Main", "2027-03-01")))!;

        var main = Assert.Single(recap.TopArtists, a => a.Name == "Main");
        Assert.Equal((3, 3), (main.Plays, main.Songs));
        Assert.DoesNotContain(recap.TopArtists, a => a.Name.Contains("Guest"));
    }

    [Fact]
    public void An_unknown_artist_is_not_a_top_artist()
    {
        var recap = Build(Filler().Concat(Times(5, "Demo", "", "2027-03-01")).Concat(Times(5, "Demo 2", "Unknown", "2027-03-01")))!;

        Assert.Equal(["Nobody"], recap.TopArtists.Select(a => a.Name));
        Assert.Equal(3, recap.TopSongs.Count);
    }

    [Fact]
    public void The_song_of_a_month_needs_three_plays()
    {
        var recap = Build(Filler().Concat(Times(2, "Few", "A", "2027-02-03")).Concat(Times(3, "Enough", "A", "2027-03-03")))!;

        Assert.Equal([3, 6], recap.SongOfMonth.Keys.Order());
        Assert.Equal(("Enough", 3), (recap.SongOfMonth[3].Title, recap.SongOfMonth[3].Plays));
    }

    [Fact]
    public void Discovery_was_added_this_year()
    {
        var old = Own("Old love", "A", new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc));
        var found = Own("New love", "A", new DateTime(2027, 5, 1, 0, 0, 0, DateTimeKind.Utc));
        var less = Own("New like", "A", new DateTime(2027, 5, 1, 0, 0, 0, DateTimeKind.Utc));

        var recap = Build(Filler().Concat(Times(9, "Old love", "A", "2027-05-02", id: old)).Concat(Times(6, "New love", "A", "2027-05-02", id: found)).Concat(Times(2, "New like", "A", "2027-05-02", id: less)))!;

        Assert.Equal("New love", recap.Discovery!.Title);
        Assert.Null(Build(Filler())!.Discovery);
    }

    [Theory]
    [InlineData("2027-04-01", 89, false)]
    [InlineData("2027-04-01", 90, true)]
    public void Comeback_was_quiet_for_90_days(string back, int gap, bool expected)
    {
        var last = DateOnly.ParseExact(back, "yyyy-MM-dd", CultureInfo.InvariantCulture).AddDays(-gap).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var recap = Build(Filler().Append(P("Back", "A", last)).Append(P("Back", "A", back)))!;

        Assert.Equal(expected ? "Back" : null, recap.Comeback?.Title);
    }

    [Fact]
    public void The_comeback_with_the_most_plays_after_the_gap_wins()
    {
        var recap = Build(Filler()
            .Concat(Times(9, "Loved before", "A", "2026-06-01")).Append(P("Loved before", "A", "2027-06-01"))
            .Append(P("Loved again", "B", "2026-06-01")).Concat(Times(4, "Loved again", "B", "2027-06-01")))!;

        Assert.Equal(("Loved again", 4), (recap.Comeback!.Title, recap.Comeback.Plays));
    }

    [Fact]
    public void A_year_that_starts_late_says_so() =>
        Assert.Equal(new DateOnly(2027, 1, 18), Build(Filler().Append(P("First", "A", "2027-01-18")))!.CountsFrom);

    [Fact]
    public void A_later_year_counts_from_the_first_of_January() =>
        Assert.Equal(new DateOnly(2028, 1, 1), Build(Filler().Concat(Filler(2028)).Append(P("First", "A", "2028-01-03")), 2028)!.CountsFrom);

    [Fact]
    public void Radio_and_audiobooks_are_not_songs()
    {
        var recap = Build(Filler().Concat(Times(60, "Station", "Radio", "2027-07-01", kind: "Radio")).Concat(Times(60, "Book", "Writer", "2027-07-01", kind: "Audiobook")))!;

        Assert.Equal(["Filler"], recap.TopSongs.Select(s => s.Title));
        Assert.Equal(["Nobody"], recap.TopArtists.Select(a => a.Name));
        Assert.Equal([6], recap.SongOfMonth.Keys);
    }

    [Fact]
    public void Minutes_come_from_the_saved_plays()
    {
        var streak = new Dictionary<DateOnly, double> { [new(2027, 6, 15)] = 99_999, [new(2027, 6, 16)] = 99_999 };

        var recap = Build(Filler().Concat(Times(2, "Other", "A", "2027-06-20", 6000)).Append(P("Station", "", "2027-06-21", 50_000, kind: "Radio")), streak: streak)!;

        Assert.Equal((50 * 180 + 12_000d, 2), (recap.Seconds, recap.Days));
        Assert.Equal((new DateOnly(2027, 6, 20), 12_000d), recap.BusiestDay);
    }

    [Fact]
    public void Without_the_streak_there_is_still_a_recap()
    {
        Assert.Equal(0, Build(Filler())!.LongestStreak);

        var days = Enumerable.Range(0, 4).ToDictionary(i => new DateOnly(2027, 6, 10).AddDays(i), _ => 3600d);
        foreach (var i in Enumerable.Range(0, 9)) days[new DateOnly(2026, 6, 10).AddDays(i)] = 3600; // the year before does not count
        Assert.Equal(4, Build(Filler(), streak: days)!.LongestStreak);
    }

    [Fact]
    public void A_list_for_a_playlist_has_at_most_fifty_songs()
    {
        var recap = Build(Enumerable.Range(0, 70).Select(i => P($"Song {i}", "A", "2027-03-01", 100 + i)))!;

        Assert.Equal(50, recap.TopSongs.Count);
        Assert.Equal("Song 69", recap.TopSongs[0].Title);
    }

    [Fact]
    public void A_row_with_a_broken_day_is_skipped()
    {
        var broken = P("Broken", "A", "2027-03-01");
        broken.DayKey = "";

        Assert.DoesNotContain(Build(Filler().Append(broken))!.TopSongs, s => s.Title == "Broken");
    }
}
