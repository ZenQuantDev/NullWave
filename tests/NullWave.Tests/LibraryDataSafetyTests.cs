using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;
using SQLite;
using Xunit;

namespace NullWave.Tests;

[Collection("Database")]
public sealed class LibraryDataSafetyTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("nw-lib-").FullName;
    private readonly DatabaseService _db;
    private readonly LibraryService _library;
    private readonly PlaylistService _playlists;

    public LibraryDataSafetyTests()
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
        try { Directory.Delete(_dir, true); } catch { }
    }

    private string Audio(string name)
    {
        var path = Path.Combine(_dir, name);
        File.WriteAllText(path, "audio");
        return path;
    }

    [Fact]
    public void Undo_brings_back_a_song_the_import_rules_would_refuse()
    {
        var file = Audio("a.mp3");
        var track = Add("Song", file);
        _library.Remove(track.Id);
        File.Delete(file); // its drive was unplugged
        Add("Song", artist: "Artist"); // and another one with the same name came in

        _library.Restore(track);

        Assert.Contains(_library.GetAll(), t => t.Id == track.Id);
        Assert.Contains(_db.LoadAll(), t => t.Id == track.Id);
    }

    [Fact]
    public void Playlists_never_share_a_name_and_take_many_songs_at_once()
    {
        var first = _playlists.Create("Road trip");
        Assert.Equal("Other", _playlists.FreeName("Other"));
        Assert.NotEqual("road trip", _playlists.FreeName("road trip"), StringComparer.OrdinalIgnoreCase);

        _playlists.Remove(first.Id);
        _playlists.Create("Road trip");
        _playlists.Restore(first); // Undo, after a new one took the name
        Assert.NotEqual("Road trip", first.Name);

        var songs = Enumerable.Range(0, 5).Select(i => Add("Song " + i)).ToList();
        Assert.Equal(5, _playlists.AddTracks(first.Id, songs));
        Assert.Equal(0, _playlists.AddTracks(first.Id, songs));
        _playlists.RemoveTracks(first.Id, songs.Take(3).Select(t => t.Id));
        Assert.Equal(songs.Skip(3), first.Tracks);
    }

    private Track Add(string title, string? file = null, string artist = "Artist", int seconds = 100, string? url = null)
    {
        var track = new Track { Title = title, Artist = artist, FilePath = file, Url = url ?? $"https://example.com/{Guid.NewGuid():N}", Duration = TimeSpan.FromSeconds(seconds) };
        Assert.True(_library.Add(track));
        return track;
    }

    [Fact]
    public void Removing_a_duplicate_keeps_its_playlist_place_and_stats_and_spares_other_recordings()
    {
        var kept = Add("Song", Audio("a.m4a"));
        var copy = Add("Song (copy)");
        var live = Add("Song (long)", seconds: 400);
        copy.Title = live.Title = "Song"; // Add() refuses an obvious duplicate, so rename afterwards
        copy.PlayCount = 3; copy.IsFavorite = true; kept.PlayCount = 2;
        var playlist = _playlists.Create("Mix");
        _playlists.AddTrack(playlist.Id, copy);
        _library.TrackMerged += _playlists.ReplaceTrack;
        _library.TrackRemovedFromLibrary += (_, id) => _playlists.RemoveTrackFromAllPlaylists(id);

        var (_, _, removed) = _library.RemoveDuplicates(dryRun: false);

        Assert.Equal(1, removed);
        Assert.Equal(new[] { kept.Id, live.Id }.OrderBy(i => i), _library.GetAll().Select(t => t.Id).OrderBy(i => i));
        Assert.Equal(5, kept.PlayCount);
        Assert.True(kept.IsFavorite);
        Assert.Equal(kept.Id, Assert.Single(_playlists.GetAll().Single().Tracks).Id);
    }

    [Fact]
    public void Merging_same_name_playlists_saves_the_moved_tracks_with_their_dates()
    {
        var first = Add("First");
        var second = Add("Second");
        var third = Add("Third");
        var a = _playlists.Create("Merge me");
        _playlists.AddTrack(a.Id, first);
        _playlists.AddTrack(a.Id, third);   // the longer one is kept
        var b = _playlists.Create("Merge me");
        _playlists.AddTrack(b.Id, second);
        var added = new DateTime(2024, 3, 1, 12, 0, 0, DateTimeKind.Utc);
        b.TrackDateAdded[second.Id] = added;
        _db.SavePlaylist(b);

        _ = new PlaylistService(_db, _library); // merges on load
        var reloaded = Assert.Single(new PlaylistService(_db, _library).GetAll(), p => p.Name == "Merge me");

        Assert.Equal(3, reloaded.Tracks.Count);
        Assert.Equal(added.Ticks, reloaded.GetDateAdded(second.Id).Ticks);
    }

    [Fact]
    public void Reimport_needs_the_artist_in_the_file_or_folder_name()
    {
        var lost = Add("Love", artist: "Queen");
        lost.FilePath = Path.Combine(_dir, "gone.m4a");
        Audio("Love.m4a");

        Assert.Equal(0, _library.ReimportAssets(_dir));

        Directory.CreateDirectory(Path.Combine(_dir, "Queen"));
        var right = Audio(Path.Combine("Queen", "Love.m4a"));

        Assert.Equal(1, _library.ReimportAssets(_dir));
        Assert.Equal(right, lost.FilePath);
    }

    [Fact]
    public void Reimport_takes_no_linked_file_and_leaves_unplugged_tracks_alone()
    {
        var file = Audio("The Night We Met.m4a");
        var owner = Add("The Night We Met", file);
        var lost = Add("The Night", artist: "Other", seconds: 250);
        lost.FilePath = Path.Combine(_dir, "gone.m4a"); // was there once
        var unplugged = Path.Combine(_dir, "no-such-drive", "away.m4a");
        var away = Add("Away");
        away.FilePath = unplugged;
        Audio("away.m4a"); // same name, but the track's own folder is not there

        Assert.Equal(0, _library.ReimportAssets(_dir));
        Assert.Equal(file, owner.FilePath);
        Assert.NotEqual(file, lost.FilePath);
        Assert.Equal(unplugged, away.FilePath);
    }

    [Fact]
    public void Force_clean_does_not_cut_again_on_a_second_run()
    {
        foreach (var name in new[] { "One", "Two", "Three" })
            Add($"{name} - Disc A - Big Collection", Audio(name + ".m4a"), "C418");

        _library.ForceCleanTitles();
        var after = _library.GetAll().Select(t => t.Title).OrderBy(t => t).ToArray();

        Assert.Equal(0, _library.ForceCleanTitles());
        Assert.Equal(after, _library.GetAll().Select(t => t.Title).OrderBy(t => t));
    }

    [Fact]
    public void M3u_import_prefers_the_exact_name()
    {
        Add("Love of My Life", artist: "Queen");
        var love = Add("Love", artist: "Queen");
        var m3u = Path.Combine(_dir, "list.m3u8");
        File.WriteAllText(m3u, "#EXTM3U\n#EXTINF:100,Queen - Love\nmissing.mp3\n");

        Assert.Equal(love.Id, Assert.Single(new M3uImporter(_library).Preview(m3u).Matches).MatchedTrack!.Id);
    }

    [Fact]
    public async Task Export_keeps_a_playlist_file_that_is_already_there()
    {
        var dest = Directory.CreateDirectory(Path.Combine(_dir, "out")).FullName;
        var mine = Path.Combine(dest, "playlist.m3u8");
        File.WriteAllText(mine, "mine");

        var result = await new ExportService().ExportToFolderAsync([Add("Song", Audio("s.m4a"))], dest);

        Assert.Equal("mine", File.ReadAllText(mine));
        Assert.NotEqual(mine, result.PlaylistPath);
    }

    // In UTC (as on CI) the conversion changes nothing, so this only catches the skip elsewhere.
    [Fact]
    public void An_old_database_gets_its_data_migrations_before_version_11()
    {
        var track = Add("Played");
        var local = new DateTime(2024, 3, 1, 12, 0, 0, DateTimeKind.Unspecified);
        track.LastPlayed = local;
        _db.Update(track);
        using (var raw = new SQLiteConnection(NullWavePaths.DatabasePath))
            raw.Execute("PRAGMA user_version = 9;");

        using var reopened = new DatabaseService();

        using var check = new SQLiteConnection(NullWavePaths.DatabasePath);
        Assert.Equal(DatabaseService.CurrentSchemaVersion, check.ExecuteScalar<int>("PRAGMA user_version;"));
        Assert.Equal(TimeZoneInfo.ConvertTimeToUtc(local, TimeZoneInfo.Local).Ticks,
            reopened.LoadAll().Single(t => t.Id == track.Id).LastPlayed!.Value.Ticks);
    }

    // Removing a track marked the duplicate index as up to date, even when it had never been built or was stale.
    [Fact]
    public void Duplicates_are_still_refused_after_another_track_was_removed()
    {
        Add("Kept");
        var other = Add("Other");
        using var fresh = new LibraryService(_db, null, null, startBackgroundWork: false); // as after a restart

        fresh.Remove(other.Id);

        var kept = fresh.GetAll().Single();
        Assert.True(fresh.IsDuplicate(new Track { Title = kept.Title, Artist = kept.Artist }));
    }

    [Fact]
    public void The_check_for_duplicates_follows_every_change_of_a_song()
    {
        static Track Named(string title, string url) => new() { Title = title, Artist = "Band", Url = url, Source = TrackSource.YouTube };
        var song = Named("First name", "https://example.org/1");
        Assert.True(_library.Add(song));
        song.Album = "Album";
        _library.Update(song); // nothing that tells songs apart
        Assert.False(_library.Add(Named("First name", "https://example.org/2")));
        Assert.False(_library.Add(Named("Other", "https://example.org/1")));

        song.Title = "Second name";
        _library.Update(song);
        Assert.False(_library.Add(Named("Second name", "https://example.org/3")));
        Assert.True(_library.Add(Named("First name", "https://example.org/4")));

        var other = _library.GetAll().Single(t => t.Title == "First name");
        other.Title = "Third name"; // changed, and saved only after another song was
        song.Album = "Album 2";
        _library.Update(song);
        _library.Update(other);
        Assert.False(_library.IsDuplicate(Named("First name", "https://example.org/5")));
        Assert.True(_library.IsDuplicate(Named("Third name", "https://example.org/5")));
        _library.Remove(song.Id);
        Assert.False(_library.IsDuplicate(Named("Second name", "https://example.org/1")));
    }
}
