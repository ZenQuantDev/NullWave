using System;

namespace NullWave.Helpers;

/// <summary>
/// Centralized UTC handling to prevent DateTimeKind mismatches.
/// </summary>
public static class UtcTime
{
    /// <summary>
    /// Ensures a DateTime is treated as UTC. 
    /// Local times are converted; Unspecified times are assumed UTC.
    /// </summary>
    public static DateTime AsUtc(DateTime d) => d.Kind switch
    {
        DateTimeKind.Utc => d,
        DateTimeKind.Local => d.ToUniversalTime(),
        _ => DateTime.SpecifyKind(d, DateTimeKind.Utc)
    };

    public static DateTime? AsUtc(DateTime? d) => d.HasValue ? AsUtc(d.Value) : null;

    /// <summary>
    /// True when <paramref name="stamp"/> lies less than <paramref name="span"/> back. A date in the future is never recent:
    /// it was saved while the computer's clock was wrong, and trusting it would put the next check off until that day.
    /// </summary>
    public static bool IsRecent(DateTime? stamp, TimeSpan span, DateTime? now = null) =>
        stamp is { } at && (now ?? DateTime.UtcNow) - at is var age && age >= TimeSpan.Zero && age < span;

    /// <summary>
    /// Generates a sortable, culture-invariant timestamp for filenames.
    /// </summary>
    public static string FileStamp() =>
        DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture);
}