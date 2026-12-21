using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Serilog;

namespace NullWave.Services;

public sealed record QueuedTrack(string TrackId, string Url, string Title, string Artist);
public sealed record QueuedPlaylist(string Url, int MixLimit);
public sealed record FailedDownload(string TrackId, string Url, string Title, string Artist, string Error, DateTime WhenUtc,
    bool IsPlaylist = false, int MixLimit = 0);

/// <summary>
/// Downloads that have not finished, and the ones that failed, in one small file next to the library. Written on every
/// change, so a crash or a power cut loses nothing: what is still listed at the next start is continued.
/// </summary>
public sealed class DownloadQueueStore
{
    private sealed class State
    {
        public List<QueuedTrack> Tracks { get; set; } = [];
        public List<QueuedPlaylist> Playlists { get; set; } = [];
        public List<FailedDownload> Failures { get; set; } = [];
    }

    private const int MaxFailures = 500;
    private readonly object _lock = new();
    private readonly string _path;
    private readonly State _state;

    public DownloadQueueStore(string path)
    {
        _path = path;
        _state = Load(path);
    }

    /// <summary>The list of failed downloads changed. May be raised from any thread.</summary>
    public event Action? FailuresChanged;

    public IReadOnlyList<QueuedTrack> Tracks { get { lock (_lock) return _state.Tracks.ToList(); } }
    public IReadOnlyList<QueuedPlaylist> Playlists { get { lock (_lock) return _state.Playlists.ToList(); } }
    public IReadOnlyList<FailedDownload> Failures { get { lock (_lock) return _state.Failures.ToList(); } }

    public void AddTrack(QueuedTrack track) => Change(s => { s.Tracks.RemoveAll(t => t.Url == track.Url); s.Tracks.Add(track); });
    public void RemoveTrack(string url) => Change(s => s.Tracks.RemoveAll(t => t.Url == url));
    public void AddPlaylist(QueuedPlaylist list) => Change(s => { s.Playlists.RemoveAll(p => p.Url == list.Url); s.Playlists.Add(list); });
    public void RemovePlaylist(string url) => Change(s => s.Playlists.RemoveAll(p => p.Url == url));

    public void AddFailure(FailedDownload failure)
    {
        Change(s =>
        {
            s.Failures.RemoveAll(f => f.Url == failure.Url);
            s.Failures.Insert(0, failure);
            if (s.Failures.Count > MaxFailures) s.Failures.RemoveRange(MaxFailures, s.Failures.Count - MaxFailures);
        });
        FailuresChanged?.Invoke();
    }

    /// <summary>Forgets a failure once the same link, or the same song from another link, has arrived.</summary>
    public void RemoveFailure(string url, string? title = null, string? artist = null)
    {
        var removed = 0;
        Change(s => removed = s.Failures.RemoveAll(f => f.Url == url
            || (!f.IsPlaylist && !string.IsNullOrWhiteSpace(title) && !string.IsNullOrWhiteSpace(artist)
                && string.Equals(f.Title, title, StringComparison.OrdinalIgnoreCase)
                && string.Equals(f.Artist, artist, StringComparison.OrdinalIgnoreCase))), () => removed > 0);
        if (removed > 0) FailuresChanged?.Invoke();
    }

    public void ClearFailures()
    {
        Change(s => s.Failures.Clear());
        FailuresChanged?.Invoke();
    }

    private void Change(Action<State> change, Func<bool>? worthSaving = null)
    {
        lock (_lock)
        {
            change(_state);
            if (worthSaving?.Invoke() == false) return;
            try
            {
                var tmp = _path + ".tmp";
                File.WriteAllText(tmp, JsonSerializer.Serialize(_state));
                File.Move(tmp, _path, overwrite: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Log.Warning(ex, "[DownloadQueue] Could not save the download queue");
            }
        }
    }

    private static State Load(string path)
    {
        try
        {
            if (File.Exists(path) && JsonSerializer.Deserialize<State>(File.ReadAllText(path)) is { } s)
            {
                s.Tracks ??= []; s.Playlists ??= []; s.Failures ??= [];
                return s;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            Log.Warning(ex, "[DownloadQueue] The saved download queue could not be read; starting with an empty one");
        }
        return new State();
    }
}
