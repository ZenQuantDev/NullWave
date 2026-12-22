using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NullWave.Helpers;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

public class EdgeSilenceTests
{
    private static byte[] Pcm(double seconds, short value) =>
        Enumerable.Repeat(BitConverter.GetBytes(value), (int)(seconds * LevelEnvelope.SampleRate)).SelectMany(b => b).ToArray();

    [Fact]
    public void Silence_is_counted_from_each_end_and_quiet_music_is_kept()
    {
        var pcm = Pcm(2, 0).Concat(Pcm(1, 200)).Concat(Pcm(3, 10)).ToArray(); // 200 = -44 dB, 10 = below -60 dB
        Assert.Equal(1.9, EdgeSilence.Silent(pcm, fromEnd: false), 2);
        Assert.Equal(2.9, EdgeSilence.Silent(pcm, fromEnd: true), 2);
        Assert.Equal(0, EdgeSilence.Silent(Pcm(1, 200), fromEnd: false));
        Assert.Equal(0, EdgeSilence.Silent(null, fromEnd: true));
        Assert.Equal(EdgeSilence.MaxSeconds, EdgeSilence.Silent(Pcm(20, 0), fromEnd: true));
    }

    [FfmpegTheory]
    [InlineData("mp3")]
    [InlineData("flac")]
    [InlineData("m4a")]
    public async Task A_real_file_is_measured_at_both_ends(string ext)
    {
        var file = Path.Combine(Path.GetTempPath(), "nw-edge-" + Guid.NewGuid().ToString("N") + "." + ext);
        try
        {
            // 3 s of silence, a 20 s tone, 4 s of silence
            var made = await ProcessRunner.RunAsync("ffmpeg", ["-v", "error", "-f", "lavfi", "-i", "sine=frequency=440:duration=20", "-af", "adelay=3000,apad=pad_dur=4", file], timeout: TimeSpan.FromSeconds(60));
            Assert.Equal(0, made.ExitCode);
            var (lead, tail) = await EdgeSilence.MeasureAsync(file);
            Assert.InRange(lead, 2.7, 3.1);
            Assert.InRange(tail, 3.7, 4.1);
        }
        finally { File.Delete(file); }
    }

    [Theory]
    [InlineData(10, 5, 0, false)]
    [InlineData(10, 5, 6, true)]   // 6 s of silence at the end: the fade starts before it
    [InlineData(5, 5, 0, true)]
    public void The_change_starts_earlier_by_the_silence_at_the_end(double remaining, double fade, double tail, bool expected) =>
        Assert.Equal(expected, AudioSettings.IsTransitionDue(remaining, fade, tail));
}
