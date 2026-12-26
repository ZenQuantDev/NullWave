using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;
using Serilog;

namespace NullWave.ViewModels.Dialogs;

/// <summary>A playlist of the file that can be ticked.</summary>
public sealed partial class SpotifyListRow(string name, M3uImportPreview preview) : ObservableObject
{
    public string Name { get; } = name;
    public M3uImportPreview Preview { get; } = preview;
    public string Info { get; } = string.Format(CultureInfo.CurrentCulture, LocalizationService.Instance["SpotifyFile_Here"], preview.MatchedCount, preview.TotalEntries);
    internal IReadOnlyList<(string Key, M3uEntry Song)> Missing { get; } =
        [.. preview.Matches.Where(m => m.MatchedTrack == null).Select(m => (SongFinder.Key(m.Entry), m.Entry))];
    [ObservableProperty] private bool _isChecked = preview.TotalEntries > 0;
}

/// <param name="Lists">Only playlists with at least one song.</param>
/// <param name="Added">New links; their covers are still web addresses.</param>
/// <param name="Had">Different songs that were in the library before.</param>
public sealed record SpotifyImportResult(IReadOnlyList<(string Name, IReadOnlyList<Track> Songs)> Lists, IReadOnlyList<Track> Added, int Had, IReadOnlyList<string> Missing);

/// <summary>File > Playlists from Spotify: reads Spotify's data file, shows its playlists and looks for missing songs when the user wants that.</summary>
public sealed partial class SpotifyImportViewModel(LibraryService library, Func<string, CancellationToken, Task<SearchOutcome>> search, Func<Task<bool>> consent, bool downloadsEnabled) : ObservableObject
{
    private const string Page = "https://www.spotify.com/account/privacy/";
    private const double SecondsPerSong = 1.8; // measured on 26-Dec-2026, three searches at once

    private CancellationTokenSource? _running;
    private bool _closed;

    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasRows))] private IReadOnlyList<SpotifyListRow> _rows = [];
    [ObservableProperty] private string _problem = "";
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(CanImport))] private bool _addMissing;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(CanFind), nameof(FindText), nameof(SearchText), nameof(CanImport))] private int _missing;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(SearchText))] private int _searched;
    [ObservableProperty] private bool _isSearching;
    /// <summary>Reading, searching or adding.</summary>
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(CanImport))] private bool _isBusy;
    /// <summary>Songs are being added: the window must stay until their playlists are known too.</summary>
    public bool IsAdding { get; private set; }

    public bool HasRows => Rows.Count > 0;
    public bool CanFind => downloadsEnabled && Missing > 0;
    public bool CanImport => !IsBusy && Rows.Any(r => r.IsChecked && (r.Preview.MatchedCount > 0 || (AddMissing && CanFind)));
    public string FindText => Text("SpotifyFile_Find", Missing, Math.Max(1, Math.Ceiling(Missing * SecondsPerSong / 60)));
    public string SearchText => Text("SpotifyFile_Searching", Searched, Missing);

    public SpotifyImportResult? DialogResult { get; private set; }
    /// <summary>Opens a file picker; set by the dialog.</summary>
    public Func<Task<string?>>? PickFile { get; set; }
    public event Action? CloseRequested;

    private static string Text(string key, params object[] values) => string.Format(CultureInfo.CurrentCulture, LocalizationService.Instance[key], values);

    private IEnumerable<SpotifyListRow> Ticked => Rows.Where(r => r.IsChecked);

    [RelayCommand] private static void OpenPage() => ShellHelper.OpenUrl(Page);

    [RelayCommand]
    private async Task Choose()
    {
        if (PickFile != null && await PickFile() is { Length: > 0 } path) await OpenAsync(path);
    }

    public async Task OpenAsync(string path)
    {
        if (IsBusy) return;
        IsBusy = true;
        (Rows, Problem) = ([], "");
        try
        {
            var liked = LocalizationService.Instance["SpotifyFile_Liked"];
            var rows = await Task.Run(() =>
            {
                var lists = SpotifyExport.Read(path);
                var previews = new M3uImporter(library).MatchAll(lists.Select(l => l.Songs));
                return lists.Zip(previews, (l, preview) => new SpotifyListRow(l.IsLiked ? liked : l.Name, preview)).ToList();
            });
            foreach (var row in rows) row.PropertyChanged += (_, _) => Recount();
            Rows = rows;
            Log.Information("[Spotify] Read {Lists} playlists with {Songs} songs", rows.Count, rows.Sum(r => r.Preview.TotalEntries));
        }
        catch (InvalidDataException) { Problem = LocalizationService.Instance["SpotifyFile_Wrong"]; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warning("[Spotify] The file cannot be read: {Error}", ex.GetType().Name);
            Problem = LocalizationService.Instance["Toast_M3uImport_Failed"];
        }
        finally { IsBusy = false; }
        Recount();
    }

    private void Recount()
    {
        Missing = Ticked.SelectMany(r => r.Missing).DistinctBy(m => m.Key).Count();
        OnPropertyChanged(nameof(CanImport));
    }

    [RelayCommand] private Task Import() => ImportAsync();

    public async Task ImportAsync()
    {
        if (!CanImport) return;
        IsBusy = true;
        try
        {
            var rows = Ticked.ToList();
            var finds = new SongFinds(new Dictionary<string, SearchHit>(), false);
            if (AddMissing && CanFind)
            {
                if (!await consent() || _closed) return;
                Searched = 0;
                IsSearching = true;
                using var running = _running = new CancellationTokenSource();
                try
                {
                    finds = await SongFinder.FindAsync([.. rows.SelectMany(r => r.Missing).Select(m => m.Song)], search, new Progress<int>(n => Searched = Math.Max(Searched, n)), running.Token);
                }
                finally { _running = null; IsSearching = false; }
            }
            if (_closed) return;

            IsAdding = true;
            try { DialogResult = await Task.Run(() => Build(rows, finds.Found)); }
            finally { IsAdding = false; }
            if (finds.Blocked) ToastService.Instance.Show(LocalizationService.Instance["SpotifyFile_Blocked"], ToastType.Warning, 9000, scope: "spotify");
        }
        finally { IsBusy = false; }
        CloseRequested?.Invoke();
    }

    /// <summary>Adds the found songs as links and puts every song in its place.</summary>
    private SpotifyImportResult Build(IReadOnlyList<SpotifyListRow> rows, IReadOnlyDictionary<string, SearchHit> found)
    {
        var added = new List<Track>();
        var links = new Dictionary<string, Track>();
        foreach (var (key, song) in rows.SelectMany(r => r.Missing).DistinctBy(m => m.Key))
        {
            if (!found.TryGetValue(key, out var hit)) continue;
            var track = new Track
            {
                Title = song.Title!, Artist = song.Artist!, Album = song.Album, Url = hit.Url, Source = hit.Source, Duration = hit.Duration,
                MediaType = TrackInputViewModel.DetectMediaType(hit.Url), AlbumArtPath = hit.Thumbnail
            };
            if (library.Add(track)) added.Add(track);
            else if (library.FindExisting(track) is { } there) track = there;
            else continue;
            links[key] = track;
        }

        var lists = rows.Select(r => (r.Name, Songs: (IReadOnlyList<Track>)[.. r.Preview.Matches.Select(m => m.MatchedTrack ?? links.GetValueOrDefault(SongFinder.Key(m.Entry))).OfType<Track>()]))
            .Where(l => l.Songs.Count > 0).ToList();
        var missing = rows.SelectMany(r => r.Missing).DistinctBy(m => m.Key).Where(m => !links.ContainsKey(m.Key)).Select(m => ImportTally.Line(m.Song.Artist, m.Song.Title, null)).ToList();
        return new SpotifyImportResult(lists, added, lists.SelectMany(l => l.Songs).DistinctBy(t => t.Id).Count() - added.Count, missing);
    }

    /// <summary>Ends the search; what was found is imported.</summary>
    [RelayCommand] public void Stop() => _running?.Cancel();

    /// <summary>The window was closed: nothing is imported.</summary>
    public void Closed()
    {
        _closed = true;
        Stop();
    }

    [RelayCommand] private void Cancel() => CloseRequested?.Invoke();
}
