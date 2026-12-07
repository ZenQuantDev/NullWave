using System;
using System.Globalization;
using NullWave.Helpers;
using NullWave.Models;

namespace NullWave.Services;

/// <summary>
/// Turns "is something audible right now" samples into stored segments. Time comes from the caller's
/// monotonic clock, never from the playback position, so seeking adds nothing.
/// </summary>
public sealed class ListeningRecorder(Action<ListeningSegmentRecord> save, Func<DateTime>? utcNow = null, Func<TimeZoneInfo>? zone = null)
{
    public const double HeartbeatSeconds = 60;
    // A longer gap between samples means sleep or a stalled app, not listening.
    private const double MaxStepSeconds = 5;

    private readonly Func<DateTime> _utcNow = utcNow ?? (() => DateTime.UtcNow);
    // shortcut: TimeZoneInfo.Local is cached by .NET, a zone change is seen after restart.
    private readonly Func<TimeZoneInfo> _zone = zone ?? (() => TimeZoneInfo.Local);
    private ListeningSegmentRecord? _open;
    private double _savedSeconds;

    /// <param name="kind">Media type of what is audible, or null when nothing is.</param>
    /// <returns>True when a segment was written.</returns>
    public bool Tick(string? kind, TimeSpan elapsed)
    {
        if (kind == null) return Flush();

        var step = Math.Clamp(elapsed.TotalSeconds, 0, MaxStepSeconds);
        var now = _utcNow();
        var zone = _zone();
        var day = ListeningStreaks.DayKey(now, zone).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var wrote = false;
        if (_open != null && (_open.Kind != kind || _open.DayKey != day)) wrote = Flush();

        var nowMs = new DateTimeOffset(UtcTime.AsUtc(now)).ToUnixTimeMilliseconds();
        _open ??= new ListeningSegmentRecord
        {
            Id = Guid.NewGuid().ToString(),
            StartUtcMs = nowMs - (long)(step * 1000),
            DayKey = day,
            Kind = kind,
            ZoneId = TimeZoneInfo.TryConvertWindowsIdToIanaId(zone.Id, out var iana) ? iana : zone.Id
        };
        _open.Seconds += step;
        _open.EndUtcMs = nowMs;

        if (_open.Seconds - _savedSeconds < HeartbeatSeconds) return wrote;
        Write();
        return true;
    }

    /// <summary>Writes and closes the open segment (pause, stop, quit).</summary>
    public bool Flush()
    {
        if (_open == null) return false;
        var wrote = _open.Seconds > _savedSeconds;
        if (wrote) Write();
        _open = null;
        _savedSeconds = 0;
        return wrote;
    }

    private void Write()
    {
        save(_open!);
        _savedSeconds = _open!.Seconds;
    }
}
