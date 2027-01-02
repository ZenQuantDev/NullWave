using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;
using NullWave.ViewModels;
using NullWave.ViewModels.Dialogs;
using NullWave.Views.Controls;
using Xunit;

namespace NullWave.Tests;

[Collection("Database")]
public sealed class SpotifyImportTests : IDisposable
{
    private readonly DatabaseService _db = new();
    private readonly LibraryService _library;
    private readonly PlaylistService _playlists;
    private readonly string _file = Path.GetTempFileName();
    private readonly List<string> _searched = [];
    private Func<string, CancellationToken, Task<SearchOutcome>> _search;
    private bool _consent = true;

    public SpotifyImportTests()
    {
        foreach (var t in _db.LoadAll()) _db.Delete(t.Id);
        _library = new LibraryService(_db, null, null, startBackgroundWork: false);
        _playlists = new PlaylistService(_db, _library);
        _search = (query, _) => Task.FromResult(new SearchOutcome([Hit(query)], false));
    }

    public void Dispose()
    {
        foreach (var p in _playlists.GetAll().ToList()) _playlists.Remove(p.Id);
        _library.Dispose();
        File.Delete(_file);
    }

    // "Band Title" is what is searched; every song here is by "Band".
    private static SearchHit Hit(string query) =>
        new(TrackSource.YouTube, "https://www.youtube.com/watch?v=" + Id(query), query["Band ".Length..], "Band - Topic", TimeSpan.FromSeconds(200), "https://i.ytimg.com/x.jpg");

    private static string Id(string query) => query["Band ".Length..].Replace(" ", "").PadRight(11, '0')[..11];

    private Track Have(string title)
    {
        var track = new Track { Title = title, Artist = "Band", Url = "https://example.org/" + title };
        Assert.True(_library.Add(track));
        return track;
    }

    private async Task<SpotifyImportViewModel> Open(params (string Name, string[] Songs)[] lists)
    {
        var album = 0;
        File.WriteAllText(_file, JsonSerializer.Serialize(new
        {
            playlists = lists.Select(l => new { name = l.Name, items = l.Songs.Select(s => new { track = new { trackName = s, artistName = "Band", albumName = $"Album {album++}" } }) })
        }));
        var vm = new SpotifyImportViewModel(_library, (query, ct) => { lock (_searched) _searched.Add(query); return _search(query, ct); }, () => Task.FromResult(_consent), downloadsEnabled: true);
        await vm.OpenAsync(_file);
        return vm;
    }

    private static string[] Titles(IReadOnlyList<Track> songs) => [.. songs.Select(s => s.Title)];

    [Fact]
    public async Task Ticked_lists_become_playlists_in_their_order()
    {
        foreach (var title in new[] { "One", "Two", "Three" }) Have(title);
        var vm = await Open(("Road", ["Three", "One"]), ("Rain", ["Two"]), ("Night", ["Two", "Three"]));
        vm.Rows[1].IsChecked = false;
        await vm.ImportAsync();

        var lists = vm.DialogResult!.Lists;
        Assert.Equal(["Road", "Night"], lists.Select(l => l.Name));
        Assert.Equal(["Three", "One"], Titles(lists[0].Songs));
        Assert.Equal(["Two", "Three"], Titles(lists[1].Songs));
        Assert.Equal(3, vm.DialogResult.Had);
    }

    [Fact]
    public async Task A_list_without_songs_is_not_ticked()
    {
        Have("One");
        var vm = await Open(("Empty", []), ("Road", ["One"]));
        Assert.Equal([false, true], vm.Rows.Select(r => r.IsChecked));
        vm.Rows[1].IsChecked = false;
        Assert.False(vm.CanImport);
    }

    [Fact]
    public async Task Without_the_tick_nothing_is_searched()
    {
        Have("One");
        var vm = await Open(("Road", ["One", "Two"]), ("Rain", ["Two", "Three"]));
        Assert.Equal(2, vm.Missing);
        var told = new List<string?>();
        vm.PropertyChanged += (_, e) => told.Add(e.PropertyName);
        vm.Rows[1].IsChecked = false;
        Assert.Equal(1, vm.Missing);
        Assert.Contains(nameof(vm.SearchText), told); // "0 of 1" stands there before the first answer
        vm.Rows[1].IsChecked = true;
        await vm.ImportAsync();

        Assert.Empty(_searched);
        Assert.Equal("Road", Assert.Single(vm.DialogResult!.Lists).Name); // no playlist without a song
        Assert.Equal(["Band - Two", "Band - Three"], vm.DialogResult.Missing);
    }

    [Fact]
    public async Task Without_consent_nothing_is_searched_or_added()
    {
        _consent = false;
        Have("One");
        var vm = await Open(("Road", ["One", "Two"]));
        vm.AddMissing = true;
        var closed = false;
        vm.CloseRequested += () => closed = true;
        await vm.ImportAsync();

        Assert.Empty(_searched);
        Assert.Null(vm.DialogResult);
        Assert.False(closed);
        Assert.Single(_library.GetAll());
    }

    [Fact]
    public async Task Closing_the_window_during_the_question_searches_nothing()
    {
        SpotifyImportViewModel? vm = null;
        File.WriteAllText(_file, """{"playlists":[{"name":"Road","items":[{"track":{"trackName":"One","artistName":"Band"}}]}]}""");
        vm = new SpotifyImportViewModel(_library, (query, ct) => { _searched.Add(query); return _search(query, ct); }, () => { vm!.Closed(); return Task.FromResult(true); }, true);
        await vm.OpenAsync(_file);
        vm.AddMissing = true;
        await vm.ImportAsync();
        Assert.Empty(_searched);
        Assert.Null(vm.DialogResult);
    }

    [Fact]
    public async Task A_song_in_three_playlists_is_searched_and_added_once()
    {
        var vm = await Open(("A", ["Two"]), ("B", ["Two"]), ("C", ["Two"]));
        vm.AddMissing = true;
        await vm.ImportAsync();

        Assert.Single(_searched);
        var song = Assert.Single(_library.GetAll());
        Assert.Equal(["A", "B", "C"], vm.DialogResult!.Lists.Select(l => l.Name));
        Assert.All(vm.DialogResult.Lists, l => Assert.Equal(song.Id, Assert.Single(l.Songs).Id));
        Assert.Equal(song.Id, Assert.Single(vm.DialogResult.Added).Id);
        Assert.Equal(("Two", "Band", "Album 0", 200d), (song.Title, song.Artist, song.Album, song.Duration.TotalSeconds));
    }

    [Fact]
    public async Task Found_songs_take_their_place_in_the_list()
    {
        Have("One");
        Have("Three");
        var vm = await Open(("Road", ["One", "Two", "Three"]));
        vm.AddMissing = true;
        await vm.ImportAsync();
        Assert.Equal(["One", "Two", "Three"], Titles(Assert.Single(vm.DialogResult!.Lists).Songs));
        Assert.Empty(vm.DialogResult.Missing);
    }

    private async Task<(SpotifyImportViewModel Vm, Task Import)> SearchingAfterTwo()
    {
        var vm = await Open(("Road", ["One", "Two", "Three", "Four", "Five"]));
        _search = async (query, ct) =>
        {
            if (query is not ("Band One" or "Band Two")) await Task.Delay(Timeout.Infinite, ct);
            return new SearchOutcome([Hit(query)], false);
        };
        vm.AddMissing = true;
        var import = vm.ImportAsync();
        for (var i = 0; vm.Searched < 2 && i < 500; i++) await Task.Delay(10);
        Assert.True(vm.IsSearching);
        return (vm, import);
    }

    [Fact]
    public async Task Stopping_keeps_what_was_found()
    {
        var (vm, import) = await SearchingAfterTwo();
        vm.Stop();
        await import;
        Assert.Equal(["One", "Two"], Titles(Assert.Single(vm.DialogResult!.Lists).Songs));
        Assert.Equal(["Band - Three", "Band - Four", "Band - Five"], vm.DialogResult.Missing);
        Assert.False(vm.IsSearching);
    }

    [Fact]
    public async Task Closing_the_window_changes_nothing()
    {
        var (vm, import) = await SearchingAfterTwo();
        vm.Closed();
        await import;
        Assert.Null(vm.DialogResult);
        Assert.Empty(_library.GetAll());
    }

    [Fact]
    public async Task A_song_the_library_refuses_uses_the_one_that_is_there()
    {
        var there = new Track { Title = "Another name", Artist = "Somebody", Url = "https://www.youtube.com/watch?v=" + Id("Band Two"), Source = TrackSource.YouTube };
        Assert.True(_library.Add(there));
        var vm = await Open(("Road", ["Two"]));
        vm.AddMissing = true;
        await vm.ImportAsync();

        Assert.Equal(there.Id, Assert.Single(Assert.Single(vm.DialogResult!.Lists).Songs).Id);
        Assert.Empty(vm.DialogResult.Added);
        Assert.Equal(1, vm.DialogResult.Had);
    }

    [Fact]
    public async Task Another_file_is_answered_in_the_window()
    {
        var vm = new SpotifyImportViewModel(_library, _search, () => Task.FromResult(true), true);
        File.WriteAllText(_file, "{}");
        await vm.OpenAsync(_file);
        Assert.Empty(vm.Rows);
        Assert.Equal(LocalizationService.Instance["SpotifyFile_Wrong"], vm.Problem);
        Assert.False(vm.CanImport);
    }

    [Fact]
    public void A_playlist_with_a_taken_name_gets_a_free_one()
    {
        var song = Have("One");
        _playlists.Create("Road");
        var page = new PlaylistViewModel(_playlists, new SmartPlaylistService(_library, TimeProvider.System));
        var told = 0;
        page.PlaylistsChanged += () => told++;
        page.AddLists([("Road", [song]), ("Rain", [song])]);

        Assert.Equal(1, told);
        Assert.Null(page.SelectedPlaylist);
        Assert.Equal(3, _playlists.GetAll().Select(p => p.Name).Distinct().Count());
        Assert.Contains(page.Playlists, p => p.Name.StartsWith("Road (") && p.Tracks.Count == 1);
    }

    // "+ Add track > File" offered audio files only, and the owner looked for the Spotify file there.
    [Theory]
    [InlineData(true, "my_spotify_data.zip", true)]
    [InlineData(true, "Playlist1.JSON", true)]
    [InlineData(true, "notes.txt", false)]
    [InlineData(false, "my_spotify_data.zip", false)]
    public void Add_track_takes_the_file_from_Spotify(bool shown, string file, bool taken)
    {
        var before = DevMode.ShowFutureFeatures;
        DevMode.ShowFutureFeatures = shown;
        try
        {
            var input = (TrackInputViewModel)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(TrackInputViewModel));
            string? opened = null;
            input.SpotifyFileChosen += path => opened = path;
            Assert.Equal(taken, input.OpenSpotifyFile(file));
            Assert.Equal(taken ? file : null, opened);
            Assert.Equal(shown, TrackInputViewModel.FilePatterns.Contains("*.zip"));
            Assert.Contains("*.mp3", TrackInputViewModel.FilePatterns);
        }
        finally { DevMode.ShowFutureFeatures = before; }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Hidden_means_no_entry(bool shown) => SettingsViewBindingTests.Session.Dispatch(() =>
    {
        var before = DevMode.ShowFutureFeatures;
        DevMode.ShowFutureFeatures = shown;
        try
        {
            var entries = new MenuBarView().Items.OfType<MenuItem>().SelectMany(m => m.Items.OfType<MenuItem>());
            Assert.Equal(shown, Assert.Single(entries, m => m.Name == "SpotifyFile").IsVisible);
        }
        finally { DevMode.ShowFutureFeatures = before; }
    }, CancellationToken.None);
}
