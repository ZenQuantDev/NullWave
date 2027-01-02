using System;
using System.IO;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

// VLC counts the position in an MP3 in bytes. With a changing bitrate that is up to 3 s behind the sound (measured with
// "Flashing Lights", 02-Jan-2027), and the lyrics came late. The time it reports is right.
public sealed class PlaybackPositionTests
{
    [Theory]
    [InlineData(42_380, 237_440, 0.166f, 0.17849)]  // the time counts, not the bytes
    [InlineData(5_000, 0, 0.25f, 0.25)]             // no length (radio): what VLC says
    [InlineData(-1, 237_440, 0.25f, 0.25)]          // no time yet
    [InlineData(240_000, 237_440, 0.99f, 1)]
    public void The_position_follows_the_time(long time, long length, float position, double expected) =>
        Assert.Equal(expected, PlaybackService.Fraction(time, length, position), 4);

    // avformat jumps to the right second, but ignores the tags for even loudness.
    [Theory]
    [InlineData("song.mp3", false, true)]
    [InlineData("song.MP3", false, true)]
    [InlineData("song.mp3", true, false)]
    [InlineData("song.flac", false, false)]
    public void An_mp3_without_loudness_tags_gets_the_exact_reader(string name, bool tagged, bool exact)
    {
        var dir = Directory.CreateTempSubdirectory("nw-pos-").FullName;
        try
        {
            var path = Path.Combine(dir, name);
            var song = new byte[20 * 417];
            for (var i = 0; i < 20; i++) new byte[] { 0xFF, 0xFB, 0x90, 0x00 }.CopyTo(song, i * 417);
            File.WriteAllBytes(path, song);
            if (tagged)
            {
                using var f = TagLib.File.Create(path);
                f.Tag.ReplayGainTrackGain = -6;
                f.Save();
            }
            Assert.Equal(exact, PlaybackService.NeedsExactReader(path));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Theory]
    [InlineData("https://example.com/live.mp3")]
    [InlineData("C:/not/here.mp3")]
    public void A_stream_or_an_unreadable_file_keeps_the_normal_reader(string path) => Assert.False(PlaybackService.NeedsExactReader(path));
}
