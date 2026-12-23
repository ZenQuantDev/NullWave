using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace NullWave.Plugins.Contracts;

/// <summary>
/// The host interface provided to plugins at runtime.
/// Plugins use this to interact with NullWave's services and data.
/// </summary>
public interface IPluginHost
{
    /// <summary>NullWave version string</summary>
    string HostVersion { get; }

    /// <summary>Plugin's own manifest</summary>
    PluginManifest Manifest { get; }

    /// <summary>
    /// HTTP for the plugin. Requires the "network" permission; only hosts in "allowedDomains" (or their sub-domains)
    /// and a server the user typed into a setting with "allowsHost" are reachable, over http/https. Sends a NullWave
    /// User-Agent, times out after 15 s (never for the kind Mood), and stops calling a remote host for a while after
    /// repeated failures. A refused request throws <see cref="HttpRequestException"/>.
    /// </summary>
    HttpClient Http { get; }

    /// <summary>Player events: track started/finished, paused/resumed.</summary>
    IPlaybackEvents Events { get; }

    /// <summary>
    /// Read a setting: the stored value, else the "default" declared in plugin.json, else default(T).
    /// Settings declared as Secret are read from the key store.
    /// </summary>
    T? GetSetting<T>(string key);

    /// <summary>Write a setting. A declared setting is checked against its declaration (range, options, URL scheme);
    /// a value that does not fit is refused and false is returned.</summary>
    bool SetSetting<T>(string key, T value);

    /// <summary>Raised with the key after a setting changed, also when the user changed it in Settings.</summary>
    event Action<string>? SettingChanged;

    /// <summary>Read an API key. Requires AccessApiKeys and the name listed in the manifest's apiKeys.</summary>
    string? GetApiKey(string keyName);

    /// <summary>Store or delete (null) an API key. Same rule as <see cref="GetApiKey"/>: permission and declared name.</summary>
    void SetApiKey(string keyName, string? value);

    /// <summary>Log a message through NullWave's logging system</summary>
    void Log(LogLevel level, string message, Exception? exception = null);

    /// <summary>Show a toast notification to the user</summary>
    void ShowToast(string message, string type = "Info", int durationMs = 3000);

    /// <summary>Request user confirmation for a destructive or sensitive action</summary>
    Task<bool> ConfirmAsync(string title, string message);

    /// <summary>Open an http/https link in the user's browser. Other schemes are ignored.</summary>
    void OpenUrl(string url);

    /// <summary>Read-only snapshot of the user's library. Requires the "readLibrary" permission; empty without it.</summary>
    IReadOnlyList<TrackSnapshot> GetLibraryTracks();

    /// <summary>Download a file through <see cref="Http"/> (same domain rule) into a new temporary file and return its
    /// path. The plugin deletes the file when done. Files over 100 MB are refused.</summary>
    Task<string> DownloadToTempAsync(string url, CancellationToken ct = default);

    /// <summary>Execute an external process (requires ExecuteProcesses permission). Not available yet: always refused.</summary>
    Task<ProcessResult> RunProcessAsync(string executable, string[] args, TimeSpan timeout, CancellationToken ct = default);
}

/// <summary>Lightweight snapshot of a track for plugin consumption</summary>
public sealed record TrackSnapshot(
    Guid Id,
    string Title,
    string Artist,
    string? Album,
    TimeSpan? Duration,
    string? FilePath,
    string? Url,
    IReadOnlyList<string> Tags
);

/// <summary>Result of an external process execution</summary>
public sealed record ProcessResult(
    int ExitCode,
    string StandardOutput,
    string StandardError,
    bool TimedOut,
    bool Canceled
);
