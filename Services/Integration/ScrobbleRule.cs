using System;

namespace NullWave.Services.Integration;

/// <summary>
/// When a play counts as a Last.fm scrobble (Last.fm's own rule): the track is longer than
/// 30 seconds and has played the user's threshold of its length (Settings, 50% by default)
/// or 4 minutes, whichever comes first. Checked while the track plays, so a song skipped
/// after the threshold still counts.
/// </summary>
public static class ScrobbleRule
{
    public const double MinTrackSeconds = 30;
    public const double MaxRequiredSeconds = 240;

    /// <summary>True when the track is long enough to count and enough of it was played: the threshold share of its length (limited to 1-100%), capped at a maximum number of seconds.</summary>
    public static bool ShouldScrobble(double playedSeconds, double durationSeconds, double threshold)
    {
        if (durationSeconds <= MinTrackSeconds) return false;
        var required = Math.Min(durationSeconds * Math.Clamp(threshold, 0.01, 1.0), MaxRequiredSeconds);
        return playedSeconds >= required;
    }
}
