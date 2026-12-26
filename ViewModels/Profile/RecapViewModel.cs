using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;

namespace NullWave.ViewModels;

/// <summary>One line of the recap: a rank or a month, a name, what stands below it, and its plays.</summary>
public sealed record RecapRow(string Label, string Title, string Sub, string Plays);

/// <summary>The yearly recap. Worked out on this PC each time it is opened.</summary>
public sealed partial class RecapViewModel(LibraryService library, PlaylistService playlists, TimeProvider clock) : ObservableObject
{
    private Recap? _recap;

    /// <summary>A new playlist was made from the year's songs.</summary>
    public event Action<Playlist>? PlaylistMade;

    [ObservableProperty] private bool _isOpen;
    /// <summary>1080 x 1920 instead of 1080 x 1350.</summary>
    [ObservableProperty] private bool _isTall = true;

    // The same day as in the history: it ends at 04:00.
    private DateOnly Today => ListeningStreaks.DayKey(clock.GetUtcNow().UtcDateTime, TimeZoneInfo.Local);

    /// <summary>In January still the year that has just ended.</summary>
    public int Year => Today.Month == 1 ? Today.Year - 1 : Today.Year;
    public bool InSeason => Today.Month is 12 or 1;
    public string Title => Text("Recap_Title", Year);
    public string CardTitle => InSeason ? Title : Text("Recap_SoFar");

    public bool HasRecap => _recap != null;
    /// <summary>At least one of the songs is still in the library.</summary>
    public bool CanMakePlaylist => _recap?.TopSongs.Any(s => s.TrackId != null) == true;
    public string TooFew { get; private set; } = "";
    public string Since { get; private set; } = "";
    public string Minutes { get; private set; } = "";
    public string Days { get; private set; } = "";
    public string BusiestDay { get; private set; } = "";
    public string Streak { get; private set; } = "";
    public string? CoverPath { get; private set; }
    public IReadOnlyList<RecapRow> TopSongs { get; private set; } = [];
    public IReadOnlyList<RecapRow> TopArtists { get; private set; } = [];
    public IReadOnlyList<RecapRow> Months { get; private set; } = [];
    public RecapRow? Discovery { get; private set; }
    public RecapRow? Comeback { get; private set; }

    private int _request; // closing while the recap is worked out drops it

    [RelayCommand]
    private async Task OpenAsync()
    {
        if (!DevMode.ShowFutureFeatures) return;
        var request = ++_request;
        var year = Year;
        var songs = library.GetAll().ToDictionary(t => t.Id);
        var (recap, plays) = await Task.Run(() =>
        {
            var all = library.GetPlays();
            return (RecapBuilder.Build(year, all, library.GetListeningDays(), songs.GetValueOrDefault), RecapBuilder.CountMusic(year, all));
        });
        if (request != _request) return;
        Show(recap, plays, songs);
        IsOpen = true;
    }

    [RelayCommand]
    private void Close() { _request++; IsOpen = false; }

    [RelayCommand]
    private void MakePlaylist()
    {
        if (_recap == null) return;
        var songs = library.GetAll().ToDictionary(t => t.Id);
        var tracks = _recap.TopSongs.Select(s => s.TrackId is { } id ? songs.GetValueOrDefault(id) : null).OfType<Track>().ToList();
        if (tracks.Count > 0) PlaylistMade?.Invoke(playlists.CreateFrom(playlists.FreeName(Text("Recap_Title", _recap.Year)), tracks));
    }

    private void Show(Recap? recap, int plays, Dictionary<Guid, Track> songs)
    {
        _recap = recap;
        var culture = CultureInfo.CurrentCulture;
        TooFew = recap == null ? Text("Recap_TooFew", plays) : "";
        Since = recap == null ? "" : Text("Recap_Since", recap.CountsFrom.ToString("d MMMM yyyy", culture));
        Minutes = recap == null ? "" : ((long)(recap.Seconds / 60)).ToString("N0", culture);
        Days = recap?.Days.ToString("N0", culture) ?? "";
        BusiestDay = recap?.BusiestDay is { } busiest ? $"{busiest.Day.ToString("d MMMM", culture)}, {Text("Collections_Minutes", (long)(busiest.Seconds / 60))}" : "";
        Streak = recap is { LongestStreak: > 0 } ? Text("Profile_Streak_Days", recap.LongestStreak) : "";
        CoverPath = recap?.TopSongs[0].TrackId is { } id ? songs.GetValueOrDefault(id)?.AlbumArtPath : null;
        TopSongs = recap?.TopSongs.Take(5).Select((s, i) => Row(s, $"{i + 1}")).ToList() ?? [];
        TopArtists = recap?.TopArtists.Select((a, i) => new RecapRow($"{i + 1}", a.Name, "", Text("Dup_Plays", a.Plays))).ToList() ?? [];
        Months = recap?.SongOfMonth.OrderBy(m => m.Key).Select(m => Row(m.Value, culture.TextInfo.ToTitleCase(culture.DateTimeFormat.GetAbbreviatedMonthName(m.Key)))).ToList() ?? [];
        Discovery = recap?.Discovery is { } found ? Row(found, "") : null;
        Comeback = recap?.Comeback is { } back ? Row(back, "") : null;
        OnPropertyChanged(string.Empty);
    }

    private static RecapRow Row(RecapSong s, string label) => new(label, s.Title, LibraryTextOf(s.Artist), Text("Dup_Plays", s.Plays));

    private static string LibraryTextOf(string artist) => Helpers.Converters.LibraryTextConverter.Text(artist) ?? "";

    private static string Text(string key, params object[] values) => string.Format(LocalizationService.Instance[key], values);
}
