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
        _playlists.AddTrack(a.Id, other);
        _playlists.AddTrack(b.Id, track);
        _playlists.AddTrack(c.Id, other);
        var added = a.GetDateAdded(track.Id);

        var places = _playlists.GetPlaces(track.Id);
        Assert.Equal(new[] { a.Id, b.Id }.OrderBy(x => x), places.Select(p => p.PlaylistId).OrderBy(x => x));

        _library.Remove(track.Id);
        Assert.Empty(_playlists.GetPlaces(track.Id));
        Assert.Single(c.Tracks);

        // Undo
        _library.Restore(track);
        _playlists.RestoreTracks([(track, places)]);
        Assert.Equal([track, other], a.Tracks); // where it was, not at the end
        Assert.Equal(added, a.GetDateAdded(track.Id));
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

    [Fact]
    public void A_batch_of_merges_and_removals_keeps_the_merged_song_and_saves_the_result()
    {
        Track copy = NewTrack("Copy"), kept = NewTrack("Kept"), gone = NewTrack("Gone"), stays = NewTrack("Stays");
        foreach (var t in new[] { copy, kept, gone, stays }) Assert.True(_library.Add(t));
        var onlyCopy = _playlists.Create("Only copy");
        var both = _playlists.Create("Both");
        foreach (var t in new[] { copy, gone, stays }) _playlists.AddTrack(onlyCopy.Id, t);
        foreach (var t in new[] { kept, copy }) _playlists.AddTrack(both.Id, t);

        Assert.True(_playlists.ApplyLibraryChanges([(copy.Id, kept), (copy.Id, null), (gone.Id, null)]));

        Assert.Equal([kept.Id, stays.Id], onlyCopy.Tracks.Select(t => t.Id));
        Assert.Equal([kept.Id], both.Tracks.Select(t => t.Id));
        _db.FlushWrites();
        var saved = new PlaylistService(_db, _library);
        Assert.Equal([kept.Id, stays.Id], saved.GetById(onlyCopy.Id)!.Tracks.Select(t => t.Id));
        Assert.Equal([kept.Id], saved.GetById(both.Id)!.Tracks.Select(t => t.Id));
    }

    [Fact]
    public void A_song_listed_twice_leaves_no_copy_behind_after_a_merge()
    {
        Track copy = NewTrack("Copy"), other = NewTrack("Other"), kept = NewTrack("Kept");
        foreach (var t in new[] { copy, other, kept }) Assert.True(_library.Add(t));
        var twice = _playlists.Create("Twice");
        foreach (var t in new[] { copy, other, copy }) twice.Tracks.Add(t);

        Assert.True(_playlists.ApplyLibraryChanges([(copy.Id, kept), (copy.Id, null)]));

        Assert.Equal([kept.Id, other.Id], twice.Tracks.Select(t => t.Id));
    }
}
