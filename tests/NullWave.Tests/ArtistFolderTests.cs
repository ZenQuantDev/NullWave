using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

/// <summary>Sorting the downloads into artist folders, and the maintenance tools that must cope with the folders.</summary>
[Collection("Database")]
public sealed class ArtistFolderTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "nw-artistfolders-" + Guid.NewGuid().ToString("N"));
    private readonly DatabaseService _db;
    private readonly PreferencesService _prefs = new();
    private readonly string? _previousDir;
    private readonly LibraryService _library;

    public ArtistFolderTests()
    {
        Directory.CreateDirectory(_root);
        _db = new DatabaseService();
        foreach (var t in _db.LoadAll()) _db.Delete(t.Id);
        _previousDir = _prefs.Current.DownloadDirectory;
        _prefs.Update(p => p.DownloadDirectory = _root);
        _library = new LibraryService(_db, null, _prefs, startBackgroundWork: false);
    }

    public void Dispose()
    {
        _prefs.Update(p => p.DownloadDirectory = _previousDir!);
        try { foreach (var t in _db.LoadAll()) _db.Delete(t.Id); } catch (Exception) { /* one test closes the database */ }
        _library.Dispose();
        _db.Dispose();
        try { Directory.Delete(_root, recursive: true); } catch (IOException) { }
    }

    private Track Song(string artist, string title, string? folder = null, bool marked = true)
    {
        var track = new Track { Title = title, Artist = artist, Source = TrackSource.Local };
        var name = marked ? $"{title} [nw-{track.Id.ToString("N")[..8]}].mp3" : $"{title}.mp3";
        var dir = folder == null ? _root : Path.Combine(_root, folder);
        Directory.CreateDirectory(dir);
        track.FilePath = Path.Combine(dir, name);
        File.WriteAllText(track.FilePath, "audio " + title);
        Assert.True(_library.Add(track));
        return track;
    }

    [Fact]
    public void The_plan_uses_the_main_artist_and_moves_nothing()
    {
        var track = Song("Eminem, Rihanna", "Monster");

        var move = Assert.Single(_library.PlanArtistFolders());

        Assert.Equal(Path.Combine(_root, "Eminem", Path.GetFileName(track.FilePath!)), move.To);
        Assert.True(File.Exists(track.FilePath));
        Assert.False(Directory.Exists(Path.Combine(_root, "Eminem")));
    }

    [Fact]
    public void Applying_moves_the_file_saves_the_new_path_and_a_second_run_does_nothing()
    {
        var track = Song("Eminem", "Stan");
        var from = track.FilePath!;

        var result = _library.ApplyArtistFolders(_library.PlanArtistFolders(), playingPath: null);

        Assert.Equal(new ArtistFolderResult(1, 0, 0), result);
        Assert.False(File.Exists(from));
        Assert.Equal(Path.Combine(_root, "Eminem", Path.GetFileName(from)), track.FilePath);
        Assert.True(File.Exists(track.FilePath));
        Assert.Equal(track.FilePath, _db.LoadAll().Single(t => t.Id == track.Id).FilePath);
        Assert.Empty(_library.PlanArtistFolders());
    }

    [Fact]
    public void Unknown_artists_own_files_and_subfolders_stay_where_they_are()
    {
        Song("Unknown", "No Artist");
        Song("Adele", "My Own Rip", marked: false);      // in a user-picked folder: not NullWave's to move
        Song("Adele", "Chapter One", folder: "Some Mix"); // split mixes keep their album folder

        Assert.Empty(_library.PlanArtistFolders());
    }

    [Fact]
    public void Songs_that_look_mislabelled_are_not_sorted_by_their_song_names()
    {
        Song("Wet Hands", "Volume Alpha");
        Song("Sweden", "Volume Alpha");
        Song("Haggstrom", "Volume Alpha");

        Assert.Empty(_library.PlanArtistFolders());
    }

    [Fact]
    public void Only_the_asked_for_songs_are_planned()
    {
        var wanted = Song("Adele", "Hello");
        Song("Eminem", "Stan");

        Assert.Equal(wanted.Id, Assert.Single(_library.PlanArtistFolders([wanted.Id])).Track.Id);
    }

    [Fact]
    public void An_existing_folder_of_the_same_artist_is_reused()
    {
        Directory.CreateDirectory(Path.Combine(_root, "EMINEM"));
        Song("Eminem", "Stan");

        Assert.Equal(Path.Combine(_root, "EMINEM"), Path.GetDirectoryName(Assert.Single(_library.PlanArtistFolders()).To));
    }

    [Fact]
    public void The_playing_song_is_skipped()
    {
        var track = Song("Eminem", "Stan");
        var from = track.FilePath!;

        var result = _library.ApplyArtistFolders(_library.PlanArtistFolders(), playingPath: from);

        Assert.Equal(new ArtistFolderResult(0, 1, 0), result);
        Assert.True(File.Exists(from));
    }

    [Fact]
    public void A_file_already_in_the_artist_folder_is_never_overwritten()
    {
        var track = Song("Eminem", "Stan");
        var other = Path.Combine(_root, "Eminem", Path.GetFileName(track.FilePath!));
        Directory.CreateDirectory(Path.GetDirectoryName(other)!);
        File.WriteAllText(other, "somebody else");

        _library.ApplyArtistFolders(_library.PlanArtistFolders(), null);

        Assert.Equal("somebody else", File.ReadAllText(other));
        Assert.NotEqual(other, track.FilePath);
        Assert.Equal("audio Stan", File.ReadAllText(track.FilePath!));
    }

    [Fact]
    public void A_song_that_changed_since_the_preview_is_left_alone()
    {
        var track = Song("Eminem", "Stan");
        var plan = _library.PlanArtistFolders();
        var renamed = track.FilePath! + ".renamed.mp3";
        File.Move(track.FilePath!, renamed);
        track.FilePath = renamed;

        Assert.Equal(new ArtistFolderResult(0, 1, 0), _library.ApplyArtistFolders(plan, null));
        Assert.True(File.Exists(renamed));
    }

    [Fact]
    public void A_song_removed_since_the_preview_is_left_alone()
    {
        var track = Song("Eminem", "Stan");
        var plan = _library.PlanArtistFolders();
        _library.Remove(track.Id);

        Assert.Equal(new ArtistFolderResult(0, 1, 0), _library.ApplyArtistFolders(plan, null));
        Assert.True(File.Exists(track.FilePath));
    }

    [Fact]
    public void The_file_goes_back_when_the_new_path_cannot_be_saved()
    {
        var track = Song("Eminem", "Stan");
        var from = track.FilePath!;
        var plan = _library.PlanArtistFolders();
        _db.Dispose();

        var result = _library.ApplyArtistFolders(plan, null);

        Assert.Equal(new ArtistFolderResult(0, 0, 1), result);
        Assert.Equal(from, track.FilePath);
        Assert.True(File.Exists(from));
    }

    [Fact]
    public void A_deleted_artist_folder_counts_as_missing_files_not_as_an_unplugged_drive()
    {
        var track = Song("Eminem", "Stan", folder: "Eminem");
        Directory.Delete(Path.GetDirectoryName(track.FilePath!)!, recursive: true);

        var (_, missing, removed) = _library.RepairPaths(removeDeadEntries: true);

        Assert.Equal(1, missing);
        Assert.Equal(1, removed);
    }

    [Fact]
    public void A_missing_download_folder_still_keeps_the_paths()
    {
        var track = Song("Eminem", "Stan", folder: "Eminem");
        var path = track.FilePath;
        Directory.Delete(_root, recursive: true);

        Assert.Equal(0, _library.RepairPaths(removeDeadEntries: true).removed);
        Assert.Equal(path, track.FilePath);
    }

    [Fact]
    public void An_unplugged_drive_inside_a_picked_music_folder_keeps_the_paths_of_the_users_own_songs()
    {
        var track = Song("Adele", "My Own Rip", folder: Path.Combine("Drive", "Album"), marked: false);
        var path = track.FilePath;
        Directory.Delete(Path.Combine(_root, "Drive"), recursive: true);

        Assert.Equal(0, _library.RepairPaths(removeDeadEntries: true).removed);
        Assert.Equal(path, track.FilePath);
    }

    [Fact]
    public void The_sweep_finds_our_orphans_in_artist_folders_only()
    {
        Song("Eminem", "Stan", folder: "Eminem");
        var ours = Path.Combine(_root, "Eminem", "Lost [nw-12345678].mp3");
        var theirs = Path.Combine(_root, "Eminem", "My Own.mp3");
        File.WriteAllText(ours, "x");
        File.WriteAllText(theirs, "x");

        var (_, orphaned, moved, _) = _library.SweepOrphanedFiles(_root, dryRun: false);

        Assert.Equal((1, 1), (orphaned, moved));
        Assert.False(File.Exists(ours));
        Assert.True(File.Exists(theirs));
        Assert.Equal(0, _library.SweepOrphanedFiles(_root).Orphaned); // _orphans is not swept again
    }
}
