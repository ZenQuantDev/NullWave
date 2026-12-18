using System;

namespace NullWave.Helpers;

public static class DurationFormatter
{
    /// <summary>A track length as mm:ss (h:mm:ss from one hour); "-" for zero or negative.</summary>
    public static string Format(TimeSpan duration)
    {
        if (duration <= TimeSpan.Zero) return "-";
        int totalHours = (int)duration.TotalHours;
        return totalHours >= 1
            ? $"{totalHours}:{duration:mm\\:ss}"
            : duration.ToString(@"mm\:ss");
    }

    /// <summary>Total listening time as "Xh Ym", "Ym" or "<1m".</summary>
    public static string FormatListeningTime(TimeSpan total)
    {
        if (total.TotalHours >= 1) return $"{(int)total.TotalHours}h {total.Minutes}m";
        if (total.TotalMinutes >= 1) return $"{(int)total.TotalMinutes}m";
        return "<1m";
    }
}