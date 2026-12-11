using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;
using Serilog;
using NullWave.Models;
using NullWave.Services;
using NullWave.Services.Integration;
using NullWave.Helpers.Logging;
using NullWave.Helpers.Diagnostics;

namespace NullWave.ViewModels;

public partial class PlayerViewModel
{
    private bool _queueInterrupt;
    private bool _forceTrackRetry;
    private System.Collections.Generic.List<Guid> _playlistDeck = new();
    private int _playlistDeckPos;

    public void PlayPlaylist(Playlist playlist)
    {
        if (playlist.Tracks.Count == 0) return;
        _activePlaylist = playlist;
        _activePlaylistIndex = 0;
        _playlistDeck.Clear();
        _playlistDeckPos = 0;
        PlayTrack(playlist.Tracks[0]);
    }

    public void PlayTrack(Track? track)
    {
        if (track == null) return;
        // Debounce: prevent rapid re-clicks on the same track
        if (!_forceTrackRetry && _currentTrack?.Id == track.Id &&
            (DateTime.UtcNow - _trackStartTime).TotalMilliseconds < 1500)
        {
            return;
        }

        // --- PATCH: Prevent UI state corruption if track is still downloading ---
        if (track.MediaType != MediaType.Radio && !string.IsNullOrEmpty(track.Url)
            && (string.IsNullOrEmpty(track.FilePath) || !File.Exists(track.FilePath))
            && _download.IsDownloading(track.Url))
        {
            ToastService.Instance.Show(LocalizationService.Instance["Toast_Download_Still"], ToastType.Info, scope: "download");
            return;
        }

        var t = new StepTimer("PlayTrack");
        try
        {
            if (track == null) return;
            NowPlayingTitle = string.Empty;
            NowPlayingArtist = string.Empty;
            t.Step("init");

            var hadPlaylist = _activePlaylist != null;
            if (_activePlaylist != null)
            {
                int idx = -1;
                for (int i = 0; i < _activePlaylist.Tracks.Count; i++) { if (_activePlaylist.Tracks[i].Id == track.Id) { idx = i; break; } }
                if (idx >= 0) _activePlaylistIndex = idx; else if (!_queueInterrupt) _activePlaylist = null;
            }
            _queueInterrupt = false;

            // Runs once _currentTrack is the new track: filled earlier, the queue starts with the song now playing.
            void SyncQueue()
            {
                if (_activePlaylist != null || hadPlaylist) RebuildAutoQueue();
                else if (KeepPlayingSimilar)
                {
                    if (_playingFromQueue) RefillAutoQueue(); // Next keeps the queue as shown
                    else RebuildAutoQueue(); // a song picked by hand: similar to that one
                }
                t.Step("queue");
            }

            var recordHistory = !_suppressHistoryRecord;
            _suppressHistoryRecord = false;
            if (_currentTrack != null && _currentTrack.Id != track.Id)
            {
                SaveAudiobookProgress();
                if (recordHistory) _navigator.RecordPlay(_currentTrack);
            }
            t.Step("history");

            _hasTriggeredCrossfade = false;
            if (!_forceTrackRetry && _currentTrack != null && track.Id == _currentTrack.Id && _state == PlaybackState.Playing)
            {
                SyncQueue(); // "play playlist" on the song already playing
                ShowAlreadyPlayingToast = true;
                _ = Task.Run(async () => { await Task.Delay(1500); Dispatcher.UIThread.Post(() => ShowAlreadyPlayingToast = false); });
                return;
            }

            _isCrossfading = false; // the engine drops a running fade; its continuation no longer reaches the flag
            var contextChanged = _currentTrack == null || _currentTrack.MediaType != track.MediaType || (track.MediaType == MediaType.Audiobook && (_currentTrack.Album != track.Album || _currentTrack.Artist != track.Artist));
            _playSessionId = Guid.NewGuid();
            CurrentTrack = track;
            _playback.CurrentTrack = track;
            t.Step("setCurrentTrack");
            _navigator.CurrentTrack = track;
            if (contextChanged) _navigator.InvalidateDeck();
            SyncQueue();
            AlbumArtPath = track.AlbumArtPath;
            t.Step("navigator");

            _playRecorded = false;
            _scrobbled = false;
            if (track.MediaType == MediaType.Radio && !string.IsNullOrEmpty(track.Url))
            {
                _pendingResumeTicks = 0;
                _playback.SetRate(1.0f);
                _playback.Play(track.Url);
                t.Step("playRadio");
                _trackStartTime = DateTime.UtcNow;
                StatusText = CurrentTrackDisplay;
                NullActionLogger.TrackPlayed(track.Id.ToString(), track.Title, track.Artist, nameof(PlayerViewModel));
                return;
            }

            // Patch D: Try to relink missing files before giving up and redownloading
            if (!string.IsNullOrEmpty(track.FilePath) && !File.Exists(track.FilePath))
            {
                _library.TryRelink(track);
                t.Step("relink");
            }

            if (!string.IsNullOrEmpty(track.FilePath) && File.Exists(track.FilePath))
            {
                _pendingResumeTicks = track.MediaType == MediaType.Audiobook && _settings.AutoResumeAudiobooks ? track.PlaybackPositionTicks : 0;
                _playback.Play(track.FilePath);
                t.Step("playFile");
                if (track.MediaType == MediaType.Audiobook) _playback.SetRate(_playbackRate); else _playback.SetRate(1.0f);
                t.Step("rate");
                // Patch D: marshal audiobook progress saves to the UI thread.
                if (track.MediaType == MediaType.Audiobook) { _audiobookSaveTimer?.Dispose(); _audiobookSaveTimer = new System.Threading.Timer(_ => Dispatcher.UIThread.Post(SaveAudiobookProgress), null, 5000, 5000); }
                else { _audiobookSaveTimer?.Dispose(); _audiobookSaveTimer = null; }
                
                _trackStartTime = DateTime.UtcNow;
                StatusText = CurrentTrackDisplay;
                NullActionLogger.TrackPlayed(track.Id.ToString(), track.Title, track.Artist, nameof(PlayerViewModel));
                return;
            }

            if (!string.IsNullOrEmpty(track.Url))
            {
                // --- CONSENT GATE ---
                if (!_download.HasConsent())
                {
                    _ = Task.Run(async () =>
                    {
                        if (await _download.EnsureConsentAsync())
                            Dispatcher.UIThread.Post(() => PlayTrack(track));
                    });
                    return;
                }

                _playback.Stop();
                t.Step("stop");
                Position = 0;
                IsDownloading = true;
                StatusText = L("Player_Status_DownloadingBeforePlayback");
                t.Step("state");
                NullActionLogger.ImportStarted(track.Url, nameof(PlayerViewModel));
                t.Step("log");
                _ = _download.DownloadAsync(track.Id.ToString(), track.Url, _settings.AudioFormat, _settings.AudioQuality,
                    title: track.Title, artist: track.Artist);
                t.Step("startDownload");
                return;
            }

            Log.Warning("[PlayerViewModel] PlayTrack failed: FilePath='{FilePath}', Exists={Exists}, Url='{Url}'", track.FilePath, File.Exists(track.FilePath), track.Url);
            _playback.Stop();
            Position = 0;
            StatusText = L("Player_Status_NoPlayableSource");
        }
        finally
        {
            t.Done();
        }
    }

    public void RetryTrack(Track? track)
    {
        _trackStartTime = DateTime.MinValue;
        _forceTrackRetry = true;
        try
        {
            PlayTrack(track);
        }
        finally
        {
            _forceTrackRetry = false;
        }
    }

    private void PlayPause()
    {
        if ((DateTime.UtcNow - _lastPlayPauseTime).TotalMilliseconds < 200) return;
        _lastPlayPauseTime = DateTime.UtcNow;
        if (IsRadio && IsPlaying) { Stop(); return; }
        var pausing = _playback.PausePending;
        if (IsPlaying && !pausing)
        {
            if (!_playback.IsPlaying && !_playback.IsCrossfading)
            {
                _playback.ResyncState();
                return;
            }
            SaveAudiobookProgress();
            if (_settings.FadeOnPauseEnabled) _ = _playback.FadeAndPauseAsync(_settings.FadeOnPauseDurationMs); else _playback.Pause();
            NullActionLogger.TrackPaused(_currentTrack?.Id.ToString() ?? "?", PositionDisplay, nameof(PlayerViewModel));
        }
        else if (_state == PlaybackState.Paused || (pausing && _state == PlaybackState.Playing))
        {
            if (!pausing && _playback.IsPlaying)
            {
                _playback.ResyncState();
                return;
            }
            if (_settings.FadeOnPauseEnabled) _ = _playback.FadeAndResumeAsync(_settings.FadeOnPauseDurationMs); else _playback.Resume();
            if (_currentTrack != null) NullActionLogger.TrackPlayed(_currentTrack.Id.ToString(), _currentTrack.Title, _currentTrack.Artist, nameof(PlayerViewModel));
        }
        else if (_currentTrack != null)
        {
            // Engine and VM disagree (e.g. a state event was swallowed mid-crossfade):
            // resync the button instead of restarting the track from zero.
            if (_playback.IsPlaying) { _playback.ResyncState(); return; }
            PlayTrack(_currentTrack);
        }
        else PlaySelectedTrackRequested?.Invoke();
    }

    private void Stop()
    {
        SaveAudiobookProgress();
        _audiobookSaveTimer?.Dispose();
        _audiobookSaveTimer = null;
        _playback.Stop();
        if (_currentTrack != null) NullActionLogger.TrackStopped(_currentTrack.Id.ToString(), nameof(PlayerViewModel));
    }

    private void SaveAudiobookProgress()
    {
        if (_currentTrack?.MediaType != MediaType.Audiobook) return;
        var duration = _playback.Duration;
        var currentTicks = (long)(_position * duration.Ticks);
        if (currentTicks > 0 && currentTicks != _currentTrack.PlaybackPositionTicks) { _currentTrack.PlaybackPositionTicks = currentTicks; _library.Update(_currentTrack); }
    }

    private void OnTrackFinished()
    {
        if (_isCrossfading) return;
        FinishCurrentTrack();
        if (_navigator.ShouldRepeatCurrent() && _currentTrack != null) PlayTrack(_currentTrack); else PlayNext();
    }

    private void FinishCurrentTrack()
    {
        if (_currentTrack == null) return;
        if (_currentTrack.MediaType == MediaType.Audiobook)
        {
            Position = 0; // or the next save writes the end position back
            _currentTrack.PlaybackPositionTicks = 0;
            _library.Update(_currentTrack);
        }
        if (!_playRecorded) _library.RecordPlay(_currentTrack.Id);
        NullActionLogger.TrackStopped(_currentTrack.Id.ToString(), nameof(PlayerViewModel));
        TryScrobble(playedToEnd: true); // position ticks may stop just short of 100%
        _trackStartTime = DateTime.MinValue; // it finished, so moving on is not a skip
    }

    private Track? DrawPlaylistShuffle()
    {
        if (_activePlaylist == null || _activePlaylist.Tracks.Count == 0) return null;
        if (_playlistDeckPos >= _playlistDeck.Count)
        {
            _playlistDeck = _activePlaylist.Tracks.Select(t => t.Id).ToList();
            for (int i = _playlistDeck.Count - 1; i > 0; i--)
            {
                int j = Random.Shared.Next(i + 1);
                (_playlistDeck[i], _playlistDeck[j]) = (_playlistDeck[j], _playlistDeck[i]);
            }
            _playlistDeckPos = 0;
            if (_currentTrack != null && _playlistDeck.Count > 1 && _playlistDeck[0] == _currentTrack.Id)
            {
                int j = Random.Shared.Next(1, _playlistDeck.Count);
                (_playlistDeck[0], _playlistDeck[j]) = (_playlistDeck[j], _playlistDeck[0]);
            }
        }
        var id = _playlistDeck[_playlistDeckPos++];
        return _activePlaylist.Tracks.FirstOrDefault(t => t.Id == id);
    }

    // Where the playlist is: the playing song, or the last playlist song while a queued one from outside plays.
    private int PlaylistPosition()
    {
        var i = _currentTrack == null ? -1 : _activePlaylist!.Tracks.IndexOf(_currentTrack);
        return i >= 0 ? i : _activePlaylistIndex;
    }

    private void RebuildAutoQueue()
    {
        var t = new StepTimer("RebuildAutoQueue");
        _library.ClearAutoQueue();
        t.Step("clear");
        RefillAutoQueue();
        t.Step("refill");
        t.Done();
    }

    private void PlayPrevious()
    {
        if (DateTime.UtcNow - _lastNavigationTime < NavigationDebounce) return;
        _lastNavigationTime = DateTime.UtcNow;
        var duration = _playback.Duration.TotalSeconds;
        if (duration > 0 && Position * duration > 3.0) { SeekTo(0f); return; }
        _download.CancelCurrentDownload();
        IsDownloading = false;
        if (_currentTrack?.MediaType == MediaType.Audiobook)
        {
            var prevChapter = _navigator.GetPreviousChapter(_currentTrack);
            if (prevChapter != null) { PlayTrack(prevChapter); return; }
        }
        if (_activePlaylist != null && _currentTrack != null && _activePlaylist.Tracks.Any(t => t.Id == _currentTrack.Id))
        {
            var idx = _activePlaylist.Tracks.IndexOf(_currentTrack);
            if (idx > 0)
            {
                _activePlaylistIndex = idx - 1;
                PlayTrack(_activePlaylist.Tracks[idx - 1]);
                return;
            }
            SeekTo(0f);
            return;
        }
        if (_activePlaylist != null) _activePlaylist = null;
        var prev = _navigator.GetPreviousTrack(_currentTrack);
        if (prev != null) { _suppressHistoryRecord = true; PlayTrack(prev); }
    }

    private void PlayNext()
    {
        var t = new StepTimer("PlayNext");
        try { PlayNextCore(); } finally { t.Done(); }
    }

    private void PlayNextCore()
    {
        if (DateTime.UtcNow - _lastNavigationTime < NavigationDebounce) return;
        _lastNavigationTime = DateTime.UtcNow;
        RecordSkipIfEarly();
        _download.CancelCurrentDownload();
        IsDownloading = false;
        if (_currentTrack?.MediaType == MediaType.Audiobook)
        {
            var nextChapter = _navigator.GetNextChapter(_currentTrack);
            if (nextChapter != null) { PlayTrack(nextChapter); return; }
            StatusText = "End of Audiobook";
            return;
        }
        var head = _library.GetQueue();
        if (head.Count > 0)
        {
            bool wasManual = head[0].IsManual;
            var queued = _library.DequeueNext();
            if (queued != null)
            {
                if (wasManual) _queueInterrupt = true;
                PlayQueued(queued);
                RefillAutoQueue();
                return;
            }
        }
        if (_activePlaylist != null && _activePlaylist.Tracks.Count > 0)
        {
            Track? pick = null;
            if (IsShuffle)
            {
                pick = DrawPlaylistShuffle();
            }
            else
            {
                var idx = PlaylistPosition();
                if (idx >= 0 && idx < _activePlaylist.Tracks.Count - 1) pick = _activePlaylist.Tracks[idx + 1];
                else if (RepeatMode == RepeatMode.All)
                {
                    _playlistDeck.Clear(); _playlistDeckPos = 0;
                    pick = _activePlaylist.Tracks[0];
                }
            }
            if (pick != null) { PlayTrack(pick); RefillAutoQueue(); return; }
            StatusText = $"End of '{_activePlaylist.Name}'.";
            return;
        }
        var queuedAuto = _library.DequeueNext();
        if (queuedAuto != null) { PlayQueued(queuedAuto); RefillAutoQueue(); return; }
        var next = _navigator.GetNextTrack(_currentTrack);
        if (next != null) PlayTrack(next); else StatusText = L("Player_Status_EndOfLibrary");
    }

    private void PlayQueued(Track track)
    {
        _playingFromQueue = true;
        try { PlayTrack(track); }
        finally { _playingFromQueue = false; }
    }

    private void RecordSkipIfEarly()
    {
        if (_currentTrack?.MediaType is MediaType.Radio or MediaType.Audiobook) return;
        if (_currentTrack == null || _trackStartTime == DateTime.MinValue) return;
        var elapsed = (DateTime.UtcNow - _trackStartTime).TotalSeconds;
        var window = _settings.SkipPenaltyWindowSeconds;
        if (elapsed < 0.5) return;
        if (elapsed <= window)
        {
            if (_currentTrack.LastSkipped.HasValue && _currentTrack.LastSkipped.Value != DateTime.MinValue) { var daysSinceLastSkip = (DateTime.UtcNow - _currentTrack.LastSkipped.Value).TotalDays; _currentTrack.SkipCount = (int)Math.Round(_currentTrack.SkipCount * Math.Pow(0.5, daysSinceLastSkip)); }
            _currentTrack.SkipCount++;
            _currentTrack.LastSkipped = DateTime.UtcNow;
            _library.Update(_currentTrack);
            Log.Information("[Player] Skip penalty recorded for '{Title}' (skipped after {Elapsed:F1}s, decayed total skips: {Count})", _currentTrack.Title, elapsed, _currentTrack.SkipCount);
            NullActionLogger.User("SkipPenalty", $"track={_currentTrack.Id} elapsed={elapsed:F1}s skips={_currentTrack.SkipCount}", nameof(PlayerViewModel));
        }
    }

    /// <summary>When no playlist is playing, fill the queue with tracks like the current one instead of library order.</summary>
    public bool KeepPlayingSimilar
    {
        get => _settings.KeepPlayingSimilar;
        set
        {
            if (value == _settings.KeepPlayingSimilar) return;
            _settings.KeepPlayingSimilar = value;
            OnPropertyChanged();
            RebuildAutoQueue();
        }
    }

    private void RefillAutoQueue()
    {
        var target = _settings.QueueAutoFillSize;
        var autoCount = _library.GetQueue().Count(e => !e.IsManual);
        var needed = target - autoCount;
        if (needed <= 0) return;
        if (_activePlaylist != null && _activePlaylist.Tracks.Count > 0)
        {
            var adds = new System.Collections.Generic.List<Track>();
            if (IsShuffle)
            {
                for (int i = 0; i < needed; i++)
                {
                    var t = DrawPlaylistShuffle();
                    if (t == null) break;
                    adds.Add(t);
                }
            }
            else
            {
                var start = PlaylistPosition() + 1;
                for (int i = 0; i < needed && start + i < _activePlaylist.Tracks.Count; i++)
                    adds.Add(_activePlaylist.Tracks[start + i]);
            }
            if (adds.Count > 0) _library.FillQueue(adds);
            return;
        }
        var queued = _library.GetQueue().Select(e => e.Track.Id).ToHashSet();
        // Library order starts right after the playing song, so ask past what is already queued. Shuffle draws new ones.
        var upcoming = KeepPlayingSimilar && _currentTrack?.MediaType == MediaType.Music
            ? _navigator.GenerateSimilar(needed, queued)
            : IsShuffle ? _navigator.GenerateUpcoming(needed)
            : _navigator.GenerateUpcoming(autoCount + needed + queued.Count).Where(t => !queued.Contains(t.Id)).Take(needed).ToList();
        _library.FillQueue(upcoming);
    }

    private void CheckCrossfade(float pos)
    {
        if (_currentTrack?.MediaType is MediaType.Radio or MediaType.Audiobook) return;
        if (!_settings.CrossfadeEnabled || _isCrossfading || _hasTriggeredCrossfade || _currentTrack == null) return;
        if (_navigator.ShouldRepeatCurrent()) return;
        
        // Patch A: use cached duration.
        var duration = TrackDuration.TotalSeconds;
        if (duration <= 0 || duration < 2 * _settings.CrossfadeDurationSeconds) return; // too short to fade
        var remaining = duration - (pos * duration);
        if (remaining <= _settings.CrossfadeDurationSeconds)
        {
            _hasTriggeredCrossfade = true;
            // Peek without side effects (queue head, or the next track of an unshuffled playlist); the normal
            // end-of-track path then plays it. shortcut: auto-picked next tracks are not peeked; they rarely continue an album.
            var peek = _library.GetQueue() is { Count: > 0 } q ? q[0].Track
                : _activePlaylist is { } pl && !IsShuffle && PlaylistPosition() is var i && i >= 0 && i < pl.Tracks.Count - 1 ? pl.Tracks[i + 1]
                : null;
            if (peek != null && AudioSettings.ContinuesAlbum(_currentTrack.Album, _currentTrack.TrackNumber, peek.Album, peek.TrackNumber))
            {
                Log.Debug("[Crossfade] Skipped: {Next} continues the album", peek.Title);
                return;
            }
            Track? next = null;
            bool nextFromQueue = false;
            var head = _library.GetQueue();
            if (head.Count > 0)
            {
                nextFromQueue = true;
                _queueInterrupt = head[0].IsManual;
                next = head[0].Track;
            }
            else if (_activePlaylist != null && _activePlaylist.Tracks.Count > 0)
            {
                if (IsShuffle) next = DrawPlaylistShuffle();
                else
                {
                    var index = PlaylistPosition();
                    next = index >= 0 && index < _activePlaylist.Tracks.Count - 1
                        ? _activePlaylist.Tracks[index + 1]
                        : (_navigator.RepeatMode == RepeatMode.All ? _activePlaylist.Tracks[0] : null);
                }
            }
            else
            {
                next = _navigator.GetNextTrack(_currentTrack);
            }

            // The normal track change resumes an audiobook's position, speed and progress saving; crossfade does not.
            if (next?.MediaType == MediaType.Audiobook)
            {
                if (!nextFromQueue && _activePlaylist != null && IsShuffle) _playlistDeckPos--; // draw it again at the end
                _queueInterrupt = false;
                return;
            }

            var hadPlaylist = _activePlaylist != null;
            if (next != null && _activePlaylist != null)
            {
                int idx = _activePlaylist.Tracks.IndexOf(next);
                if (idx >= 0) _activePlaylistIndex = idx; else if (!_queueInterrupt) _activePlaylist = null;
                _queueInterrupt = false;
            }

            // Patch D: don't silently lose a queued track whose file moved.
            if (next != null && !string.IsNullOrEmpty(next.FilePath) && !File.Exists(next.FilePath))
                _library.TryRelink(next);

            // A song that would end while still fading in is left to the normal end-of-track path.
            var tooShort = next != null && next.Duration > TimeSpan.Zero && next.Duration.TotalSeconds < 2 * _settings.CrossfadeDurationSeconds;

            if (next != null && !tooShort && !string.IsNullOrEmpty(next.FilePath)
                && File.Exists(next.FilePath) && PlaybackService.CanOpenLocal(next.FilePath))
            {
                if (nextFromQueue)
                    _library.DequeueNext();

                TryScrobble(playedToEnd: true); // the outgoing track is finishing
                _isCrossfading = true;
                var left = _currentTrack;
                CurrentTrack = next;
                _navigator.CurrentTrack = next;
                // After the dequeue: rebuilt before it, a shuffled playlist dropped a different song than the one playing.
                if (hadPlaylist) RebuildAutoQueue(); // also drops the entries of a playlist just left
                else if (nextFromQueue) RefillAutoQueue();
                AlbumArtPath = next.AlbumArtPath;
                StatusText = CurrentTrackDisplay;
                Log.Information("Starting crossfade transition to {NextTitle}", next.Title);
                var sessionId = _playSessionId;
                var crossfadeTask = _playback.CrossfadeToAsync(next.FilePath, _settings.CrossfadeDurationSeconds * 1000, _volume);
                _ = crossfadeTask.ContinueWith(t =>
                {
                    Dispatcher.UIThread.Post(() =>
                    {
                        if (sessionId != _playSessionId) return;
                        _isCrossfading = false;
                        if (!t.IsCompletedSuccessfully) return;
                        _trackStartTime = DateTime.UtcNow;
                        // Mitigation for silent track B after crossfade. A pause mid-fade ends the fade early,
                        // but the new track is still the one playing, so the rest below still applies.
                        if (t.Result == _playback.CrossfadeGeneration) _playback.Volume = _volume;
                        if (left != null) _navigator.RecordPlay(left);
                        _playRecorded = false;
                        _scrobbled = false;
                        _hasTriggeredCrossfade = false;
                        NullActionLogger.TrackPlayed(next.Id.ToString(), next.Title, next.Artist, nameof(PlayerViewModel));
                    });
                });
            }
            else
            {
                _queueInterrupt = false;
                Log.Debug("[PlayerViewModel] Approaching end of playlist or no valid next track. Crossfade bypassed.");
            }
        }
    }

    /// <summary>
    /// Sends the current track to Last.fm once it passes <see cref="ScrobbleRule"/>. Runs on every
    /// position tick, so skipping a song after the threshold still scrobbles. The timestamp is the
    /// time the track started, as Last.fm expects.
    /// </summary>
    private void TryScrobble(bool playedToEnd = false)
    {
        var track = _currentTrack;
        if (track == null || _scrobbled || track.MediaType == MediaType.Audiobook) return;
        var duration = TrackDuration.TotalSeconds;
        var played = playedToEnd ? duration : Position * duration;
        if (!ScrobbleRule.ShouldScrobble(played, duration, _settings.ScrobbleThreshold)) return;

        _scrobbled = true;
        var fresh = _library.GetAll().FirstOrDefault(t => t.Id == track.Id) ?? track;
        var startedAt = _trackStartTime == DateTime.MinValue ? DateTime.UtcNow : _trackStartTime;
#if !DEBUG
        TrackScrobbleRequested?.Invoke(fresh.Title, fresh.Artist, startedAt);
#else
        _ = (fresh, startedAt); // scrobbling is off in debug builds
#endif
    }

    private void CheckPlayRecorded()
    {
        if (_currentTrack == null) return;
        if (!_isCrossfading) TryScrobble();
        if (_playRecorded) return;

        // Patch A: use cached duration.
        var duration = TrackDuration.TotalSeconds;
        if (duration <= 0) return;
        var elapsed = Position * duration;
        if (elapsed >= Math.Min(30, duration * _settings.ScrobbleThreshold)) { _playRecorded = true; _library.RecordPlay(_currentTrack.Id); }
    }

    private void StartSleepTimer(int minutes)
    {
        CancelSleepTimer();
        SleepTimerRemaining = TimeSpan.FromMinutes(minutes);
        SleepTimerMinutes = minutes;
        _sleepTimer = new System.Threading.Timer(_ =>
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (SleepTimerRemaining.TotalSeconds <= 1)
                {
                    CancelSleepTimer();
                    if (IsPlaying) { _ = _playback.FadeAndPauseAsync(1500).ContinueWith(_ => Dispatcher.UIThread.Post(() => { Stop(); ToastService.Instance.Show(L("MiniPlayer_SleepTimer_Stopped"), ToastType.Info, scope: "sleep"); })); }
                    return;
                }
                SleepTimerRemaining = SleepTimerRemaining.Add(TimeSpan.FromSeconds(-1));
            });
        }, null, 1000, 1000);
        ToastService.Instance.Show(string.Format(L("MiniPlayer_SleepTimer_Started"), minutes), ToastType.Success, scope: "sleep");
    }

    private void CancelSleepTimer()
    {
        _sleepTimer?.Dispose();
        _sleepTimer = null;
        SleepTimerRemaining = TimeSpan.Zero;
        SleepTimerMinutes = 0;
        SleepTimerEndOfChapter = false; // or a timed preset leaves two items ticked
    }
}