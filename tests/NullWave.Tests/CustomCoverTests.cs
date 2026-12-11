using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;
using SkiaSharp;
using Xunit;

namespace NullWave.Tests;

[Collection("Database")]
public sealed class CustomCoverTests : IDisposable
{
    private readonly DatabaseService _db = new();
    private readonly LibraryService _library;
    private readonly string _work = Path.Combine(Path.GetTempPath(), $"nw-covers-{Guid.NewGuid():N}");

    public CustomCoverTests()
    {
        foreach (var t in _db.LoadAll()) _db.Delete(t.Id);
        Directory.CreateDirectory(_work);
        Directory.CreateDirectory(NullWavePaths.ArtCacheDir);
        _library = new LibraryService(_db, null, new PreferencesService(), startBackgroundWork: false); // not disposed: it closes _db
    }

    public void Dispose()
    {
        foreach (var t in _db.LoadAll()) _db.Delete(t.Id);
        _db.Dispose();
        try { Directory.Delete(_work, true); } catch { }
    }

    private string Png(int width, int height, SKColor color)
    {
        var path = Path.Combine(_work, $"{Guid.NewGuid():N}.png");
        using var bmp = new SKBitmap(width, height);
        bmp.Erase(color);
        using var data = bmp.Encode(SKEncodedImageFormat.Png, 100);
        File.WriteAllBytes(path, data.ToArray());
        return path;
    }

    private Track AddTrackWithAutoArt(string name)
    {
        var audio = Path.Combine(_work, $"{name}.m4a");
        File.WriteAllText(audio, "audio");
        var auto = Path.Combine(NullWavePaths.ArtCacheDir, $"yt_{Guid.NewGuid():N}.jpg");
        File.Copy(Png(10, 10, SKColors.Red), auto);
        var t = new Track { Title = name, Artist = "A", FilePath = audio, Source = TrackSource.YouTube };
        _library.Add(t);
        t.AlbumArtPath = auto;
        return t;
    }

    [Theory]
    [InlineData(300, 300)]
    [InlineData(-1, 0)]
    public async Task A_downloaded_file_gets_the_chosen_cover_and_the_library_keeps_the_full_one(int size, int widthInFile)
    {
        var wav = Path.Combine(_work, "download.wav");
        WriteSilentWav(wav);
        Assert.True(MetadataService.EmbedCover(wav, LibraryService.EncodeCoverJpeg(Png(800, 800, SKColors.Red))));
        using var prefs = new PreferencesService();
        prefs.Update(p => { p.EmbeddedCoverSize = size; p.TagWriteMode = TagWriteMode.Always; });
        var library = new LibraryService(_db, new MetadataService(
            new ConfigService(new NullWave.Services.Security.KeyStoreService(Path.Combine(_work, "keys.enc"))),
            new NullWave.Services.Integration.MetadataLookup(() => null)), prefs, startBackgroundWork: false);
        var track = new Track { Title = "d", Artist = "A", FilePath = wav };

        await library.ApplyEmbeddedCoverSettingAsync(track);

        using (var file = TagLib.File.Create(wav))
        {
            var picture = file.Tag.Pictures.FirstOrDefault()?.Data.Data;
            Assert.Equal(widthInFile, picture == null ? 0 : SKBitmap.Decode(picture).Width);
        }
        using var kept = SKBitmap.Decode(track.AlbumArtPath);
        Assert.Equal(800, kept.Width);
        prefs.Update(p => { p.EmbeddedCoverSize = 0; p.TagWriteMode = TagWriteMode.DownloadsOnly; });
        File.Delete(track.AlbumArtPath!);
    }

    [Fact]
    public void Clear_thumbnails_keeps_playlist_covers_and_the_imported_wallpaper()
    {
        var track = AddTrackWithAutoArt("cached");
        var cached = track.AlbumArtPath!;
        var playlistCover = Path.Combine(NullWavePaths.ArtCacheDir, $"pl_{Guid.NewGuid():N}_1.png");
        var wallpaper = Path.Combine(NullWavePaths.ArtCacheDir, $"wallpaper-{Guid.NewGuid():N}.jpg");
        File.WriteAllText(playlistCover, "x");
        File.WriteAllText(wallpaper, "x");

        _library.ClearAllArt();

        Assert.False(File.Exists(cached));
        Assert.True(File.Exists(playlistCover));
        Assert.True(File.Exists(wallpaper));
        File.Delete(playlistCover);
        File.Delete(wallpaper);
    }

    [Fact]
    public void Custom_cover_survives_clear_thumbnails_and_reset_brings_the_automatic_one_back()
    {
        var a = AddTrackWithAutoArt("one");
        var b = AddTrackWithAutoArt("two");
        var autoBytes = File.ReadAllBytes(a.AlbumArtPath!);

        Assert.Equal(2, _library.SetCustomArt(new[] { a, b }, Png(50, 50, SKColors.Blue)));
        Assert.All(new[] { a, b }, t =>
        {
            Assert.True(NullWavePaths.IsCustomArt(t.AlbumArtPath));
            Assert.True(File.Exists(t.AlbumArtPath));
        });
        var custom = a.AlbumArtPath!;

        _library.ClearAllArt();
        Assert.Equal(custom, a.AlbumArtPath);
        Assert.True(File.Exists(custom));

        Assert.Equal(2, _library.ResetArt(new[] { a, b }));
        Assert.False(File.Exists(custom));
        Assert.False(NullWavePaths.IsUserArt(a.AlbumArtPath));
        Assert.Equal(autoBytes, File.ReadAllBytes(a.AlbumArtPath!));
        Assert.Equal(0, _library.ResetArt(new[] { a })); // nothing custom left
    }

    [Fact]
    public void Large_images_are_stored_as_jpeg_at_most_1200px_wide()
    {
        var jpeg = LibraryService.EncodeCoverJpeg(Png(3000, 1500, SKColors.Green));
        using var decoded = SKBitmap.Decode(jpeg);
        Assert.Equal(LibraryService.MaxCoverWidth, decoded.Width);
        Assert.Equal(600, decoded.Height);
        Assert.Equal(0xFF, jpeg[0]); // JPEG magic
    }

    [Fact]
    public void A_file_that_is_not_an_image_is_refused_and_the_track_keeps_its_cover()
    {
        var t = AddTrackWithAutoArt("three");
        var before = t.AlbumArtPath;
        var notImage = Path.Combine(_work, "notes.png");
        File.WriteAllText(notImage, "not an image");

        Assert.Throws<InvalidDataException>(() => _library.SetCustomArt(new[] { t }, notImage));
        Assert.Equal(before, t.AlbumArtPath);
    }

    [Fact]
    public void Cover_is_embedded_in_and_removed_from_the_audio_file()
    {
        var wav = Path.Combine(_work, "tone.wav");
        WriteSilentWav(wav);
        var jpeg = LibraryService.EncodeCoverJpeg(Png(20, 20, SKColors.Yellow));

        Assert.True(MetadataService.EmbedCover(wav, jpeg));
        using (var f = TagLib.File.Create(wav))
            Assert.Equal(jpeg, f.Tag.Pictures.Single().Data.Data);

        Assert.True(MetadataService.EmbedCover(wav, null));
        using (var f = TagLib.File.Create(wav))
            Assert.Empty(f.Tag.Pictures);
    }

    private static void WriteSilentWav(string path)
    {
        const int rate = 8000, samples = 800;
        using var w = new BinaryWriter(File.Create(path));
        w.Write("RIFF"u8); w.Write(36 + samples * 2); w.Write("WAVE"u8);
        w.Write("fmt "u8); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
        w.Write("data"u8); w.Write(samples * 2); w.Write(new byte[samples * 2]);
    }

    [Fact]
    public void Startup_sweep_deletes_only_cover_files_nothing_uses()
    {
        var kept = AddTrackWithAutoArt("Kept");
        _library.SetCustomArt(new[] { kept }, Png(20, 20, SKColors.Blue));
        var keptOrig = Directory.EnumerateFiles(NullWavePaths.ArtCacheDir, $"orig_{kept.Id:N}.*").Single();
        var gone = Guid.NewGuid();
        var strayCustom = Path.Combine(NullWavePaths.ArtCacheDir, $"custom_{gone:N}_1.jpg");
        var strayOrig = Path.Combine(NullWavePaths.ArtCacheDir, $"orig_{gone:N}.jpg");
        var unrelated = Path.Combine(NullWavePaths.ArtCacheDir, $"yt_{gone:N}.jpg");
        foreach (var f in new[] { strayCustom, strayOrig, unrelated }) File.WriteAllText(f, "x");

        _library.SweepUnusedUserArt();

        Assert.False(File.Exists(strayCustom));
        Assert.False(File.Exists(strayOrig));
        Assert.True(File.Exists(unrelated)); // automatic art is not this sweep's business
        Assert.True(File.Exists(kept.AlbumArtPath));
        Assert.True(File.Exists(keptOrig));
        File.Delete(unrelated);
    }
}
