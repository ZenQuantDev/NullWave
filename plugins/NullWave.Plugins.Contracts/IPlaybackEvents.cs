using System;

namespace NullWave.Plugins.Contracts;

/// <summary>
/// What the player is doing. Raised off the UI thread; each handler runs in its own try/catch, so a failing handler
/// does not stop the others or the player.
/// </summary>
public interface IPlaybackEvents
{
    /// <summary>A track became the current track.</summary>
    event Action<TrackInfo>? TrackStarted;

    /// <summary>A track stopped being the current track (played out, skipped or replaced).</summary>
    event Action<TrackInfo>? TrackFinished;

    event Action<TrackInfo>? PlaybackPaused;

    event Action<TrackInfo>? PlaybackResumed;
}
