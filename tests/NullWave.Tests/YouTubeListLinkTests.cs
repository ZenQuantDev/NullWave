using NullWave.Helpers;
using Xunit;

namespace NullWave.Tests;

public class YouTubeListLinkTests
{
    [Theory]
    [InlineData("https://www.youtube.com/watch?v=abc123DEF45&list=RDabc123DEF45&start_radio=1", YouTubeListKind.Mix)]
    [InlineData("https://www.youtube.com/watch?v=abc123DEF45&list=RDMM", YouTubeListKind.Mix)]
    [InlineData("https://youtu.be/abc123DEF45?list=RDabc123DEF45", YouTubeListKind.Mix)]
    [InlineData("https://www.youtube.com/watch?v=abc123DEF45&list=PLabcdef&index=3", YouTubeListKind.Playlist)]
    [InlineData("https://www.youtube.com/watch?v=abc123DEF45&list=LL", YouTubeListKind.Private)]
    [InlineData("https://www.youtube.com/watch?v=abc123DEF45&list=WL", YouTubeListKind.Private)]
    [InlineData("https://www.youtube.com/watch?v=abc123DEF45", YouTubeListKind.None)]
    [InlineData("https://soundcloud.com/a/b?list=RDx", YouTubeListKind.None)]
    [InlineData(null, YouTubeListKind.None)]
    public void Classify_table(string? url, YouTubeListKind expected)
        => Assert.Equal(expected, YouTubeListLink.Classify(url));

    // One rule for the add box, the import button and the downloader (they used to disagree).
    [Theory]
    [InlineData("https://www.youtube.com/playlist?list=RDCLAK5uy_abc", true)]
    [InlineData("https://www.youtube.com/watch?v=abc&list=PLx&start_radio=1", true)]
    [InlineData("https://www.youtube.com/watch?v=abc&list=RDabc", true)]
    [InlineData("https://www.youtube.com/playlist?list=PLabcdef", false)]
    [InlineData("https://www.youtube.com/watch?v=abc&list=rdlowercase", false)]
    [InlineData("not a url", false)]
    [InlineData(null, false)]
    public void IsMix_table(string? url, bool expected) => Assert.Equal(expected, YouTubeListLink.IsMix(url));

    [Fact]
    public void Default_normalize_strips_list_but_keepListParam_preserves_it()
    {
        const string mix = "https://www.youtube.com/watch?v=abc123DEF45&list=RDabc123DEF45&start_radio=1";
        Assert.DoesNotContain("list=", SourceDetector.NormalizeUrl(mix));
        Assert.Contains("list=RDabc123DEF45", SourceDetector.NormalizeUrl(mix, keepListParam: true));
    }

    // The id becomes a file name (yt_<id>.jpg), so path characters are refused, not trimmed.
    [Theory]
    [InlineData("https://www.youtube.com/watch?v=abc-DEF_123", "abc-DEF_123")]
    [InlineData("https://www.youtube.com/watch?v=../../x", null)]
    [InlineData(@"https://youtu.be/a\b", null)]
    public void Only_safe_video_ids_are_accepted(string url, string? expected)
        => Assert.Equal(expected, NullWave.Services.Metadata.YouTubeMetadataFetcher.ExtractYouTubeId(url));
}