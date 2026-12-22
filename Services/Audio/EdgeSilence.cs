using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;

namespace NullWave.Services;

/// <summary>Silence at the start and end of local files, so a crossfade or gapless change blends music with music.
/// Needs ffmpeg; without it nothing is skipped.</summary>
public sealed class EdgeSilence
{
    public const int MaxSeconds = 10;
    private const double Threshold = 0.001;   // -60 dB: quiet intros and fading ends stay
    private const double Margin = 0.1;        // kept, so the first note is never clipped

    private readonly ConcurrentDictionary<string, (double Lead, double Tail)> _known = new(StringComparer.Ordinal);

    /// <summary>The seconds to skip at both ends; zeros until <see cref="Prepare"/> has finished for this file.</summary>
    public (double Lead, double Tail) Get(string? path) => path != null && _known.TryGetValue(path, out var e) ? e : default;

    /// <summary>Measures the file in the background, once per run. Cheap to call again.</summary>
    public void Prepare(string? path)
    {
        if (!string.IsNullOrEmpty(path) && _known.TryAdd(path, default)) _ = Task.Run(async () => _known[path] = await MeasureAsync(path));
    }

    /// <summary>Decodes only the first and last <see cref="MaxSeconds"/> seconds.</summary>
    internal static async Task<(double Lead, double Tail)> MeasureAsync(string path)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var start = await LevelEnvelope.DecodeAsync(path, [], MaxSeconds, timeout.Token);
        var end = await LevelEnvelope.DecodeAsync(path, ["-sseof", $"-{MaxSeconds}"], MaxSeconds + 1, timeout.Token);
        return (Silent(start, fromEnd: false), Silent(end, fromEnd: true));
    }

    /// <summary>Seconds of silence at one end of 16-bit mono samples, less a small margin.</summary>
    internal static double Silent(byte[]? pcm, bool fromEnd, int sampleRate = LevelEnvelope.SampleRate)
    {
        if (pcm == null) return 0;
        var samples = pcm.Length / 2;
        var quiet = 0;
        while (quiet < samples && Math.Abs(BitConverter.ToInt16(pcm, (fromEnd ? samples - 1 - quiet : quiet) * 2) / 32768.0) < Threshold) quiet++;
        return Math.Clamp((double)quiet / sampleRate - Margin, 0, MaxSeconds);
    }
}
