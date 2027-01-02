using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;
using LibVLCSharp.Shared;
using NullWave.Helpers;
using NullWave.Helpers.Diagnostics;
using NullWave.Models;
using Serilog;

namespace NullWave.Services;

/// <summary>The native handles. Created on first use (or by WarmUpAsync), never in the constructor.</summary>
internal sealed record NativeEngine(LibVLC Vlc, MediaPlayer A, MediaPlayer B);

public class PlaybackService : IDisposable
{
    // --- Native engine (null until EnsureReady succeeds; every public member checks _ready first) ---
    private LibVLC _libVlc = null!;
    private MediaPlayer _playerA = null!;
    private MediaPlayer _playerB = null!;
    private MediaPlayer _activePlayer = null!;
    private MediaPlayer _standbyPlayer = null!;
    private readonly Func<NativeEngine> _engineFactory;
    private readonly Action<Action> _uiPost;
    private readonly object _initLock = new();
    private volatile bool _ready;          // written last, after every engine field is assigned
    private string? _engineError;          // guarded by _initLock
    private float? _pendingRate;           // guarded by _initLock; applied when the engine comes up
    private float _lastRate = 1.0f;
    private int _warmUpStarted;
    private string? _deferredPlayPath;
    private readonly object _standbyLock = new();
    private Media? _currentMedia;
    public Track? CurrentTrack { get; set; }
    private bool _disposed;                // guarded by _initLock
    private CancellationTokenSource? _fadeCts;
    private readonly object _fadeLock = new();   // guards _fadeCts and _fadingOut across fade-pause and fade-resume
    private bool _fadingOut;                      // a fade-pause is running and has not paused the player yet
    private CancellationTokenSource? _crossfadeCts;
    private volatile bool _isCrossfading;
    private volatile bool _pausePending;
    private int _fadesRunning;   // volume ramps in progress (pause/resume fades, crossfade): the start-of-playback volume push must not fight them
    private int _crossfadeGeneration;
    private int _targetVolume = 80;
    private volatile float _duck = 1;
    private int _playRequestGeneration;
    private volatile int _mediaGeneration;  // the request whose media is on the player; behind it, reports are the old track's
    private readonly object _playLock = new();

    public int CrossfadeGeneration => Volatile.Read(ref _crossfadeGeneration);
    public bool IsCrossfading => _isCrossfading;
    public bool PausePending => _pausePending;

    /// <summary>True once LibVLC and both players exist.</summary>
    public bool IsEngineReady => _ready;

    /// <summary>Why the engine failed to start (for example VLC is not installed), or null.</summary>
    public string? EngineError
    {
        get { lock (_initLock) return _engineError; }
    }

    private System.Threading.Timer? _icyTimer;
    private string _lastIcyTitle = string.Empty;
    private string _lastIcyArtist = string.Empty;

    public event Action<float>? PositionChanged;
    public event Action<PlaybackState>? StateChanged;
    public event Action? TrackFinished;
    public event Action<TimeSpan>? DurationDiscovered;
    public event Action<string, string>? RadioMetadataChanged;
    public event Action<string>? StreamFailed;
    public event Action<Track>? PlaybackFailed;

    public bool IsPlaying => _ready && _activePlayer.IsPlaying;
    public bool IsPaused => _ready && !_activePlayer.IsPlaying && _activePlayer.Media != null;

    public float Volume
    {
        get
        {
            if (!_ready) return _targetVolume / 100f;
            return _isCrossfading || _duck < 1 ? _targetVolume / 100f : _activePlayer.Volume / 100f;
        }
        set
        {
            _targetVolume = (int)Math.Clamp(value * 100, 0, 100);
            // Not ready: applied by Play(). In a fade: its next step uses the new value; set here it would jump to full.
            if (!_ready || Volatile.Read(ref _fadesRunning) > 0) return;
            _activePlayer.Volume = Effective;
        }
    }

    /// <summary>Lowers the music for a moment without touching the volume the person set: 1 = untouched, down to 0.1.</summary>
    public float Duck
    {
        get => _duck;
        set
        {
            value = Math.Clamp(value, 0.1f, 1f);
            if (value == _duck) return;
            _duck = value;
            // A fade reads the new value in its next step, as with Volume.
            if (_ready && Volatile.Read(ref _fadesRunning) == 0) _activePlayer.Volume = Effective;
        }
    }

    /// <summary>What VLC gets.</summary>
    internal int Effective => (int)Math.Round(_targetVolume * _duck);

    private MediaPlayer PositionSource => _isCrossfading ? _standbyPlayer : _activePlayer;
    public TimeSpan Position => _ready ? TimeSpan.FromMilliseconds(PositionSource.Time) : TimeSpan.Zero;
    public TimeSpan Duration => _ready ? TimeSpan.FromMilliseconds(PositionSource.Length) : TimeSpan.Zero;

    /// <summary>Cheap: no native code runs here. LibVLC starts in WarmUpAsync or on the first Play.
    /// <paramref name="engineArgs"/> is read when the engine starts (ReplayGain, mono).</summary>
    public PlaybackService(Func<string[]> engineArgs) : this(() => CreateNativeEngine(engineArgs()), null) { }

    internal PlaybackService(Func<NativeEngine>? engineFactory, Action<Action>? uiPost)
    {
        _engineFactory = engineFactory ?? (() => CreateNativeEngine(AudioSettings.EngineArgs(new Preferences(), OperatingSystem.IsWindows())));
        _uiPost = uiPost ?? (action => Dispatcher.UIThread.Post(action));
    }

    // Live sound settings: kept here so they reach both players, and a player that starts later.
    private (bool Enabled, float Preamp, float[] Bands) _equalizer = (false, 0, new float[AudioSettings.BandCount]);
    private string _outputDevice = string.Empty;

    /// <summary>Sets the equalizer on both players, so a crossfade keeps the sound. Off makes it neutral (see below).</summary>
    public void ApplyEqualizer(bool enabled, float preamp, float[] bands)
    {
        _equalizer = (enabled, preamp, bands);
        if (!_ready) return;
        // A slider drag sends many values a second and each one reaches the native equalizer; at most one per
        // EqualizerMinGapMs goes through, and the last value always does.
        var wait = EqualizerMinGapMs - (Environment.TickCount64 - Volatile.Read(ref _equalizerAppliedAt));
        if (wait <= 0) { ApplyEqualizerNow(); return; }
        if (Interlocked.Exchange(ref _equalizerPending, 1) == 1) return;
        _ = Task.Delay((int)wait).ContinueWith(_ => _uiPost(() => { Volatile.Write(ref _equalizerPending, 0); ApplyEqualizerNow(); }));
    }

    internal const int EqualizerMinGapMs = 200;
    private long _equalizerAppliedAt;
    private int _equalizerPending;

    /// <summary>Per-track loudness gain in dB (0 or lower) for a local file, or null for none. Set by the app.</summary>
    public Func<string, double?>? TrackGainDb { get; set; }
    private float _gainA, _gainB;   // dB, one per player: during a crossfade each plays its own track

    /// <summary>The gain rides on the equalizer preamp: changing a preamp does not restart VLC's output, and a volume
    /// scale would have to be repeated in every fade. Called before a player starts a track.</summary>
    private void SetTrackGain(MediaPlayer player, string path)
    {
        var isUrl = path.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || path.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
        var db = isUrl ? 0f : (float)Math.Clamp(TrackGainDb?.Invoke(path) ?? 0, -12, 0);
        ref var slot = ref (ReferenceEquals(player, _playerA) ? ref _gainA : ref _gainB);
        if (slot == db) return;
        slot = db;
        if (_ready) ApplyEqualizerNow(player);
    }

    private void ApplyEqualizerNow(MediaPlayer? only = null)
    {
        var (enabled, preamp, bands) = _equalizer;
        try
        {
            // VLC 3 sets the player's whole audio-filter list when an equalizer is set or unset, and every change of
            // that list restarts the audio output (on Linux about 0.5 s of silence, and the music in it is lost).
            // New bands or preamp on an equalizer that is already there do not restart it. So the equalizer is
            // installed once and "off" means flat at VLC's neutral preamp, never removed.
            Volatile.Write(ref _equalizerAppliedAt, Environment.TickCount64);
            foreach (var (player, gain) in new[] { (_playerA, _gainA), (_playerB, _gainB) })
            {
                if (only != null && !ReferenceEquals(only, player)) continue;
                using var eq = new Equalizer();
                eq.SetPreamp(Math.Max(-AudioSettings.MaxDb, AudioSettings.VlcPreamp(enabled ? preamp : 0) + gain));
                for (uint i = 0; i < Math.Min(eq.BandCount, (uint)bands.Length); i++) eq.SetAmp(enabled ? AudioSettings.Clamp(bands[i]) : 0, i);
                player.SetEqualizer(eq); // VLC copies the values, so the native equalizer can be freed now
            }
        }
        catch (Exception ex) { Log.Warning(ex, "[PlaybackService] Equalizer could not be applied"); }
    }

    private const AudioOutputChannel MonoChannel = (AudioOutputChannel)7; // libvlc's "mono"; LibVLCSharp has no name for it
    private bool _mono;
    private int _monoBusy;

    /// <summary>Plays both channels in each ear, on both players. Done through the player's stereo mode, not the
    /// <c>mono</c> audio filter: VLC 3 never loads that filter in a media player, and any filter-list change would also
    /// drop the equalizer. Changing it while playing restarts VLC's audio output (about half a second of silence);
    /// following tracks start in the new mode through <see cref="VlcStereoDefault"/>.</summary>
    public void SetMono(bool mono)
    {
        var changed = _mono != mono;
        _mono = mono;
        if (!_ready) return;
        if (changed) VlcStereoDefault.Set(mono); // later tracks start in the right mode, with no cut
        ApplyMono(_playerA);
        ApplyMono(_playerB);
    }

    /// <summary>VLC may create a new audio output for a new track and a player has none before it plays, which resets the
    /// stereo mode; so every player is checked while it plays. Called from VLC's event threads, where libvlc must not
    /// be called: the work runs on the thread pool, one at a time.</summary>
    private void EnsureMono(MediaPlayer player)
    {
        if (Interlocked.CompareExchange(ref _monoBusy, 1, 0) != 0) return;
        Task.Run(() => { try { ApplyMono(player); } finally { Volatile.Write(ref _monoBusy, 0); } });
    }

    private int _deviceBusy;
    private int _deviceTries;   // at most 3 attempts per playback start: a device that is gone never matches

    /// <summary>A device chosen before a player has an audio output is forgotten when VLC creates that output (the player
    /// reports no device and plays on the system default). So, like Mono, the chosen device is checked while a player
    /// plays and set again when it differs. Runs on the thread pool, one at a time.</summary>
    private void EnsureOutputDevice(MediaPlayer player)
    {
        if (_outputDevice.Length == 0 || Volatile.Read(ref _deviceTries) >= 3) return;
        if (Interlocked.CompareExchange(ref _deviceBusy, 1, 0) != 0) return;
        Task.Run(() =>
        {
            try
            {
                var wanted = _outputDevice;
                if (wanted.Length > 0 && player.OutputDevice != wanted)
                {
                    Interlocked.Increment(ref _deviceTries);
                    player.SetOutputDevice(wanted);
                }
            }
            catch (Exception ex) { Log.Warning(ex, "[PlaybackService] Audio output {Device} could not be set", _outputDevice); }
            finally { Volatile.Write(ref _deviceBusy, 0); }
        });
    }

    /// <summary>A player with no audio output yet reports no mode (0 or an error). Setting it then does not stick and
    /// later costs a second cut, so it waits for the output.</summary>
    internal static bool NeedsMonoChange(AudioOutputChannel current, bool wantMono)
        => (int)current > 0 && (current == MonoChannel) != wantMono;

    private void ApplyMono(MediaPlayer player)
    {
        try
        {
            if (!NeedsMonoChange(player.Channel, _mono)) return;
            player.SetChannel(_mono ? MonoChannel : AudioOutputChannel.Stereo); // fails while the player has no output: tried again on the next position update
        }
        catch (Exception ex) { Log.Warning(ex, "[PlaybackService] Mono could not be applied"); }
    }

    /// <summary>The audio outputs VLC sees, as (id, name). Empty until the engine is up.</summary>
    public IReadOnlyList<(string Id, string Name)> OutputDevices()
    {
        if (!_ready) return Array.Empty<(string, string)>();
        try
        {
            return _activePlayer.AudioOutputDeviceEnum
                .Where(d => !string.IsNullOrEmpty(d.DeviceIdentifier))
                .Select(d => (d.DeviceIdentifier, string.IsNullOrWhiteSpace(d.Description) ? d.DeviceIdentifier : d.Description))
                .ToList();
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[PlaybackService] Could not list audio outputs");
            return Array.Empty<(string, string)>();
        }
    }

    /// <summary>Plays through this device on both players; empty means the system default.</summary>
    public void SetOutputDevice(string deviceId)
    {
        _outputDevice = deviceId ?? string.Empty;
        if (_ready) ApplyOutputDeviceNow();
    }

    private void ApplyOutputDeviceNow()
    {
        try
        {
            _playerA.SetOutputDevice(_outputDevice);
            _playerB.SetOutputDevice(_outputDevice);
        }
        catch (Exception ex) { Log.Warning(ex, "[PlaybackService] Audio output {Device} could not be set", _outputDevice); }
    }

    private static NativeEngine CreateNativeEngine(string[] args)
    {
        var stopwatch = Stopwatch.StartNew();
        LinuxLibVlcResolver.Install(); // accept libvlc.so.5, not only the development package's libvlc.so
        var vlcDir = NullWave.Helpers.PlatformHelper.ResolveVlcDirectory();
        if (vlcDir != null)
        {
            Log.Information("[PlaybackService] Initializing LibVLC from: {Path}", vlcDir);
            Core.Initialize(vlcDir);
        }
        else
        {
            Core.Initialize();
        }

        LibVLC? vlc = null;
        MediaPlayer? a = null;
        MediaPlayer? b = null;
        try
        {
            vlc = new LibVLC(args);
            Log.Debug("[PlaybackService] LibVLC options: {Args}", string.Join(' ', args));
            a = new MediaPlayer(vlc);
            b = new MediaPlayer(vlc);
            Log.Information("[PlaybackService] LibVLC ready in {Ms} ms", stopwatch.ElapsedMilliseconds);
            return new NativeEngine(vlc, a, b);
        }
        catch
        {
            b?.Dispose();
            a?.Dispose();
            vlc?.Dispose();
            throw;
        }
    }

    /// <summary>How far the song is, 0 to 1. VLC's own position counts bytes in an MP3, up to 3 s behind the sound when the bitrate changes.</summary>
    internal static double Fraction(long time, long length, float position) =>
        time >= 0 && length > 0 ? Math.Min(1, time / (double)length) : position;

    /// <summary>VLC's usual MP3 reader also jumps by bytes, up to 3 s beside the chosen place. Its other one (avformat) is exact,
    /// but ignores the tags for even loudness, so a song that has them keeps the usual one.</summary>
    internal static bool NeedsExactReader(string path)
    {
        if (!path.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase) || !File.Exists(path)) return false;
        try
        {
            using var song = TagLib.File.Create(path, TagLib.ReadStyle.None);
            return double.IsNaN(song.Tag.ReplayGainTrackGain) && double.IsNaN(song.Tag.ReplayGainAlbumGain);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or TagLib.CorruptFileException or TagLib.UnsupportedFormatException) { return false; }
    }

    private Media CreateMedia(string path)
    {
        var isUrl = path.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                    path.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
        var media = isUrl ? new Media(_libVlc, new Uri(path)) : new Media(_libVlc, path);
        if (isUrl)
        {
            media.AddOption(":network-caching=1500");
            media.AddOption(":http-reconnect");
        }
        else if (NeedsExactReader(path)) media.AddOption(":demux=avformat,any"); // any: some Linux packages of VLC come without avformat
        return media;
    }

    /// <summary>Local files only: can this process actually open the bytes? EFS/locked => false.</summary>
    public static bool CanOpenLocal(string path)
    {
        if (path.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            return true; // streams are checked by LibVLC itself
        try
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);
            return true;
        }
        catch (UnauthorizedAccessException) { return false; }
        catch (IOException) { return false; }
        catch { return false; }
    }

    private void FailLocalUnreadable(string path)
    {
        var failedTrack = CurrentTrack;
        Log.Warning("[PlaybackService] Local file unreadable (EFS/locked), refusing to play: {Path}", path);
        SetBuffering(false);
        _uiPost(() =>
        {
            if (failedTrack != null) PlaybackFailed?.Invoke(failedTrack);
            StateChanged?.Invoke(PlaybackState.Stopped);
        });
    }

    public event Action<bool>? BufferingChanged;
    private int _buffering;

    private void SetBuffering(bool on)
    {
        if (Interlocked.Exchange(ref _buffering, on ? 1 : 0) == (on ? 1 : 0)) return;
        _uiPost(() => BufferingChanged?.Invoke(on));
    }

    /// <summary>
    /// Starts the engine on a pool thread. Safe to call more than once. Call it after the main
    /// window is visible so native loading does not compete with the first paint.
    /// </summary>
    public Task WarmUpAsync()
    {
        if (Interlocked.Exchange(ref _warmUpStarted, 1) == 1) return Task.CompletedTask;
        return Task.Run(() => { EnsureReady(); });
    }

    /// <summary>
    /// Creates the engine once. Blocks only if another thread is already creating it (the
    /// creation does not need the UI thread, so waiting on it cannot deadlock). A failure is
    /// remembered for the rest of the session instead of being retried on every click.
    /// </summary>
    private bool EnsureReady()
    {
        if (_ready) return true;
        lock (_initLock)
        {
            if (_ready) return true;
            if (_disposed || _engineError != null) return false;
            try
            {
                var engine = _engineFactory();
                _libVlc = engine.Vlc;
                _playerA = engine.A;
                _playerB = engine.B;
                _activePlayer = _playerA;
                _standbyPlayer = _playerB;
                AttachEvents(_playerA);
                AttachEvents(_playerB);

                if (_pendingRate is float rate)
                {
                    try
                    {
                        _activePlayer.SetRate(rate);
                        _lastRate = rate;
                    }
                    catch { /* ignore native teardown */ }

                    _pendingRate = null;
                }

                ApplyEqualizerNow();
                if (_mono) VlcStereoDefault.Set(true); // before the first output exists
                if (_outputDevice.Length > 0) ApplyOutputDeviceNow();

                _ready = true;
                return true;
            }
            catch (Exception ex)
            {
                _engineError = ex.Message;
                Log.Error(ex, "[PlaybackService] Audio engine (LibVLC) failed to start");
                return false;
            }
        }
    }

    private void ReportEngineUnavailable()
    {
        string detail;
        lock (_initLock)
        {
            detail = _disposed ? "the audio service was shut down" : _engineError ?? "VLC could not be loaded";
        }
        var message = $"Audio engine unavailable: {detail}. Install VLC, then restart NullWave.";
        var failedTrack = CurrentTrack;
        Log.Warning("[PlaybackService] Playback requested but the audio engine is unavailable: {Detail}", detail);
        _uiPost(() =>
        {
            StreamFailed?.Invoke(message);
            if (failedTrack != null && failedTrack.MediaType != NullWave.Models.MediaType.Radio)
                PlaybackFailed?.Invoke(failedTrack);
            StateChanged?.Invoke(PlaybackState.Stopped);
        });
    }

    private void AttachEvents(MediaPlayer player)
    {
        player.PositionChanged += (s, e) => OnPositionChanged(player, e);
        player.Playing += (s, e) => OnPlaying(player, e);
        player.Paused += (s, e) => OnPaused(player, e);
        player.LengthChanged += (s, e) => OnLengthChanged(player, e.Length);
        player.Stopped += (s, e) => OnStopped(player, e);
        player.EndReached += (s, e) => OnEndReached(player, e);
        player.EncounteredError += (s, e) => OnEncounteredError(player, e);
        player.Buffering += (s, e) => { if (ReferenceEquals(player, _activePlayer)) SetBuffering(e.Cache < 100f); };
    }

    private void OnPositionChanged(MediaPlayer player, MediaPlayerPositionChangedEventArgs e)
    {
        EnsureMono(player);
        EnsureOutputDevice(player);
        // During a fade only the incoming player's position is meaningful to the UI;
        // forwarding the outgoing player's fraction too makes the seekbar oscillate.
        if (_isCrossfading)
        {
            if (!ReferenceEquals(player, _standbyPlayer)) return;
        }
        else
        {
            if (!ReferenceEquals(player, _activePlayer)) return;
        }
        var media = _mediaGeneration;
        if (media != Volatile.Read(ref _playRequestGeneration)) return; // a skip is loading: this is still the old track
        var position = (float)Fraction(player.Time, player.Length, e.Position);
        _uiPost(() =>
        {
            // Checked again on delivery: a skip or a crossfade may have started while this was queued.
            if (media == Volatile.Read(ref _playRequestGeneration) && ReferenceEquals(player, PositionSource))
                PositionChanged?.Invoke(position);
        });
    }

    private void OnPlaying(MediaPlayer player, EventArgs e)
    {
        Volatile.Write(ref _deviceTries, 0);
        EnsureMono(player);
        EnsureOutputDevice(player);
        bool isActive = ReferenceEquals(player, _activePlayer);
        _uiPost(() =>
        {
            if (!isActive) return;
            SetBuffering(false);
            if (_pausePending)
            {
                player.SetPause(true);
                return;
            }
            if (!_isCrossfading && Volatile.Read(ref _fadesRunning) == 0)
            {
                PushVolume(player, Effective);
                _ = RepushVolumeAsync(player); // the output stream may not exist yet at this event
            }
            StateChanged?.Invoke(PlaybackState.Playing);
            if (player.Length > 0)
                DurationDiscovered?.Invoke(TimeSpan.FromMilliseconds(player.Length));
        });
    }

    /// <summary>
    /// Sets the volume so that it reaches the audio output. LibVLC ignores a set to the value it already holds, and does not
    /// send its volume when the PulseAudio/PipeWire stream is created, so the stream would start at the system's default
    /// (100 %) while the slider said 60 %. A one-step nudge first makes the change real; it lasts microseconds.
    /// </summary>
    private static void PushVolume(MediaPlayer player, int volume)
    {
        player.Volume = volume < 100 ? volume + 1 : volume - 1;
        player.Volume = volume;
    }

    /// <summary>
    /// Pushes the volume again while the output stream appears. On PipeWire, WirePlumber puts back the volume it remembers for
    /// "VLC" (shared with every other VLC, and with an earlier NullWave session, because NullWave does not save its slider),
    /// and LibVLC never sends its own, so the stream stayed at that value for the whole session while the slider said
    /// something else. Many short steps keep a wrong start to a few tens of milliseconds.
    /// </summary>
    private async Task RepushVolumeAsync(MediaPlayer player)
    {
        foreach (var delayMs in new[] { 40, 40, 40, 40, 40, 100, 100, 200, 200 })
        {
            await Task.Delay(delayMs).ConfigureAwait(false);
            _uiPost(() =>
            {
                if (ReferenceEquals(player, _activePlayer) && !_isCrossfading && !_pausePending && Volatile.Read(ref _fadesRunning) == 0 && player.IsPlaying)
                    PushVolume(player, Effective);
            });
        }
    }

    /// <summary>VLC refines its length estimate while a file plays (a CBR MP3 starts as size / bitrate); pass the new value on.</summary>
    private void OnLengthChanged(MediaPlayer player, long lengthMs)
    {
        if (lengthMs <= 0 || !ReferenceEquals(player, _activePlayer)) return;
        _uiPost(() =>
        {
            if (ReferenceEquals(player, _activePlayer)) DurationDiscovered?.Invoke(TimeSpan.FromMilliseconds(lengthMs));
        });
    }

    private void OnPaused(MediaPlayer player, EventArgs e)
    {
        if (!ReferenceEquals(player, _activePlayer)) return;
        _uiPost(() => StateChanged?.Invoke(PlaybackState.Paused));
    }

    private void OnStopped(MediaPlayer player, EventArgs e)
    {
        if (!ReferenceEquals(player, _activePlayer)) return;
        _uiPost(() => StateChanged?.Invoke(PlaybackState.Stopped));
    }

    private void OnEndReached(MediaPlayer player, EventArgs e)
    {
        if (!ReferenceEquals(player, _activePlayer)) return;

        // Mid-crossfade the outgoing player reaching its end is expected: the incoming
        // player owns the session. Forwarding Stopped here is what flips the UI button
        // to "Play" while audio is still fading over. Only forward ends from the player
        // the UI is actually following (PositionSource).
        if (_isCrossfading && !ReferenceEquals(player, PositionSource)) return;

        SetBuffering(false);
        _uiPost(() =>
        {
            StateChanged?.Invoke(PlaybackState.Stopped);
            TrackFinished?.Invoke();
        });
    }

    private void OnEncounteredError(MediaPlayer player, EventArgs e)
    {
        if (!ReferenceEquals(player, _activePlayer)) return;
        if (_isCrossfading) return; // the outgoing track no longer matters; the incoming one is checked after the fade
        var failedTrack = CurrentTrack;
        SetBuffering(false);
        _icyTimer?.Dispose();
        _icyTimer = null;
        _uiPost(() =>
        {
            StreamFailed?.Invoke("Stream stopped or unreachable");
            if (failedTrack != null) PlaybackFailed?.Invoke(failedTrack);
            StateChanged?.Invoke(PlaybackState.Stopped);
        });
    }

    /// <summary>Starts a file. If the engine is still loading, remembers the path and plays it as soon as the engine is ready.</summary>
    public void Play(string path)
    {
        if (!_ready)
        {
            Volatile.Write(ref _deferredPlayPath, path);
            _ = Task.Run(() =>
            {
                var ok = EnsureReady();
                _uiPost(() =>
                {
                    var pending = Interlocked.Exchange(ref _deferredPlayPath, null);
                    if (pending == null) return;
                    if (ok) Play(pending); else ReportEngineUnavailable();
                });
            });
            return;
        }

        try
        {
            var t = new StepTimer("PlaybackService.Play");
            var playRequest = Interlocked.Increment(ref _playRequestGeneration);
            AbortCrossfade();
            _pausePending = false;
            _fadeCts?.Cancel();
            t.Step("abort");

            _ = Task.Run(() => StartTrack(path, playRequest, t));
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Playback failed for {Path}", path);
        }
    }

    private void StartTrack(string path, int playRequest, StepTimer t)
    {
        try
        {
            // A song that has just been downloaded can be locked for a moment while its tags are written.
            for (var i = 0; i < 10 && File.Exists(path) && !CanOpenLocal(path); i++) Thread.Sleep(50);
            bool Stale() => _disposed || playRequest != Volatile.Read(ref _playRequestGeneration);
            var stream = path;
            if (StationPlaylist.IsPlaylist(path))
            {
                lock (_playLock) { if (Stale()) return; SetBuffering(true); _activePlayer.Stop(); } // else the old song plays on while a slow server answers
                stream = StationPlaylist.FetchFirstStreamAsync(path).GetAwaiter().GetResult(); // network: not under the lock
            }
            lock (_playLock)
            {
                if (Stale()) return;

                // EFS/locked local files never reach LibVLC: no phantom EndReached => no auto-next cascade.
                if (!CanOpenLocal(path)) { _activePlayer.Stop(); FailLocalUnreadable(path); return; }
                if (stream == null) { _activePlayer.Stop(); OnEncounteredError(_activePlayer, EventArgs.Empty); return; }
                path = stream;

                _activePlayer.Stop();
                t.Step("stop");
                if (Stale()) return;

                _currentMedia?.Dispose();
                _currentMedia = null;
                t.Step("disposeMedia");

                _icyTimer?.Dispose();
                _icyTimer = null;
                _lastIcyTitle = string.Empty;
                _lastIcyArtist = string.Empty;

                var isUrl = path.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                            path.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
                _currentMedia = CreateMedia(path);
                if (isUrl) SetBuffering(true); else SetBuffering(false);
                t.Step("newMedia");

                if (Stale()) { SetBuffering(false); return; } // Stop was pressed while the media was prepared

                _activePlayer.Media = _currentMedia;
                _mediaGeneration = playRequest;
                _activePlayer.Volume = Effective;
                SetTrackGain(_activePlayer, path);
                _activePlayer.Play();
                t.Step("play");
                t.Done();

                Log.Information("Playback started: {Path}", isUrl ? path.Split('?')[0] : path);

                _ = Task.Run(async () =>
                {
                    await Task.Delay(2500);
                    var state = _activePlayer.State;
                    if (playRequest != Volatile.Read(ref _playRequestGeneration)
                        || _currentMedia == null
                        || _activePlayer.IsPlaying
                        || (state != VLCState.Error && state != VLCState.Ended))
                        return;

                    _uiPost(() =>
                    {
                        var currentState = _activePlayer.State;
                        if (playRequest == Volatile.Read(ref _playRequestGeneration)
                            && _currentMedia != null
                            && !_activePlayer.IsPlaying
                            && (currentState == VLCState.Error || currentState == VLCState.Ended))
                            StateChanged?.Invoke(PlaybackState.Stopped);
                    });
                });

                if (isUrl)
                {
                    _icyTimer = new System.Threading.Timer(_ =>
                    {
                        try
                        {
                            if (_currentMedia == null) return;
                            var nowPlaying = _currentMedia.Meta(MetadataType.NowPlaying);
                            var artist = _currentMedia.Meta(MetadataType.Artist) ?? string.Empty;
                            var title = !string.IsNullOrWhiteSpace(nowPlaying) ? nowPlaying
                                : !string.IsNullOrWhiteSpace(artist) ? (_currentMedia.Meta(MetadataType.Title) ?? string.Empty)
                                : string.Empty;

                            if (string.IsNullOrWhiteSpace(artist) && title.Contains(" - "))
                            {
                                var parts = title.Split(" - ", StringSplitOptions.None);
                                if (parts.Length == 2) { artist = parts[0].Trim(); title = parts[1].Trim(); }
                            }

                            if (title != _lastIcyTitle || artist != _lastIcyArtist)
                            {
                                _lastIcyTitle = title;
                                _lastIcyArtist = artist;
                                _uiPost(() => RadioMetadataChanged?.Invoke(title, artist));
                            }
                        }
                        catch { /* ignore native teardown exceptions */ }
                    }, null, 1500, 3000);
                }
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Playback failed for {Path}", path);
        }
    }

    /// <summary>Pauses at once (a fade in progress is cancelled).</summary>
    public void Pause()
    {
        if (!_ready) return;
        _pausePending = true;
        _fadeCts?.Cancel();

        if (_isCrossfading)
        {
            _crossfadeCts?.Cancel();
            _crossfadeCts?.Dispose();
            _crossfadeCts = null;
            _isCrossfading = false;
            Interlocked.Increment(ref _crossfadeGeneration);   // Invalidate any in-flight fade task
            lock (_standbyLock)
            {
                var incoming = _standbyPlayer;
                var outgoing = _activePlayer;
                _activePlayer = incoming;
                _standbyPlayer = outgoing;
                _currentMedia = incoming.Media;
                try { outgoing.Stop(); } catch { }
                incoming.Volume = Effective;
                incoming.SetPause(true);
            }
            Log.Debug("Crossfade aborted and paused");
            return;
        }

        if (_activePlayer.Media != null)
        {
            _activePlayer.SetPause(true);
            Log.Debug("Playback paused");
        }
    }

    /// <summary>Continues a paused track.</summary>
    public void Resume()
    {
        if (!_ready) return;
        _pausePending = false;
        if (!_activePlayer.IsPlaying && _activePlayer.Media != null)
        {
            _fadeCts?.Cancel();
            _activePlayer.Volume = Effective;
            _activePlayer.Play();
            Log.Debug("Playback resumed");
        }
    }

    /// <summary>Stops playback and cancels any fade; a play request still starting up is dropped.</summary>
    public void Stop()
    {
        if (!_ready) return;
        Interlocked.Increment(ref _playRequestGeneration);
        _fadeCts?.Cancel();
        _pausePending = false;
        AbortCrossfade();
        _icyTimer?.Dispose();
        _icyTimer = null;
        _activePlayer.Stop();
        SetBuffering(false);
        Log.Debug("Playback stopped");
    }

    private void AbortCrossfade()
    {
        _crossfadeCts?.Cancel();
        _crossfadeCts?.Dispose();
        _crossfadeCts = null;
        var fading = _isCrossfading;
        _isCrossfading = false;
        Interlocked.Increment(ref _crossfadeGeneration);   // Invalidate any in-flight fade task
        // With no fade running the standby player is idle, or a finished fade is still stopping it in the background:
        // taking the lock then would only hold up the UI thread.
        if (!fading) return;
        lock (_standbyLock)
        {
            try { _standbyPlayer.Stop(); _standbyPlayer.Volume = 0; } catch { }
        }
    }

    /// <summary>Jumps to a place in the track: 0 is the start, 1 the end (values outside are clamped).</summary>
    public void Seek(float position)
    {
        if (!_ready) return;
        PositionSource.Position = Math.Clamp(position, 0f, 1f);
    }

    /// <summary>Sets the playback speed (used by audiobooks). Kept for later if the engine is not ready yet.</summary>
    public void SetRate(float rate)
    {
        lock (_initLock)
        {
            if (!_ready)
            {
                _pendingRate = rate;
                return;
            }
        }
        if (Math.Abs(rate - _lastRate) < 0.001f) return;
        _lastRate = rate;
        try { _activePlayer.SetRate(rate); } catch { /* ignore native teardown */ }
    }

    /// <summary>Re-sends the current state (playing, paused, stopped) so a screen that missed it can catch up.</summary>
    public void ResyncState()
    {
        if (!_ready)
        {
            _uiPost(() => StateChanged?.Invoke(PlaybackState.Stopped));
            return;
        }

        var snapshot = _activePlayer.IsPlaying
            ? PlaybackState.Playing
            : (_activePlayer.Media != null && _activePlayer.State == VLCState.Paused ? PlaybackState.Paused : PlaybackState.Stopped);
        _uiPost(() => StateChanged?.Invoke(snapshot));
    }

    /// <summary>Lowers the volume over the given time, then pauses.</summary>
    public async Task FadeAndPauseAsync(int durationMs)
    {
        if (!_ready) return;
        _pausePending = true;

        if (_isCrossfading)
        {
            _crossfadeCts?.Cancel();
            _crossfadeCts?.Dispose();
            _crossfadeCts = null;
            _isCrossfading = false;
            Interlocked.Increment(ref _crossfadeGeneration);   // Invalidate any in-flight fade task
            lock (_standbyLock)
            {
                var incoming = _standbyPlayer;
                var outgoing = _activePlayer;
                _activePlayer = incoming;
                _standbyPlayer = outgoing;
                _currentMedia = incoming.Media;
                try { outgoing.Stop(); } catch { }
            }
        }

        CancellationTokenSource cts;   // keep a local: _fadeCts may be replaced while we await
        lock (_fadeLock)
        {
            _fadeCts?.Cancel();
            cts = _fadeCts = new CancellationTokenSource();
            _fadingOut = true;
        }

        try
        {
            await FadeVolumeAsync(_activePlayer, VolumeShare(_activePlayer), 0f, durationMs, cts.Token);
            // Under the lock, so a resume cannot slip in between the check and the pause and leave a "playing" button on a paused player.
            lock (_fadeLock)
            {
                if (!cts.Token.IsCancellationRequested)
                {
                    _fadingOut = false;
                    _activePlayer.SetPause(true);
                    _activePlayer.Volume = Effective;
                }
            }
        }
        catch (OperationCanceledException) { }
    }

    /// <summary>Resumes and raises the volume back over the given time; if a fade-out is still running it is turned around.</summary>
    public async Task FadeAndResumeAsync(int durationMs)
    {
        if (!_ready) return;
        _pausePending = false;
        CancellationTokenSource cts;
        bool midFadeOut;
        lock (_fadeLock)
        {
            _fadeCts?.Cancel();
            cts = _fadeCts = new CancellationTokenSource();
            midFadeOut = _fadingOut;   // our own flag: IsPlaying still says true for a moment after SetPause(true)
            _fadingOut = false;
        }

        try
        {
            float start = 0f;
            if (midFadeOut) start = VolumeShare(_activePlayer);   // resumed in the middle of a fade-out
            else _activePlayer.Volume = 0;
            _activePlayer.Play();   // a no-op while playing; resumes a player that was just paused
            await FadeVolumeAsync(_activePlayer, start, 1f, durationMs, cts.Token);
        }
        catch (OperationCanceledException) { }
    }

    /// <summary>Starts the next file on the standby player and fades between the two. Returns the crossfade generation so the caller can tell a stale one.</summary>
    public async Task<int> CrossfadeToAsync(string nextPath, int durationMs, double startSeconds = 0)
    {
        if (string.IsNullOrWhiteSpace(nextPath))
        {
            Log.Debug("[PlaybackService] Crossfade skipped: No next track path provided.");
            return CrossfadeGeneration;
        }

        if (!EnsureReady())
        {
            Log.Debug("[PlaybackService] Crossfade skipped: audio engine unavailable.");
            return CrossfadeGeneration;
        }

        AbortCrossfade();
        int generation = Interlocked.Increment(ref _crossfadeGeneration);
        MediaPlayer incoming;
        lock (_standbyLock)
        {
            incoming = _standbyPlayer;
            incoming.Stop();
            incoming.Media?.Dispose();
            if (!CanOpenLocal(nextPath))
            {
                _isCrossfading = false;
                Interlocked.Increment(ref _crossfadeGeneration);
                Log.Warning("[PlaybackService] Crossfade skipped, unreadable: {Path}", nextPath);
                return generation;
            }
            incoming.Media = CreateMedia(nextPath);
            if (startSeconds > 0) incoming.Media.AddOption(System.FormattableString.Invariant($":start-time={startSeconds:0.##}"));
        }

        var outgoing = _activePlayer;
        _crossfadeCts = new CancellationTokenSource();
        var ct = _crossfadeCts.Token;
        _isCrossfading = true;

        try
        {
            incoming.Volume = 0;
            SetTrackGain(incoming, nextPath);
            incoming.Play();
            incoming.Volume = incoming.Volume;

            var fadeOutTask = FadeVolumeAsync(outgoing, VolumeShare(outgoing), 0f, durationMs, ct, equalPower: true);
            var fadeInTask = FadeVolumeAsync(incoming, 0f, 1f, durationMs, ct, equalPower: true);
            await Task.WhenAll(fadeOutTask, fadeInTask);

            var promoted = false;
            var failed = false;
            var playedOut = false;
            lock (_standbyLock)
            {
                if (!ct.IsCancellationRequested)
                {
                    // A file VLC cannot decode reports only here: the standby player's events are ignored.
                    // One that ended with a length was only shorter than the fade: it moves on to the next track.
                    var state = incoming.State;
                    failed = state == VLCState.Error || (state == VLCState.Ended && incoming.Length <= 0);
                    playedOut = state == VLCState.Ended && !failed;
                    incoming.Volume = Effective;
                    _activePlayer = incoming;
                    _standbyPlayer = outgoing;
                    _currentMedia = incoming.Media;
                    _isCrossfading = false; // with the swap, so PositionSource never points back at the outgoing player
                    promoted = true;
                }
            }

            if (promoted)
            {
                // Stopping a player can take most of a second (its audio output drains), and this continuation runs on
                // the UI thread. The lock keeps a next track or Dispose from using the player while it stops.
                _ = Task.Run(() =>
                {
                    lock (_standbyLock)
                    {
                        if (_disposed || !ReferenceEquals(outgoing, _standbyPlayer)) return;
                        try { outgoing.Stop(); }
                        catch (Exception ex) { Log.Debug(ex, "[Crossfade] outgoing player did not stop cleanly"); }
                    }
                });

                if (failed)
                {
                    var failedTrack = CurrentTrack;
                    Log.Warning("[Crossfade] the incoming track could not be played: {Path}", nextPath);
                    _uiPost(() =>
                    {
                        if (failedTrack != null) PlaybackFailed?.Invoke(failedTrack);
                        StateChanged?.Invoke(PlaybackState.Stopped);
                    });
                    return generation;
                }

                Log.Information("[Crossfade] promoted: vol={Vol} target={Target} mute={Mute} playing={Playing}",
                _activePlayer.Volume, _targetVolume, _activePlayer.Mute, _activePlayer.IsPlaying);
                // The incoming player's Playing/DurationDiscovered events fired while it
                // was still the standby player and were ignored by design, so announce
                // the new active session here. Without this the VM keeps the stale
                // Stopped state and the play/pause button shows the wrong icon.
                _uiPost(() =>
                {
                    if (playedOut)
                    {
                        StateChanged?.Invoke(PlaybackState.Stopped);
                        TrackFinished?.Invoke();
                        return;
                    }
                    StateChanged?.Invoke(PlaybackState.Playing);
                    if (_ready && _activePlayer.Length > 0)
                        DurationDiscovered?.Invoke(TimeSpan.FromMilliseconds(_activePlayer.Length));
                });
            }
        }
        catch (OperationCanceledException)
        {
            if (Volatile.Read(ref _crossfadeGeneration) == generation)
            {
                Interlocked.Increment(ref _crossfadeGeneration);
                _isCrossfading = false;
                lock (_standbyLock)
                {
                    if (ReferenceEquals(incoming, _standbyPlayer))
                    {
                        try { incoming.Stop(); } catch { }
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[PlaybackService] Error during crossfade");
            if (Volatile.Read(ref _crossfadeGeneration) == generation)
            {
                Interlocked.Increment(ref _crossfadeGeneration);
                _isCrossfading = false;
                lock (_standbyLock)
                {
                    if (ReferenceEquals(incoming, _standbyPlayer))
                    {
                        try { incoming.Stop(); } catch { }
                    }
                }
            }
        }
        finally
        {
            if (Volatile.Read(ref _crossfadeGeneration) == generation)
            {
                _isCrossfading = false;
            }
        }

        return generation;
    }

    private float VolumeShare(MediaPlayer p) => Effective > 0 ? Math.Clamp(p.Volume / (float)Effective, 0f, 1f) : 1f;

    // start and end are shares of the volume the person set. It is read in every step, so muting during a fade stays muted.
    private async Task FadeVolumeAsync(MediaPlayer p, float start, float end, int durationMs, CancellationToken ct, bool equalPower = false)
    {
        Interlocked.Increment(ref _fadesRunning);
        try
        {
            int stepDelay = 32;
            int steps = durationMs / stepDelay;
            if (steps <= 0) steps = 1;

            for (int i = 1; i <= steps; i++)
            {
                if (ct.IsCancellationRequested) return;
                float progress = (float)i / steps;
                float ease = FadeCurve.Ease(progress, end > start, equalPower);
                float current = start + (end - start) * ease;
                await Task.Delay(stepDelay, ct);
                if (ct.IsCancellationRequested) return;
                p.Volume = (int)Math.Clamp(current * Effective, 0, 100);
            }

            if (ct.IsCancellationRequested) return;
            p.Volume = (int)Math.Clamp(end * Effective, 0, 100);
        }
        finally { Interlocked.Decrement(ref _fadesRunning); }
    }

    public void Dispose()
    {
        lock (_initLock)
        {
            if (_disposed) return;
            _disposed = true;   // EnsureReady refuses to start the engine after this
        }

        _fadeCts?.Cancel();
        _fadeCts?.Dispose();
        _icyTimer?.Dispose();
        _icyTimer = null;

        if (!_ready) return;    // the engine never started: nothing native to release

        AbortCrossfade();
        lock (_standbyLock) { } // lets a finished crossfade stop its old player first; it sees _disposed after this
        _playerA.Stop();
        _playerB.Stop();

        _currentMedia?.Dispose();
        if (!ReferenceEquals(_playerA.Media, _currentMedia))
            _playerA.Media?.Dispose();
        if (!ReferenceEquals(_playerB.Media, _currentMedia))
            _playerB.Media?.Dispose();

        _playerA.Dispose();
        _playerB.Dispose();
        _libVlc.Dispose();
    }
}

public enum PlaybackState { Stopped, Playing, Paused }