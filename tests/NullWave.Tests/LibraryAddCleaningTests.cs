using System;
using System.IO;
using System.Linq;
using NullWave.Models;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

[Collection("Database")]
public sealed class LibraryAddCleaningTests : IDisposable
{
    private readonly string _file = Path.Combine(Path.GetTempPath(), $"nw-add-clean-{Guid.NewGuid():N}.m4a");
    private readonly DatabaseService _db = new();

    public LibraryAddCleaningTests()
    {
        foreach (var t in _db.LoadAll()) _db.Delete(t.Id);
        File.WriteAllText(_file, "audio");
    }

    public void Dispose()
    {
        foreach (var t in _db.LoadAll()) _db.Delete(t.Id);
        _db.Dispose();
        try { File.Delete(_file); } catch { }
    }

    [Fact]
    public void Adding_a_downloaded_track_does_not_re_split_its_title()
    {
        var prefs = new PreferencesService();
        Assert.True(prefs.Current.AutoCleanMetadata);
        var library = new LibraryService(_db, null, prefs, startBackgroundWork: false); // not disposed: it closes _db

        // What the downloader hands over after resolving "C418 - Haggstrom - Minecraft Volume Alpha" by SMORT.
        var track = new Track { Title = "Haggstrom - Minecraft Volume Alpha", Artist = "C418", FilePath = _file, Source = TrackSource.YouTube };
        Assert.True(library.Add(track));

        Assert.Equal("C418", track.Artist);
        Assert.Equal("Haggstrom - Minecraft Volume Alpha", track.Title);
    }

    [Fact]
    public void Force_clean_moves_a_shared_album_tail_into_the_album_field()
    {
        var library = new LibraryService(_db, null, new PreferencesService(), startBackgroundWork: false);
        var songs = new[] { "Haggstrom", "Wet Hands", "Sweden" };
        var files = songs.Select(n => Path.Combine(Path.GetTempPath(), $"nw-album-{Guid.NewGuid():N}.m4a")).ToArray();
        try
        {
            for (int i = 0; i < songs.Length; i++)
            {
                File.WriteAllText(files[i], "audio");
                library.Add(new Track { Title = $"{songs[i]} - Minecraft Volume Alpha", Artist = "C418", FilePath = files[i], Source = TrackSource.YouTube });
            }

            Assert.Equal(3, library.ForceCleanTitles());

            var cleaned = library.GetAll().OrderBy(t => t.Title).ToList();
            Assert.Equal(new[] { "Haggstrom", "Sweden", "Wet Hands" }, cleaned.Select(t => t.Title));
            Assert.All(cleaned, t => { Assert.Equal("C418", t.Artist); Assert.Equal("Minecraft Volume Alpha", t.Album); });
            Assert.Equal(0, library.ForceCleanTitles()); // nothing left to do on a second run
        }
        finally { foreach (var f in files) try { File.Delete(f); } catch { } }
    }
}
