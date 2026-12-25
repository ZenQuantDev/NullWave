using System;
using System.IO;
using NullWave.Models;
using NullWave.Services;
using NullWave.ViewModels;
using Xunit;

namespace NullWave.Tests;

[Collection("Database")]
public sealed class ImportCopyTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "nw-import-copy-" + Guid.NewGuid().ToString("N"));
    private readonly string _dest;
    private readonly DatabaseService _db;
    private readonly LibraryService _library;

    public ImportCopyTests()
    {
        _dest = Path.Combine(_root, "library");
        Directory.CreateDirectory(_dest);
        _db = new DatabaseService();
        foreach (var track in _db.LoadAll()) _db.Delete(track.Id);
        _library = new LibraryService(_db, null, null, startBackgroundWork: false);
    }

    public void Dispose()
    {
        _library.Dispose();
        foreach (var track in _db.LoadAll()) _db.Delete(track.Id);
        _db.Dispose();
        try { Directory.Delete(_root, recursive: true); } catch { }
    }

    private string Source(string name)
    {
        var path = Path.Combine(_root, name);
        File.WriteAllText(path, "audio");
        return path;
    }

    private MetadataService Metadata() => new(
        new ConfigService(new NullWave.Services.Security.KeyStoreService(Path.Combine(_root, "keys.enc"))),
        new NullWave.Services.Integration.MetadataLookup(() => null));

    private static Track Song(string path) =>
        new() { Title = "Same Song", Artist = "Same Artist", FilePath = path, Source = TrackSource.Local };

    [Fact]
    public async Task Files_that_differ_only_in_capital_letters_are_two_on_Linux()
    {
        if (OperatingSystem.IsWindows()) return; // there it is one file
        string[] both = [Source("Song.mp3"), Source("song.mp3")];
        using var prefs = new PreferencesService(Path.Combine(_root, "prefs.json"));
        prefs.Update(p => p.ImportMode = "Keep");

        var result = await new ImportViewModel(_library, Metadata(), prefs).ImportDroppedPathsAsync(both);

        Assert.Equal(2, result.Added + result.Skipped + result.Failed); // each one was looked at
    }

    [Fact]
    public async Task Dropping_one_song_that_is_already_there_says_so()
    {
        ToastService.Instance.ResetForTests();
        using var prefs = new PreferencesService(Path.Combine(_root, "prefs.json"));
        prefs.Update(p => p.ImportMode = "Keep");
        var import = new ImportViewModel(_library, Metadata(), prefs);
        string[] song = [Source("Artist - Song.mp3")];

        Assert.Equal(1, (await import.ImportDroppedPathsAsync(song)).Added);
        Assert.Empty(ToastService.Instance.ActiveToasts);
        Assert.Equal(1, (await import.ImportDroppedPathsAsync(song)).Skipped);

        Assert.Equal(LocalizationService.Instance["Files_AlreadyInLibrary"], Assert.Single(ToastService.Instance.ActiveToasts).Message);
        ToastService.Instance.ResetForTests();
    }

    [Fact]
    public void A_playlist_file_finds_the_song_with_the_same_capital_letters()
    {
        if (OperatingSystem.IsWindows()) return;
        var first = new Track { Title = "One", Artist = "A", FilePath = Source("Song.mp3"), Source = TrackSource.Local };
        var second = new Track { Title = "Two", Artist = "B", FilePath = Source("song.mp3"), Source = TrackSource.Local };
        Assert.True(_library.Add(first) && _library.Add(second));
        var list = Path.Combine(_root, "list.m3u");
        File.WriteAllLines(list, ["song.mp3", "Song.mp3", "SONG.mp3"]);

        var found = new M3uImporter(_library).Preview(list).Matches.Select(m => m.MatchedTrack?.Title).ToList();

        Assert.Equal("Two", found[0]);
        Assert.Equal("One", found[1]);
        Assert.NotNull(found[2]); // a list written on Windows may spell it differently
    }

    [Fact]
    public void Copied_import_lands_in_the_library_folder()
    {
        var track = Song(Source("a.mp3"));

        Assert.True(ImportViewModel.CopyAndAdd(_library, track, track.FilePath!, _dest));

        Assert.StartsWith(_dest, track.FilePath);
        Assert.True(File.Exists(track.FilePath));
    }

    [Fact]
    public void A_name_as_long_as_Linux_allows_can_be_copied()
    {
        var track = Song(Source("a.mp3"));
        track.Title = new string('夜', 90);
        Assert.True(ImportViewModel.CopyAndAdd(_library, track, track.FilePath!, _dest));
    }

    [Fact]
    public void Refused_add_deletes_the_fresh_copy()
    {
        // Two imports of the same song raced past the duplicate check; the first one won.
        var first = Song(Source("a.mp3"));
        Assert.True(ImportViewModel.CopyAndAdd(_library, first, first.FilePath!, _dest));

        var secondSource = Source("b.mp3");
        var second = Song(secondSource);
        Assert.False(ImportViewModel.CopyAndAdd(_library, second, secondSource, _dest));

        Assert.Single(Directory.GetFiles(_dest));   // only the first copy
        Assert.True(File.Exists(secondSource));      // the user's original is never touched
    }

    [Theory]
    [InlineData("book.m4b", MediaType.Audiobook)]
    [InlineData("song.mp3", MediaType.Music)]
    public async Task Folder_import_recognises_an_audiobook(string name, MediaType expected)
    {
        using var prefs = new PreferencesService();

        var result = await new ImportViewModel(_library, Metadata(), prefs).ImportFilesAsync([Source(name)], forceKeepInPlace: true);

        Assert.Equal(1, result.Added);
        Assert.Equal(expected, Assert.Single(_library.GetAll()).MediaType);
    }
}
