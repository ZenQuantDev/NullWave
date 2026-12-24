using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Collections;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;
using NullWave.Services.Metadata;

namespace NullWave.ViewModels.Dialogs;

public sealed partial class OnlineSearchRow : ObservableObject
{
    public OnlineSearchRow(Track track, TimeSpan duration, bool isPreview)
    {
        Track = track;
        IsPreview = isPreview;
        Length = duration <= TimeSpan.Zero ? "" : duration.ToString(duration.TotalHours >= 1 ? @"h\:mm\:ss" : @"m\:ss");
    }

    /// <summary>What Add puts in the library.</summary>
    public Track Track { get; }
    public string Length { get; }
    public bool IsPreview { get; }
    [ObservableProperty] private bool _inLibrary;
    /// <summary>The cover, once it is saved locally.</summary>
    [ObservableProperty] private string? _thumb;
    [ObservableProperty] private bool _isListening;
    /// <summary>The sound is being fetched; the button stops that.</summary>
    [ObservableProperty] private bool _isFetching;
    /// <summary>False while the source chips hide this row. A hidden row stays selected.</summary>
    [ObservableProperty] private bool _isShown = true;
}

public sealed partial class OnlineSearchViewModel : ObservableObject
{
    private static readonly TrackSource[] Sources = [TrackSource.YouTube, TrackSource.SoundCloud];

    private readonly LibraryService _library;
    private readonly Func<TrackSource, string, CancellationToken, Task<SearchOutcome>> _search;
    private readonly Func<Task<bool>> _consent;
    private readonly Action<Track, bool> _added;
    private CancellationTokenSource? _running;
    private bool _adding;

    /// <param name="added">Called after each track is added; true means download it too.</param>
    public OnlineSearchViewModel(LibraryService library, Func<TrackSource, string, CancellationToken, Task<SearchOutcome>> search,
        Func<Task<bool>> consent, Action<Track, bool> added, bool downloadsEnabled)
    {
        _library = library;
        _search = search;
        _consent = consent;
        _added = added;
        DownloadsEnabled = downloadsEnabled;
        Selected.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(CanAdd));
            OnPropertyChanged(nameof(CanDownload));
            OnPropertyChanged(nameof(SelectedText));
            OnPropertyChanged(nameof(DownloadText));
        };
        Rows.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HasRows));
    }

    private TrackSource? _filter;
    public bool HasRows => Rows.Count > 0;
    public bool IsAll => _filter == null;
    public bool IsYouTube => _filter == TrackSource.YouTube;
    public bool IsSoundCloud => _filter == TrackSource.SoundCloud;
    public string SelectedText => Selected.Count == 0 ? "" : string.Format(LocalizationService.Instance["OnlineSearch_Selected"], Selected.Count);
    public string DownloadText => Selected.Count == 0 ? LocalizationService.Instance["OnlineSearch_Download"]
        : string.Format(LocalizationService.Instance["OnlineSearch_DownloadCount"], Selected.Count);

    /// <param name="source">A source name, or empty for all.</param>
    [RelayCommand]
    private void Filter(string? source)
    {
        _filter = Enum.TryParse<TrackSource>(source, out var s) ? s : null;
        foreach (var row in Rows) row.IsShown = _filter == null || row.Track.Source == _filter;
        OnPropertyChanged(nameof(IsAll));
        OnPropertyChanged(nameof(IsYouTube));
        OnPropertyChanged(nameof(IsSoundCloud));
    }

    [ObservableProperty] private string _query = "";
    [ObservableProperty] private string _youTubeStatus = "";
    [ObservableProperty] private string _soundCloudStatus = "";
    [ObservableProperty] private string _resultText = "";

    public ObservableCollection<OnlineSearchRow> Rows { get; } = new();
    public AvaloniaList<OnlineSearchRow> Selected { get; } = new();
    public bool DownloadsEnabled { get; }
    /// <summary>Plays a track that is not in the library; null in tests.</summary>
    public Action<Track>? Play { get; init; }
    /// <summary>Stops that track if it is still the one playing.</summary>
    public Action<Track>? Stop { get; init; }
    /// <summary>Saves a result's sound to a temporary file and returns its path; null when that fails.</summary>
    public Func<string, CancellationToken, Task<string?>> Fetch { get; init; } = OnlineSearch.FetchForListeningAsync;
    private (OnlineSearchRow Row, Track Track)? _listening;
    private CancellationTokenSource? _fetching;
    private readonly List<string> _files = [];

    /// <summary>Ends the preview that is playing or being fetched.</summary>
    public void StopListening()
    {
        _fetching?.Cancel();
        _fetching = null;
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

    /// <summary>The window closed: stops everything and deletes the files made for listening.</summary>
    public async Task CloseAsync()
    {
        StopListening();
        Cancel();
        if (_files.Count == 0) return;
        await Task.Delay(1000); // the player lets go of its file a moment after the stop
        foreach (var file in _files) OnlineSearch.DeleteQuietly(file);
        _files.Clear();
    }

    [RelayCommand(AllowConcurrentExecutions = true)] // a second click stops the first
    private async Task Listen(OnlineSearchRow row)
    {
        var again = _listening?.Row == row || row.IsFetching;
        StopListening();
        if (again || !await _consent()) return;
        var cts = _fetching = new CancellationTokenSource(); // a stop, another row, a new search or closing cancels it
        ResultText = "";
        string? file = null;
        row.IsFetching = true;
        try { file = await Fetch(row.Track.Url!, cts.Token); }
        catch (Exception ex) { Serilog.Log.Warning(ex, "[OnlineSearch] No sound for {Url}", row.Track.Url); }
        finally { row.IsFetching = false; }
        if (cts.IsCancellationRequested)
        {
            if (file != null) OnlineSearch.DeleteQuietly(file);
            return;
        }
        if (file == null)
        {
            ResultText = LocalizationService.Instance["OnlineSearch_ListenFailed"];
            return;
        }
        _files.Add(file);
        var track = new Track { Title = row.Track.Title, Artist = row.Track.Artist, FilePath = file, Source = row.Track.Source, Duration = row.Track.Duration, AlbumArtPath = row.Thumb };
        _listening = (row, track);
        row.IsListening = true;
        Play?.Invoke(track);
    }

    // shortcut: covers go to the art cache even for songs never added; the maintenance sweep removes unused files.
    private static async Task LoadThumbAsync(OnlineSearchRow row, string url)
    {
        var key = "search_" + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(url)))[..16];
        row.Thumb = await ThumbnailDownloader.FetchAsync(url, key);
    }
    public bool CanAdd => Selected.Count > 0;
    public bool CanDownload => DownloadsEnabled && Selected.Count > 0;

    /// <summary>Stops the running search and its yt-dlp processes.</summary>
    public void Cancel()
    {
        _running?.Cancel();
        _running = null;
    }

    /// <summary>Searches every source at the same time. A new search cancels the one before.</summary>
    public async Task SearchAsync()
    {
        var query = Query.Trim();
        if (query.Length == 0) return;
        StopListening();
        Cancel();
        var cts = _running = new CancellationTokenSource();
        Selected.Clear();
        Rows.Clear();
        ResultText = "";
        await Task.WhenAll(Sources.Select(s => SearchSourceAsync(s, query, cts.Token)));
    }

    private async Task SearchSourceAsync(TrackSource source, string query, CancellationToken ct)
    {
        void Status(string key, int count = 0)
        {
            var text = string.Format(LocalizationService.Instance[key], source, count);
            if (source == TrackSource.YouTube) YouTubeStatus = text;
            else SoundCloudStatus = text;
        }

        Status("OnlineSearch_Searching");
        SearchOutcome outcome;
        try { outcome = await _search(source, query, ct); }
        catch (Exception ex)
        {
            Serilog.Log.Warning(ex, "[OnlineSearch] {Source} search failed", source);
            outcome = new SearchOutcome([], true);
        }
        if (ct.IsCancellationRequested) return; // a newer search owns the list now

        var artists = TrackNormalizer.ArtistKeys(_library.GetAll().Select(t => t.Artist));
        foreach (var hit in outcome.Hits)
        {
            var (artist, title) = TrackNormalizer.ResolveArtistTitle(hit.Title, hit.Uploader, artists);
            var track = new Track
            {
                Title = title, Artist = artist, Url = hit.Url, Source = hit.Source, Duration = hit.Duration,
                MediaType = TrackInputViewModel.DetectMediaType(hit.Url), AlbumArtPath = hit.Thumbnail
            };
            var row = new OnlineSearchRow(track, hit.Duration, hit.IsPreview)
            {
                InLibrary = _library.IsDuplicate(track),
                IsShown = _filter == null || track.Source == _filter
            };
            Rows.Add(row);
            if (hit.Thumbnail is { Length: > 0 } thumb) _ = LoadThumbAsync(row, thumb);
        }
        Status(outcome.Failed ? "OnlineSearch_Failed" : "OnlineSearch_Found", outcome.Hits.Count);
    }

    /// <summary>Adds the selected rows; tracks already in the library are skipped, not added or downloaded again.</summary>
    public async Task AddSelectedAsync(bool download)
    {
        if (_adding || Selected.Count == 0 || (download && !DownloadsEnabled)) return;
        _adding = true;
        try
        {
            var picked = Selected.ToList();
            if (!await _consent()) return; // the same gate the Add box has, before anything reaches the library
            int added = 0, skipped = 0;
            foreach (var row in picked)
            {
                if (_library.Add(row.Track))
                {
                    added++;
                    _added(row.Track, download);
                }
                else skipped++;
                row.InLibrary = true;
            }
            Selected.Clear();
            ResultText = string.Format(LocalizationService.Instance["OnlineSearch_Added"], added, skipped);
        }
        finally { _adding = false; }
    }
}
