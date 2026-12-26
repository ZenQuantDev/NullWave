using System;
using System.Collections.Generic;
using System.Linq;
using NullWave.Plugins.Contracts;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

public class ReleaseFilterTests
{
    private static readonly DateOnly Today = new(2027, 3, 1);
    private static ReleaseInfo Release(string title, int daysAgo, string kind = "single", string? id = null) => new(id ?? title + daysAgo, title, Today.AddDays(-daysAgo), kind);
    private static IReadOnlyList<ReleaseInfo> Fresh(params ReleaseInfo[] releases) => ReleaseFilter.Fresh(releases, DateOnly.MinValue, Today, new HashSet<string>(), _ => false);

    [Theory]
    [InlineData("New Song", true)]
    [InlineData("Album (10th Anniversary Edition)", false)]
    [InlineData("Album (Deluxe)", false)]
    [InlineData("Song - Remastered 2011", false)]
    [InlineData("Song (Live at Wembley)", false)]
    [InlineData("Album [The Remixes]", false)]
    [InlineData("Song (Karaoke Version)", false)]
    [InlineData("Song (sped up)", false)]
    [InlineData("Live Forever", true)]          // the word is part of the title
    [InlineData("Karaoke Queen", true)]
    [InlineData("Album (Taylor's Version)", true)] // recorded again: new
    [InlineData("Song (feat. Someone)", true)]
    public void Editions_are_not_new(string title, bool shown) => Assert.Equal(shown, Fresh(Release(title, 3)).Count == 1);

    [Fact]
    public void A_kind_is_read_in_any_case_and_an_unknown_one_is_left_out() =>
        Assert.Equal(["album", "single"], Fresh(Release("A", 1, "Album"), Release("B", 2, "SINGLE"), Release("C", 3, "mixtape")).Select(r => r.Kind));

    [Theory]
    [InlineData(0, true)]
    [InlineData(60, true)]
    [InlineData(61, false)]
    [InlineData(-1, false)] // not out yet
    public void Only_the_last_60_days_count(int daysAgo, bool shown) => Assert.Equal(shown, Fresh(Release("S", daysAgo)).Count == 1);

    [Fact]
    public void Nothing_from_before_the_day_of_following()
    {
        var kept = ReleaseFilter.Fresh([Release("Before", 6), Release("That day", 5), Release("After", 4)], Today.AddDays(-5), Today, new HashSet<string>(), _ => false);
        Assert.Equal(["After", "That day"], kept.Select(r => r.Title)); // the latest first
    }

    [Fact]
    public void Seen_ones_do_not_come_back() =>
        Assert.Equal("b", ReleaseFilter.Fresh([Release("A", 1, id: "a"), Release("B", 1, id: "b")], DateOnly.MinValue, Today, new HashSet<string> { "a" }, _ => false).Single().Id);

    [Fact]
    public void A_single_the_user_has_is_left_out_but_an_album_with_that_title_is_not()
    {
        var kept = ReleaseFilter.Fresh([Release("Have", 1), Release("Have", 2, "album")], DateOnly.MinValue, Today, new HashSet<string>(), t => t == "Have");
        Assert.Equal("album", kept.Single().Kind);
    }

    [Fact]
    public void One_title_is_shown_once_as_the_album() =>
        Assert.Equal("album", Fresh(Release("Same", 1), Release("same", 9, "album"), Release("Same", 20, "ep")).Single().Kind);
}
