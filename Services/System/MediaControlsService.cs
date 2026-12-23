using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows.Input;
using Avalonia.Threading;
using NullWave.Models;
using NullWave.ViewModels;
using Serilog;
using Tmds.DBus.Protocol;

namespace NullWave.Services;

public enum MediaButton { Play, Pause, PlayPause, Stop, Next, Previous }

/// <summary>What the OS media flyout shows. Built on the UI thread, read by backend threads (immutable).</summary>
internal sealed record MediaSnapshot(Guid? TrackId, string Title, string Artist, string? Album, string? ArtPath,
    TimeSpan Duration, TimeSpan Position, PlaybackState State, bool CanSeek, double Volume = 1)
{
    public static readonly MediaSnapshot Empty = new(null, "", "", null, null, TimeSpan.Zero, TimeSpan.Zero, PlaybackState.Stopped, false);
    public bool HasTrack => TrackId != null;
}

/// <summary>An OS media-controls publisher (SMTC on Windows, MPRIS on Linux). Called on the UI thread.</summary>
internal interface IMediaControlsBackend : IDisposable
{
    /// <param name="positionOnly">Only the playback position moved; metadata is unchanged.</param>
    /// <param name="seeked">The position jumped (user seek), not normal playback progress.</param>
    void Update(MediaSnapshot s, bool positionOnly, bool seeked);
}

/// <summary>Pure mappings shared by the backends; no OS calls, so they are unit-tested directly.</summary>
internal static class MediaControlsMap
{
    /// <summary>Builds what the OS media overlay shows. For radio the current song replaces the title/artist and the station name becomes the album; seeking is off for radio and unknown lengths.</summary>
    public static MediaSnapshot Snapshot(Track? t, PlaybackState state, float positionFraction, string? nowTitle, string? nowArtist, string? artPath,
        float volume = 1)
    {
        if (t == null) return MediaSnapshot.Empty with { Volume = volume };
        var duration = t.Duration > TimeSpan.Zero ? t.Duration : TimeSpan.Zero;
        var radioNow = t.MediaType == MediaType.Radio && !string.IsNullOrWhiteSpace(nowTitle);
        return new MediaSnapshot(t.Id,
            radioNow ? nowTitle! : t.Title ?? "",
            radioNow ? nowArtist ?? "" : t.Artist ?? "",
            radioNow ? t.Title : t.Album,
            string.IsNullOrEmpty(artPath) ? null : artPath,
            duration,
            TimeSpan.FromTicks((long)(Math.Clamp(positionFraction, 0f, 1f) * duration.Ticks)),
            state,
            CanSeek: duration > TimeSpan.Zero && t.MediaType != MediaType.Radio,
            Volume: volume);
    }

    /// <summary>Which player command a media button runs; null when it would do nothing (Play while playing).</summary>
    public static ICommand? CommandFor(MediaButton b, bool isPlaying, ICommand playPause, ICommand stop, ICommand next, ICommand previous) => b switch
    {
        MediaButton.Play => isPlaying ? null : playPause,
        MediaButton.Pause => isPlaying ? playPause : null,
        MediaButton.PlayPause => playPause,
        MediaButton.Stop => stop,
        MediaButton.Next => next,
        MediaButton.Previous => previous,
        _ => null,
    };

    // Windows.Media.SystemMediaTransportControlsButton and MediaPlaybackStatus values (Windows.Media.winmd).
    /// <summary>Maps a Windows media-key code to a button (0 play, 1 pause, 2 stop, 6 next, 7 previous); null for others.</summary>
    public static MediaButton? FromSmtcButton(int b) => b switch
    {
        0 => MediaButton.Play, 1 => MediaButton.Pause, 2 => MediaButton.Stop, 6 => MediaButton.Next, 7 => MediaButton.Previous, _ => null,
    };

    /// <summary>Maps the player state to the Windows playback status (0 closed, 2 stopped, 3 playing, 4 paused).</summary>
    public static int SmtcStatus(MediaSnapshot s) => !s.HasTrack ? 0 /*Closed*/ : s.State switch
    {
        PlaybackState.Playing => 3, PlaybackState.Paused => 4, _ => 2, /*Stopped*/
    };

    /// <summary>Maps the player state to the Linux MPRIS status text.</summary>
    public static string MprisStatus(PlaybackState state) => state switch
    {
        PlaybackState.Playing => "Playing", PlaybackState.Paused => "Paused", _ => "Stopped",
    };

    /// <summary>Maps a Linux MPRIS method name (Play, Pause, Next...) to a button; null for unknown ones.</summary>
    public static MediaButton? FromMprisMethod(string member) => member switch
    {
        "Play" => MediaButton.Play, "Pause" => MediaButton.Pause, "PlayPause" => MediaButton.PlayPause,
        "Stop" => MediaButton.Stop, "Next" => MediaButton.Next, "Previous" => MediaButton.Previous, _ => null,
    };

    /// <summary>Converts a time to microseconds (what MPRIS uses).</summary>
    public static long Microseconds(TimeSpan t) => t.Ticks / 10;
    /// <summary>Converts MPRIS microseconds back to a time.</summary>
    public static TimeSpan FromMicroseconds(long us) => TimeSpan.FromTicks(us * 10);

    /// <summary>MPRIS track ids are D-Bus object paths; "/org/mpris/MediaPlayer2/TrackList/NoTrack" means nothing loaded.</summary>
    public static string TrackObjectPath(Guid? id) => id is { } g ? $"/org/nullwave/track/{g:N}" : "/org/mpris/MediaPlayer2/TrackList/NoTrack";

    /// <summary>The current song in the form Linux media controls expect.</summary>
    public static Dictionary<string, VariantValue> MprisMetadata(MediaSnapshot s)
    {
        var m = new Dictionary<string, VariantValue> { ["mpris:trackid"] = VariantValue.ObjectPath(TrackObjectPath(s.TrackId)) };
        if (!s.HasTrack) return m;
        m["xesam:title"] = VariantValue.String(s.Title);
        if (s.Artist.Length > 0) m["xesam:artist"] = VariantValue.Array(new[] { s.Artist });
        if (!string.IsNullOrEmpty(s.Album)) m["xesam:album"] = VariantValue.String(s.Album);
        if (s.Duration > TimeSpan.Zero) m["mpris:length"] = VariantValue.Int64(Microseconds(s.Duration));
        if (s.ArtPath != null) m["mpris:artUrl"] = VariantValue.String(new Uri(System.IO.Path.GetFullPath(s.ArtPath)).AbsoluteUri);
        return m;
    }

    /// <summary>True when the position moved by more than normal playback explains (2 s slack): a seek.</summary>
    public static bool IsJump(TimeSpan before, TimeSpan after, TimeSpan elapsed, bool playing)
    {
        var expected = playing ? before + elapsed : before;
        return Math.Abs((after - expected).TotalSeconds) > 2;
    }
}

/// <summary>
/// Publishes the player to the OS media controls (hardware media keys, the volume/lock-screen flyout, desktop
/// shell widgets) and runs the player commands they send. On by default. Any backend failure logs one warning
/// and media controls stay off; the app is unaffected.
/// </summary>
public sealed class MediaControlsService : IDisposable
{
    private static readonly TimeSpan PositionInterval = TimeSpan.FromSeconds(1);

    private readonly IMediaControlsBackend? _backend;
    private PlayerViewModel? _player;
    private MediaSnapshot _last = MediaSnapshot.Empty;
    private long _lastPushAt;

    internal MediaControlsService(Func<Action<MediaButton?, TimeSpan?>, IMediaControlsBackend?> create)
    {
        try { _backend = create(OnButton); }
        catch (Exception ex) { Log.Warning("[MediaControls] OS media controls are off: {Reason}", ex.Message); }
    }

    internal bool IsActive => _backend != null;

    /// <summary>Starts the platform backend for the main window (hwnd is only used on Windows).</summary>
    public static MediaControlsService Start(PlayerViewModel player, nint hwnd)
    {
        var service = new MediaControlsService(cb =>
            OperatingSystem.IsWindows() ? SmtcMediaControls.Create(hwnd, cb)
            : OperatingSystem.IsLinux() ? MprisMediaControls.Create(cb)
            : null);
        service.Attach(player);
        return service;
    }

    private void Attach(PlayerViewModel player)
    {
        if (_backend == null) return;
        _player = player;
        if (_backend is MprisMediaControls mpris)
            mpris.VolumeRequested = v => Dispatcher.UIThread.Post(() => { if (_player is { } p) p.Volume = (float)Math.Clamp(v, 0, 1); });
        player.PropertyChanged += OnPlayerChanged;
        Push(positionOnly: false);
    }

    private void OnPlayerChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(PlayerViewModel.CurrentTrack) or nameof(PlayerViewModel.State) or nameof(PlayerViewModel.AlbumArtPath)
                or nameof(PlayerViewModel.NowPlayingTitle) or nameof(PlayerViewModel.NowPlayingArtist) or nameof(PlayerViewModel.Volume):
                Push(positionOnly: false);
                break;
            // shortcut: a seek while paused within 1 s of the last push shows up at the next push, add a trailing timer if that matters.
            case nameof(PlayerViewModel.Position) when Environment.TickCount64 - _lastPushAt >= PositionInterval.TotalMilliseconds:
                Push(positionOnly: true);
                break;
        }
    }

    private void Push(bool positionOnly)
    {
        if (_player is not { } p || _backend == null) return;
        var now = Environment.TickCount64;
        var s = MediaControlsMap.Snapshot(p.CurrentTrack, p.State, p.Position,
            p.HasNowPlaying ? p.NowPlayingTitle : null, p.HasNowPlaying ? p.NowPlayingArtist : null, p.AlbumArtPath, p.Volume);
        var seeked = s.TrackId == _last.TrackId && MediaControlsMap.IsJump(_last.Position, s.Position,
            TimeSpan.FromMilliseconds(now - _lastPushAt), _last.State == PlaybackState.Playing);
        if (s.Duration != _last.Duration) positionOnly = false; // length found after the track started
        _last = s;
        _lastPushAt = now;
        try { _backend.Update(s, positionOnly, seeked); }
        catch (Exception ex) { Log.Debug(ex, "[MediaControls] Update failed"); }
    }

    /// <summary>Backends call this from their own threads: a button, or (null, position) for a seek request.</summary>
    private void OnButton(MediaButton? button, TimeSpan? seekTo) => Dispatcher.UIThread.Post(() =>
    {
        if (_player is not { } p) return;
        if (seekTo is { } pos)
        {
            var duration = p.CurrentTrack?.Duration ?? TimeSpan.Zero;
            if (duration > TimeSpan.Zero) p.SeekTo((float)(pos.Ticks / (double)duration.Ticks));
            return;
        }
        if (button is not { } b) return;
        var command = MediaControlsMap.CommandFor(b, p.IsPlaying, p.PlayPauseCommand, p.StopCommand, p.NextTrackCommand, p.PreviousTrackCommand);
        if (command?.CanExecute(null) == true) command.Execute(null);
    });

    public void Dispose()
    {
        if (_player != null) _player.PropertyChanged -= OnPlayerChanged;
        _player = null;
        try { _backend?.Dispose(); }
        catch (Exception ex) { Log.Debug(ex, "[MediaControls] Dispose failed"); }
    }
}
