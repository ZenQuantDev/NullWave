using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

/// <summary>Many songs at once must end like the same songs one by one, only with less writing.</summary>
[Collection("Database")]
public sealed class BulkActionTests : IDisposable
{
    private readonly DatabaseService _db = new();
    private readonly LibraryService _library;
    private readonly string _dir = Directory.CreateTempSubdirectory("nw-bulk-").FullName;

    public BulkActionTests()
    {
        foreach (var t in _db.LoadAll()) _db.Delete(t.Id);
        _library = new LibraryService(_db, null, null, startBackgroundWork: false);
    }

    public void Dispose()
    {
        _library.Dispose();
        foreach (var t in _db.LoadAll()) _db.Delete(t.Id);
        _db.Dispose();
        Directory.Delete(_dir, recursive: true);
    }

    private Track Song(string title)
    {
        var path = Path.Combine(_dir, $"{title}-{Guid.NewGuid():N}.mp3");
        File.WriteAllBytes(path, new byte[8]);
        var track = new Track { Title = title, Artist = "Artist", FilePath = path };
        Assert.True(_library.Add(track));
        return track;
    }

    [Fact]
    public void Many_queued_saves_all_arrive_and_a_deleted_song_stays_deleted()
    {
        var songs = Enumerable.Range(0, 1200).Select(i => new Track { Title = "t" + i, Artist = "a" }).ToList();
        _db.RunInTransaction(() => { foreach (var t in songs) _db.Insert(t); });

        foreach (var t in songs) { t.Album = "new"; _db.UpdateAsync(t); }
        _db.Delete(songs[700].Id);
        _db.FlushWrites();

        var saved = _db.LoadAll();
        Assert.Equal(1199, saved.Count);
        Assert.All(saved, t => Assert.Equal("new", t.Album));
        Assert.DoesNotContain(saved, t => t.Id == songs[700].Id);
    }

    [Fact]
    public void One_song_that_breaks_the_transaction_does_not_lose_the_other_queued_saves()
    {
        var other = Song("other");
        var songs = new[] { Song("one"), Song("bad"), Song("three") };
        using var raw = new SQLite.SQLiteConnection(_db.DbPath);
        raw.Execute("CREATE TRIGGER nw_test_bad BEFORE UPDATE ON Tracks WHEN NEW.Album = 'bad' BEGIN SELECT RAISE(ROLLBACK, 'test'); END");
        try
        {
            _db.RunInTransaction(() =>
            {
                _db.UpdateAsync(other); // the writer takes this one and waits for the lock
                System.Threading.Thread.Sleep(100);
                foreach (var t in songs) { t.Album = t.Title == "bad" ? "bad" : "new"; _db.UpdateAsync(t); }
            });
            _db.FlushWrites();

            var saved = _db.LoadAll().ToDictionary(t => t.Id);
            Assert.Equal("new", saved[songs[0].Id].Album);
            Assert.Equal("new", saved[songs[2].Id].Album);
        }
        finally { raw.Execute("DROP TRIGGER nw_test_bad"); }
    }

    [Fact]
    public void Saves_made_while_another_program_holds_the_database_are_written_later()
    {
        var songs = new[] { Song("one"), Song("two") };
        using var other = new SQLite.SQLiteConnection(_db.DbPath);
        other.Execute("BEGIN IMMEDIATE");
        try
        {
            foreach (var t in songs) { t.Album = "new"; _db.UpdateAsync(t); }
            System.Threading.Thread.Sleep(5000); // the writer has tried and failed
        }
        finally { other.Execute("ROLLBACK"); }

        Assert.True(_db.FlushWrites());

        Assert.All(_db.LoadAll().Where(t => songs.Any(s => s.Id == t.Id)), t => Assert.Equal("new", t.Album));
    }

    [Fact]
    public void Waiting_for_the_queued_saves_gives_up_when_the_database_stays_locked()
    {
        var song = Song("one");
        var patience = _db.FlushPatience;
        using var other = new SQLite.SQLiteConnection(_db.DbPath);
        other.Execute("BEGIN IMMEDIATE");
        try
        {
            _db.FlushPatience = TimeSpan.FromSeconds(1);
            song.Album = "new";
            _db.UpdateAsync(song);

            Assert.False(_db.FlushWrites());
        }
        finally { other.Execute("ROLLBACK"); _db.FlushPatience = patience; }

        Assert.True(_db.FlushWrites()); // and nothing was thrown away
        Assert.Equal("new", _db.LoadAll().Single(t => t.Id == song.Id).Album);
    }
}
