using NullWave.Models;
using NullWave.Services;

namespace NullWave.Tests;

public class SponsorBlockArgsTests
{
    [Theory]
    [InlineData(true, TrackSource.YouTube, true, true)]
    [InlineData(false, TrackSource.YouTube, true, false)]
    [InlineData(true, TrackSource.YouTube, false, false)]   // no FFmpeg: it could not cut
    [InlineData(true, TrackSource.SoundCloud, true, false)] // SponsorBlock is YouTube-only
    public void Cuts_only_when_enabled_on_youtube_with_ffmpeg(bool on, TrackSource src, bool ffmpeg, bool expected) =>
        Assert.Equal(expected ? ["--sponsorblock-remove", "music_offtopic"] : [],
            DownloadService.SponsorBlockArgs(on, src, ffmpeg));
}
