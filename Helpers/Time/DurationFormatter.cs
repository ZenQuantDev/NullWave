using System;

namespace NullWave.Helpers;

public static class DurationFormatter
{
    /// <summary>A track length as m:ss, or h:mm:ss from one hour.</summary>
    public static string Format(TimeSpan duration) =>
        duration.TotalHours >= 1 ? $"{(int)duration.TotalHours}:{duration:mm\\:ss}" : duration.ToString(@"m\:ss");

    /// <summary>Total listening time as "Xh Ym", "Ym" or "<1m".</summary>
    public static string FormatListeningTime(TimeSpan total)
    {
        if (total.TotalHours >= 1) return $"{(int)total.TotalHours}h {total.Minutes}m";
        if (total.TotalMinutes >= 1) return $"{(int)total.TotalMinutes}m";
        return "<1m";
    }
}