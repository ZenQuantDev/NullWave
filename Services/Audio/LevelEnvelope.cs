using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Serilog;

namespace NullWave.Services;

/// <summary>
/// How loud a file is over time, in 100 ms steps (0..1, 1 = the louder parts of that file). Scenes read it at the playing position
/// to follow the music (W13, audio roadmap A8 option 1: analysed ahead with ffmpeg, so the output path is not touched).
/// </summary>
public sealed class LevelEnvelope
{
    public const int WindowMs = 100, SampleRate = 8000, MaxSeconds = 900;

    private readonly float[] _levels;

    private LevelEnvelope(float[] levels) => _levels = levels;

    public int Steps => _levels.Length;

    /// <summary>The level at a time, blended between the two nearest steps. 0 outside the file.</summary>
    public double At(double seconds)
    {
        if (_levels.Length == 0 || seconds < 0) return 0;
        var position = seconds * 1000.0 / WindowMs;
        var i = (int)position;
        if (i >= _levels.Length) return 0;
        var next = i + 1 < _levels.Length ? _levels[i + 1] : _levels[i];
        return _levels[i] + (next - _levels[i]) * (position - i);
    }

    /// <summary>Builds the envelope from raw 16-bit little-endian mono samples. Levels are RMS per step, divided by the file's
    /// 95th-percentile step, so a quiet file moves a scene as much as a loud one.</summary>
    public static LevelEnvelope FromPcm(ReadOnlySpan<byte> pcm, int sampleRate = SampleRate, int windowMs = WindowMs)
    {
        var perStep = Math.Max(1, sampleRate * windowMs / 1000);
        var samples = pcm.Length / 2;
        var steps = (samples + perStep - 1) / perStep;
        var rms = new double[steps];
        for (var s = 0; s < steps; s++)
        {
            double sum = 0;
            var from = s * perStep;
            var to = Math.Min(samples, from + perStep);
            for (var i = from; i < to; i++)
            {
                double v = BitConverter.ToInt16(pcm.Slice(i * 2, 2)) / 32768.0;
                sum += v * v;
            }
            rms[s] = Math.Sqrt(sum / Math.Max(1, to - from));
        }
        if (steps == 0) return new LevelEnvelope([]);
        var reference = rms.OrderBy(v => v).ElementAt((int)Math.Min(steps - 1, steps * 0.95));
        if (reference < 1e-4) return new LevelEnvelope(new float[steps]);   // silence stays at 0
        return new LevelEnvelope(rms.Select(v => (float)Math.Min(1.0, v / reference)).ToArray());
    }

    /// <summary>Decodes the file with ffmpeg (8 kHz mono, at most 15 minutes) and builds the envelope. Null when the file is
    /// missing, ffmpeg is not installed or it fails; the scene then simply does not react.</summary>
    public static async Task<LevelEnvelope?> ComputeAsync(string path, CancellationToken ct = default)
        => await DecodeAsync(path, [], MaxSeconds, ct) is { } pcm ? FromPcm(pcm) : null;

    /// <summary>16-bit mono samples of (a part of) the file, or null when it cannot be read.
    /// <paramref name="seek"/>: ffmpeg options placed before the input. <paramref name="maxSeconds"/>: null for the whole file.</summary>
    internal static async Task<byte[]?> DecodeAsync(string path, string[] seek, int? maxSeconds, CancellationToken ct, int sampleRate = SampleRate)
    {
        if (!File.Exists(path)) return null;
        var psi = new ProcessStartInfo(NullWave.Helpers.PlatformHelper.ResolveExecutable("ffmpeg"))
        {
            RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true,
        };
        string[] limit = maxSeconds is { } seconds ? ["-t", seconds.ToString()] : [];
        foreach (var a in (string[])["-v", "quiet", "-nostdin", .. seek, "-i", path, "-vn", "-ac", "1", "-ar", sampleRate.ToString(), .. limit, "-f", "s16le", "-"])
            psi.ArgumentList.Add(a);
        try
        {
            using var process = Process.Start(psi);
            if (process == null) return null;
            using var killOnCancel = ct.Register(() => { try { process.Kill(true); } catch { /* already gone */ } });
            using var buffer = new MemoryStream();
            await process.StandardOutput.BaseStream.CopyToAsync(buffer, ct);
            await process.WaitForExitAsync(ct);
            return process.ExitCode == 0 && buffer.Length > 0 ? buffer.ToArray() : null;
        }
        catch (OperationCanceledException) { return null; }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or IOException or InvalidOperationException)
        {
            Log.Debug("[LevelEnvelope] Could not analyse {Path}: {Message}", path, ex.Message);
            return null;
        }
    }
}
