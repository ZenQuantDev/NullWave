using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

[Collection("Database")]
public sealed class PlayHistoryTests : IDisposable
{
    private static readonly DateTime Noon = new(2026, 6, 8, 12, 0, 0, DateTimeKind.Utc);

    private readonly string _dir = Directory.CreateTempSubdirectory("nw-plays-").FullName;
    private readonly DatabaseService _db;
    private readonly LibraryService _library;

    public PlayHistoryTests()
    {
        _db = new DatabaseService();
        foreach (var track in _db.LoadAll()) _db.Delete(track.Id);
        _db.ClearPlays();
        _library = new LibraryService(_db, null, null, startBackgroundWork: false);
    }

    public void Dispose()
    {
        _library.Dispose();
        foreach (var track in _db.LoadAll()) _db.Delete(track.Id);
        _db.ClearPlays();
        _db.Dispose();
        try { Directory.Delete(_dir, true); } catch { }
    }

    private static PlayRecord Row(Guid track, DateTime startUtc) => new()
    {
        Id = Guid.NewGuid().ToString(), TrackId = track.ToString(), Title = "T", Artist = "A", Seconds = 30,
        StartUtcMs = new DateTimeOffset(startUtc).ToUnixTimeMilliseconds(), DayKey = "2026-06-08", Kind = "Music"
    };

    private List<PlayRecord> Plays() => _db.GetPlays(DateTime.UnixEpoch, DateTime.UtcNow.AddDays(1));

    private Track Song(string title)
    {
        var track = new Track { Title = title, Artist = "Artist" };
        Assert.True(_library.Add(track));
        return track;
    }

    [Fact]
    public void Plays_and_days_are_counted_between_two_moments()
    {
        var song = Guid.NewGuid();
        foreach (var (hours, day) in new[] { (0, "2026-06-08"), (1, "2026-06-08"), (24, "2026-06-09"), (48, "2026-06-10") })
        {
            var row = Row(song, Noon.AddHours(hours));
            row.DayKey = day;
            _db.SavePlay(row);
        }
        var radio = Row(Guid.NewGuid(), Noon);
        radio.Kind = "Radio";
        _db.SavePlay(radio);
        var odd = Row(song, Noon);
        odd.TrackId = "not an id";
        _db.SavePlay(odd);
        var counts = _db.CountPlays(Noon, Noon.AddHours(48)); // the last one is outside
        Assert.Equal((3, 2), Assert.Single(counts).Value);
        Assert.Equal(song, counts.Keys.Single());
    }

    [Theory]
    [InlineData(true, 10, true)]
    [InlineData(true, 9, false)]   // too few songs for a list
    [InlineData(false, 10, false)] // hidden
    public void The_month_ago_list_shows_with_ten_songs_and_only_when_it_is_not_hidden(bool shown, int songs, bool expected)
    {
        var before = DevMode.ShowFutureFeatures;
        DevMode.ShowFutureFeatures = shown;
        using var prefs = new PreferencesService(Path.Combine(_dir, "prefs.json"));
        try
        {
            for (var i = 0; i < songs; i++)
            {
                var song = Song($"S{i}");
                for (var d = 60; d < 63; d++)
                {
                    var row = Row(song.Id, DateTime.UtcNow.AddDays(-d));
                    row.DayKey = $"day {d}";
                    _db.SavePlay(row);
                }
            }
            var asked = 0;
            var service = new SmartPlaylistService(_library, TimeProvider.System, (from, to) => { asked++; return _library.CountPlays(from, to); });
            var noCommand = () => (System.Windows.Input.ICommand)new RelayCommand(() => { });
            var nav = new NullWave.ViewModels.NavigationViewModel(prefs, new PlaylistService(_db, _library), service,
                noCommand, noCommand, noCommand, noCommand, noCommand, noCommand, noCommand, _ => { }, _ => { }, _ => { });
            nav.RefreshPlaylistLists();
            Assert.Equal(expected, nav.FolderNodes.SelectMany(n => n.Playlists).Any(p => p.Id == SmartPlaylistIds.ToGuid("smart.month-ago")));
            Assert.Equal(shown, asked > 0); // hidden: the history is not even asked

            _library.ClearPlays();
            nav.RefreshPlaylistLists();
            Assert.DoesNotContain(nav.FolderNodes.SelectMany(n => n.Playlists), p => p.Id == SmartPlaylistIds.ToGuid("smart.month-ago"));
        }
        finally { DevMode.ShowFutureFeatures = before; }
    }

    [Fact]
    public void Plays_are_read_by_time_oldest_first()
    {
        var song = Guid.NewGuid();
        _db.SavePlay(Row(song, Noon.AddHours(1)));
        _db.SavePlay(Row(song, Noon));
        _db.SavePlay(Row(song, Noon.AddHours(2)));
        var plays = _db.GetPlays(Noon, Noon.AddHours(2)); // the end is not included
        Assert.Equal(2, plays.Count);
        Assert.True(plays[0].StartUtcMs < plays[1].StartUtcMs);
    }

    [Fact]
    public void A_row_cleared_while_its_song_plays_does_not_come_back()
    {
        var row = Row(Guid.NewGuid(), Noon);
        _db.SavePlay(row);
        _db.UpdatePlaySeconds(row.Id, 200);
        Assert.Equal(200, Assert.Single(_db.GetPlays(Noon, Noon.AddDays(1))).Seconds);
        _db.ClearPlays();
        _db.UpdatePlaySeconds(row.Id, 210);
        Assert.Empty(_db.GetPlays(Noon, Noon.AddDays(1)));
    }

    [Fact]
    public void A_counted_play_is_saved_with_the_song_as_it_was()
    {
        var song = Song("First name");
        var start = DateTime.UtcNow.AddMinutes(-2);
        Assert.NotNull(_library.RecordPlay(song.Id, start, 31));
        song.Title = "Second name";
        _library.Update(song);

        var row = Assert.Single(Plays());
        Assert.Equal((song.Id.ToString(), "First name", 31d, "Music"), (row.TrackId, row.Title, row.Seconds, row.Kind));
        Assert.Equal(new DateTimeOffset(start).ToUnixTimeMilliseconds(), row.StartUtcMs);
        Assert.Equal(ListeningStreaks.DayKey(start, TimeZoneInfo.Local).ToString("yyyy-MM-dd"), row.DayKey);
        Assert.Equal(1, song.PlayCount);
    }

    [Fact]
    public void Switched_off_counts_the_play_but_saves_no_row()
    {
        using var prefs = new PreferencesService(Path.Combine(_dir, "prefs.json"));
        prefs.Update(p => p.SongHistoryEnabled = false);
        using var library = new LibraryService(_db, null, prefs, startBackgroundWork: false);
        var song = new Track { Title = "Quiet", Artist = "A" };
        library.Add(song);
        Assert.Null(library.RecordPlay(song.Id));
        Assert.Empty(Plays());
        Assert.Equal(1, song.PlayCount);
    }

    [Fact]
    public void Merging_moves_the_plays_and_removing_keeps_them()
    {
        var (keep, dup) = (Song("Keep"), Song("Double"));
        var open = _library.RecordPlay(dup.Id)!;
        _library.MergeDuplicates(keep, [dup]);
        _library.UpdatePlaySeconds(open, 180); // it was still playing
        var row = Assert.Single(Plays());
        Assert.Equal((keep.Id.ToString(), 180d), (row.TrackId, row.Seconds));

        _library.Remove(keep.Id);
        Assert.Equal("Double", Assert.Single(Plays()).Title);
    }

    [Fact]
    public async Task A_play_during_a_game_knows_the_game()
    {
        var song = Song("Fast");
        _library.RecordPlay(song.Id);
        _library.CurrentGame = () => "steam:1";
        _library.RecordPlay(song.Id);
        await _library.GameNoted;
        Assert.Equal([null, "steam:1"], Plays().Select(p => p.GameId));
        var (songs, days) = _db.GetGamePlays("steam:1");
        Assert.Equal(((song.Id, 1), 1), (Assert.Single(songs), days));
    }

    [Fact]
    public async Task Looking_for_the_game_does_not_hold_up_the_player()
    {
        using var go = new System.Threading.ManualResetEventSlim();
        _library.CurrentGame = () => go.Wait(10_000) ? "steam:1" : null;
        var id = _library.RecordPlay(Song("Fast").Id);
        Assert.NotNull(id);
        Assert.Null(Assert.Single(Plays()).GameId); // saved, while the search still runs
        _library.UpdatePlaySeconds(id, 90);
        go.Set();
        await _library.GameNoted;
        var play = Assert.Single(Plays());
        Assert.Equal(("steam:1", 90d), (play.GameId, play.Seconds));
    }

    [Fact]
    public async Task Forgetting_a_game_keeps_its_plays()
    {
        _library.CurrentGame = () => "steam:1";
        _library.RecordPlay(Song("Fast").Id);
        await _library.GameNoted;
        _db.SaveGame(new GameRecord { Id = "steam:1", Name = "Race" });
        _db.ForgetGame("steam:1");
        Assert.Null(Assert.Single(Plays()).GameId);
        Assert.Null(_db.GetGame("steam:1"));
        Assert.Empty(_db.GetGamePlays("steam:1").Songs);
    }

    [Fact]
    public void A_history_without_games_opens()
    {
        using var db = new SQLite.SQLiteConnection(Path.Combine(_dir, "old.db"));
        db.Execute("CREATE TABLE Plays (Id varchar PRIMARY KEY, TrackId varchar, Title varchar, Artist varchar, StartUtcMs bigint, Seconds float, DayKey varchar, Kind varchar)");
        db.Execute("INSERT INTO Plays (Id, TrackId, Title) VALUES ('1', '2', 'Old')");
        db.CreateTable<PlayRecord>();
        var row = Assert.Single(db.Table<PlayRecord>().ToList());
        Assert.Equal(("Old", null), (row.Title, row.GameId));
    }
}
