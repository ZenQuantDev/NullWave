using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

public class LoudnessScannerTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("nw-loud-").FullName;
    public void Dispose() { try { Directory.Delete(_dir, true); } catch { } }

    private string Song(string name, int bytes = 10)
    {
        var p = Path.Combine(_dir, name);
        File.WriteAllBytes(p, new byte[bytes]);
        return p;
    }

    private const string Summary = "[Parsed_ebur128_0 @ 0000] Summary:\n\n  Integrated loudness:\n    I:         -9.4 LUFS\n    Threshold: -19.4 LUFS\n\n  Loudness range:\n    LRA:  6.0 LU\n";

    [Fact]
    public void Reads_the_integrated_loudness_from_the_ffmpeg_summary()
        => Assert.Equal(-9.4, LoudnessScanner.ParseIntegratedLufs(Summary));

    [Theory]
    [InlineData("no summary here")]
    [InlineData("Integrated loudness:\n    I:         -inf LUFS")]
    [InlineData("Integrated loudness:\n    I:         -70.0 LUFS")]
    public void Silence_and_missing_summaries_give_no_value(string log)
        => Assert.Null(LoudnessScanner.ParseIntegratedLufs(log));

    [Theory]
    [InlineData(-9.4, -8.6)]    // loud: turned down toward -18
    [InlineData(-18, 0)]
    [InlineData(-25, 0)]        // quiet: never raised
    [InlineData(-2, -12)]       // limit
    public void Gain_only_lowers_loud_tracks_and_stops_at_the_limit(double lufs, double expected)
        => Assert.Equal(expected, LoudnessScanner.GainDb(lufs), 3);

    [Fact]
    public async Task Scans_once_saves_to_disk_and_scans_again_only_when_the_file_changes()
    {
        var song = Song("a.mp3");
        var json = Path.Combine(_dir, "loudness.json");
        var calls = 0;
        Task<double?> Measure(string _, System.Threading.CancellationToken __) { calls++; return Task.FromResult<double?>(-10); }

        var first = new LoudnessScanner(json, Measure);
        Assert.Null(first.TryGetGain(song));
        await first.ScanAsync(new[] { song });
        Assert.Equal(-8, first.TryGetGain(song));

        var reopened = new LoudnessScanner(json, Measure);   // the saved file is read back
        Assert.Equal(-8, reopened.TryGetGain(song));
        await reopened.ScanAsync(new[] { song });
        Assert.Equal(1, calls);

        File.WriteAllBytes(song, new byte[50]);              // a different file under the same name
        Assert.Null(reopened.TryGetGain(song));
        await reopened.ScanAsync(new[] { song });
        Assert.Equal(2, calls);
    }

    [Fact]
    public async Task A_failed_measurement_and_a_missing_file_save_nothing_and_do_not_stop_the_scan()
    {
        var bad = Song("bad.mp3");
        var good = Song("good.mp3", 20);
        var scanner = new LoudnessScanner(Path.Combine(_dir, "l.json"),
            (p, _) => Task.FromResult<double?>(p == bad ? null : -12));
        await scanner.ScanAsync(new[] { bad, Path.Combine(_dir, "gone.mp3"), good });
        Assert.Null(scanner.TryGetGain(bad));
        Assert.Equal(-6, scanner.TryGetGain(good));
    }
}
