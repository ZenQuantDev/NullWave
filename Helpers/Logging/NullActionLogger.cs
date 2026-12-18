using System;
using Serilog;

namespace NullWave.Helpers.Logging;

/// <summary>
/// Structured user-action logger. Every call produces a single, consistently
/// formatted entry in UserActions.log and the main log.
/// </summary>
public static class NullActionLogger
{
    /// <summary>Writes one "[ACTION] name | Target | Source" line on the UserAction channel. The named helpers below (TrackAdded, SettingChanged, ...) all call this, so every user action is logged in one format.</summary>
    public static void User(string actionTemplate, string target, string source, params object[] args)
    => Log.ForContext("Channel", "UserAction")
          .ForContext("ActionSource", source)
          .Information($"[ACTION] {actionTemplate} | Target: {{Target}} | Source: {{ActionSource}}",
              [.. args, target ?? "None", source]);

    /// <summary>Logs that a track started playing, with its title and artist.</summary>
    public static void TrackPlayed(string trackId, string title, string artist, string source)
    => User("TrackPlayed title=\"{Title}\" artist=\"{Artist}\"", trackId, source, title, artist);

    /// <summary>Logs that a track was paused, with the position.</summary>
    public static void TrackPaused(string trackId, string positionDisplay, string source)
    => User("TrackPaused position={Position}", trackId, source, positionDisplay);

    /// <summary>Logs that playback of a track stopped.</summary>
    public static void TrackStopped(string trackId, string source)
    => User("TrackStopped", trackId, source);

    /// <summary>Logs that a track was added, and from which import source.</summary>
    public static void TrackAdded(string trackId, string importSource, string callerSource)
    => User("TrackAdded importSource={ImportSource}", trackId, callerSource, importSource);

    /// <summary>Logs that a track was removed.</summary>
    public static void TrackRemoved(string trackId, string source)
    => User("TrackRemoved", trackId, source);

    /// <summary>Logs that a track was edited, with the changed fields.</summary>
    public static void TrackEdited(string trackId, string changedFields, string source)
    => User("TrackEdited fields=[{ChangedFields}]", trackId, source, changedFields);

    /// <summary>Logs a favorite being switched on or off.</summary>
    public static void FavoriteToggled(string trackId, bool newValue, string source)
    => User("FavoriteToggled newValue={NewValue}", trackId, source, newValue);

    /// <summary>Logs the start of an import from a web address.</summary>
    public static void ImportStarted(string url, string source)
    => User("ImportStarted", url, source);

    /// <summary>Logs a finished import with the track id and how long it took.</summary>
    public static void ImportCompleted(string url, string trackId, long durationMs, string source)
    => User("ImportCompleted durationMs={DurationMs}", $"{url} -> {trackId}", source, durationMs);

    /// <summary>Logs a failed import with the error.</summary>
    public static void ImportFailed(string url, string error, string source)
    => User("ImportFailed error=\"{Error}\"", url, source, error);

    /// <summary>Logs a new playlist.</summary>
    public static void PlaylistCreated(string playlistId, string name, string source)
    => User("PlaylistCreated name=\"{Name}\"", playlistId, source, name);

    /// <summary>Logs a deleted playlist.</summary>
    public static void PlaylistDeleted(string playlistId, string source)
    => User("PlaylistDeleted", playlistId, source);

    /// <summary>Logs a track added to a playlist.</summary>
    public static void PlaylistTrackAdded(string playlistId, string trackId, string source)
    => User("PlaylistTrackAdded", $"playlist={playlistId} track={trackId}", source);

    // Graceful fallback value for clean parsing instead of "(no value logged)"
    /// <summary>Logs that a setting changed (the name only, not the value).</summary>
    public static void SettingChanged(string key, string source)
    => User("SettingChanged key={Key}", "None", source, key);

    /// <summary>Logs a search with its text and number of results.</summary>
    public static void SearchPerformed(string query, int resultCount, string source)
    => User("SearchPerformed results={ResultCount}", $"query=\"{query}\"", source, resultCount);

    /// <summary>Logs an error line on the Error channel, tagged with the part of the app that raised it.</summary>
    public static void Error(string callerSource, string message, string? context = null)
    => Log.ForContext("Channel", "Error")
          .ForContext("ErrorSource", callerSource)
          .Error("[{ErrorSource}] {Message}{Context}",
              callerSource, message,
              context is null ? string.Empty : $" | {context}");

    /// <summary>Same, with the exception attached.</summary>
    public static void Error(string callerSource, Exception ex, string? context = null)
    => Log.ForContext("Channel", "Error")
          .ForContext("ErrorSource", callerSource)
          .Error(ex, "[{ErrorSource}] {Message}{Context}",
              callerSource, ex.Message,
              context is null ? string.Empty : $" | {context}");

    /// <summary>Logs one "[STARTUP]" line (versions, found tools); shown in the in-app log and the support bundle.</summary>
    public static void StartupLine(string message)
    => Log.ForContext("Channel", "Startup")
          .Information("[STARTUP] {Message}", message);
}