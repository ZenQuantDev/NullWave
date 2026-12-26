using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Extensions.Time.Testing;
using NullWave.Models;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

public class SmartPlaylistServiceTests
{
    // 26 Oct 2026 in UTC
    private static readonly DateTimeOffset Now = new(2026, 10, 26, 12, 0, 0, TimeSpan.Zero);
    private static FakeTimeProvider Clock() => new(Now);

    private static Track MakeTrack(string title, int playCount, DateTime? lastPlayed,
        MediaType mediaType = MediaType.Music, DateTime? dateAdded = null) =>
        new() { Title = title, PlayCount = playCount, LastPlayed = lastPlayed, MediaType = mediaType,
                DateAdded = dateAdded ?? Now.UtcDateTime };

    private SmartPlaylistService CreateService(TimeProvider? clock = null)
    {
        return new SmartPlaylistService(null!, clock ?? TimeProvider.System);
    }

    [Fact]
    public void RecentlyAdded_excludes_radio_audiobooks_AND_stale_tracks()
    {
        // Fake "now" = 2026-10-26 -> the 30-day window cutoff is 2026-09-26.
        var clock = Clock();
        var tracks = new List<Track>
        {
            MakeTrack("Recent",    0, null, MediaType.Music,     dateAdded: Now.UtcDateTime.AddDays(-5)),  // inside 30d -> in
            MakeTrack("Stale",     0, null, MediaType.Music,     dateAdded: Now.UtcDateTime.AddDays(-60)), // outside 30d -> out (proves the window)
            MakeTrack("Radio",     0, null, MediaType.Radio),                                              // out by media type
            MakeTrack("Audiobook", 0, null, MediaType.Audiobook)                                           // out by media type
        };
        var service = CreateService(clock);
        var result = service.ResolveInternal(service.RecentlyAdded, tracks); // instance member, not static
        Assert.Single(result);
        Assert.Equal("Recent", result[0].Title);
    }

    [Fact]
    public void MostPlayed_requires_at_least_one_play()
    {
        var tracks = new List<Track>
        {
            MakeTrack("Never", 0, null),
            MakeTrack("Once", 1, null),
            MakeTrack("Twice", 2, null)
        };
        var service = CreateService();
        var result = service.ResolveInternal(SmartPlaylistService.MostPlayed, tracks);
        Assert.Equal(2, result.Count);
        Assert.DoesNotContain(result, t => t.Title == "Never");
    }

    [Fact]
    public void ForgottenFavorites_respects_90_day_boundary()
    {
        var clock = Clock();
        var tracks = new List<Track>
        {
            MakeTrack("Recent", 5, DateTime.Parse("2026-10-01T12:00:00Z")),
            MakeTrack("Old", 5, DateTime.Parse("2026-07-01T12:00:00Z")),
            MakeTrack("Exactly90Days", 5, DateTime.Parse("2026-07-28T12:00:00Z"))
        };
        var service = CreateService(clock);
        var result = service.ResolveInternal(service.ForgottenFavorites, tracks);
        Assert.Single(result);
        Assert.Equal("Old", result[0].Title);
    }

    [Fact]
    public void ForgottenFavorites_requires_at_least_two_plays()
    {
        var clock = Clock();
        var tracks = new List<Track>
        {
            MakeTrack("Once", 1, DateTime.Parse("2026-01-01T12:00:00Z")),
            MakeTrack("Twice", 2, DateTime.Parse("2026-01-01T12:00:00Z"))
        };
        var service = CreateService(clock);
        var result = service.ResolveInternal(service.ForgottenFavorites, tracks);
        Assert.Single(result);
        Assert.Equal("Twice", result[0].Title);
    }

    // Answers like LibraryService.CountPlays for one song that was played this many days ago; day keys come from the time.
    private static Func<DateTime, DateTime, IReadOnlyDictionary<Guid, (int Plays, int Days)>> CountsOf(Track song, int[] daysAgo) => (from, to) =>
    {
        var plays = daysAgo.Select(d => Now.UtcDateTime.AddDays(-d)).Where(t => t >= from && t < to).ToList();
        return plays.Count == 0 ? new() : new Dictionary<Guid, (int, int)> { [song.Id] = (plays.Count, plays.Select(t => t.Date).Distinct().Count()) };
    };

    [Theory]
    [InlineData(new[] { 60, 61, 62 }, true)]
    [InlineData(new[] { 60, 61 }, false)]             // too few plays
    [InlineData(new[] { 60, 60, 60 }, false)]         // one day only
    [InlineData(new[] { 60, 61, 62, 29 }, false)]     // played again
    [InlineData(new[] { 60, 61, 62, 0 }, false)]      // right now
    [InlineData(new[] { 60, 61, 31 }, true)]
    [InlineData(new[] { 60, 61, 30 }, false)]         // exactly 30 days ago is "now"
    [InlineData(new[] { 60, 61, 120 }, true)]         // exactly 120 days ago still counts
    [InlineData(new[] { 60, 61, 121 }, false)]
    public void Songs_loved_then_and_quiet_now(int[] daysAgo, bool expected)
    {
        var song = MakeTrack("S", 5, null);
        var service = new SmartPlaylistService(null!, Clock(), CountsOf(song, daysAgo));
        Assert.Equal(expected, service.ResolveInternal(service.MonthAgo, [song]).Count == 1);
    }

    [Theory]
    [InlineData(5, false)]
    [InlineData(29, false)]
    [InlineData(31, true)]
    public void Played_while_the_history_was_off_is_not_forgotten(int lastPlayedDaysAgo, bool expected)
    {
        var song = MakeTrack("S", 5, Now.UtcDateTime.AddDays(-lastPlayedDaysAgo));
        var service = new SmartPlaylistService(null!, Clock(), CountsOf(song, [60, 61, 62]));
        Assert.Equal(expected, service.ResolveInternal(service.MonthAgo, [song]).Count == 1);
    }

    [Fact]
    public void Most_plays_come_first_then_the_title_and_no_radio()
    {
        Track b = MakeTrack("B", 9, null), a = MakeTrack("A", 1, null), top = MakeTrack("Z", 1, null), radio = MakeTrack("R", 9, null, MediaType.Radio);
        var counts = new Dictionary<Guid, (int, int)> { [b.Id] = (3, 2), [a.Id] = (3, 2), [top.Id] = (7, 2), [radio.Id] = (20, 9), [Guid.NewGuid()] = (50, 9) }; // the last one is not in the library any more
        var service = new SmartPlaylistService(null!, Clock(), (_, to) => to < Now.UtcDateTime ? counts : new Dictionary<Guid, (int, int)>());
        Assert.Equal(["Z", "A", "B"], service.ResolveInternal(service.MonthAgo, [b, radio, a, top]).Select(t => t.Title));
    }

    [Fact]
    public void Without_a_history_the_list_does_not_exist() =>
        Assert.DoesNotContain(CreateService().All, d => d.Id == "smart.month-ago");
}