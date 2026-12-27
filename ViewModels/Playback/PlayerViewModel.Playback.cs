using System;
using System.Collections.Specialized;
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
    private Guid? _steppedBackFrom;
    private Track? _listedTrack; // the last song that played as part of the list, not one queued by hand in between

    /// <summary>A song picked from the whole library: forget any list that was playing.</summary>
    public void PlayFromLibrary(Track track)
    {
        var list = _activePlaylist;
        var hadList = list != null;
        _activePlaylist = null;
        PlayTrack(track);
        if (_currentTrack?.Id != track.Id) { _activePlaylist = list; return; } // refused: it is still downloading
        // In library order the queue still continues from the old song; a shuffled one fits any song.
        _filledUpTo = null; // picked by hand: the library goes on from here
        if (hadList || (!IsShuffle && _library.GetQueue().Any(e => !e.IsManual))) RebuildAutoQueue();
    }

    /// <summary>A clip heard from a dialog: the list that was playing stays. It is not counted, scrobbled or kept in the history,
    /// has no crossfade, and nothing follows it.</summary>
    public void PlayPreview(Track preview)
    {
        _queueInterrupt = true;
        _preview = preview;
        PlayTrack(preview);
    }

    private Track? _preview;
    private bool IsClip => _preview != null && ReferenceEquals(_currentTrack, _preview);
    /// <summary>A clip started with <see cref="PlayPreview"/> reached its end by itself, so its dialog can drop the stop icon.</summary>
    public event Action<Track>? PreviewFinished;

    /// <summary>A track removed from the library also leaves the list being played; a merged duplicate is replaced there by
    /// <paramref name="kept"/>. Call it after the playlists were changed: the list can be a playlist itself (already
    /// changed then) or a copy of what a page showed.</summary>
    public void ForgetTrack(Guid id, Track? kept = null) => ForgetTracks([(id, kept)]);

    /// <summary>The same for many at once, in their order; the queue follows once.</summary>
    public void ForgetTracks(System.Collections.Generic.IReadOnlyCollection<(Guid Id, Track? Kept)> changes)
    {
        if (_activePlaylist == null) return;
        var tracks = _activePlaylist.Tracks;
        var listed = ListedIds();
        var gone = new System.Collections.Generic.HashSet<Guid>();
        var removed = false;
        void TakeOut()
        {
            for (var i = tracks.Count - 1; i >= 0 && gone.Count > 0; i--)
                if (gone.Contains(tracks[i].Id)) tracks.RemoveAt(i); // OnListEdited moves the place
            gone.Clear();
        }
        foreach (var (id, kept) in changes)
        {
            if (kept != null)
            {
                TakeOut();
                if (listed.Contains(id) && listed.Add(kept.Id))
                {
                    tracks[IndexInList(id)] = kept;
                    if (IndexInList(id) < 0) listed.Remove(id); // listed twice: the other copy still has to go
                }
                // Only when it took the old place: from elsewhere in the list it would move the place there.
                if (_listedTrack?.Id == id && IndexInList(kept.Id) == _activePlaylistIndex) _listedTrack = kept;
                continue; // the removal of the duplicate follows
            }
            removed = true;
            if (listed.Remove(id)) gone.Add(id);
        }
        TakeOut();
        if (removed) FollowListEdits(false);
    }

    /// <summary>The same for songs taken out of one playlist only.</summary>
    public void ForgetTracksFrom(Guid playlist, System.Collections.Generic.IReadOnlyCollection<Guid> ids)
    {
        if (_activePlaylist?.Id == playlist) ForgetTracks(ids.Select(id => (id, (Track?)null)).ToList());
    }

    /// <summary>Songs added to the playlist that is playing, also when what plays is a sorted or filtered copy of it.</summary>
    public void AddedToList(Guid playlist, System.Collections.Generic.IReadOnlyCollection<Track> tracks)
    {
        if (_activePlaylist?.Id != playlist) return;
        var listed = ListedIds();
        foreach (var track in tracks) if (listed.Add(track.Id)) _activePlaylist.Tracks.Add(track);
    }

    private System.Collections.Generic.HashSet<Guid> ListedIds() => _activePlaylist!.Tracks.Select(t => t.Id).ToHashSet();

    // In list order: songs already played out of their turn, or taken out of the queue, are passed over
    // until the person picks a song again. Not used while shuffled: the deck does that there.
    private readonly System.Collections.Generic.HashSet<Guid> _skip = new();
    private bool _queueArranged; // the queue was reordered or thinned by hand since it was last built

    private void OnQueueArranged(QueueEntry? removed)
    {
        _queueArranged = true;
        if (removed is { IsManual: false } && !IsShuffle) _skip.Add(removed.Track.Id);
    }

    private Track? NextInList() => _activePlaylist!.Tracks.Skip(PlaylistPosition() + 1).FirstOrDefault(t => !_skip.Contains(t.Id));

    /// <summary>A song added to the playlist that is playing, also when what plays is a sorted or filtered copy of it.</summary>
    public void AddedToList(Guid playlist, Track track)
    {
        if (_activePlaylist?.Id == playlist && IndexInList(track.Id) < 0) _activePlaylist.Tracks.Add(track);
    }

    // In list order: songs already played out of their turn, or taken out of the queue, are passed over
    // until the person picks a song again. Not used while shuffled: the deck does that there.
    private readonly System.Collections.Generic.HashSet<Guid> _skip = new();
    private bool _queueArranged; // the queue was reordered or thinned by hand since it was last built

    private void OnQueueArranged(QueueEntry? removed)
    {
        _queueArranged = true;
        if (removed is { IsManual: false } && !IsShuffle) _skip.Add(removed.Track.Id);
    }

    private Track? NextInList() => _activePlaylist!.Tracks.Skip(PlaylistPosition() + 1).FirstOrDefault(t => !_skip.Contains(t.Id));

    private bool _listEdited, _listReordered;
    // Keeps the place exact on every edit; the queue follows once for many edits.
    private void OnListEdited(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (!ReferenceEquals(sender, _activePlaylist?.Tracks)) return;
        var append = e.Action == NotifyCollectionChangedAction.Add && e.NewStartingIndex == _activePlaylist!.Tracks.Count - 1;
        if (e.Action != NotifyCollectionChangedAction.Replace)
        {
            if (e.OldItems != null && e.OldStartingIndex <= _activePlaylistIndex) _activePlaylistIndex--;
            if (e.NewItems != null && e.NewStartingIndex <= _activePlaylistIndex) _activePlaylistIndex++;
            if (e.Action == NotifyCollectionChangedAction.Move) PlaylistPosition(); // it may be the playing song that moved
        }
        // A new song joins this shuffled round, unless it waits already.
        if (e.Action == NotifyCollectionChangedAction.Add && IsShuffle && _playlistDeck.Count > 0)
            foreach (Track t in e.NewItems!)
                if (_playlistDeck.IndexOf(t.Id, _playlistDeckPos) < 0 && !_library.GetQueue().Any(q => !q.IsManual && q.Track.Id == t.Id))
                    _playlistDeck.Insert(Random.Shared.Next(_playlistDeckPos, _playlistDeck.Count + 1), t.Id);
        _listReordered |= !append && e.Action != NotifyCollectionChangedAction.Remove;
        if (_listEdited) return;
        _listEdited = true;
        Dispatcher.UIThread.Post(() => { _listEdited = false; FollowListEdits(_listReordered); _listReordered = false; });
    }

    // Songs taken out or added at the end leave the queue's hand-made order alone.
    private void FollowListEdits(bool reordered)
    {
        if (_activePlaylist == null) return;
        if (reordered && !_queueArranged) { RebuildAutoQueue(); return; }
        foreach (var e in _library.GetQueue())
            if (!e.IsManual && IndexInList(e.Track.Id) < 0) _library.RemoveFromQueue(e, byHand: false);
        if (reordered && !IsShuffle) QueueWhatWasPutInBetween();
        RefillAutoQueue();
    }

    // A song moved or put back between the ones waiting joins them after its neighbour in the list; the order
    // made by hand stays. Songs further down come with the next fill.
    private void QueueWhatWasPutInBetween()
    {
        var tracks = _activePlaylist!.Tracks;
        var place = PlaylistPosition();
        var furthest = _library.GetQueue().Where(e => !e.IsManual).Select(e => IndexInList(e.Track.Id)).Append(place).Max();
        for (var i = place + 1; i < furthest; i++)
        {
            var queue = _library.GetQueue().ToList();
            if (_skip.Contains(tracks[i].Id) || queue.Any(e => e.Track.Id == tracks[i].Id)) continue;
            var at = -1;
            for (var before = i - 1; before > place && at < 0; before--)
                at = queue.FindIndex(e => !e.IsManual && e.Track.Id == tracks[before].Id);
            if (at < 0) at = queue.FindIndex(e => !e.IsManual) - 1; // none before it waits: first of the automatic ones
            _library.InsertAutoQueue(at < -1 ? queue.Count : at + 1, tracks[i]);
        }
    }

    private int IndexInList(Guid id)
    {
        for (var i = 0; i < _activePlaylist!.Tracks.Count; i++)
            if (_activePlaylist.Tracks[i].Id == id) return i;
        return -1;
    }

    /// <summary>Plays a list from <paramref name="start"/> (or its top); Next and Previous stay inside it.</summary>
    public void PlayPlaylist(Playlist playlist, Track? start = null)
    {
        if (playlist.Tracks.Count == 0) return;
        start ??= playlist.Tracks[0];
        if (StillDownloading(start)) { PlayTrack(start); return; } // only says so; the old list plays on
        _activePlaylist = playlist;
        playlist.Tracks.CollectionChanged -= OnListEdited;
        playlist.Tracks.CollectionChanged += OnListEdited;
        _activePlaylistIndex = 0;
        _listedTrack = null;
        _playlistDeck.Clear();
        _playlistDeckPos = 0;
        _skip.Clear();
        PlayTrack(start);
    }

    private bool StillDownloading(Track track) => track.MediaType != MediaType.Radio && !string.IsNullOrEmpty(track.Url)
        && (string.IsNullOrEmpty(track.FilePath) || !File.Exists(track.FilePath)) && _download.IsDownloading(track.Url);

    /// <summary>Plays a song. A second click on the same one within 1.5 seconds is ignored.</summary>
    public void PlayTrack(Track? track)
    {
        if (track == null) return;
        // Debounce: prevent rapid re-clicks on the same track
        if (!_forceTrackRetry && _currentTrack?.Id == track.Id &&
            _trackStartTime != DateTime.MinValue && Environment.TickCount64 - _trackStartedAt < 1500)
        {
            return;
        }

        // --- PATCH: Prevent UI state corruption if track is still downloading ---
        if (StillDownloading(track))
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
                // A song queued by hand (also when it repeats) leaves the place in the list alone, even if the list has it too.
                var visitor = _queueInterrupt || (_listedTrack != null && _currentTrack?.Id == track.Id && _listedTrack.Id != track.Id);
                if (!visitor) FollowList(track);
                if (!visitor && !_playingFromQueue && !_steppingBack && _currentTrack?.Id != track.Id) _skip.Clear(); // a song picked by hand
                if (!IsShuffle) _skip.Add(track.Id);
            }
            _queueInterrupt = false;

            // Runs once _currentTrack is the new track: filled earlier, the queue starts with the song now playing.
            void SyncQueue()
            {
                if (_activePlaylist != null && _playingFromQueue) RefillAutoQueue(); // the queue already is what comes next
                else if (_activePlaylist != null || hadPlaylist) RebuildAutoQueue();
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
                if (recordHistory && !IsClip) _navigator.RecordPlay(_currentTrack);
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
            Position = 0; // or the old track's position counts for this one until its first report
            t.Step("setCurrentTrack");
            _navigator.CurrentTrack = track;
            if (contextChanged) _navigator.InvalidateDeck();
            SyncQueue();
            AlbumArtPath = track.AlbumArtPath;
            t.Step("navigator");

            _playRecorded = false;
            _scrobbled = false;
            ResetHeard();
            if (track.MediaType == MediaType.Radio && !string.IsNullOrEmpty(track.Url))
            {
                _pendingResumeTicks = 0;
                _playback.SetRate(1.0f);
                _playback.Play(track.Url);
                t.Step("playRadio");
                MarkTrackStart();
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
                
                MarkTrackStart();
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
                _nothingLoaded = true;
                Position = 0;
                t.Step("state");
                NullActionLogger.ImportStarted(track.Url, nameof(PlayerViewModel));
                t.Step("log");
                _ = _download.DownloadAsync(track.Id.ToString(), track.Url, _settings.AudioFormat, _settings.AudioQuality,
                    title: track.Title, artist: track.Artist, cancelOnSkip: true);
                t.Step("startDownload");
                return;
            }

            Log.Warning("[PlayerViewModel] PlayTrack failed: FilePath='{FilePath}', Exists={Exists}, Url='{Url}'", track.FilePath, File.Exists(track.FilePath), track.Url);
            _playback.Stop();
            _nothingLoaded = true;
            Position = 0;
            ToastService.Instance.Show(LocalizationService.Instance["Files_FileMissing"], ToastType.Warning, title: track.Title, scope: "playback"); // a pulled USB stick, a deleted file
        }
        finally
        {
            t.Done();
        }
    }

    /// <summary>Plays the song again at once, without the double-click guard of <see cref="PlayTrack"/>.</summary>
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
        if (Environment.TickCount64 - _lastPlayPauseAt < 200) return;
        _lastPlayPauseAt = Environment.TickCount64;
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

    /// <summary>Stops a listen-before-adding clip and takes it out of the player bar, so Play cannot reach a file or address that is gone.</summary>
    public void EndPreview(Track preview)
    {
        if (CurrentTrack?.Id != preview.Id) return; // something else was started since
        Stop();
        CurrentTrack = null;
        _playback.CurrentTrack = null;
        _navigator.CurrentTrack = null;
        AlbumArtPath = null;
        Position = 0;
    }

    private void SaveAudiobookProgress()
    {
        if (_currentTrack?.MediaType != MediaType.Audiobook) return;
        var duration = _playback.Duration;
        var currentTicks = (long)(_position * duration.Ticks);
        if (currentTicks > 0 && currentTicks != _currentTrack.PlaybackPositionTicks) { _currentTrack.PlaybackPositionTicks = currentTicks; _library.Update(_currentTrack); }
    }

    /// <summary>"Auto-play next" is off: playback stops when the song ends, unless the user queued the next one by hand. Chapters of an audiobook always go on.</summary>
    private bool StopsAtEnd => !_settings.AutoPlayNext && _currentTrack?.MediaType != MediaType.Audiobook && _library.GetQueue() is not [{ IsManual: true }, ..];

    private void OnTrackFinished()
    {
        if (_isCrossfading) return;
        if (IsClip)
        {
            var ended = _preview!;
            PreviewFinished?.Invoke(ended);
            EndPreview(ended);
            return;
        }
        FinishCurrentTrack();
        if (_navigator.ShouldRepeatCurrent() && _currentTrack != null) PlayTrack(_currentTrack);
        else if (!StopsAtEnd) PlayNext();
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
        var duration = TrackDuration.TotalSeconds;
        if (!_playRecorded && (duration <= 0 || HeardSeconds(playedToEnd: true) >= PlayCountSeconds(duration))) SavePlay(HeardSeconds(playedToEnd: true));
        ClosePlay(HeardSeconds(playedToEnd: true));
        NullActionLogger.TrackStopped(_currentTrack.Id.ToString(), nameof(PlayerViewModel));
        TryScrobble(playedToEnd: true); // position ticks may stop just short of 100%
        _trackStartTime = DateTime.MinValue; // it finished, so moving on is not a skip
    }

    private Track? DrawPlaylistShuffle()
    {
        if (_activePlaylist == null || _activePlaylist.Tracks.Count == 0) return null;
        if (_playlistDeckPos >= _playlistDeck.Count)
        {
            // The first round leaves out the song the list was started with: it has played.
            var started = _playlistDeck.Count == 0 && _activePlaylist.Tracks.Count > 1 ? (_listedTrack ?? _currentTrack)?.Id : null;
            _playlistDeck = _activePlaylist.Tracks.Select(t => t.Id).Where(id => id != started).ToList();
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
        // Removed from the list since the deck was dealt: draw again. The next deck holds only what is left.
        return _activePlaylist.Tracks.FirstOrDefault(t => t.Id == id) ?? DrawPlaylistShuffle();
    }

    // Where the playlist is: its last song that played, also while one queued by hand plays. -1 is before its first song.
    private int PlaylistPosition()
    {
        var i = (_listedTrack ?? _currentTrack) is { } last ? IndexInList(last.Id) : -1;
        if (i >= 0) _activePlaylistIndex = i;
        return _activePlaylistIndex;
    }

    // A song of the list moves the place in it; any other song ends the list.
    private void FollowList(Track track)
    {
        var i = IndexInList(track.Id);
        if (i < 0) { _activePlaylist = null; _listedTrack = null; return; }
        _activePlaylistIndex = i;
        _listedTrack = track;
    }

    private void RebuildAutoQueue()
    {
        var t = new StepTimer("RebuildAutoQueue");
        _queueArranged = false;
        _filledUpTo = null;
        // Shuffled songs that were waiting go back on the deck, or this round would leave them out.
        if (IsShuffle && _activePlaylist != null && _playlistDeck.Count > 0)
        {
            _playlistDeck.InsertRange(_playlistDeckPos, _library.GetQueue()
                .Where(e => !e.IsManual && e.Track.Id != _currentTrack?.Id && IndexInList(e.Track.Id) >= 0).Select(e => e.Track.Id));
            if (_steppedBackFrom is { } next) // Next after Previous returns to it
            {
                if (_playlistDeck.IndexOf(next, _playlistDeckPos) is >= 0 and var dealt) _playlistDeck.RemoveAt(dealt); // a new round has it already
                _playlistDeck.Insert(_playlistDeckPos, next);
            }
        }
        _library.ClearAutoQueue();
        t.Step("clear");
        RefillAutoQueue();
        t.Step("refill");
        t.Done();
    }

    private void PlayPrevious()
    {
        if (Environment.TickCount64 - _lastNavigationAt < NavigationDebounceMs) return;
        _lastNavigationAt = Environment.TickCount64;
        var duration = _playback.Duration.TotalSeconds;
        if (duration > 0 && Position * duration > 3.0) { SeekTo(0f); return; }
        _download.CancelCurrentDownload();
        if (_currentTrack?.MediaType == MediaType.Audiobook)
        {
            var prevChapter = _navigator.GetPreviousChapter(_currentTrack);
            if (prevChapter != null) { PlayTrack(prevChapter); return; }
        }
        if (_activePlaylist != null && _currentTrack != null)
        {
            // Shuffled: the song really heard before this one. After a song queued by hand: the list's own last song.
            var inPlace = _listedTrack == null || (_listedTrack.Id == _currentTrack.Id && IndexInList(_currentTrack.Id) >= 0);
            var back = IsShuffle ? _navigator.TakeLastPlayed(_currentTrack, _activePlaylist.Tracks)
                : _activePlaylist.Tracks.ElementAtOrDefault(PlaylistPosition() - (inPlace ? 1 : 0));
            if (back == null) { SeekTo(0f); return; }
            _suppressHistoryRecord = IsShuffle; // or the next Previous comes straight back here
            if (IsShuffle && inPlace) _steppedBackFrom = _currentTrack.Id;
            // Previous keeps what was taken out or heard; only the song it leaves comes again.
            if (inPlace) _skip.Remove(_currentTrack.Id);
            _steppingBack = true;
            PlayTrack(back);
            _steppingBack = false;
            _steppedBackFrom = null;
            return;
        }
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
        if (Environment.TickCount64 - _lastNavigationAt < NavigationDebounceMs) return;
        _lastNavigationAt = Environment.TickCount64;
        RecordSkipIfEarly();
        _download.CancelCurrentDownload();
        if (_currentTrack?.MediaType == MediaType.Audiobook)
        {
            var nextChapter = _navigator.GetNextChapter(_currentTrack);
            if (nextChapter != null) { PlayTrack(nextChapter); return; }
            if (_library.GetQueue() is not [{ IsManual: true }, ..]) return; // the book is over; only a song queued by hand follows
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
        if (_activePlaylist is { Tracks.Count: 0 }) return; // emptied: the library does not take over
        if (_activePlaylist != null)
        {
            if (IsShuffle)
            {
                if (DrawPlaylistShuffle() is { } drawn) { PlayTrack(drawn); RefillAutoQueue(); }
                return;
            }
            var pick = NextInList();
            if (pick == null && RepeatMode == RepeatMode.All)
            {
                _playlistDeck.Clear(); _playlistDeckPos = 0;
                _skip.Clear();
                pick = _activePlaylist.Tracks[0];
            }
            if (pick != null) { PlayQueued(pick); RefillAutoQueue(); } // it goes on, so the round's passed-over songs stay
            return;
        }
        var queuedAuto = _library.DequeueNext();
        if (queuedAuto != null) { PlayQueued(queuedAuto); RefillAutoQueue(); return; }
        var next = _navigator.GetNextTrack(_currentTrack);
        if (next != null) PlayTrack(next);
    }

    private void PlayQueued(Track track)
    {
        _playingFromQueue = true;
        try { PlayTrack(track); }
        finally { _playingFromQueue = false; }
    }

    private void MarkTrackStart()
    {
        _trackStartTime = DateTime.UtcNow;
        _trackStartedAt = Environment.TickCount64;
    }

    private void RecordSkipIfEarly()
    {
        if (IsClip || _currentTrack?.MediaType is MediaType.Radio or MediaType.Audiobook) return;
        if (_currentTrack == null || _trackStartTime == DateTime.MinValue) return;
        var elapsed = (Environment.TickCount64 - _trackStartedAt) / 1000.0;
        var window = _settings.SkipPenaltyWindowSeconds;
        if (elapsed < 0.5) return;
        if (elapsed <= window)
        {
            _currentTrack.SkipCount = PlaybackNavigator.EffectiveSkips(_currentTrack) + 1;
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
        if (needed <= 0 || _activePlaylist is { Tracks.Count: 0 }) return; // an emptied playlist does not go on with the library
        if (_activePlaylist != null && _activePlaylist.Tracks.Count > 0)
        {
            var adds = new System.Collections.Generic.List<Track>();
            if (IsShuffle)
            {
                // This round only: the next one is dealt when the queue has run empty, so no song waits in it twice.
                bool Left()
                {
                    while (_playlistDeckPos < _playlistDeck.Count && IndexInList(_playlistDeck[_playlistDeckPos]) < 0) _playlistDeckPos++; // gone from the list
                    return _playlistDeckPos < _playlistDeck.Count;
                }
                while (adds.Count < needed && (Left() || autoCount + adds.Count == 0))
                {
                    var t = DrawPlaylistShuffle();
                    if (t == null) break;
                    adds.Add(t);
                }
            }
            else
            {
                var queue = _library.GetQueue();
                var start = queue.Where(e => !e.IsManual).Select(e => IndexInList(e.Track.Id)).Append(PlaylistPosition()).Max() + 1;
                var waiting = queue.Select(e => e.Track.Id).ToHashSet();
                adds.AddRange(_activePlaylist.Tracks.Skip(start).Where(t => !_skip.Contains(t.Id) && !waiting.Contains(t.Id)).Take(needed));
            }
            if (adds.Count > 0) _library.FillQueue(adds);
            return;
        }
        var queued = _library.GetQueue().Select(e => e.Track.Id).ToHashSet();
        // Library order starts right after the playing song, so ask past what is already queued. Shuffle draws new ones.
        var upcoming = KeepPlayingSimilar && _currentTrack?.MediaType == MediaType.Music
            ? _navigator.GenerateSimilar(needed, queued)
            : IsShuffle ? _navigator.GenerateUpcoming(needed)
            // After the furthest song filled so far: a moved or removed entry, or one queued by hand, does not change that.
            : _navigator.GenerateUpcoming(autoCount + needed + queued.Count, autoCount == 0 ? null : _filledUpTo ?? _library.GetQueue().LastOrDefault(e => !e.IsManual)?.Track).Where(t => !queued.Contains(t.Id)).Take(needed).ToList();
        if (!IsShuffle && !KeepPlayingSimilar && upcoming.Count > 0) _filledUpTo = upcoming[^1];
        _library.FillQueue(upcoming);
    }

    private Track? _filledUpTo; // library order only
    private bool _steppingBack;

    private int _crossfadeTick;

    /// <summary>VLC's last position tick comes up to a second before the end, too early for the short gapless overlap.
    /// The newest tick therefore looks again at the right moment.</summary>
    private async Task CheckCrossfadeLaterAsync(double seconds, float pos)
    {
        var (tick, track) = (_crossfadeTick, _currentTrack);
        await Task.Delay(TimeSpan.FromSeconds(seconds));
        if (tick == _crossfadeTick && ReferenceEquals(track, _currentTrack) && State == PlaybackState.Playing) CheckCrossfade(pos);
    }

    /// <summary>The user's own transitions between two songs; null in tests that do not need them.</summary>
    public TransitionService? Transitions { get; set; }

    // Without side effects: the queue head, or the next track of an unshuffled playlist or library. The normal
    // end-of-track path then plays it. shortcut: shuffled next tracks are not peeked; they rarely continue an album,
    // and silence at their start is not skipped.
    private Track? PeekNext() => _library.GetQueue() is { Count: > 0 } q ? q[0].Track
        : _activePlaylist == null ? _navigator.PeekNext(_currentTrack!)
        : IsShuffle ? null
        : NextInList();

    private void CheckCrossfade(float pos)
    {
        _crossfadeTick++;
        if (IsClip || _currentTrack?.MediaType is MediaType.Radio or MediaType.Audiobook) return;
        if (_isCrossfading || _hasTriggeredCrossfade || _currentTrack == null) return;
        if (_navigator.ShouldRepeatCurrent() || StopsAtEnd) return;
        // The user's own transition wins over the settings, also when crossfade is off.
        var own = Transitions?.StartsAt(_currentTrack) == true && PeekNext() is { } after ? Transitions.Find(_currentTrack, after) : null;
        var fadeSeconds = own?.Fade.TotalSeconds ?? AudioSettings.TransitionSeconds(_settings.CrossfadeEnabled, _settings.CrossfadeDurationSeconds, _settings.GaplessEnabled);
        var gapless = !_settings.CrossfadeEnabled; // fadeSeconds > 0 and no crossfade: the short overlap that hides the gap
        if (fadeSeconds <= 0) return;
        
        // Patch A: use cached duration.
        var duration = TrackDuration.TotalSeconds;
        if (duration <= 0 || duration < (own != null ? 1 : 2) * fadeSeconds) return; // too short to fade; an own transition was checked when it was saved
        var remaining = duration - (pos * duration);
        if (remaining > fadeSeconds + (own != null ? duration - own.FromEnd.TotalSeconds : EdgeSilence.MaxSeconds) + 10) return; // the 10 s are for measuring the silence
        var peek = PeekNext();
        var sameAlbum = peek != null && AudioSettings.ContinuesAlbum(_currentTrack.Album, _currentTrack.TrackNumber, peek.Album, peek.TrackNumber);
        var trim = !sameAlbum && own == null; // a pause inside an album is meant to be there
        if (trim)
        {
            _edges.Prepare(_currentTrack.FilePath);
            _edges.Prepare(peek?.FilePath);
        }
        var tail = trim ? Math.Min(_edges.Get(_currentTrack.FilePath).Tail, duration - 2 * fadeSeconds) // a short song is still heard
            : own != null ? duration - own.FromEnd.TotalSeconds : 0;
        tail = Math.Max(tail, AudioSettings.EndLossSeconds);
        var wait = remaining - fadeSeconds - tail;
        if (wait is > 0 and < 1.5) _ = CheckCrossfadeLaterAsync(wait, (float)((duration - fadeSeconds - tail + 0.01) / duration)); // a hair past the moment, for rounding
        if (AudioSettings.IsTransitionDue(remaining, fadeSeconds, tail))
        {
            _hasTriggeredCrossfade = true;
            // A crossfade would cut into an album meant to run on; the gapless overlap is made for exactly that case.
            if (!gapless && sameAlbum && own == null)
            {
                Log.Debug("[Crossfade] Skipped: {Next} continues the album", peek!.Title);
                return;
            }
            Track? next = null;
            bool nextFromQueue = false, wraps = false;
            var head = _library.GetQueue();
            if (head.Count > 0)
            {
                nextFromQueue = true;
                _queueInterrupt = head[0].IsManual;
                next = head[0].Track;
            }
            else if (_activePlaylist != null)
            {
                if (IsShuffle) next = DrawPlaylistShuffle();
                else
                {
                    next = NextInList();
                    wraps = next == null && _navigator.RepeatMode == RepeatMode.All && _activePlaylist.Tracks.Count > 0;
                    if (wraps) next = _activePlaylist.Tracks[0];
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
            var byHand = _queueInterrupt;
            _queueInterrupt = false;

            // Patch D: don't silently lose a queued track whose file moved.
            if (next != null && !string.IsNullOrEmpty(next.FilePath) && !File.Exists(next.FilePath))
                _library.TryRelink(next);

            // A song that would end while still fading in is left to the normal end-of-track path.
            // An own transition was checked when it was saved; asking for the same room again would refuse it for a rounding.
            var lead = own?.ToStart.TotalSeconds ?? (trim ? _edges.Get(next?.FilePath).Lead : 0);
            var tooShort = next != null && next.Duration > TimeSpan.Zero && next.Duration.TotalSeconds - lead < (own != null ? 1 : 2) * fadeSeconds;

            if (next != null && !tooShort && !string.IsNullOrEmpty(next.FilePath)
                && File.Exists(next.FilePath) && PlaybackService.CanOpenLocal(next.FilePath))
            {
                if (nextFromQueue)
                    _library.DequeueNext();
                if (wraps) _skip.Clear();
                if (_activePlaylist != null && !IsShuffle) _skip.Add(next.Id);
                if (_activePlaylist != null && !byHand) FollowList(next);

                _heardSeconds += own != null ? Math.Min(remaining, fadeSeconds) : remaining; // the outgoing track is finishing, and the fade-out is still heard
                TryScrobble();
                ResetHeard(); // here, not after the fade: the fade-in is already listening to the next one
                _isCrossfading = true;
                _navigator.RecordPlay(_currentTrack);
                CurrentTrack = next;
                _playback.CurrentTrack = next; // or a playback error names the previous song
                Position = 0;
                _navigator.CurrentTrack = next;
                if (hadPlaylist && _activePlaylist == null) RebuildAutoQueue(); // drops the entries of a playlist just left
                else if (hadPlaylist || nextFromQueue) RefillAutoQueue();
                AlbumArtPath = next.AlbumArtPath;
                Log.Information("Starting crossfade transition to {NextTitle}, {Tail:0.0} s before the end and {Lead:0.0} s into the next", next.Title, tail, lead);
                var sessionId = _playSessionId;
                var crossfadeTask = _playback.CrossfadeToAsync(next.FilePath, (int)(fadeSeconds * 1000), lead);
                _ = crossfadeTask.ContinueWith(t =>
                {
                    Dispatcher.UIThread.Post(() =>
                    {
                        if (sessionId != _playSessionId) return;
                        _isCrossfading = false;
                        if (!t.IsCompletedSuccessfully) return;
                        MarkTrackStart();
                        // Mitigation for silent track B after crossfade. A pause mid-fade ends the fade early,
                        // but the new track is still the one playing, so the rest below still applies.
                        if (t.Result == _playback.CrossfadeGeneration) _playback.Volume = _volume;
                        _playRecorded = false;
                        _scrobbled = false;
                        _hasTriggeredCrossfade = false;
                        NullActionLogger.TrackPlayed(next.Id.ToString(), next.Title, next.Artist, nameof(PlayerViewModel));
                    });
                });
            }
            else
            {
                if (next != null && !nextFromQueue && IsShuffle) { if (hadPlaylist) _playlistDeckPos--; else _navigator.PutBack(next); } // draw it again at the end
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
        var played = HeardSeconds(playedToEnd);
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
        if (_currentTrack == null || IsClip) return;
        if (!_isCrossfading) TryScrobble();
        if (_playRecorded) return;

        // Patch A: use cached duration.
        var duration = TrackDuration.TotalSeconds;
        if (duration <= 0) return;
        if (HeardSeconds() >= PlayCountSeconds(duration)) { _playRecorded = true; SavePlay(HeardSeconds()); }
    }

    private double PlayCountSeconds(double duration) => Math.Min(30, duration * _settings.ScrobbleThreshold);

    // Seconds really heard, unlike Position: seeking past a part is not listening to it.
    private double _heardSeconds;
    private float _heardFrom = -1; // the last reported position; -1 before the first one

    // Runs after CurrentTrack has changed; the open play and the seconds still belong to the song before.
    private void ResetHeard() { ClosePlay(_heardSeconds); _heardSeconds = 0; _heardFrom = -1; }

    private string? _openPlay; // the history row of the playing song, until its final seconds are known

    private void SavePlay(double seconds) =>
        _openPlay = _library.RecordPlay(_currentTrack!.Id, _trackStartTime == DateTime.MinValue ? null : _trackStartTime, seconds);

    private void ClosePlay(double seconds)
    {
        if (_openPlay is { } play) _library.UpdatePlaySeconds(play, seconds);
        _openPlay = null;
    }

    private void CountHeard(float pos)
    {
        // Until something was heard, the cached duration may still be the previous track's.
        if (_heardSeconds <= 0) _durationCache = TimeSpan.Zero;
        _heardSeconds += HeardStep(_heardFrom, pos, TrackDuration.TotalSeconds);
        _heardFrom = pos;
    }

    /// <summary>Seconds between two position reports. A jump (seek, resume) or a step back counts as nothing.</summary>
    internal static double HeardStep(float from, float to, double duration)
    {
        if (from < 0) return 0;
        var step = (to - from) * duration;
        return step > 0 && step <= 3 ? step : 0;
    }

    // Reports stop just short of the end, so a finished track is credited the last moments.
    private double HeardSeconds(bool playedToEnd = false)
        => _heardSeconds + (playedToEnd && _heardFrom >= 0 ? Math.Clamp((1 - _heardFrom) * TrackDuration.TotalSeconds, 0, 3) : 0);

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