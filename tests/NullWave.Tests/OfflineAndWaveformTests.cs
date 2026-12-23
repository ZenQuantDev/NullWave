using System;
using System.Linq;
using System.Threading.Tasks;
using System.IO;
using NullWave.Helpers;
using NullWave.Helpers.Audio;
using NullWave.Plugins.Contracts;
using NullWave.Services;
using NullWave.ViewModels;
using Xunit;

namespace NullWave.Tests;

public class OfflineAndWaveformTests
{
    [Fact]
    public void The_loudest_possible_sample_does_not_throw()
    {
        var peaks = Waveform.FromPcm([0x00, 0x80, 0x00, 0x40], 2); // -32768, 16384
        Assert.Equal([1f, 0.5f], peaks);
    }

    [Fact]
    public void Saved_artist_info_and_photo_are_found_again()
    {
        var dir = Directory.CreateTempSubdirectory("nw-artist").FullName;
        try
        {
            TrackDetailViewModel.SaveArtistInfo(dir, "AC/DC", new ArtistDetails("AC/DC") { Bio = "Band." });
            Assert.Equal("Band.", TrackDetailViewModel.SavedArtistInfo(dir, "AC/DC")?.Bio);
            Assert.Null(TrackDetailViewModel.SavedArtistInfo(dir, "Nobody"));

            File.WriteAllBytes(Path.Combine(dir, "artist_A_0123ABCD.jpg"), [1]);
            File.WriteAllBytes(Path.Combine(dir, "artist_A_B_0123ABCD.jpg"), [1]); // another artist
            Assert.EndsWith("artist_A_0123ABCD.jpg", TrackDetailViewModel.SavedArtistPhoto(dir, "A"));
            Assert.Null(TrackDetailViewModel.SavedArtistPhoto(dir, "B"));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task A_reset_circuit_takes_requests_again()
    {
        var breaker = new CircuitBreaker("offline-test", failureThreshold: 1);
        _ = await breaker.ExecuteAsync<int>(() => throw new System.Net.Http.HttpRequestException("No such host"));
        Assert.Equal(CircuitState.Open, breaker.State);
        breaker.Reset();
        Assert.Equal(CircuitState.Closed, breaker.State);
    }
}

public class InboxSettleTests
{
    [Fact]
    public void On_Linux_a_file_changed_a_moment_ago_counts_as_still_being_written()
    {
        if (OperatingSystem.IsWindows()) return; // Windows reports a copy in progress through the file lock instead
        var file = Path.Combine(Path.GetTempPath(), $"nw-settle-{Guid.NewGuid():N}.mp3");
        try
        {
            File.WriteAllText(file, "x");
            Assert.True(LibraryService.IsBeingWritten(file, TimeSpan.FromSeconds(3)));
            Assert.False(LibraryService.IsBeingWritten(file)); // a manual import does not wait
            File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddMinutes(-1));
            Assert.False(LibraryService.IsBeingWritten(file, TimeSpan.FromSeconds(3)));
            File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddHours(4)); // written while the clock was ahead
            Assert.False(LibraryService.IsBeingWritten(file, TimeSpan.FromSeconds(3)));
        }
        finally { File.Delete(file); }
    }
}

public class DurationCorrectionTests
{
    private static TimeSpan S(double s) => TimeSpan.FromSeconds(s);

    [Theory]
    [InlineData(0, 25, true, true)]      // nothing stored: take the measured length
    [InlineData(28.7, 25, true, true)]   // mono 64 kbps MP3 read 15 % long by the tag reader
    [InlineData(25, 25.4, true, false)]  // normal estimate noise
    [InlineData(100, 101.5, true, false)] // under 2 %
    [InlineData(28.7, 25, false, false)] // a stream keeps its length
    [InlineData(25, 0, true, false)]     // nothing measured yet
    public void The_measured_length_replaces_a_clearly_wrong_stored_one(double stored, double measured, bool local, bool expected)
        => Assert.Equal(expected, PlayerViewModel.ShouldCorrectDuration(S(stored), S(measured), local));
}

public class Mp3HeaderTests
{
    // MPEG-1 Layer III 44.1 kHz header FF FB, then bitrate/sample rate byte 40, channel byte C0 = mono; Info frame at offset 4 + 17.
    private static byte[] Mono(int frames, bool withInfo = true)
    {
        var b = new byte[600];
        b[0] = 0xFF; b[1] = 0xFB; b[2] = 0x40; b[3] = 0xC0;
        if (!withInfo) return b;
        "Info"u8.CopyTo(b.AsSpan(21));
        b[28] = 1; // flags: frame count present
        b[29] = (byte)(frames >> 24); b[30] = (byte)(frames >> 16); b[31] = (byte)(frames >> 8); b[32] = (byte)frames;
        return b;
    }

    [Fact]
    public void The_frame_count_gives_the_length_the_file_really_has()
        => Assert.Equal(959 * 1152.0 / 44100, Mp3Header.LengthFromFrameCount(Mono(959))!.Value.TotalSeconds, 3);

    [Fact]
    public void A_leading_id3_tag_is_skipped()
    {
        var tag = new byte[10 + 108]; tag[0] = (byte)'I'; tag[1] = (byte)'D'; tag[2] = (byte)'3'; tag[3] = 3; tag[9] = 108;
        var data = tag.Concat(Mono(959)).ToArray();
        Assert.Equal(25.05, Mp3Header.LengthFromFrameCount(data)!.Value.TotalSeconds, 2);
    }

    [Fact]
    public void No_info_frame_or_not_an_mp3_gives_nothing()
    {
        Assert.Null(Mp3Header.LengthFromFrameCount(Mono(959, withInfo: false)));
        Assert.Null(Mp3Header.LengthFromFrameCount(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27, 28, 29, 30, 31, 32, 33 }));
        Assert.Null(Mp3Header.LengthFromFrameCount(Array.Empty<byte>()));
    }

    [Fact]
    public void A_stated_length_far_from_the_estimate_is_not_trusted()
    {
        static TimeSpan s(double v) => TimeSpan.FromSeconds(v);
        Assert.Equal(s(25.05), Mp3Header.Prefer(s(28.7), s(25.05)));
        Assert.Equal(s(60), Mp3Header.Prefer(s(60), s(600)));
        Assert.Equal(s(25), Mp3Header.Prefer(TimeSpan.Zero, s(25)));
        Assert.Equal(s(60), Mp3Header.Prefer(s(60), null));
    }

    [Fact]
    public void The_real_mono_file_that_TagLib_misreads_is_read_right()
    {
        var path = Path.Combine(Path.GetTempPath(), $"nw-mono-{Guid.NewGuid():N}.mp3");
        try
        {
            File.WriteAllBytes(path, Mono(959));
            Assert.Equal(25.05, Mp3Header.LengthFromFrameCount(path)!.Value.TotalSeconds, 2);
        }
        finally { File.Delete(path); }
    }
}
