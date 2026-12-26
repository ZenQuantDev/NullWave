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
public sealed class SongFileSwapTests : IDisposable
{
    private const string NewUrl = "https://www.youtube.com/watch?v=bbbbbbbbbbb";
    private readonly string _dir = Directory.CreateTempSubdirectory("nw-swap-").FullName, _temp = Directory.CreateTempSubdirectory("nw-swap-new-").FullName;
    private readonly DatabaseService _db = new();
    private readonly LibraryService _library;
    private readonly List<string> _recycled = [];
    private readonly SongFileSwap _swap;

    public SongFileSwapTests()
    {
        foreach (var track in _db.LoadAll()) _db.Delete(track.Id);
        _library = new LibraryService(_db, null, null, startBackgroundWork: false);
        _swap = new SongFileSwap(_library) { Recycle = file => { _recycled.Add(Path.GetFileName(file)); File.Delete(file); return true; } };
    }

    public void Dispose()
    {
        _swap.Dispose();
        _library.Dispose();
        foreach (var track in _db.LoadAll()) _db.Delete(track.Id);
        _db.Dispose();
        foreach (var dir in new[] { _dir, _temp }) try { Directory.Delete(dir, true); } catch { }
    }

    private static async Task<string> Sound(string file, int seconds)
    {
        var made = await ProcessRunner.RunAsync("ffmpeg", ["-v", "error", "-y", "-f", "lavfi", "-i", $"sine=frequency=440:duration={seconds}", file], timeout: TimeSpan.FromSeconds(60));
        Assert.True(made.ExitCode == 0, made.StandardError);
        return file;
    }

    private async Task<Track> Song(string name = "Band - Song.mp3")
    {
        var track = new Track
        {
            Title = "Song", Artist = "Band", Album = "Album", Url = "https://www.youtube.com/watch?v=aaaaaaaaaaa", Source = TrackSource.YouTube, FilePath = await Sound(Path.Combine(_dir, name), 6),
            Duration = TimeSpan.FromSeconds(6), PlayCount = 7, IsFavorite = true, Tags = ["own"], AlbumArtPath = "cover.jpg",
            ContentHash = "old key", Fingerprint = "old print", SourceHash = "old hash",
        };
        Assert.True(_library.Add(track));
        return track;
    }

    private string[] Files() => Directory.GetFiles(_dir).Select(f => Path.GetFileName(f)).Order(StringComparer.Ordinal).ToArray();

    [Theory]
    [InlineData("new.mp3", "Band - Song.mp3")]
    [InlineData("new.m4a", "Band - Song.m4a")]
    public async Task A_swap_keeps_the_song(string made, string expected)
    {
        var song = await Song();
        var id = song.Id;
        var undo = await _swap.SwapAsync(song, await Sound(Path.Combine(_temp, made), 3), NewUrl);

        Assert.NotNull(undo);
        Assert.Equal((id, "Song", "Band", "Album", 7, true, "cover.jpg"), (song.Id, song.Title, song.Artist, song.Album, song.PlayCount, song.IsFavorite, song.AlbumArtPath));
        Assert.Equal(["own"], song.Tags);
        Assert.Equal((Path.Combine(_dir, expected), NewUrl), (song.FilePath, song.Url));
        Assert.InRange(song.Duration.TotalSeconds, 2.9, 3.2);
        Assert.Equal((null, null, null), (song.ContentHash, song.Fingerprint, song.SourceHash));
        Assert.Equal([expected, "~old-Band - Song.mp3.bak"], Files()); // no ending of a song, so nothing takes it for a new one
        using (var tags = TagLib.File.Create(song.FilePath))
            Assert.Equal(("Song", "Band", "Album"), (tags.Tag.Title, tags.Tag.FirstPerformer, tags.Tag.Album));

        _swap.Finish(undo);
        Assert.Equal([expected], Files());
        Assert.Equal(["~old-Band - Song.mp3.bak"], _recycled);
        Assert.False(await _swap.UndoAsync(undo));
    }

    [Theory]
    [InlineData("new.mp3")]
    [InlineData("new.m4a")]
    public async Task Undo_brings_the_old_file_back(string made)
    {
        var song = await Song();
        var before = File.ReadAllBytes(song.FilePath!);
        var undo = await _swap.SwapAsync(song, await Sound(Path.Combine(_temp, made), 3), NewUrl);
        Assert.True(await _swap.UndoAsync(undo!));
        Assert.Equal((Path.Combine(_dir, "Band - Song.mp3"), "https://www.youtube.com/watch?v=aaaaaaaaaaa", 6.0, "old key", "old hash"),
            (song.FilePath, song.Url, song.Duration.TotalSeconds, song.ContentHash, song.SourceHash));
        Assert.Equal(["Band - Song.mp3"], Files());
        Assert.Equal(before, File.ReadAllBytes(song.FilePath!));
    }

    [Fact]
    public async Task A_failure_keeps_the_old_file()
    {
        var song = await Song();
        var text = Path.Combine(_temp, "no-music.mp3");
        File.WriteAllText(text, "not music");
        Assert.Null(await _swap.SwapAsync(song, text, NewUrl));

        // The song is open somewhere (Windows then refuses to rename it).
        if (OperatingSystem.IsWindows())
            using (File.Open(song.FilePath!, FileMode.Open, FileAccess.Read, FileShare.Read))
                Assert.Null(await _swap.SwapAsync(song, await Sound(Path.Combine(_temp, "new.mp3"), 3), NewUrl));

        Assert.Equal(["Band - Song.mp3"], Files());
        Assert.Equal((Path.Combine(_dir, "Band - Song.mp3"), "https://www.youtube.com/watch?v=aaaaaaaaaaa", 6.0, "old key", "old print"),
            (song.FilePath, song.Url, song.Duration.TotalSeconds, song.ContentHash, song.Fingerprint));
        Assert.Empty(_recycled);
    }

    [Fact]
    public async Task A_link_of_another_song_is_not_taken()
    {
        var song = await Song();
        Assert.True(_library.Add(new Track { Title = "Other", Artist = "Someone", Url = NewUrl }));
        Assert.Null(await _swap.SwapAsync(song, await Sound(Path.Combine(_temp, "new.mp3"), 3), NewUrl));
        Assert.Equal(["Band - Song.mp3"], Files());
    }

    [Fact]
    public async Task A_song_removed_meanwhile_does_not_come_back()
    {
        var song = await Song();
        var undo = await _swap.SwapAsync(song, await Sound(Path.Combine(_temp, "new.mp3"), 3), NewUrl);
        _library.Remove(song.Id);
        Assert.False(await _swap.UndoAsync(undo!));
        Assert.DoesNotContain(_library.GetAll(), t => t.Id == song.Id);
    }

    [Fact]
    public async Task A_crash_in_the_middle_of_a_swap_or_an_undo_does_not_cost_the_song()
    {
        var (swapped, undone) = (await Song(), new Track { Title = "Undone", Artist = "Band", FilePath = Path.Combine(_dir, "Undone.m4a") });
        File.WriteAllText(undone.FilePath!, "new");
        Assert.True(_library.Add(undone));
        File.Move(swapped.FilePath!, Path.Combine(_dir, "~old-Band - Song.mp3.bak")); // moved aside, the new one was not there yet
        File.Move(undone.FilePath!, Path.Combine(_dir, "~new-Undone.m4a.part")); // an undo had moved the new one aside
        File.WriteAllText(Path.Combine(_dir, "~old-Undone.mp3.bak"), "old");
        File.WriteAllText(Path.Combine(_dir, "~old-notes.txt.bak"), "somebody else's file");
        File.WriteAllText(Path.Combine(_dir, "~new-1.part"), "half");

        _swap.CleanUp(_temp); // the songs are not in the download folder
        Assert.Equal(["Band - Song.mp3", "Undone.m4a", "~old-notes.txt.bak"], Files());
        Assert.Equal(["~old-Undone.mp3.bak"], _recycled);
    }

    [Fact]
    public async Task A_library_that_could_not_be_read_does_not_cost_the_song()
    {
        var song = await Song();
        File.Move(song.FilePath!, Path.Combine(_dir, "~old-Band - Song.mp3.bak")); // a crash in the middle of a swap
        File.WriteAllText(Path.Combine(_dir, "~new-Other.m4a.part"), "the only copy");
        using var other = new SQLite.SQLiteConnection(_db.DbPath);
        other.Execute("ALTER TABLE Tracks RENAME TO Unreadable");
        LibraryService empty;
        try { empty = new LibraryService(_db, null, null, startBackgroundWork: false); }
        finally { other.Execute("ALTER TABLE Unreadable RENAME TO Tracks"); }
        using (empty)
        using (var swap = new SongFileSwap(empty) { Recycle = file => { _recycled.Add(file); File.Delete(file); return true; } })
            swap.CleanUp(_dir);
        Assert.Empty(_recycled);
        Assert.Equal(["~new-Other.m4a.part", "~old-Band - Song.mp3.bak"], Files());
    }

    [Fact]
    public async Task Tags_that_cannot_be_written_stop_the_swap()
    {
        if (!OperatingSystem.IsWindows()) return; // elsewhere an open file can be written
        var song = await Song();
        var made = await Sound(Path.Combine(_temp, "new.mp3"), 3);
        using (File.Open(made, FileMode.Open, FileAccess.Read, FileShare.Read)) Assert.Null(await _swap.SwapAsync(song, made, NewUrl));
        Assert.Equal(["Band - Song.mp3"], Files());

        var player = File.Open(made, FileMode.Open, FileAccess.Read, FileShare.Read); // lets go a moment after the stop
        var swap = _swap.SwapAsync(song, made, NewUrl);
        await Task.Delay(400);
        player.Dispose();
        Assert.NotNull(await swap);
        using var tags = TagLib.File.Create(song.FilePath!);
        Assert.Equal("Album", tags.Tag.Album);
    }

    [Fact]
    public async Task Closing_and_the_next_start_clear_old_files_away()
    {
        var song = await Song();
        await _swap.SwapAsync(song, await Sound(Path.Combine(_temp, "new.mp3"), 3), NewUrl);
        _swap.Dispose();
        Assert.Equal(["Band - Song.mp3"], Files());

        File.WriteAllText(Path.Combine(_dir, "~old-Left.mp3.bak"), "after a crash");
        File.WriteAllText(Path.Combine(_dir, "~new-1.part"), "half");
        _swap.CleanUp(_dir);
        _swap.CleanUp(Path.Combine(_dir, "nowhere"));
        Assert.Equal(["Band - Song.mp3"], Files());
        Assert.Equal(["~old-Band - Song.mp3.bak", "~old-Left.mp3.bak"], _recycled);
    }
}
