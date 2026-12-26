using System;
using System.Diagnostics;
using Avalonia.Threading;
using NullWave.Helpers;
using NullWave.Services;

namespace NullWave.ViewModels;

public partial class PlayerViewModel
{
    private ListeningRecorder? _listening;
    private DispatcherTimer? _listeningTimer;
    private long _listeningStamp;
    private int _listeningTicks;
    private ListeningStreaks.Result? _streak;

    public bool HasStreakCue => _settings.ListeningStreakEnabled && _streak is { Current: > 0 };
    public int StreakDays => _streak?.Current ?? 0;
    public bool IsStreakTodayValid => _streak?.TodayValid == true;
    public string StreakCueTooltip => string.Format(L("MainWindow_Streak_Tooltip"), _streak?.Current ?? 0, (int)((_streak?.TodaySeconds ?? 0) / 60));

    private void StartListeningTracking()
    {
        _listening = new ListeningRecorder(_library.SaveListeningSegment);
        _listeningStamp = Stopwatch.GetTimestamp();
        _listeningTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _listeningTimer.Tick += (_, _) => SampleListening();
        _listeningTimer.Start();
        _settings.PropertyChanged += OnStreakSettingChanged;
        RefreshStreakCue();
    }

    private void SampleListening()
    {
        var elapsed = Stopwatch.GetElapsedTime(_listeningStamp);
        _listeningStamp = Stopwatch.GetTimestamp();
        var audible = _settings.ListeningStreakEnabled && _currentTrack != null && _state == PlaybackState.Playing
            && (_playback.IsPlaying || _playback.IsCrossfading) && !_isBuffering && !_isMuted && _volume > 0;
        var wrote = _listening!.Tick(audible ? _currentTrack!.MediaType.ToString() : null, elapsed);
        // The minute refresh also catches the 04:00 rollover while idle.
        if (wrote || ++_listeningTicks % 60 == 0) RefreshStreakCue();
    }

    private void OnStreakSettingChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SettingsViewModel.ListeningStreakEnabled)) RefreshStreakCue();
    }

    private void RefreshStreakCue()
    {
        _streak = _library.GetListeningStreak();
        OnPropertyChanged(nameof(HasStreakCue));
        OnPropertyChanged(nameof(StreakDays));
        OnPropertyChanged(nameof(IsStreakTodayValid));
        OnPropertyChanged(nameof(StreakCueTooltip));
    }

    private void StopListeningTracking()
    {
        _listeningTimer?.Stop();
        _settings.PropertyChanged -= OnStreakSettingChanged;
        _listening?.Flush();
        ClosePlay(HeardSeconds());
    }
}
