using System;
using System.Linq;
using NullWave.Models;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

/// <summary>A deleted track must stay deleted, and must leave its playlists (Undo puts it back).</summary>
[Collection("Database")]
public sealed class TrackDeletionTests : IDisposable
{
    private readonly DatabaseService _db;
    private readonly LibraryService _library;
    private readonly PlaylistService _playlists;

    public TrackDeletionTests()
    {
        _db = new DatabaseService();
        foreach (var track in _db.LoadAll()) _db.Delete(track.Id);
        _library = new LibraryService(_db, null, null, startBackgroundWork: false);
        _playlists = new PlaylistService(_db, _library);
    }

    public void Dispose()
    {
        foreach (var playlist in _playlists.GetAll().ToList()) _playlists.Remove(playlist.Id);
        _library.Dispose();
        foreach (var track in _db.LoadAll()) _db.Delete(track.Id);
        _db.Dispose();
    }

    private static Track NewTrack(string title) =>
        new() { Title = title, Artist = "Artist", Url = $"https://example.com/{Guid.NewGuid():N}" };

    [Fact]
    public void Saving_a_deleted_track_does_not_bring_it_back()
    {
        var track = NewTrack("Gone");
        _db.Insert(track);
        _db.Delete(track.Id);

        track.Title = "Edited by a background job";
        _db.Update(track);

        Assert.DoesNotContain(_db.LoadAll(), t => t.Id == track.Id);
    }

    [Fact]
    public void A_queued_save_of_a_deleted_track_does_not_bring_it_back()
    {
        var track = NewTrack("Gone");
        Assert.True(_library.Add(track));
        _library.Remove(track.Id);

        _library.Update(track); // e.g. Last.fm backfill finishing after the delete
        _db.FlushWrites();

        Assert.DoesNotContain(_db.LoadAll(), t => t.Id == track.Id);
        Assert.DoesNotContain(_library.GetAll(), t => t.Id == track.Id);
    }

    [Fact]
    public void Update_still_saves_tracks_that_exist()
    {
        var track = NewTrack("Before");
        Assert.True(_library.Add(track));

        track.Title = "After";
        _library.Update(track);
        _db.FlushWrites();

        Assert.Equal("After", _db.LoadAll().Single(t => t.Id == track.Id).Title);
    }

    [Fact]
    public void Removing_a_track_takes_it_out_of_playlists_and_undo_puts_it_back()
    {
        _library.TrackRemovedFromLibrary += (_, id) => _playlists.RemoveTrackFromAllPlaylists(id);
        var track = NewTrack("Song");
        var other = NewTrack("Other");
        Assert.True(_library.Add(track));
        Assert.True(_library.Add(other));
        var a = _playlists.Create("A");
        var b = _playlists.Create("B");
        var c = _playlists.Create("C");
        _playlists.AddTrack(a.Id, track);
        _playlists.AddTrack(b.Id, track);
        _playlists.AddTrack(c.Id, other);

        var memberships = _playlists.GetPlaylistIdsContaining(track.Id);
        Assert.Equal(new[] { a.Id, b.Id }.OrderBy(x => x), memberships.OrderBy(x => x));

        _library.Remove(track.Id);
        Assert.Empty(_playlists.GetPlaylistIdsContaining(track.Id));
        Assert.Single(c.Tracks);

        // Undo
        Assert.True(_library.Add(track));
        _playlists.AddTrackToPlaylists(track, memberships);
        Assert.Contains(track, a.Tracks);
        Assert.Contains(track, b.Tracks);
        Assert.DoesNotContain(track, c.Tracks);
    }

    [Fact]
    public void RemoveTrackFromAllPlaylists_reports_whether_anything_changed()
    {
        var track = NewTrack("Song");
        Assert.True(_library.Add(track));
        Assert.False(_playlists.RemoveTrackFromAllPlaylists(track.Id));

        var p = _playlists.Create("P");
        _playlists.AddTrack(p.Id, track);
        Assert.True(_playlists.RemoveTrackFromAllPlaylists(track.Id));
    }
}
