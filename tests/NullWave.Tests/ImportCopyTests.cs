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

    private static Track Song(string path) =>
        new() { Title = "Same Song", Artist = "Same Artist", FilePath = path, Source = TrackSource.Local };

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
        var metadata = new MetadataService(
            new ConfigService(new NullWave.Services.Security.KeyStoreService(Path.Combine(_root, "keys.enc"))),
            new NullWave.Services.Integration.MetadataLookup(() => null));

        var result = await new ImportViewModel(_library, metadata, prefs).ImportFilesAsync([Source(name)], forceKeepInPlace: true);

        Assert.Equal(1, result.Added);
        Assert.Equal(expected, Assert.Single(_library.GetAll()).MediaType);
    }
}
