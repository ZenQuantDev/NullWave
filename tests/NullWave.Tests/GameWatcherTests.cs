using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Extensions.Time.Testing;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

[Collection("Database")]
public sealed class GameWatcherTests : IDisposable, IGameDetector
{
    private static readonly RunningGame Race = new("steam:1", "Race"), Farm = new("steam:2", "Farm");

    private readonly string _dir = Directory.CreateTempSubdirectory("nw-games-").FullName;
    private readonly DatabaseService _db = new();
    private readonly LibraryService _library;
    private readonly PreferencesService _prefs;
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 6, 8, 12, 0, 0, TimeSpan.Zero));
    private readonly GameWatcher _watcher;
    private readonly List<GameOffer> _offers = [];
    private readonly bool _shown = DevMode.ShowFutureFeatures;
    private RunningGame? _game;
    private bool _playing;
    private int _looks;

    public GameWatcherTests()
    {
        DevMode.ShowFutureFeatures = true;
        CleanUp();
        _library = new LibraryService(_db, null, null, startBackgroundWork: false);
        _prefs = new PreferencesService(Path.Combine(_dir, "prefs.json"));
        _prefs.Update(p => p.GameMusic = true);
        _watcher = new GameWatcher(this, _db, _library, _prefs, () => _playing, _clock);
        _watcher.Offered += _offers.Add;
    }

    public RunningGame? Current() { _looks++; return _game; }

    private void CleanUp()
    {
        foreach (var track in _db.LoadAll()) _db.Delete(track.Id);
        foreach (var game in _db.GetGames()) _db.ForgetGame(game.Id);
        _db.ClearPlays();
    }

    public void Dispose()
    {
        DevMode.ShowFutureFeatures = _shown;
        _watcher.Dispose();
        _library.Dispose();
        CleanUp();
        _db.Dispose();
        try { Directory.Delete(_dir, true); } catch { }
    }

    private void Wait(double seconds) { for (var s = 0; s < seconds; s += 10) _clock.Advance(TimeSpan.FromSeconds(10)); }

    /// <summary>One song, played 20 times on 4 days during the game.</summary>
    private Track Learned(string gameId)
    {
        var song = new Track { Title = "Song " + gameId, Artist = "A" };
        Assert.True(_library.Add(song));
        for (var i = 0; i < 20; i++)
            _db.SavePlay(new PlayRecord { Id = Guid.NewGuid().ToString(), TrackId = song.Id.ToString(), StartUtcMs = i, DayKey = $"2026-06-0{1 + i % 4}", Kind = "Music", GameId = gameId });
        return song;
    }

    [Fact]
    public void One_offer_per_start()
    {
        var song = Learned(Race.Id);
        _watcher.Update();
        _game = Race;
        Wait(3600);
        var offer = Assert.Single(_offers);
        Assert.Equal((Race.Id, "Race", null, false), (offer.GameId, offer.GameName, offer.PlaylistId, offer.Start));
        Assert.Equal(song.Id, Assert.Single(offer.Mix).Id);

        _game = null;
        Wait(300);
        _game = Race;
        Wait(300);
        Assert.Equal(2, _offers.Count);
    }

    [Fact]
    public void One_look_is_not_a_start()
    {
        Learned(Race.Id);
        _watcher.Update();
        _game = Race;
        Wait(30);
        _game = null;
        Wait(300);
        Assert.Empty(_offers);
    }

    [Fact]
    public void A_short_gap_is_the_same_start()
    {
        Learned(Race.Id);
        _watcher.Update();
        _game = Race;
        Wait(120);
        _game = null;
        Wait(30);
        _game = Race;
        Wait(300);
        Assert.Single(_offers);
    }

    [Fact]
    public void Another_game_right_after_gets_its_own_offer()
    {
        Learned(Race.Id);
        Learned(Farm.Id);
        _watcher.Update();
        _game = Race;
        Wait(120);
        _game = Farm;
        Wait(120);
        Assert.Equal([Race.Id, Farm.Id], _offers.Select(o => o.GameId));
    }

    [Fact]
    public void Nothing_learned_gives_no_offer_but_the_game_is_known()
    {
        _watcher.Update();
        _game = Race;
        Wait(120);
        Assert.Empty(_offers);
        Assert.Equal("Race", Assert.Single(_db.GetGames()).Name);
    }

    [Fact]
    public void Never_is_never()
    {
        Learned(Race.Id);
        _db.SaveGame(new GameRecord { Id = Race.Id, Name = "Race", Never = true });
        _watcher.Update();
        _game = Race;
        Wait(300);
        Assert.Empty(_offers);
        Assert.True(Assert.Single(_db.GetGames()).Never); // being seen again does not change the choice
    }

    [Fact]
    public void Playing_music_is_left_alone()
    {
        Learned(Race.Id);
        _playing = true;
        _watcher.Update();
        _game = Race;
        Wait(300);
        _playing = false;
        Wait(3600);
        Assert.Empty(_offers);
    }

    [Fact]
    public void The_users_choice_wins()
    {
        var playlist = Guid.NewGuid();
        _db.SaveGame(new GameRecord { Id = Race.Id, Name = "Race", PlaylistId = playlist.ToString() });
        _watcher.Update();
        _game = Race;
        Wait(300);
        Assert.Equal(playlist, Assert.Single(_offers).PlaylistId);
    }

    [Fact]
    public void The_learned_mix_comes_along_in_case_the_chosen_playlist_is_gone()
    {
        Learned(Race.Id);
        _db.SaveGame(new GameRecord { Id = Race.Id, Name = "Race", PlaylistId = Guid.NewGuid().ToString() });
        _watcher.Update();
        _game = Race;
        Wait(300);
        Assert.Single(Assert.Single(_offers).Mix);
    }

    [Fact]
    public void Only_a_ticked_game_starts_by_itself()
    {
        Learned(Race.Id);
        Learned(Farm.Id);
        _db.SaveGame(new GameRecord { Id = Race.Id, Name = "Race", StartByItself = true });
        _watcher.Update();
        _game = Race;
        Wait(300);
        _game = Farm;
        Wait(300);
        Assert.Equal([true, false], _offers.Select(o => o.Start));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Off_reads_nothing(bool on, bool shown)
    {
        _prefs.Update(p => p.GameMusic = on);
        DevMode.ShowFutureFeatures = shown;
        _game = Race;
        _watcher.Update();
        Wait(300);
        Assert.Null(_watcher.CurrentId());
        Assert.Equal(0, _looks);
    }

    [Fact]
    public void Switching_it_off_stops_the_looks()
    {
        _watcher.Update();
        Wait(60);
        Assert.True(_looks > 0);
        _prefs.Update(p => p.GameMusic = false);
        _watcher.Update();
        var before = _looks;
        Wait(300);
        Assert.Equal(before, _looks);
    }

    [Fact]
    public void A_detector_that_fails_does_not_stop_the_looks()
    {
        Learned(Race.Id);
        using var watcher = new GameWatcher(new Failing(this), _db, _library, _prefs, () => false, _clock);
        watcher.Offered += _offers.Add;
        watcher.Update();
        _game = Race;
        Wait(300);
        Assert.Single(_offers);
        Assert.Null(new GameWatcher(new Failing(this), _db, _library, _prefs, () => false, _clock).CurrentId());
    }

    private sealed class Failing(IGameDetector inner) : IGameDetector
    {
        private bool _failed;
        public RunningGame? Current() { if (_failed) return inner.Current(); _failed = true; throw new IOException("gone"); }
    }
}
