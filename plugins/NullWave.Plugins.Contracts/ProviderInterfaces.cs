using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace NullWave.Plugins.Contracts;

// Every method may be called on a pool thread, with a timeout, through the host's fault boundary.
// Return null (or false / empty) for "no answer"; exceptions are caught and logged by the host.

/// <summary>Downloads audio for a URL it supports.</summary>
public interface IDownloadProvider : IProvider
{
    bool SupportsUrl(string url);
    Task<DownloadResult> DownloadAsync(string url, DownloadOptions options, CancellationToken ct = default);
}

public sealed class DownloadOptions
{
    public string Format { get; set; } = "mp3";
    public string Quality { get; set; } = "best";
    public string? OutputDirectory { get; set; }
}

public sealed class DownloadResult
{
    public bool Success { get; init; }
    public string? FilePath { get; init; }
    public string? ErrorMessage { get; init; }

    public static DownloadResult Failed(string error) => new() { Success = false, ErrorMessage = error };
    public static DownloadResult Succeeded(string path) => new() { Success = true, FilePath = path };
}

[Flags]
public enum MetadataCapabilities
{
    None = 0,
    Search = 1,
    TrackInfo = 2,
    ArtistInfo = 4,
    Tags = 8,
    Artwork = 16
}

/// <summary>Track and artist information. Callers check <see cref="Capabilities"/> before calling.</summary>
public interface IMetadataProvider : IProvider
{
    MetadataCapabilities Capabilities { get; }
    Task<TrackMatch?> SearchTrackAsync(string title, string artist, CancellationToken ct = default);
    Task<TrackDetails?> GetTrackInfoAsync(string title, string artist, CancellationToken ct = default);
    Task<ArtistDetails?> GetArtistInfoAsync(string artist, CancellationToken ct = default);
}

/// <summary>Current weather for a location. The host caches answers.</summary>
public interface IWeatherProvider : IProvider
{
    Task<WeatherReport?> GetCurrentWeatherAsync(double latitude, double longitude, CancellationToken ct = default);
}

/// <param name="Condition">Short main condition, OpenWeather style: Clear, Clouds, Rain, Snow, Thunderstorm, Drizzle, Mist...</param>
public sealed record WeatherReport(string Condition, double TemperatureC, string Description);

/// <summary>Sends listens to a service, after the user connected an account.</summary>
public interface IScrobbleProvider : IProvider
{
    bool IsConnected { get; }
    string? AccountName { get; }

    /// <summary>Starts connecting: the host opens <see cref="ScrobbleConnectStart.AuthorizeUrl"/> in the browser.</summary>
    Task<ScrobbleConnectStart?> BeginConnectAsync(CancellationToken ct = default);

    /// <summary>Finishes connecting after the user approved in the browser.</summary>
    Task<ScrobbleConnectResult> CompleteConnectAsync(string state, CancellationToken ct = default);

    Task DisconnectAsync(CancellationToken ct = default);

    Task<bool> ScrobbleAsync(TrackInfo track, DateTime playedAtUtc, CancellationToken ct = default);
}

public sealed record ScrobbleConnectStart(string AuthorizeUrl, string State);

public sealed record ScrobbleConnectResult(bool Success, string? AccountName = null, string? Error = null);

/// <summary>
/// A local language-model backend for Mood Mix, AI search and AI tagging. NullWave owns the prompts and
/// the parsing; the provider runs the model.
/// </summary>
public interface IMoodProvider : IProvider
{
    /// <summary>True when the backend answers.</summary>
    Task<bool> PingAsync(CancellationToken ct = default);
    Task<IReadOnlyList<string>> ListModelsAsync(CancellationToken ct = default);
    /// <summary>Downloads a model, reporting 0..1. Returns false on failure.</summary>
    Task<bool> PullModelAsync(string model, IProgress<double>? progress = null, CancellationToken ct = default);
    Task UnloadModelAsync(string model, CancellationToken ct = default);
    /// <summary>The model's raw text answer, or null on failure.</summary>
    Task<string?> GenerateAsync(ModelRequest request, CancellationToken ct = default);
}

public sealed record ModelRequest(string Model, string Prompt)
{
    /// <summary>Ask the backend to constrain the answer to JSON.</summary>
    public bool Json { get; init; } = true;
    public double Temperature { get; init; } = 0.4;
    public double TopP { get; init; } = 0.9;
    public int MaxTokens { get; init; } = 2048;
    public int ContextSize { get; init; } = 4096;
    /// <summary>How long the backend keeps the model loaded afterwards, e.g. "5m".</summary>
    public string KeepAlive { get; init; } = "5m";
}

/// <summary>Lyrics for a track. The host asks every enabled lyrics provider and keeps the best answer
/// (synced over plain), then caches it. Return null when the provider has nothing for this track.</summary>
public interface ILyricsProvider : IProvider
{
    Task<Lyrics?> GetLyricsAsync(TrackInfo track, CancellationToken ct = default);
}

/// <summary>Best first: the host prefers Synced over Plain over Instrumental.</summary>
public enum LyricsKind { Instrumental = 0, Plain = 1, Synced = 2 }

/// <param name="Lines">For Synced, each line's start time; for Plain, every time is zero. Empty for Instrumental.</param>
/// <param name="Source">The provider's display name, shown as credit.</param>
public sealed record Lyrics(LyricsKind Kind, IReadOnlyList<LyricsLine> Lines, string Source);

public sealed record LyricsLine(TimeSpan Time, string Text);
