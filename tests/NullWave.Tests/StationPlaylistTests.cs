using NullWave.Helpers;
using Xunit;

namespace NullWave.Tests;

public class StationPlaylistTests
{
    [Theory]
    [InlineData("https://api.somafm.com/groovesalad256.pls", true)]
    [InlineData("http://x.example/listen.M3U?sid=1", true)]
    [InlineData("https://x.example/live.m3u8", false)]  // HLS: LibVLC plays it itself
    [InlineData("https://x.example/stream", false)]
    [InlineData("C:\\music\\list.pls", false)]
    public void Only_web_playlists_are_opened_first(string url, bool expected) => Assert.Equal(expected, StationPlaylist.IsPlaylist(url));

    [Theory]
    [InlineData("[playlist]\r\nnumberofentries=2\r\nFile1=https://ice6.example/a?x=1\r\nTitle1=A\r\nFile2=https://ice4.example/a\r\n", "https://ice6.example/a?x=1")]
    [InlineData("#EXTM3U\n#EXTINF:-1,Name\nhttp://ice.example/b\n", "http://ice.example/b")]
    [InlineData("[playlist]\nFile1=file:///C:/Windows/win.ini\nFile2=C:\\a.mp3\nFile3=https://ok.example/c\n", "https://ok.example/c")]
    [InlineData("<html>not found</html>", null)]
    [InlineData("", null)]
    public void The_first_web_stream_is_taken(string text, string? expected) => Assert.Equal(expected, StationPlaylist.FirstStream(text));
}
