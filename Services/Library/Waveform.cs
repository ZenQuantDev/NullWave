using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Helpers;
using Serilog;

namespace NullWave.Services;

/// <summary>A picture of a file's loudness over its whole length: one peak (0..1) per bin, for the track editor's time picker.</summary>
public static class Waveform
{
    public const int SampleRate = 1000;

    /// <summary>Peaks of raw 16-bit little-endian mono samples, <paramref name="bins"/> of them, scaled so the loudest bin is 1 (silence stays 0).</summary>
    public static float[] FromPcm(ReadOnlySpan<byte> pcm, int bins)
    {
        var peaks = new float[Math.Max(0, bins)];
        var samples = pcm.Length / 2;
        if (peaks.Length == 0 || samples == 0) return peaks;
        float max = 0;
        for (var i = 0; i < samples; i++)
        {
            var bin = (int)((long)i * peaks.Length / samples);
            var v = Math.Abs(BitConverter.ToInt16(pcm.Slice(i * 2, 2)) / 32768f) /* divide first: Abs(short.MinValue) throws */;
            if (v > peaks[bin]) peaks[bin] = v;
            if (v > max) max = v;
        }
        if (max < 1e-4f) return new float[peaks.Length];
        for (var i = 0; i < peaks.Length; i++) peaks[i] /= max;
        return peaks;
    }

    /// <summary>Decodes the whole file with ffmpeg at 1 kHz mono (about 2 KB per second, so a 3-hour mix is 21 MB). Null when ffmpeg is missing or fails.</summary>
    public static async Task<float[]?> ComputeAsync(string path, int bins, CancellationToken ct = default)
    {
        if (!File.Exists(path)) return null;
        var psi = new ProcessStartInfo(PlatformHelper.ResolveExecutable("ffmpeg")) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true };
        foreach (var a in new[] { "-v", "quiet", "-nostdin", "-i", path, "-vn", "-ac", "1", "-ar", SampleRate.ToString(), "-f", "s16le", "-" })
            psi.ArgumentList.Add(a);
        try
        {
            using var process = Process.Start(psi);
            if (process == null) return null;
            using var killOnCancel = ct.Register(() => { try { process.Kill(true); } catch { /* already gone */ } });
            using var buffer = new MemoryStream();
            await process.StandardOutput.BaseStream.CopyToAsync(buffer, ct);
            await process.WaitForExitAsync(ct);
            return process.ExitCode == 0 && buffer.Length > 0 ? FromPcm(buffer.GetBuffer().AsSpan(0, (int)buffer.Length), bins) : null;
        }
        catch (OperationCanceledException) { return null; }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or IOException or InvalidOperationException)
        {
            Log.Debug("[Waveform] Could not read {Path}: {Message}", path, ex.Message);
            return null;
        }
    }
}
