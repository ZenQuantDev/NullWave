using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Helpers;
using Serilog;

namespace NullWave.Services;

/// <summary>
/// Measures how loud a file is (EBU R128, through ffmpeg) and keeps one gain per file in <c>loudness.json</c>.
/// The gain only lowers loud tracks toward the ReplayGain reference, never raises quiet ones, so it cannot clip.
/// </summary>
public sealed class LoudnessScanner
{
    public const double ReferenceLufs = -18;   // ReplayGain 2.0 reference
    public const double MinGainDb = -12;       // a track this loud is a mastering outlier; do not crush it further

    private static readonly Regex Integrated = new(@"Integrated loudness:\s*I:\s*(-?\d+(?:\.\d+)?)\s*LUFS", RegexOptions.Compiled);

    /// <summary>The integrated loudness from ffmpeg's ebur128 summary, or null (no summary, or silence).</summary>
    public static double? ParseIntegratedLufs(string log)
    {
        var m = Integrated.Matches(log);
        // Silence prints -70 or "-inf"; the regex skips "-inf", and -70 is not music worth levelling.
        return m.Count > 0 && double.TryParse(m[^1].Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && v > -70 ? v : null;
    }

    /// <summary>The gain that brings a measured loudness (LUFS) to the reference level; only cuts, never boosts, and not below the minimum.</summary>
    public static double GainDb(double lufs) => Math.Clamp(ReferenceLufs - lufs, MinGainDb, 0);

    private readonly string _file;
    private readonly Func<string, CancellationToken, Task<double?>> _measure;
    private readonly object _lock = new();
    private Dictionary<string, Entry>? _entries;
    private int _running;

    private sealed record Entry(double GainDb, long Size, long Ticks);

    public LoudnessScanner(string? file = null, Func<string, CancellationToken, Task<double?>>? measure = null)
    {
        _file = file ?? Path.Combine(NullWavePaths.DataDir, "loudness.json");
        _measure = measure ?? MeasureWithFfmpegAsync;
    }

    /// <summary>The saved gain for this file in dB (0 or lower), or null when it was not scanned or has changed since.</summary>
    public double? TryGetGain(string path)
    {
        if (!Stamp(path, out var size, out var ticks)) return null;
        lock (_lock)
            return Load().TryGetValue(path, out var e) && e.Size == size && e.Ticks == ticks ? e.GainDb : null;
    }

    /// <summary>Scans the files that have no saved gain, one at a time. Only one run at a time; a second call returns at once.</summary>
    public async Task ScanAsync(IEnumerable<string> paths, CancellationToken ct = default)
    {
        if (Interlocked.Exchange(ref _running, 1) == 1) return;
        try
        {
            var todo = paths.Where(p => TryGetGain(p) == null && Stamp(p, out _, out _)).Distinct().ToList();
            if (todo.Count == 0) return;
            Log.Information("[Loudness] Scanning {Count} files", todo.Count);
            int done = 0;
            foreach (var path in todo)
            {
                ct.ThrowIfCancellationRequested();
                var lufs = await _measure(path, ct);
                // shortcut: a silent or unreadable file is not remembered and is tried again at the next scan; save a mark if that ever gets slow.
                if (lufs is { } l && Stamp(path, out var size, out var ticks))
                    lock (_lock) Load()[path] = new Entry(Math.Round(GainDb(l), 1), size, ticks);
                if (++done % 10 == 0) Save();
            }
            Save();
            Log.Information("[Loudness] Scan finished");
        }
        catch (OperationCanceledException) { Save(); }
        catch (Exception ex) { Log.Warning(ex, "[Loudness] Scan stopped"); }
        finally { Volatile.Write(ref _running, 0); }
    }

    private static bool Stamp(string path, out long size, out long ticks)
    {
        size = ticks = 0;
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists) return false;
            size = info.Length; ticks = info.LastWriteTimeUtc.Ticks;
            return true;
        }
        catch (IOException) { return false; }
    }

    private Dictionary<string, Entry> Load()   // call under _lock
    {
        if (_entries != null) return _entries;
        try { _entries = JsonSerializer.Deserialize<Dictionary<string, Entry>>(File.ReadAllText(_file)); }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { }
        return _entries ??= new();
    }

    private void Save()
    {
        try
        {
            string json;
            lock (_lock) json = JsonSerializer.Serialize(Load());
            var tmp = _file + ".tmp";
            File.WriteAllText(tmp, json);
            File.Move(tmp, _file, overwrite: true);
        }
        catch (Exception ex) { Log.Debug(ex, "[Loudness] Could not save {File}", _file); }
    }

    private static async Task<double?> MeasureWithFfmpegAsync(string path, CancellationToken ct)
    {
        var r = await ProcessRunner.RunAsync("ffmpeg",
            new[] { "-hide_banner", "-nostats", "-i", path, "-vn", "-af", "ebur128=framelog=quiet", "-f", "null", "-" },
            TimeSpan.FromMinutes(3), ct);
        return r.ExitCode == 0 ? ParseIntegratedLufs(r.StandardError) : null;
    }
}
