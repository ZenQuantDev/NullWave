using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;
using NullWave.Services.Integration;
using Xunit;

namespace NullWave.Tests;

[Collection("Database")]
public sealed class TagImportTests : IDisposable
{
    private readonly DatabaseService _db = new();
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"nw-tags-{Guid.NewGuid():N}");

    public TagImportTests()
    {
        foreach (var t in _db.LoadAll()) _db.Delete(t.Id);
        Directory.CreateDirectory(_dir);
    }

    public void Dispose()
    {
        foreach (var t in _db.LoadAll()) _db.Delete(t.Id);
        _db.Dispose();
        try { Directory.Delete(_dir, true); } catch { }
    }

    [FfmpegFact]
    public async Task Imported_songs_keep_genre_and_year_and_tagged_songs_are_left_alone()
    {
        var song = Path.Combine(_dir, "song.mp3");
        await ProcessRunner.RunAsync("ffmpeg", ["-hide_banner", "-y", "-f", "lavfi", "-i", "sine=duration=1", "-metadata", "title=Song", "-metadata", "artist=Band", "-metadata", "genre=Hip Hop", "-metadata", "date=2004", song]);
        var library = new LibraryService(_db, new MetadataService(new ConfigService(new NullWave.Services.Security.KeyStoreService(Path.Combine(_dir, "keys.enc"))), new MetadataLookup(() => null)), new PreferencesService(), startBackgroundWork: false);

        library.ImportFolder(_dir);
        var track = library.GetAll().Single();
        Assert.Equal(["hip-hop", "2004"], track.Tags);

        var bare = new Track { Title = "Bare", Artist = "Band" };
        Assert.Equal(1, library.SetMissingTags([(track, ["other"]), (bare, ["rock"])]));
        Assert.Equal("hip-hop", track.Tags[0]);
        Assert.Equal(["rock"], bare.Tags);
    }
}
