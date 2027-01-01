using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Plugins.Contracts;
using NullWave.Services;
using NullWave.Services.Plugins;
using Serilog;

namespace NullWave.ViewModels.Dialogs;

public sealed partial class AlbumVersionRow(SearchHit hit, bool canUse) : ObservableObject
{
    public string Title => hit.Title;
    public string Channel => hit.Uploader;
    public string Length => DurationFormatter.Format(hit.Duration);
    public string Url => hit.Url;
    public TimeSpan Duration => hit.Duration;
    /// <summary>False when another song of the library has this link.</summary>
    public bool CanUse => canUse;
    /// <summary>The loaded sound, once there is one.</summary>
    internal string? File { get; set; }
    /// <summary>The user heard it, or was told that it may be another recording: the next click counts.</summary>
    internal bool Known { get; set; }

    /// <summary>Compared with the song's own sound; null until it is loaded.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Note))] private bool? _isSame;
    [ObservableProperty] private bool _isListening;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Note))] private bool _isFetching;

    public string Note => LocalizationService.Instance[!CanUse ? "Version_InLibrary" : IsFetching ? "OnlineSearch_Fetching" : IsSame switch { true => "Version_Same", false => "Version_Maybe", null => "Version_NotCompared" }];
}

/// <summary>Finds the album version of a song whose file is the longer music video. The user listens and decides.</summary>
public sealed partial class AlbumVersionViewModel(Track song, Func<string, string, CancellationToken, Task<TrackDetails?>> ask,
    Func<TrackSource, string, CancellationToken, Task<SearchOutcome>> search, Func<Task<bool>> consent, Func<string, CancellationToken, Task<string?>> fetch,
    Func<string, CancellationToken, Task<uint[]?>> print, Func<string, Track?> ownerOf, Func<string, string, Task<bool>> use) : ObservableObject
{
    private const int MaxRows = 3;

    private readonly CancellationTokenSource _stop = new();
    private Task<uint[]?>? _ownPrint;
    private (AlbumVersionRow Row, Track Track)? _listening;

    public ObservableCollection<AlbumVersionRow> Rows { get; } = [];
    public string SongTitle => song.Title;
    [ObservableProperty] private string _lengthText = "";
    [ObservableProperty] private string _status = "";
    [ObservableProperty] private bool _isBusy;
    /// <summary>A file is being loaded or swapped: one at a time.</summary>
    [ObservableProperty] private bool _isWorking;

    /// <summary>The song is getting its new file: a window closed now would lose the message with "Undo".</summary>
    public bool IsSwapping { get; private set; }

    public Action<Track>? Play { get; init; }
    public Action<Track>? Stop { get; init; }
    /// <summary>The song has its new file: the dialog can close.</summary>
    public event Action? Finished;

    private static string Text(string key) => LocalizationService.Instance[key];

    public async Task StartAsync()
    {
        (IsBusy, Status) = (true, Text("Version_Searching"));
        try { Status = Text(await FindAsync()); }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Log.Warning(ex, "[Version] The search failed"); Status = Text("Version_SearchFailed"); }
        finally { IsBusy = false; }
    }

    private async Task<string> FindAsync()
    {
        var failures = ProviderCaller.Failures;
        var found = await ask(song.Title, song.Artist, _stop.Token);
        // Nothing came back and a call failed meanwhile: the source was busy, not without an answer.
        if (found == null && ProviderCaller.Failures != failures) return "Version_Busy";
        if (!VersionPicker.IsSameSong(song, found) || found?.Duration is not { } albumLength) return "Version_Unknown";
        LengthText = string.Format(Text("Version_Now"), DurationFormatter.Format(song.Duration), DurationFormatter.Format(albumLength));
        if (VersionPicker.AlbumLength(song, found) is not { } length) return "Version_Already";
        var outcome = await search(TrackSource.YouTube, $"{song.Artist} {song.Title}", _stop.Token);
        _stop.Token.ThrowIfCancellationRequested();
        if (outcome.Failed) return "Version_SearchFailed";
        foreach (var hit in VersionPicker.Candidates(song, length, outcome.Hits).Take(MaxRows)) Rows.Add(new(hit, ownerOf(hit.Url) == null));
        return Rows.Count == 0 ? "Version_None" : "Version_Choose";
    }

    /// <summary>Loads the sound of a row once and compares it with the song.</summary>
    private async Task<bool> LoadAsync(AlbumVersionRow row)
    {
        if (row.File != null) return true;
        if (!await consent()) return false;
        row.IsFetching = true;
        try
        {
            row.File = await fetch(row.Url, _stop.Token);
            if (_stop.IsCancellationRequested) { Delete(row); return false; }
            if (row.File == null) { Status = Text("OnlineSearch_ListenFailed"); return false; }
            var (own, other) = (await (_ownPrint ??= print(song.FilePath!, _stop.Token)), await print(row.File, _stop.Token));
            row.IsSame = own is { Length: > 0 } && other is { Length: > 0 }
                && await Task.Run(() => SoundMatcher.Similarity(own, other, SoundMatcher.VideoShift)) >= SoundMatcher.SameRecording;
            return !_stop.IsCancellationRequested;
        }
        catch (OperationCanceledException) { return false; }
        catch (Exception ex) { Log.Warning(ex, "[Version] The sound could not be loaded"); Status = Text("OnlineSearch_ListenFailed"); return false; }
        finally { row.IsFetching = false; }
    }

    [RelayCommand]
    private async Task Listen(AlbumVersionRow row)
    {
        var again = _listening?.Row == row;
        StopListening();
        if (again || IsWorking) return;
        IsWorking = true;
        try { if (!await LoadAsync(row)) return; }
        finally { IsWorking = false; }
        row.Known = true;
        var track = new Track { Title = song.Title, Artist = song.Artist, FilePath = row.File, Source = TrackSource.YouTube, Duration = row.Duration, AlbumArtPath = song.AlbumArtPath };
        _listening = (row, track);
        row.IsListening = true;
        Play?.Invoke(track);
    }

    [RelayCommand]
    private async Task Use(AlbumVersionRow row)
    {
        if (IsWorking || !row.CanUse) return;
        IsWorking = true;
        try
        {
            if (!await LoadAsync(row)) return;
            if (row.IsSame != true && !row.Known) { row.Known = true; Status = Text("Version_Maybe"); return; }
            StopListening();
            bool done;
            IsSwapping = true;
            try { done = await use(row.File!, row.Url); }
            finally { IsSwapping = false; }
            if (done) Finished?.Invoke();
            else Status = Text("Version_Failed");
        }
        finally { IsWorking = false; }
    }

    private void StopListening()
    {
        if (_listening is not { } now) return;
        _listening = null;
        now.Row.IsListening = false;
        Stop?.Invoke(now.Track);
    }

    /// <summary>The clip played to its end: the row goes back to its play icon.</summary>
    public void PreviewEnded(Track track)
    {
        if (_listening is { } now && now.Track.Id == track.Id) { _listening = null; now.Row.IsListening = false; }
    }

    private static void Delete(AlbumVersionRow row)
    {
        if (row.File is { } file) PathHelper.TryDelete(file);
        row.File = null;
    }

    /// <summary>The window closed: stops everything and deletes the loaded files.</summary>
    public async Task CloseAsync()
    {
        var wasPlaying = _listening != null;
        StopListening();
        _stop.Cancel();
        if (Rows.All(r => r.File == null)) return;
        if (wasPlaying) await Task.Delay(1000); // the player lets go of its file a moment after the stop
        foreach (var row in Rows) Delete(row);
    }
}
