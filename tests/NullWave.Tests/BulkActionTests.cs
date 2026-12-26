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

    private static string RemovedList() => Path.Combine(NullWavePaths.DataDir, "removed-files.txt");
    private bool Listed(Track t) => File.Exists(RemovedList()) && File.ReadAllLines(RemovedList()).Contains(t.FilePath);

    [Fact]
    public void Songs_removed_together_leave_the_library_the_queue_and_the_database()
    {
        Track a = Song("a"), b = Song("b"), c = Song("c");
        _library.AddToQueue(a.Id);
        _library.AddToQueue(b.Id);
        _library.AddToQueue(c.Id);
        var queueChanges = 0;
        var told = new List<Guid>();
        _library.QueueChanged += (_, _) => queueChanges++;
        _library.TrackRemovedFromLibrary += (_, id) => told.Add(id);

        _library.Remove(new[] { a.Id, b.Id, Guid.NewGuid() });

        Assert.Equal([c], _library.GetAll());
        Assert.Equal([c.Id], _library.GetQueue().Select(e => e.Track.Id));
        Assert.Equal([c.Id], _db.LoadAll().Select(t => t.Id));
        Assert.Equal([a.Id, b.Id], told);
        Assert.Equal(1, queueChanges);
        Assert.True(Listed(a) && Listed(b) && !Listed(c));   // the inbox must not bring them back
        Assert.True(File.Exists(a.FilePath));
    }

    [Fact]
    public void Songs_restored_together_come_back_once_and_are_saved()
    {
        Track a = Song("a"), b = Song("b"), c = Song("c");
        _library.Remove(new[] { a.Id, b.Id });

        _library.Restore(new[] { a, b, c, a });

        Assert.Equal(new[] { a.Id, b.Id, c.Id }.Order(), _library.GetAll().Select(t => t.Id).Order());
        Assert.Equal(3, _db.LoadAll().Count);
        Assert.False(Listed(a) || Listed(b));
        Assert.True(_library.IsDuplicate(new Track { Title = "a", Artist = "Artist" }));
    }

    [Fact]
    public void The_places_of_many_songs_match_the_places_of_each_one()
    {
        Track a = Song("a"), b = Song("b"), c = Song("c");
        var playlists = new PlaylistService(_db, _library);
        var first = playlists.Create("bulk first");
        var second = playlists.Create("bulk second");
        try
        {
            playlists.AddTracks(first.Id, [c, a, b]);
            playlists.AddTracks(second.Id, [b]);

            var places = playlists.GetPlaces(new[] { a.Id, b.Id });

            Assert.Equal([(first.Id, 1)], places[a.Id].Select(p => (p.PlaylistId, p.Index)));
            Assert.Equal(playlists.GetPlaces(b.Id), places[b.Id]);
            Assert.Equal(2, places[b.Id].Count);
        }
        finally
        {
            playlists.Remove(first.Id);
            playlists.Remove(second.Id);
        }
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
}
