using System.Collections.Generic;
using System.Linq;
using NullWave.Models;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

public class PlaylistDiffTests
{
    private static PlaylistEntry E(string url, bool gone = false) => new("T", "A", url, TrackSource.YouTube, null, true, gone);
    private static FollowedEntry F(string url, FollowedState state = FollowedState.There) => new(url, state);
    private static List<FollowedEntry> Saved(int n) => Enumerable.Range(0, n).Select(i => F($"u/{i}")).ToList();
    private static List<PlaylistEntry> Now(int n) => Enumerable.Range(0, n).Select(i => E($"u/{i}")).ToList();

    [Fact]
    public void New_gone_missing_and_back_are_told_apart()
    {
        var c = PlaylistDiff.Compare([F("u/a"), F("u/b"), F("u/c"), F("u/d", FollowedState.NotInList), F("u/e", FollowedState.Gone), F("u/f")],
            [E("u/a"), E("u/f"), E("u/b", gone: true), E("u/d"), E("u/e", gone: true), E("u/new"), E("u/new"), E("u/dead", gone: true)], 0);
        Assert.False(c.Rejected);
        Assert.Equal(["u/new"], c.New.Select(e => e.Url)); // once, and not the one that is dead already
        Assert.Equal(["u/b"], c.Gone);
        Assert.Equal(["u/c"], c.Missing);
        Assert.Equal(["u/d"], c.Back);
    }

    // Real answers of YouTube through yt-dlp, 26-Dec-2026, except the last three.
    [Theory]
    [InlineData(0, "", true)]
    [InlineData(1, "ERROR: [youtube] Zz0Zz0Zz0Zw: This video is unavailable", false)]                  // never existed
    [InlineData(1, "ERROR: [youtube] r7hmhzlRSfA: Video unavailable. This video is not available", true)] // blocked here; others can play it
    [InlineData(1, "ERROR: [youtube] x: Video unavailable. The uploader has not made this video available in your country", true)]
    [InlineData(1, "ERROR: [youtube] x: Private video. Sign in if you've been granted access to this video", false)]
    [InlineData(1, "ERROR: Unable to download webpage: getaddrinfo failed", null)]
    public void Only_a_video_that_is_really_gone_counts_as_gone(int exitCode, string error, bool? expected) =>
        Assert.Equal(expected, DownloadService.StillOnline(exitCode, error));

    [Theory]
    [InlineData(100, 0, 0, true)]     // empty
    [InlineData(100, 49, 0, true)]    // more than half lost
    [InlineData(100, 50, 0, false)]
    [InlineData(100, 49, 2, true)]
    [InlineData(100, 49, 3, false)]   // the same for 3 days: believed
    [InlineData(100, 0, 30, true)]    // empty is never believed
    [InlineData(1, 0, 0, true)]
    [InlineData(0, 0, 0, false)]      // it was empty before
    public void A_reading_that_lost_too_much_changes_nothing(int before, int now, int shortDays, bool rejected)
    {
        var c = PlaylistDiff.Compare(Saved(before), Now(now), shortDays);
        Assert.Equal(rejected, c.Rejected);
        if (rejected) Assert.Empty(c.Missing);
    }

    [Fact]
    public void A_list_that_is_suddenly_all_dead_is_not_believed_at_once() =>
        Assert.True(PlaylistDiff.Compare(Saved(10), Now(10).Select(e => e with { Gone = true }).ToList(), 0).Rejected);

    [Fact]
    public void Links_that_differ_only_in_case_are_two_songs() =>
        Assert.Single(PlaylistDiff.Compare([F("u/aB")], [E("u/aB"), E("u/Ab")], 0).New);
}
