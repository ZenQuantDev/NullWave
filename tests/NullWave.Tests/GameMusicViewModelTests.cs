using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NullWave.Models;
using NullWave.Services;
using NullWave.ViewModels.Settings;
using Xunit;

namespace NullWave.Tests;

[Collection("Database")]
public sealed class GameMusicViewModelTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("nw-gamevm-").FullName;
    private readonly DatabaseService _db = new();
    private readonly LibraryService _library;
    private readonly PlaylistService _playlists;
    private readonly PreferencesService _prefs;
    private readonly GameMusicViewModel _vm;
    private int _changed;
    private bool _yes = true;

    public GameMusicViewModelTests()
    {
        CleanUp();
        _library = new LibraryService(_db, null, null, startBackgroundWork: false);
        _playlists = new PlaylistService(_db, _library);
        _prefs = new PreferencesService(Path.Combine(_dir, "prefs.json"));
        _vm = new GameMusicViewModel(_db, _playlists, _prefs, () => _changed++, _ => Task.FromResult(_yes));
    }

    private void CleanUp()
    {
        foreach (var game in _db.GetGames()) _db.ForgetGame(game.Id);
        _db.ClearPlays();
    }

    public void Dispose()
    {
        _library.Dispose();
        foreach (var p in _playlists.GetAll().ToList()) _playlists.Remove(p.Id);
        CleanUp();
        _db.Dispose();
        try { Directory.Delete(_dir, true); } catch { }
    }

    private void Plays(int count, int days)
    {
        for (var i = 0; i < count; i++)
            _db.SavePlay(new PlayRecord { Id = Guid.NewGuid().ToString(), TrackId = Guid.NewGuid().ToString(), StartUtcMs = i, DayKey = "2026-06-0" + (1 + i % days), Kind = "Music", GameId = "steam:1" });
    }

    [Fact]
    public void The_switch_is_saved_and_told()
    {
        Assert.False(_vm.IsOn);
        _vm.IsOn = true;
        Assert.True(_prefs.Current.GameMusic);
        Assert.Equal(1, _changed);
        _vm.Refresh();
        Assert.True(_vm.NoneSeen);
        Assert.False(_vm.NeedsHistory);
        _prefs.Update(p => p.SongHistoryEnabled = false);
        _vm.Refresh();
        Assert.True(_vm.NeedsHistory);
    }

    [Fact]
    public void A_choice_is_saved()
    {
        var evening = _playlists.Create("Evening");
        _db.SaveGame(new GameRecord { Id = "steam:1", Name = "Race" });
        _vm.Refresh();
        var row = Assert.Single(_vm.Games);
        Assert.False(_vm.NoneSeen);
        Assert.Equal(row.Choices[0], row.Choice); // the learned mix

        row.Choice = row.Choices.Single(c => c.Name == "Evening");
        row.StartByItself = true;
        Assert.Equal((evening.Id.ToString(), true, false), (_db.GetGame("steam:1")!.PlaylistId, _db.GetGame("steam:1")!.StartByItself, _db.GetGame("steam:1")!.Never));

        row.Choice = row.Choices.Single(c => c.Never);
        Assert.Equal((null, true), (_db.GetGame("steam:1")!.PlaylistId, _db.GetGame("steam:1")!.Never));

        _vm.Refresh();
        Assert.True(Assert.Single(_vm.Games).Choice!.Never);
        Assert.True(_vm.Games[0].StartByItself);
    }

    [Fact]
    public void A_deleted_playlist_falls_back_to_the_learned_mix()
    {
        _db.SaveGame(new GameRecord { Id = "steam:1", Name = "Race", PlaylistId = Guid.NewGuid().ToString() });
        _vm.Refresh();
        Assert.Equal(_vm.Games[0].Choices[0], _vm.Games[0].Choice);
    }

    [Fact]
    public void A_list_that_loses_its_selection_on_screen_changes_nothing()
    {
        _db.SaveGame(new GameRecord { Id = "steam:1", Name = "Race", Never = true });
        _vm.Refresh();
        _vm.Games[0].Choice = null; // what a ComboBox writes back while it is taken down
        Assert.True(_db.GetGame("steam:1")!.Never);
    }

    [Theory]
    [InlineData(5, 1, "5")]
    [InlineData(25, 2, "2")]
    [InlineData(25, 3, null)]
    public void It_says_how_far_the_learning_is(int plays, int days, string? number)
    {
        _db.SaveGame(new GameRecord { Id = "steam:1", Name = "Race" });
        Plays(plays, days);
        _vm.Refresh();
        if (number == null) Assert.Null(_vm.Games[0].Learning);
        else Assert.Contains(number, _vm.Games[0].Learning);
    }

    [Fact]
    public async Task Forgetting_asks_first()
    {
        _db.SaveGame(new GameRecord { Id = "steam:1", Name = "Race" });
        Plays(3, 1);
        _vm.Refresh();
        _yes = false;
        await _vm.ForgetCommand.ExecuteAsync(_vm.Games[0]);
        Assert.Single(_vm.Games);
        _yes = true;
        await _vm.ForgetCommand.ExecuteAsync(_vm.Games[0]);
        Assert.Empty(_vm.Games);
        Assert.Empty(_db.GetGamePlays("steam:1").Songs);
        Assert.Equal(3, _db.GetPlays(DateTime.UnixEpoch, DateTime.UtcNow).Count);
    }
}
