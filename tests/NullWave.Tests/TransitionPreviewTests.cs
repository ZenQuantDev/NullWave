using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Helpers;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

public sealed class TransitionPreviewTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("nw-transition-").FullName;
    public void Dispose() => Directory.Delete(_dir, true);

    private async Task<string> Sine(string name, int seconds, int rate, int channels)
    {
        var file = Path.Combine(_dir, name);
        var made = await ProcessRunner.RunAsync("ffmpeg", ["-v", "error", "-f", "lavfi", "-i", $"sine=frequency=440:duration={seconds}:sample_rate={rate}", "-ac", channels.ToString(), file], timeout: TimeSpan.FromSeconds(60));
        Assert.Equal(0, made.ExitCode);
        return file;
    }

    [FfmpegTheory]
    [InlineData(30, 18)] // 8 s of A, 2 s of both, 8 s of B
    [InlineData(6, 14)]  // A has only 4 s before the overlap
    public async Task The_preview_holds_the_end_the_overlap_and_the_start(int fromEnd, double length)
    {
        var a = await Sine("a.mp3", 40, 44100, 1);
        var b = await Sine("b.flac", 40, 48000, 2); // another rate and number of channels
        var file = await TransitionPreview.MakeAsync(a, b, new Transition(TimeSpan.FromSeconds(fromEnd), TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(2)), CancellationToken.None);
        Assert.NotNull(file);
        try
        {
            using var tags = TagLib.File.Create(file);
            Assert.InRange(tags.Properties.Duration.TotalSeconds, length - 0.2, length + 0.2);
        }
        finally { File.Delete(file!); }
    }

    [FfmpegFact]
    public async Task A_missing_file_gives_nothing() =>
        Assert.Null(await TransitionPreview.MakeAsync(Path.Combine(_dir, "no.mp3"), Path.Combine(_dir, "no2.mp3"), new Transition(TimeSpan.FromSeconds(30), TimeSpan.Zero, TimeSpan.FromSeconds(2)), CancellationToken.None));
}
