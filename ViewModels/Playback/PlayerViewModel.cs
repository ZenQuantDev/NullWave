using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using Avalonia;
using Avalonia.Media;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Material.Icons;
using Serilog;
using NullWave.Helpers.Converters;
using NullWave.Models;
using NullWave.Services;
using NullWave.Helpers;
using NullWave.Helpers.Logging;
using NullWave.ViewModels.Base;
using NullWave.Services.Metadata;

namespace NullWave.ViewModels;

public enum ShuffleMode { Off, Normal, Smart }

public partial class PlayerViewModel : ViewModelBase, IDisposable
{
    private readonly PlaybackService _playback;
    private readonly DownloadService _download;
    private readonly LibraryService _library;
    private readonly SettingsViewModel _settings;
    private readonly PlaybackNavigator _navigator;
    private readonly MetadataService _metadata;

    private Track? _currentTrack;
    private PlaybackState _state = PlaybackState.Stopped;
    private float _position;
    private float _volume = 0.8f;
    private DateTime _trackStartTime = DateTime.MinValue; // the time of day, for scrobbles
    // Moments in Environment.TickCount64: waits must not depend on the clock, which can be set back while a song plays.
    private long _trackStartedAt;
    private bool _isCrossfading;
    private bool _isBuffering;
    private bool _hasTriggeredCrossfade;
    private readonly EdgeSilence _edges = new();
    private bool _playRecorded;
    private bool _scrobbled;
    private Guid _playSessionId = Guid.NewGuid();
    private long _pendingResumeTicks;
    private System.Threading.Timer? _audiobookSaveTimer;
    private bool _suppressHistoryRecord;
    private System.Threading.Timer? _sleepTimer;
    private TimeSpan _sleepTimerRemaining;
    private bool _sleepTimerEndOfChapter;
    private Playlist? _activePlaylist;
    private int _activePlaylistIndex = -1;
    private bool _playingFromQueue;
    private float _volumeBeforeMute = 0.8f;
    private bool _isMuted;
    private ShuffleMode _shuffleMode = ShuffleMode.Off;
    private string _nowPlayingTitle = string.Empty;
    private string _nowPlayingArtist = string.Empty;
    private float _playbackRate = 1.0f;
    private long _lastNavigationAt;
    private const int NavigationDebounceMs = 300;
    private long _lastPlayPauseAt;

    // Patch A: cached duration
    private TimeSpan _durationCache;
    private long _durationCacheAt;
    private bool _nothingLoaded; // this song's file is gone or still downloading: the engine only knows the song before it

    private static string L(string key) => LocalizationService.Instance[key];

    internal TimeSpan TrackDuration
    {
        get
        {
            if (_currentTrack == null) return TimeSpan.Zero; // the engine still knows the length of what was stopped
            if (_nothingLoaded) return _currentTrack.Duration;
            var now = Environment.TickCount64;
            if (_durationCache <= TimeSpan.Zero || now - _durationCacheAt > 5000)
            {
                _durationCache = _playback.Duration;
                _durationCacheAt = now;
            }
            return _durationCache;
        }
    }

    public bool SleepTimerEndOfChapter { get => _sleepTimerEndOfChapter; set { _sleepTimerEndOfChapter = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsSleepTimerSet)); } }
    public bool IsSleepTimerSet => IsSleepTimerActive || SleepTimerEndOfChapter; // either one can be cancelled
    
    public float PlaybackRate
    {
        get => _playbackRate;
        set { _playbackRate = value; _playback.SetRate(value); OnPropertyChanged(); OnPropertyChanged(nameof(PlaybackRateDisplay)); OnPropertyChanged(nameof(PlaybackRateForeground)); OnPropertyChanged(nameof(IsRateAdjusted)); _settings.AudiobookPlaybackRate = value; }
    }
    public string PlaybackRateDisplay => $"{_playbackRate:0.0#}x";
    
    #pragma warning disable CS0067
    public event Action<string, string, DateTime>? TrackScrobbleRequested;
    #pragma warning restore CS0067
    public event Action? PlaySelectedTrackRequested;

    public PlayerViewModel(PlaybackService playback, DownloadService download, LibraryService library, SettingsViewModel settings, MetadataService metadata)
    {
        _playback = playback; _download = download; _library = library; _settings = settings; _metadata = metadata;
        _navigator = new PlaybackNavigator(library);
        _playbackRate = _settings.AudiobookPlaybackRate;
        _playback.Volume = _volume;

        _playback.PositionChanged += OnPlaybackPositionChanged;
        _playback.StateChanged += OnPlaybackStateChanged;
        _playback.TrackFinished += OnPlaybackTrackFinished;
        _playback.DurationDiscovered += OnPlaybackDurationDiscovered;
        _playback.RadioMetadataChanged += OnRadioMetadataChanged;
        _playback.StreamFailed += OnStreamFailed;
        _playback.BufferingChanged += OnBufferingChanged;
        _playback.PlaybackFailed += OnPlaybackFailed;
        
        _download.DownloadCompleted += OnDownloadCompleted;
        _download.DownloadFailed += OnDownloadFailed;
        _library.QueueArrangedByHand += OnQueueArranged;
        
        InitializeCommands();
        StartListeningTracking();
    }

    public void Dispose()
    {
        SaveAudiobookProgress(); // while the engine is still there to say how long the file is
        StopListeningTracking();
        _playback.PositionChanged -= OnPlaybackPositionChanged;
        _playback.StateChanged -= OnPlaybackStateChanged;
        _playback.TrackFinished -= OnPlaybackTrackFinished;
        _playback.DurationDiscovered -= OnPlaybackDurationDiscovered;
        _playback.RadioMetadataChanged -= OnRadioMetadataChanged;
        _playback.StreamFailed -= OnStreamFailed;
        _playback.BufferingChanged -= OnBufferingChanged;
        _playback.PlaybackFailed -= OnPlaybackFailed;
        
        _download.DownloadCompleted -= OnDownloadCompleted;
        _download.DownloadFailed -= OnDownloadFailed;
        _library.QueueArrangedByHand -= OnQueueArranged;

        _audiobookSaveTimer?.Dispose();
        _sleepTimer?.Dispose();
    }

    private void OnCurrentTrackChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(Track.AlbumArtPath)) return;
        void Apply() { if (ReferenceEquals(sender, _currentTrack)) AlbumArtPath = _currentTrack?.AlbumArtPath; }
        if (Dispatcher.UIThread.CheckAccess()) Apply();
        else Dispatcher.UIThread.Post(Apply); // covers are saved in the background
    }

    private void OnPlaybackPositionChanged(float pos) 
    {
        void Apply() { CountHeard(pos); Position = pos; CheckPlayRecorded(); CheckCrossfade(pos); }
        if (Dispatcher.UIThread.CheckAccess()) Apply(); 
        else Dispatcher.UIThread.Post(Apply);
    }

    private void OnPlaybackStateChanged(PlaybackState state) 
        => Dispatcher.UIThread.Post(() => { 
            State = state; 
            if (state == PlaybackState.Playing && _pendingResumeTicks > 0 && _playback.Duration > TimeSpan.Zero) { 
                var frac = (float)Math.Clamp(_pendingResumeTicks / (double)_playback.Duration.Ticks, 0, 0.98); 
                _playback.Seek(frac); 
                _pendingResumeTicks = 0; 
            } 
            if (state is PlaybackState.Paused or PlaybackState.Stopped) SaveAudiobookProgress(); 
        });

    private void OnPlaybackTrackFinished() 
        => Dispatcher.UIThread.Post(() => { 
            if (_currentTrack?.MediaType == MediaType.Radio) return; 
            if (_sleepTimerEndOfChapter && _currentTrack?.MediaType == MediaType.Audiobook) { 
                SleepTimerEndOfChapter = false; 
                FinishCurrentTrack(); 
                _ = _playback.FadeAndPauseAsync(1500).ContinueWith(_ => Dispatcher.UIThread.Post(() => { Stop(); ToastService.Instance.Show(L("MiniPlayer_SleepTimer_ChapterStopped"), ToastType.Info, scope: "sleep"); })); 
                return; 
            } 
            OnTrackFinished(); 
        });

    /// <summary>
    /// True when the length the player measured should replace the stored one: none stored, or (local files only) the two
    /// differ by more than 1.5 s and 2 %. Tag readers get some files wrong (a mono 64 kbps MP3 whose first frame declares
    /// a lower bitrate reads about 15 % long); streams and radio keep what they have, their length is not final.
    /// </summary>
    internal static bool ShouldCorrectDuration(TimeSpan stored, TimeSpan measured, bool isLocalFile)
    {
        if (measured <= TimeSpan.Zero) return false;
        if (stored <= TimeSpan.Zero) return true;
        if (!isLocalFile) return false;
        var diff = (measured - stored).Duration();
        return diff > TimeSpan.FromSeconds(1.5) && diff > stored * 0.02;
    }

    private void OnPlaybackDurationDiscovered(TimeSpan duration) 
        => Dispatcher.UIThread.Post(() => { 
            _durationCache = TimeSpan.Zero; 
            var track = CurrentTrack; 
            if (track != null && track.MediaType != MediaType.Radio
                && ShouldCorrectDuration(track.Duration, duration, !string.IsNullOrEmpty(track.FilePath))) { 
                track.Duration = duration; 
                if (!IsClip) _library.Update(track); 
            } 
        });

    private void OnStreamFailed(string reason) 
        => Dispatcher.UIThread.Post(() => { 
            if (_currentTrack?.MediaType != MediaType.Radio) return; 
            ToastService.Instance.Show(string.Format(LocalizationService.Instance["Toast_Radio_Unreachable"], _currentTrack.Title), ToastType.Warning, scope: "radio"); 
        });

    /// <summary>False while NullWave only finishes its downloads in the background: a song that arrives then must not start.</summary>
    public bool PlaysFinishedDownloads { get; set; } = true;

    private void OnDownloadCompleted(string trackId, string filePath, bool isInteractive)
    {
        if (!isInteractive || string.IsNullOrEmpty(filePath)) return;

        Dispatcher.UIThread.Post(() =>
        {
            NullActionLogger.ImportCompleted(filePath, trackId, 0, nameof(PlayerViewModel));
        });

        if (Guid.TryParse(trackId, out var id))
        {
            _ = CompleteDownloadAsync(id, trackId, filePath);
        }
    }

    private async Task CompleteDownloadAsync(Guid id, string trackId, string filePath)
    {
        try
        {
            // TagLib read off the UI thread.
            var tags = await Task.Run(() => _metadata.FetchFromLocalFile(filePath));
            
            // Model mutation on the UI thread.
            var track = await Dispatcher.UIThread.InvokeAsync(() => ApplyDownloadedTags(id, trackId, filePath, tags));
            if (track == null) return;
            
            // TagLib write + rename + DB update off the UI thread.
            await Task.Run(() => _library.NormalizeLocalFile(track));
            await _library.ApplyEmbeddedCoverSettingAsync(track);
            
            Dispatcher.UIThread.Post(() =>
            {
                var fresh = _library.GetAll().FirstOrDefault(t => t.Id == id) ?? track;
                
                if (PlaysFinishedDownloads && (_currentTrack?.Id == id || _state != PlaybackState.Playing)) 
                    PlayTrack(fresh);
                else 
                    ToastService.Instance.Show(string.Format(LocalizationService.Instance["Toast_Download_Done"], fresh.Title), ToastType.Success, scope: "download", important: true);
            });
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[PlayerViewModel] Download completion failed for {Path}", filePath);
        }
    }

    private Track? ApplyDownloadedTags(
        Guid id, 
        string trackId, 
        string filePath, 
        (string? Title, string? Artist, TimeSpan Duration) tags)
    {
        var track = _library.GetAll().FirstOrDefault(t => t.Id == id);
        if (track == null) return null;

        track.FilePath = filePath;
        var (tagTitle, tagArtist, duration) = tags;
        
        tagArtist = System.Text.RegularExpressions.Regex.Replace(
            tagArtist ?? "", 
            @"\s*-\s*Topic\s*$", 
            "", 
            System.Text.RegularExpressions.RegexOptions.IgnoreCase).Trim();
        
        if (!string.IsNullOrWhiteSpace(tagTitle))
        {
            var parsedTags = NullWave.Helpers.TrackNormalizer.TrySplit(tagTitle);
            var cleanTitle  = tagTitle;
            var cleanArtist = tagArtist;
            
            if (parsedTags != null && !string.IsNullOrWhiteSpace(parsedTags.Value.Title))
            {
                cleanTitle = parsedTags.Value.Title;
                if (!string.IsNullOrWhiteSpace(parsedTags.Value.Artist))
                    cleanArtist = parsedTags.Value.Artist;
            }
            
            if (NullWave.Helpers.TrackNormalizer.IsPlaceholderTitle(track.Title) || 
                System.Text.RegularExpressions.Regex.IsMatch(track.Title ?? "", @"\([A-Za-z0-9_-]{11}\)$")) 
            {
                track.Title = cleanTitle;
            }
            
            if (NullWave.Helpers.TrackNormalizer.IsPlaceholderArtist(track.Artist) && 
                !string.IsNullOrWhiteSpace(cleanArtist)) 
            {
                track.Artist = cleanArtist;
            }
            
            _download.UpdateJobMetadata(trackId, track.Title, track.Artist);
        }
        
        track.Duration = duration;
        _library.Update(track);
        
        return track;
    }

    private void OnDownloadFailed(string trackId, string? error, bool isInteractive)
    {
        if (!isInteractive) return;
        if (string.Equals(error, "Cancelled", StringComparison.OrdinalIgnoreCase))
            return; 
            
        Dispatcher.UIThread.Post(() => { 
            NullActionLogger.Error(nameof(PlayerViewModel), $"Download failed: {error ?? "Unknown error"}", $"trackId={trackId}"); 
            
            if (Guid.TryParse(trackId, out var id)) { 
                var failedTrack = _library.GetAll().FirstOrDefault(t => t.Id == id); 
                if (failedTrack != null) { 
                    var retryTarget = failedTrack; 
                    ToastService.Instance.Show(
                        message: string.Format(LocalizationService.Instance["Toast_Download_Failed"], retryTarget?.Title ?? "?"), 
                        type: ToastType.Error, 
                        durationMs: 6000, 
                        detailedMessage: error ?? LocalizationService.Instance["Toast_Download_Failed_Unknown"], 
                        actionText: LocalizationService.Instance["Common_Retry"], 
                        actionCallback: () => { if (retryTarget != null) DownloadTrackCommand?.Execute(retryTarget); }, 
                        scope: "download-fail"); 
                } 
            } 
        });
    }

    public Track? CurrentTrack
    {
        get => _currentTrack;
        private set
        {
            // The cover can be edited while the song plays.
            if (_currentTrack != null) _currentTrack.PropertyChanged -= OnCurrentTrackChanged;
            if (value != null) value.PropertyChanged += OnCurrentTrackChanged;
            _currentTrack = value; 
            _durationCache = TimeSpan.Zero; // Patch A: force duration re-read
            _nothingLoaded = false;
            
            OnPropertyChanged(); OnPropertyChanged(nameof(CurrentTrackId)); OnPropertyChanged(nameof(CurrentTrackDisplay)); OnPropertyChanged(nameof(CurrentArtistDisplay));
            OnPropertyChanged(nameof(CurrentArtistOrNowPlayingDisplay)); OnPropertyChanged(nameof(HasAlbumArt)); OnPropertyChanged(nameof(AlbumArtPath));
            OnPropertyChanged(nameof(IsCurrentFavorite)); OnPropertyChanged(nameof(IsAudiobook)); OnPropertyChanged(nameof(IsRadio));
            OnPropertyChanged(nameof(Show10sSeek)); OnPropertyChanged(nameof(ArtPlaceholderKind));
        }
    }

    // Null-safe for row highlights: binding CurrentTrack.Id logs a binding warning while nothing plays.
    public Guid? CurrentTrackId => _currentTrack?.Id;
    public bool IsAudiobook => _currentTrack?.MediaType == MediaType.Audiobook;
    public bool IsRadio => _currentTrack?.MediaType == MediaType.Radio;
    public bool Show10sSeek => !IsAudiobook && !IsRadio;
    public bool IsShuffleNormal => _shuffleMode == ShuffleMode.Normal;
    public bool IsSmartShuffle => _shuffleMode == ShuffleMode.Smart;
    public bool IsRateAdjusted => Math.Abs(_playbackRate - 1.0f) > 0.001f;
    public MaterialIconKind ArtPlaceholderKind => _currentTrack?.MediaType switch { MediaType.Radio => MaterialIconKind.Radio, MediaType.Audiobook => MaterialIconKind.BookOpen, MediaType.Podcast => MaterialIconKind.Podcast, _ => MaterialIconKind.MusicNote };
    public IBrush PlaybackRateForeground => Math.Abs(_playbackRate - 1.0f) > 0.001f ? (IBrush)Application.Current!.Resources["BrushAccent"]! : (IBrush)Application.Current!.Resources["BrushTextSecondary"]!;
    public string CurrentTrackDisplay => _currentTrack == null ? L("Player_Status_NoTrack") : _currentTrack.Title;
    public string CurrentArtistDisplay => LibraryTextConverter.Text(_currentTrack?.Artist) ?? string.Empty;
    
    public string NowPlayingTitle { get => _nowPlayingTitle; private set { _nowPlayingTitle = value; OnPropertyChanged(); OnPropertyChanged(nameof(NowPlayingDisplay)); OnPropertyChanged(nameof(CurrentArtistOrNowPlayingDisplay)); OnPropertyChanged(nameof(HasNowPlaying)); } }
    public string NowPlayingArtist { get => _nowPlayingArtist; private set { _nowPlayingArtist = value; OnPropertyChanged(); OnPropertyChanged(nameof(NowPlayingDisplay)); OnPropertyChanged(nameof(CurrentArtistOrNowPlayingDisplay)); OnPropertyChanged(nameof(HasNowPlaying)); } }
    public bool HasNowPlaying => !string.IsNullOrWhiteSpace(_nowPlayingTitle) && _currentTrack?.MediaType == MediaType.Radio;
    public string NowPlayingDisplay => !HasNowPlaying ? string.Empty : (string.IsNullOrWhiteSpace(_nowPlayingArtist) ? _nowPlayingTitle : $"{_nowPlayingArtist} - {_nowPlayingTitle}");
    public string CurrentArtistOrNowPlayingDisplay => HasNowPlaying ? NowPlayingDisplay : CurrentArtistDisplay;
    
    private string? _albumArtPath;
    public string? AlbumArtPath { get => _albumArtPath; set { _albumArtPath = value; OnPropertyChanged(); OnPropertyChanged(nameof(HasAlbumArt)); } }
    public bool HasAlbumArt => !string.IsNullOrEmpty(_albumArtPath);
    
    public PlaybackState State { get => _state; private set { _state = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsPlaying)); OnPropertyChanged(nameof(PlayPauseIconKind)); } }
    public bool IsPlaying => _state == PlaybackState.Playing;
    public bool IsBuffering { get => _isBuffering; private set { _isBuffering = value; OnPropertyChanged(); } }
    public MaterialIconKind PlayPauseIconKind => IsPlaying ? MaterialIconKind.Pause : MaterialIconKind.Play;
    
    public float Position { get => _position; set { _position = value; OnPropertyChanged(); OnPropertyChanged(nameof(PositionDisplay)); OnPropertyChanged(nameof(DurationDisplay)); } }
    
    public string PositionDisplay 
    { 
        get { var total = TrackDuration; var current = TimeSpan.FromSeconds(Position * total.TotalSeconds); return $"{(int)current.TotalMinutes:D2}:{current.Seconds:D2}"; } 
    }
    public string DurationDisplay 
    { 
        get { var total = TrackDuration; return $"{(int)total.TotalMinutes:D2}:{total.Seconds:D2}"; } 
    }
    
    // Raising the volume (slider, mouse wheel) while muted is an unmute; otherwise sound plays under a "muted" icon.
    public float Volume { get => _volume; set { _volume = value; if (value > 0) _isMuted = false; _playback.Volume = value; OnPropertyChanged(); OnPropertyChanged(nameof(VolumeIconKind)); } }
    
    private bool _showAlreadyPlayingToast;
    public bool ShowAlreadyPlayingToast { get => _showAlreadyPlayingToast; private set { _showAlreadyPlayingToast = value; OnPropertyChanged(); } }
    
    public ShuffleMode ShuffleMode
    {
        get => _shuffleMode;
        private set { _shuffleMode = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsShuffle)); OnPropertyChanged(nameof(IsShuffleNormal)); OnPropertyChanged(nameof(IsSmartShuffle)); OnPropertyChanged(nameof(ShuffleIconKind)); OnPropertyChanged(nameof(ShuffleTooltip)); OnPropertyChanged(nameof(ShuffleForeground)); }
    }
    public bool IsShuffle => _shuffleMode != ShuffleMode.Off;
    public RepeatMode RepeatMode => _navigator.RepeatMode;
    public bool IsRepeat => _navigator.RepeatMode != RepeatMode.None;
    public MaterialIconKind ShuffleIconKind => _shuffleMode == ShuffleMode.Smart ? MaterialIconKind.AutoFixHigh : MaterialIconKind.Shuffle;
    public MaterialIconKind RepeatIconKind => RepeatMode switch { RepeatMode.One => MaterialIconKind.RepeatOnce, RepeatMode.All => MaterialIconKind.Repeat, _ => MaterialIconKind.RepeatOff };
    public MaterialIconKind VolumeIconKind => _isMuted || _volume == 0 ? MaterialIconKind.VolumeMute : (_volume < 0.5f ? MaterialIconKind.VolumeLow : MaterialIconKind.VolumeHigh);
    public string ShuffleTooltip => _shuffleMode switch { ShuffleMode.Normal => L("Player_Tooltip_ShuffleNormal"), ShuffleMode.Smart => L("Player_Tooltip_ShuffleSmart"), _ => L("Player_Tooltip_ShuffleOff") };
    public string RepeatTooltip => RepeatMode switch { RepeatMode.One => L("Player_Tooltip_RepeatOne"), RepeatMode.All => L("Player_Tooltip_RepeatAll"), _ => L("Player_Tooltip_RepeatOff") };
    public IBrush ShuffleForeground => _shuffleMode switch { ShuffleMode.Normal => (IBrush)Application.Current!.Resources["BrushAccent2"]!, ShuffleMode.Smart => (IBrush)Application.Current!.Resources["BrushAmberDark"]!, _ => (IBrush)Application.Current!.Resources["BrushPlayerIcon"]! };
    public IBrush RepeatForeground => IsRepeat ? (IBrush)Application.Current!.Resources["BrushAccent2"]! : (IBrush)Application.Current!.Resources["BrushPlayerIcon"]!;
    public bool IsCurrentFavorite => _currentTrack?.IsFavorite ?? false;

    public ICommand PlayPauseCommand { get; private set; } = null!;
    public ICommand StopCommand { get; private set; } = null!;
    public ICommand PlayTrackCommand { get; private set; } = null!;
    public ICommand DownloadTrackCommand { get; private set; } = null!;
    public ICommand SeekBackwardCommand { get; private set; } = null!;
    public ICommand SeekForwardCommand { get; private set; } = null!;
    public ICommand SkipBack30Command { get; private set; } = null!;
    public ICommand SkipForward30Command { get; private set; } = null!;
    public ICommand PreviousTrackCommand { get; private set; } = null!;
    public ICommand NextTrackCommand { get; private set; } = null!;
    public ICommand CycleShuffleCommand { get; private set; } = null!;
    public ICommand CycleRepeatCommand { get; private set; } = null!;
    public ICommand ToggleMuteCommand { get; private set; } = null!;
    public ICommand ToggleCurrentFavoriteCommand { get; private set; } = null!;
    public ICommand SetSleepTimerCommand { get; private set; } = null!;
    public ICommand CancelSleepTimerCommand { get; private set; } = null!;
    public ICommand SetEndOfChapterTimerCommand { get; private set; } = null!;
    public ICommand SetPlaybackRateCommand { get; private set; } = null!;

    public TimeSpan SleepTimerRemaining
    {
        get => _sleepTimerRemaining;
        private set { _sleepTimerRemaining = value; OnPropertyChanged(); OnPropertyChanged(nameof(SleepTimerDisplay)); OnPropertyChanged(nameof(IsSleepTimerActive)); OnPropertyChanged(nameof(SleepTimerTitle)); OnPropertyChanged(nameof(IsSleepTimerSet)); }
    }
    private int _sleepTimerMinutes;
    /// <summary>The preset that is running (0 = none); the menu ticks it.</summary>
    public int SleepTimerMinutes { get => _sleepTimerMinutes; private set { _sleepTimerMinutes = value; OnPropertyChanged(); } }
    public string SleepTimerTitle => IsSleepTimerActive ? $"{L("MiniPlayer_Tooltip_SleepTimer")} · {SleepTimerDisplay}" : L("MiniPlayer_Tooltip_SleepTimer");
    public bool IsSleepTimerActive => _sleepTimerRemaining > TimeSpan.Zero;
    public string SleepTimerDisplay => IsSleepTimerActive ? $"{(int)_sleepTimerRemaining.TotalMinutes:D2}:{_sleepTimerRemaining.Seconds:D2}" : "";

    private void OnBufferingChanged(bool isBuffering)
        => Dispatcher.UIThread.Post(() => IsBuffering = isBuffering);

    private void OnRadioMetadataChanged(string title, string artist)
        => Dispatcher.UIThread.Post(() => {
            if (_currentTrack?.MediaType != MediaType.Radio) return;
            NowPlayingTitle = title ?? string.Empty;
            NowPlayingArtist = artist ?? string.Empty;
        });

    private void OnPlaybackFailed(Track track)
    => Dispatcher.UIThread.Post(() =>
    {
        if (track.MediaType == MediaType.Radio) return; // radio already handled by OnStreamFailed
        ToastService.Instance.Show(string.Format(L("Player_PlaybackFailed"), track.Title), ToastType.Error, durationMs: 5000, scope: "playback-fail");
        // Intentionally do NOT advance: the engine left us Stopped, and StartTrack
        // refused the unreadable file, so there is no EndReached to chase.
    });
}