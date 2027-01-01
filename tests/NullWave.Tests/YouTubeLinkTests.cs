using NullWave.Helpers;
using Xunit;

namespace NullWave.Tests;

/// <summary>One place reads the video id of a YouTube address; every form of link gives the same id.</summary>
public sealed class YouTubeLinkTests
{
    [Theory]
    [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXcQ")]
    [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXcQ&t=43s")]
    [InlineData("https://www.youtube.com/watch?list=PLabcdefghijklmnop&v=dQw4w9WgXcQ")]
    [InlineData("https://music.youtube.com/watch?v=dQw4w9WgXcQ&pp=abc")]
    [InlineData("https://m.youtube.com/watch?v=dQw4w9WgXcQ#top")]
    [InlineData("http://YouTube.com/watch?v=dQw4w9WgXcQ")]
    [InlineData("https://youtu.be/dQw4w9WgXcQ")]
    [InlineData("https://youtu.be/dQw4w9WgXcQ?si=abcdefghijk")]
    [InlineData("https://www.youtube.com/shorts/dQw4w9WgXcQ")]
    [InlineData("https://www.youtube.com/live/dQw4w9WgXcQ?feature=share")]
    [InlineData("https://www.youtube.com/embed/dQw4w9WgXcQ/")]
    [InlineData("youtube.com/watch?v=dQw4w9WgXcQ")]
    [InlineData(" youtu.be/dQw4w9WgXcQ ")]
    public void Every_form_of_a_video_link_gives_its_id(string url) => Assert.Equal("dQw4w9WgXcQ", YouTubeLink.IdOf(url));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("dQw4w9WgXcQ")]
    [InlineData("https://soundcloud.com/some-artist/some-song-name")]
    [InlineData("https://example.com/watch?v=dQw4w9WgXcQ")]
    [InlineData("https://notyoutube.com/watch?v=dQw4w9WgXcQ")]
    [InlineData("https://www.youtube.com/playlist?list=PLabcdefghijklmnop")]
    [InlineData("https://www.youtube.com/channel/UCabcdefghijklmnop")]
    [InlineData("https://www.youtube.com/watch?v=../../evil")]
    [InlineData("https://youtu.be/")]
    [InlineData("C:\\Music\\dQw4w9WgXcQ.mp3")]
    public void Anything_else_has_no_id(string? url) => Assert.Null(YouTubeLink.IdOf(url));
}
