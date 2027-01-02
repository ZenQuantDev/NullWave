using NullWave.Models;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

public class SpotifyPageParserTests
{
    // Layout copied from a real track page (Axolotl by C418). Replace with a saved page
    // (Invoke-WebRequest <url> | Select-Object -ExpandProperty Content) to confirm the raw HTML.
    private const string TrackHtml = """
        <html><head>
        <meta property="og:type" content="music.song"/>
        <meta property="og:title" content="Axolotl"/>
        <meta property="og:description" content="C418 · Axolotl · Song · 2018"/>
        <meta name="music:musician_description" content="C418"/>
        <meta name="music:duration" content="303"/>
        </head></html>
        """;

    private const string AlbumHtml = """
        <html><head>
        <meta property="og:type" content="music.album"/>
        <meta property="og:title" content="Axolotl - Single by C418 | Spotify"/>
        <meta property="og:description" content="C418 · single · 2018 · 1 songs"/>
        <meta name="music:song" content="https://open.spotify.com/track/0DDrhNi7QBhJkSK3lL9ghD"/>
        </head></html>
        """;

    [Fact]
    public void Track_page_gives_title_artist_and_duration()
    {
        var page = SpotifyPageParser.Parse(TrackHtml);

        Assert.Equal(SpotifyPageKind.Track, page.Kind);
        Assert.Equal("Axolotl", page.Title);
        Assert.Equal("C418", page.Artist);
        Assert.Equal(303, page.DurationSeconds);
    }

    [Fact]
    public void Spotify_is_asked_under_NullWaves_own_name() => // a browser's name gets a page without title and artist
        Assert.Equal(NullWave.Helpers.AppVersionInfo.UserAgent, SpotifyBridgeService.Http.DefaultRequestHeaders.UserAgent.ToString());

    [Fact]
    public void An_album_link_is_named_as_such()
    {
        Assert.True(SpotifyBridgeService.ReadPage(AlbumHtml).IsList);
        var song = SpotifyBridgeService.ReadPage(TrackHtml);
        Assert.Equal((false, "Axolotl", "C418"), (song.IsList, song.SpotifyTitle, song.SpotifyArtist));
        Assert.False(SpotifyBridgeService.ReadPage("<html></html>").IsList);
    }

    [Theory] // the first result of a search can be a long mix of the artist's songs
    [InlineData(326, new[] { 1429, 321, 326 }, 1)]
    [InlineData(225, new[] { 244, 235, 225 }, 0)] // a video is often a little longer: YouTube's order counts
    [InlineData(200, new[] { 3600, 90, 260 }, 2)] // nothing fits: the closest
    [InlineData(0, new[] { 1429, 321 }, 0)]       // Spotify's page names no length
    public void The_YouTube_match_has_about_the_length_of_the_song(int song, int[] results, int expected)
    {
        var hits = results.Select((s, i) => new SearchHit(TrackSource.YouTube, $"{i}", "", "", TimeSpan.FromSeconds(s), null)).ToList();
        Assert.Equal($"{expected}", SpotifyBridgeService.BestMatch(hits, song, "", "")?.Url);
    }

    [Theory] // YouTube put a remix of the same length first (seen 02-Jan-2027)
    [InlineData("In the End", "Linkin Park", new[] { "Linkin Park - In The End (Mellen Gi & Tommee Profitt Remix)", "In the End" }, 1)]
    [InlineData("In the End - Live", "Linkin Park", new[] { "In the End", "In the End (Live in Texas)" }, 1)]
    [InlineData("Live Forever", "Oasis", new[] { "Oasis - Live Forever", "Live Forever (Karaoke)" }, 0)]
    [InlineData("Lightning Crashes", "Live", new[] { "Live - Lightning Crashes", "Lightning Crashes" }, 0)] // the band is called that
    [InlineData("In the End", "Linkin Park", new[] { "In the End (Remix)", "In the End (Cover)" }, 0)]       // nothing better
    public void The_YouTube_match_is_the_same_version_of_the_song(string title, string artist, string[] results, int expected)
    {
        var hits = results.Select((t, i) => new SearchHit(TrackSource.YouTube, $"{i}", t, "", TimeSpan.FromSeconds(216), null)).ToList();
        Assert.Equal($"{expected}", SpotifyBridgeService.BestMatch(hits, 216, title, artist)?.Url);
        Assert.Equal($"{expected}", SpotifyBridgeService.BestMatch(hits, 0, title, artist)?.Url); // also when Spotify names no length
    }

    [Fact]
    public void A_remix_of_the_right_length_is_better_than_an_hour_long_mix()
    {
        SearchHit Hit(string title, int seconds) => new(TrackSource.YouTube, title, title, "", TimeSpan.FromSeconds(seconds), null);
        Assert.Equal("Song (Remix)", SpotifyBridgeService.BestMatch([Hit("Song", 3600), Hit("Song (Remix)", 216)], 216, "Song", "Band")?.Url);
    }

    [Fact]
    public void No_YouTube_result_is_no_match() => Assert.Null(SpotifyBridgeService.BestMatch([], 200, "", ""));

    [Fact]
    public void The_length_of_the_song_comes_from_its_page() =>
        Assert.Equal(214, SpotifyBridgeService.ReadPage("<meta property=\"og:title\" content=\"A\"/><meta name=\"music:duration\" content=\"214\"/>").Seconds);

    [Fact]
    public void Album_page_strips_suffix_and_lists_tracks()
    {
        var page = SpotifyPageParser.Parse(AlbumHtml);

        Assert.Equal(SpotifyPageKind.Album, page.Kind);
        Assert.Equal("Axolotl", page.Title);
        Assert.Equal("C418", page.Artist);
        Assert.Single(page.TrackUrls);
        Assert.EndsWith("0DDrhNi7QBhJkSK3lL9ghD", page.TrackUrls[0]);
    }

    [Theory]
    [InlineData("Currents - Album by Tame Impala | Spotify", "Currents")]
    [InlineData("Cookie Clicker - EP by C418 | Spotify", "Cookie Clicker")]
    [InlineData("Minecraft - Volume Alpha - Album by C418 | Spotify", "Minecraft - Volume Alpha")]
    [InlineData("Already Clean", "Already Clean")]
    public void Album_title_suffix_is_removed(string ogTitle, string expected)
    {
        var html = $"<meta property=\"og:title\" content=\"{ogTitle}\"/>";

        Assert.Equal(expected, SpotifyPageParser.Parse(html).Title);
    }

    [Fact]
    public void Attribute_order_and_html_entities_do_not_matter()
    {
        var html = "<meta content=\"Rock &amp; Roll\" property=\"og:title\"/>";

        Assert.Equal("Rock & Roll", SpotifyPageParser.Parse(html).Title);
    }

    [Theory]
    [InlineData("")]
    [InlineData("<html></html>")]
    public void Missing_tags_give_unknown_and_empty(string html)
    {
        var page = SpotifyPageParser.Parse(html);

        Assert.Equal(SpotifyPageKind.Unknown, page.Kind);
        Assert.Equal(string.Empty, page.Title);
        Assert.Empty(page.TrackUrls);
    }

    [Fact]
    public void CleanUrl_removes_tracking_query()
    {
        var clean = SpotifyPageParser.CleanUrl("https://open.spotify.com/album/4UMfKzi3CJKGDVZU7k9Wvr?si=f3f7624f55d348c0");

        Assert.Equal("https://open.spotify.com/album/4UMfKzi3CJKGDVZU7k9Wvr", clean);
    }
}