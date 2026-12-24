using System;
using System.Buffers.Binary;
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

    private static TimeSpan? Stated(byte[] data) => Mp3Header.LengthFromFrameCount(data, data.Length, out _);

    [Fact]
    public void The_frame_count_gives_the_length_the_file_really_has()
        => Assert.Equal(959 * 1152.0 / 44100, Stated(Mono(959))!.Value.TotalSeconds, 3);

    [Fact]
    public void A_leading_id3_tag_is_skipped()
    {
        var tag = new byte[10 + 108]; tag[0] = (byte)'I'; tag[1] = (byte)'D'; tag[2] = (byte)'3'; tag[3] = 3; tag[9] = 108;
        var data = tag.Concat(Mono(959)).ToArray();
        Assert.Equal(25.05, Stated(data)!.Value.TotalSeconds, 2);
    }

    [Fact]
    public void No_info_frame_or_not_an_mp3_gives_nothing()
    {
        Assert.Null(Stated(Mono(959, withInfo: false)));
        Assert.Null(Stated(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27, 28, 29, 30, 31, 32, 33 }));
        Assert.Null(Stated(Array.Empty<byte>()));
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

    [Theory]
    [InlineData(600, 0, 25.05)]       // FFmpeg 8 and later: TagLib says double, but the stated bytes are the whole file
    [InlineData(600, 128, 25.05)]     // an old ID3 tag at the end does not count
    [InlineData(600, 600_000, 50.1)]  // two songs joined: the frame count is only for the first
    [InlineData(900_000, 0, 50.1)]    // cut off: the file is shorter than it says
    public void The_frame_count_is_trusted_when_the_stated_size_is_the_size_of_the_file(int stated, int after, double expected)
    {
        var song = Mono(959);
        song[28] = 3; // flags: frame count and byte count present
        song[33] = (byte)(stated >> 24); song[34] = (byte)(stated >> 16); song[35] = (byte)(stated >> 8); song[36] = (byte)stated;
        var path = Path.Combine(Path.GetTempPath(), $"nw-size-{Guid.NewGuid():N}.mp3");
        try
        {
            File.WriteAllBytes(path, [.. song, .. new byte[after]]);
            Assert.Equal(expected, Mp3Header.Length(path, TimeSpan.FromSeconds(50.1)).TotalSeconds, 2);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void The_files_page_shows_the_bitrate_of_the_audio()
    {
        // As FFmpeg 8 writes it: the Info frame is a 64 kbps frame (208 bytes), the audio is 128 kbps (417 bytes a frame).
        const int frames = 1500; // about 40 s
        var song = new byte[208 + frames * 417];
        new byte[] { 0xFF, 0xFB, 0x50, 0x00 }.CopyTo(song, 0);
        "Info"u8.CopyTo(song.AsSpan(36));
        song[43] = 3; // flags: frame count and byte count present
        BinaryPrimitives.WriteInt32BigEndian(song.AsSpan(44), frames);
        BinaryPrimitives.WriteInt32BigEndian(song.AsSpan(48), song.Length);
        for (var i = 0; i < frames; i++) new byte[] { 0xFF, 0xFB, 0x90, 0x00 }.CopyTo(song, 208 + i * 417);
        var path = Path.Combine(Path.GetTempPath(), $"nw-rate-{Guid.NewGuid():N}.mp3");
        try
        {
            File.WriteAllBytes(path, song);
            Assert.Contains("128 kbps", new NullWave.Services.FileSystem.FileBrowserService().ReadTags(path)!.Details);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void A_cover_in_the_tag_does_not_hide_the_frame_count()
    {
        var tag = new byte[10 + 40_000]; tag[0] = (byte)'I'; tag[1] = (byte)'D'; tag[2] = (byte)'3'; tag[3] = 3;
        tag[7] = 40_000 >> 14; tag[8] = (40_000 >> 7) & 0x7F; tag[9] = 40_000 & 0x7F;
        var path = Path.Combine(Path.GetTempPath(), $"nw-cover-{Guid.NewGuid():N}.mp3");
        try
        {
            File.WriteAllBytes(path, [.. tag, .. Mono(959)]);
            Assert.Equal(25.05, Mp3Header.Length(path, TimeSpan.FromSeconds(28.7)).TotalSeconds, 2);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void The_real_mono_file_that_TagLib_misreads_is_read_right()
    {
        var path = Path.Combine(Path.GetTempPath(), $"nw-mono-{Guid.NewGuid():N}.mp3");
        try
        {
            File.WriteAllBytes(path, Mono(959));
            Assert.Equal(25.05, Mp3Header.LengthFromFrameCount(path, out _)!.Value.TotalSeconds, 2);
        }
        finally { File.Delete(path); }
    }
}
