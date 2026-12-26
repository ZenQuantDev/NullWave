using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Time.Testing;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;
using NullWave.ViewModels;
using Xunit;

namespace NullWave.Tests;

[Collection("Database")]
public sealed class RecapViewModelTests : IDisposable
{
    private readonly DatabaseService _db = new();
    private readonly LibraryService _library;
    private readonly PlaylistService _playlists;
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2027, 12, 10, 12, 0, 0, TimeSpan.Zero));
    private readonly RecapViewModel _recap;
    private readonly bool _shown = DevMode.ShowFutureFeatures;
    private readonly HashSet<Guid> _before;

    public RecapViewModelTests()
    {
        foreach (var track in _db.LoadAll()) _db.Delete(track.Id);
        _db.ClearPlays();
        _library = new LibraryService(_db, null, null, startBackgroundWork: false);
        _playlists = new PlaylistService(_db, _library);
        _before = _playlists.GetAll().Select(p => p.Id).ToHashSet();
        _recap = new RecapViewModel(_library, _playlists, _clock);
        DevMode.ShowFutureFeatures = true;
    }

    public void Dispose()
    {
        DevMode.ShowFutureFeatures = _shown;
        foreach (var list in _playlists.GetAll().Where(p => !_before.Contains(p.Id)).ToList()) _playlists.Remove(list.Id);
        _library.Dispose();
        foreach (var track in _db.LoadAll()) _db.Delete(track.Id);
        _db.ClearPlays();
        _db.Dispose();
    }

    private static Task Ui(Func<Task> test) => SettingsViewBindingTests.Session.Dispatch(async () => { await test(); return true; }, default);

    private Track Song(string title)
    {
        var track = new Track { Title = title, Artist = "Artist" };
        Assert.True(_library.Add(track));
        return track;
    }

    private void Play(int times, string title, string day, Guid? id = null)
    {
        for (var i = 0; i < times; i++)
            _db.SavePlay(new PlayRecord { Id = Guid.NewGuid().ToString(), TrackId = (id ?? Guid.NewGuid()).ToString(), Title = title, Artist = "Artist", Seconds = 60, DayKey = day, Kind = "Music", StartUtcMs = 1_800_000_000_000 });
    }

    [Theory]
    [InlineData(2027, 11, 30, 2027, false)]
    [InlineData(2027, 12, 2, 2027, true)]
    [InlineData(2028, 1, 30, 2027, true)]
    [InlineData(2028, 2, 2, 2028, false)]
    public void December_and_January_show_the_year_that_ends(int year, int month, int day, int expected, bool season)
    {
        var recap = new RecapViewModel(_library, _playlists, new FakeTimeProvider(new DateTimeOffset(year, month, day, 12, 0, 0, TimeSpan.Zero)));

        Assert.Equal((expected, season), (recap.Year, recap.InSeason));
    }

    [Fact]
    public Task Closed_while_it_is_worked_out_it_stays_closed() => Ui(async () =>
    {
        var open = _recap.OpenCommand.ExecuteAsync(null);
        _recap.CloseCommand.Execute(null);
        await open;
        Assert.False(_recap.IsOpen);
        await _recap.OpenCommand.ExecuteAsync(null);
        Assert.True(_recap.IsOpen);
    });

    [Fact]
    public Task Too_few_plays_say_how_many_are_missing() => Ui(async () =>
    {
        Play(12, "Song", "2027-06-01");
        Play(9, "Song", "2026-06-01");

        await _recap.OpenCommand.ExecuteAsync(null);

        Assert.True(_recap.IsOpen);
        Assert.False(_recap.HasRecap);
        Assert.Equal(string.Format(LocalizationService.Instance["Recap_TooFew"], 12), _recap.TooFew);
    });

    [Fact]
    public Task The_page_shows_five_songs_and_the_playlist_gets_all() => Ui(async () =>
    {
        var songs = Enumerable.Range(1, 8).Select(i => Song($"Song {i}")).ToList();
        for (var i = 0; i < songs.Count; i++) Play(20 - i, songs[i].Title, "2027-06-01", songs[i].Id);
        Play(5, "Removed", "2027-06-02");
        Playlist? made = null;
        _recap.PlaylistMade += p => made = p;

        await _recap.OpenCommand.ExecuteAsync(null);
        Assert.Equal(["Song 1", "Song 2", "Song 3", "Song 4", "Song 5"], _recap.TopSongs.Select(s => s.Title));

        Assert.True(_recap.CanMakePlaylist);
        _recap.MakePlaylistCommand.Execute(null);
        Assert.Equal(songs.Select(s => s.Id), made!.Tracks.Select(t => t.Id)); // the removed one cannot be played
        var first = made.Name;
        _recap.MakePlaylistCommand.Execute(null);
        Assert.NotEqual(first, made.Name);
    });

    [Fact]
    public Task Opening_again_shows_the_plays_since_then() => Ui(async () =>
    {
        Play(49, "Song", "2027-06-01");
        await _recap.OpenCommand.ExecuteAsync(null);
        _recap.CloseCommand.Execute(null);
        Assert.False(_recap.IsOpen);

        Play(1, "Song", "2027-06-02");
        await _recap.OpenCommand.ExecuteAsync(null);
        Assert.True(_recap.HasRecap);
        Assert.False(_recap.CanMakePlaylist); // the song is not in the library

        _library.ClearPlays();
        await _recap.OpenCommand.ExecuteAsync(null);
        Assert.False(_recap.HasRecap);
        Assert.Empty(_recap.TopSongs);
    });

    [Fact]
    public Task The_picture_has_the_size_of_the_chosen_format() => Ui(() =>
    {
        var picture = new Views.Controls.RecapPicture { DataContext = _recap };
        Assert.Equal((1080d, 1920d), (picture.Width, picture.Height));
        picture.IsTall = false;
        Assert.Equal((1080d, 1350d), (picture.Width, picture.Height));
        return Task.CompletedTask;
    });

    [Fact]
    public Task The_page_loads() => Ui(() => // not the whole profile window: its messages would listen to the tests after this one
    {
        Assert.NotNull(new Views.Controls.RecapView { DataContext = _recap }.Content);
        return Task.CompletedTask;
    });

    [Fact]
    public Task Hidden_means_it_does_not_open() => Ui(async () =>
    {
        DevMode.ShowFutureFeatures = false;
        await _recap.OpenCommand.ExecuteAsync(null);
        Assert.False(_recap.IsOpen);
    });
}
