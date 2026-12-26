using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;
using NullWave.Services.Metadata;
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

    [Fact]
    public void Saved_covers_that_are_nearly_square_are_made_square_once()
    {
        var near = AddTrackWithAutoArt("near");
        var wide = AddTrackWithAutoArt("wide");
        var mine = AddTrackWithAutoArt("mine");
        File.Copy(Png(726, 720, SKColors.SkyBlue), near.AlbumArtPath!, overwrite: true);
        File.Copy(Png(1280, 720, SKColors.SkyBlue), wide.AlbumArtPath!, overwrite: true);
        var picked = Path.Combine(NullWavePaths.ArtCacheDir, $"custom_{Guid.NewGuid():N}_1.png");
        File.Copy(Png(726, 720, SKColors.SkyBlue), picked);
        mine.AlbumArtPath = picked;
        _library.Update(mine);
        File.WriteAllText(ThumbSidecar.SidecarPath(near.AlbumArtPath!), "old");

        Assert.Equal(1, _library.SquareSavedCovers());

        Assert.Equal((720, 720), Size(near.AlbumArtPath!));
        Assert.Equal((1280, 720), Size(wide.AlbumArtPath!));
        Assert.Equal((726, 720), Size(picked));
        Assert.False(File.Exists(ThumbSidecar.SidecarPath(near.AlbumArtPath!)));
        Assert.Equal(0, _library.SquareSavedCovers());
    }

    // Embedded art of a song saved before the border trim: a square cover in the middle of a 16:9 frame.
    // A frame around anything else stays: wide art with dark sides is not to be cut.
    [Theory]
    [InlineData(720, 720, 720)]
    [InlineData(960, 1280, 720)]
    public void A_square_cover_inside_a_wide_frame_loses_the_frame(int inside, int width, int height)
    {
        var track = AddTrackWithAutoArt("framed");
        using (var bmp = new SKBitmap(1280, 720))
        {
            using (var canvas = new SKCanvas(bmp))
            {
                canvas.Clear(SKColors.Black);
                canvas.DrawRect((1280 - inside) / 2, 0, inside, 720, new SKPaint { Color = SKColors.SkyBlue });
            }
            using var data = bmp.Encode(SKEncodedImageFormat.Jpeg, 90);
            File.WriteAllBytes(track.AlbumArtPath!, data.ToArray());
        }

        _library.SquareSavedCovers();

        Assert.Equal((width, height), Size(track.AlbumArtPath!));
    }

    // A video thumbnail with coloured sides and a black line along its top and bottom edge.
    [Fact]
    public void A_coloured_frame_with_a_black_edge_line_is_still_removed()
    {
        var track = AddTrackWithAutoArt("coloured");
        using (var bmp = new SKBitmap(480, 273))
        {
            using (var canvas = new SKCanvas(bmp))
            {
                canvas.Clear(new SKColor(89, 23, 33));
                canvas.DrawRect(105, 0, 270, 273, new SKPaint { Color = SKColors.SkyBlue });
                canvas.DrawRect(0, 0, 480, 1, new SKPaint { Color = SKColors.Black });
                canvas.DrawRect(0, 271, 480, 2, new SKPaint { Color = SKColors.Black });
                // Compression darkens the frame beside the black line.
                canvas.DrawRect(0, 1, 105, 1, new SKPaint { Color = new SKColor(40, 8, 12) });
                canvas.DrawRect(375, 1, 105, 1, new SKPaint { Color = new SKColor(40, 8, 12) });
            }
            using var data = bmp.Encode(SKEncodedImageFormat.Png, 100);
            File.WriteAllBytes(track.AlbumArtPath!, data.ToArray());
        }

        _library.SquareSavedCovers();

        Assert.Equal((270, 270), Size(track.AlbumArtPath!));
    }

    // At every start only new files are read; decoding every wide cover each time cost seconds.
    [Fact]
    public void A_cover_is_looked_at_again_only_when_it_is_newer_than_the_last_look()
    {
        var mark = Path.Combine(NullWavePaths.DataDir, "covers-squared");
        File.Delete(mark);
        var track = AddTrackWithAutoArt("near");
        void Untrimmed() => File.Copy(Png(726, 720, SKColors.SkyBlue), track.AlbumArtPath!, overwrite: true);
        Untrimmed();
        Assert.Equal(1, _library.SquareNewCovers());

        Untrimmed();
        File.SetLastWriteTimeUtc(mark, DateTime.UtcNow.AddHours(1));
        Assert.Equal(0, _library.SquareNewCovers());

        File.SetLastWriteTimeUtc(mark, DateTime.UtcNow.AddHours(-1));
        Assert.Equal(1, _library.SquareNewCovers());
        File.Delete(mark);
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

    /// <summary>A black 640x480 frame around a square picture, as in a YouTube thumbnail of a square cover.</summary>
    private string Framed()
    {
        var path = Path.Combine(_work, $"{Guid.NewGuid():N}.jpg");
        using var bmp = new SKBitmap(640, 480);
        using (var canvas = new SKCanvas(bmp))
        {
            canvas.Clear(SKColors.Black);
            using var paint = new SKPaint { Color = SKColors.SkyBlue };
            canvas.DrawRect(new SKRect(140, 60, 500, 420), paint);
        }
        using var data = bmp.Encode(SKEncodedImageFormat.Jpeg, 90);
        File.WriteAllBytes(path, data.ToArray());
        return path;
    }

    private static (int, int) Size(string path)
    {
        using var bmp = SKBitmap.Decode(path);
        return (bmp.Width, bmp.Height);
    }

    [Fact]
    public void Automatic_trimming_never_rewrites_a_picked_cover()
    {
        var picked = Path.Combine(NullWavePaths.ArtCacheDir, $"custom_{Guid.NewGuid():N}_1.jpg");
        File.Copy(Framed(), picked);

        Assert.False(ThumbnailCropper.TrimLetterboxInPlace(picked));
        Assert.Equal((640, 480), Size(picked));
        File.Delete(picked);
    }

    [Fact]
    public void Changing_or_resetting_a_shared_cover_keeps_the_file_for_the_other_song()
    {
        var song = AddTrackWithAutoArt("source");
        var autoBytes = File.ReadAllBytes(song.AlbumArtPath!);
        _library.SetCustomArt(new[] { song }, Png(30, 30, SKColors.Blue));
        var shared = song.AlbumArtPath!;
        var parts = new[] { "part 1", "part 2" }.Select(name => { var t = AddTrackWithAutoArt(name); t.AlbumArtPath = shared; return t; }).ToArray();

        _library.SetCustomArt(new[] { parts[0] }, Png(30, 30, SKColors.Green));
        Assert.True(File.Exists(shared));

        // A part has no original of its own: it gets the source's, and the source keeps it too.
        _library.ResetArt(new[] { parts[1] });
        Assert.True(File.Exists(shared));
        Assert.Equal(autoBytes, File.ReadAllBytes(parts[1].AlbumArtPath!));
        _library.SweepUnusedUserArt();
        _library.ResetArt(new[] { song });
        Assert.False(File.Exists(shared));
        Assert.Equal(autoBytes, File.ReadAllBytes(song.AlbumArtPath!));

        // The part with its own cover can still go back too.
        _library.ResetArt(new[] { parts[0] });
        Assert.Equal(autoBytes, File.ReadAllBytes(parts[0].AlbumArtPath!));
    }

    [Fact]
    public void A_sideways_photo_is_stored_upright()
    {
        var jpeg = Path.Combine(_work, "photo.jpg");
        using (var bmp = new SKBitmap(40, 20))
        {
            bmp.Erase(SKColors.Red);
            using var data = bmp.Encode(SKEncodedImageFormat.Jpeg, 90);
            var bytes = data.ToArray();
            // EXIF block saying "rotate 90 degrees to show".
            byte[] exif = [0xFF, 0xE1, 0, 34, (byte)'E', (byte)'x', (byte)'i', (byte)'f', 0, 0,
                (byte)'I', (byte)'I', 42, 0, 8, 0, 0, 0, 1, 0, 0x12, 1, 3, 0, 1, 0, 0, 0, 6, 0, 0, 0, 0, 0, 0, 0];
            File.WriteAllBytes(jpeg, [.. bytes[..2], .. exif, .. bytes[2..]]);
        }

        using var stored = SKBitmap.Decode(LibraryService.EncodeCoverJpeg(jpeg));

        Assert.Equal((20, 40), (stored.Width, stored.Height));
    }

    [Fact]
    public void Transparent_areas_become_white_not_black()
    {
        using var stored = SKBitmap.Decode(LibraryService.EncodeCoverJpeg(Png(20, 20, SKColors.Transparent)));

        Assert.True(stored.GetPixel(10, 10).Red > 240);
    }

    [Theory]
    [InlineData(true, 360, 360)]   // framed thumbnail: trimmed
    [InlineData(false, 300, 300)]  // square cover with a dark margin of its own: left alone
    public async Task A_cover_read_from_a_file_loses_its_frame_only_when_it_is_not_square(bool framed, int width, int height)
    {
        var picture = Framed();
        if (!framed)
        {
            using var bmp = new SKBitmap(300, 300);
            using (var canvas = new SKCanvas(bmp))
            {
                canvas.Clear(SKColors.Black);
                using var paint = new SKPaint { Color = SKColors.SkyBlue };
                canvas.DrawRect(new SKRect(30, 30, 270, 270), paint);
            }
            using var data = bmp.Encode(SKEncodedImageFormat.Jpeg, 90);
            File.WriteAllBytes(picture, data.ToArray());
        }
        var wav = Path.Combine(_work, $"{Guid.NewGuid():N}.wav");
        WriteSilentWav(wav);
        Assert.True(MetadataService.EmbedCover(wav, File.ReadAllBytes(picture)));
        var metadata = new MetadataService(
            new ConfigService(new NullWave.Services.Security.KeyStoreService(Path.Combine(_work, "keys.enc"))),
            new NullWave.Services.Integration.MetadataLookup(() => null));

        var art = await metadata.ExtractAlbumArtAsync(wav);

        Assert.Equal((width, height), Size(art!));
        File.Delete(art!);
    }

    private string[] Kept(Track t) => Directory.GetFiles(NullWavePaths.ArtCacheDir, $"*_{t.Id:N}*")
        .Select(Path.GetFileName).Where(n => n!.StartsWith("src_") || n.StartsWith("edit_")).Select(n => n!).ToArray();

    [Fact]
    public void An_edit_is_always_made_from_the_untouched_picture()
    {
        var t = AddTrackWithAutoArt("edited");
        File.Copy(Framed(), t.AlbumArtPath!, overwrite: true);
        var untouched = File.ReadAllBytes(t.AlbumArtPath!);

        _library.SaveCoverEdit(t, new CoverEdit { Crop = new CropRect(0, 0, 0.5, 0.5) });
        var first = t.AlbumArtPath!;
        Assert.True(NullWavePaths.IsCustomArt(first));
        Assert.Equal((320, 240), Size(first));

        var (source, edit) = _library.LoadCoverEdit(t);
        Assert.Equal(untouched, File.ReadAllBytes(source!));
        Assert.Equal(0.5, edit.Crop.Width);

        _library.SaveCoverEdit(t, edit with { Crop = CropRect.Full, Format = "png" });
        Assert.Equal((640, 480), Size(t.AlbumArtPath!)); // back to the whole picture, not the quarter
        Assert.EndsWith(".png", t.AlbumArtPath);
        Assert.False(File.Exists(first));

        _library.ClearAllArt();
        _library.SweepUnusedUserArt();
        Assert.Equal(2, Kept(t).Length);

        _library.ResetArt(new[] { t });
        Assert.Equal(untouched, File.ReadAllBytes(t.AlbumArtPath!));
        Assert.Empty(Kept(t));
    }

    [Fact]
    public void Picking_another_picture_after_an_edit_starts_a_new_one()
    {
        var t = AddTrackWithAutoArt("repicked");
        _library.SaveCoverEdit(t, new CoverEdit { Turns = 1 });

        _library.SetCustomArt(new[] { t }, Png(60, 30, SKColors.Blue));
        var (source, edit) = _library.LoadCoverEdit(t);

        Assert.Equal(t.AlbumArtPath, source);
        Assert.Equal(new CoverEdit(), edit);
        _library.ResetArt(new[] { t });
    }

    [Fact]
    public void Remove_borders_trims_framed_covers_and_leaves_plain_ones()
    {
        var framed = AddTrackWithAutoArt("framed");
        File.Copy(Framed(), framed.AlbumArtPath!, overwrite: true);
        var plain = AddTrackWithAutoArt("plain");
        var plainArt = plain.AlbumArtPath;

        Assert.Equal(1, _library.RemoveCoverBorders(new[] { framed, plain }));

        Assert.Equal((360, 360), Size(framed.AlbumArtPath!));
        Assert.Equal(plainArt, plain.AlbumArtPath);
        Assert.Equal(0, _library.RemoveCoverBorders(new[] { framed })); // nothing left to remove
        _library.ResetArt(new[] { framed });
        Assert.Equal((640, 480), Size(framed.AlbumArtPath!));
    }

    [Fact]
    public void Converted_covers_keep_their_crop_and_a_second_run_changes_nothing()
    {
        var t = AddTrackWithAutoArt("converted");
        File.Copy(Framed(), t.AlbumArtPath!, overwrite: true);
        _library.SaveCoverEdit(t, new CoverEdit { Crop = new CropRect(0, 0, 0.5, 0.5) });

        Assert.Equal(1, _library.ConvertCovers([t], "webp", 160, 90));
        Assert.EndsWith(".webp", t.AlbumArtPath);
        Assert.Equal((160, 120), Size(t.AlbumArtPath!));
        Assert.Equal(0, _library.ConvertCovers([t], "webp", 160, 90));

        _library.ResetArt([t]);
        Assert.Equal((640, 480), Size(t.AlbumArtPath!));
    }

    [Fact]
    public void A_reset_cover_is_on_disk_before_anything_is_told_about_it()
    {
        var t = AddTrackWithAutoArt("announced");
        _library.SetCustomArt(new[] { t }, Png(20, 20, SKColors.Blue));
        var missing = new System.Collections.Generic.List<string>();
        t.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(Track.AlbumArtPath) && t.AlbumArtPath is { } p && !File.Exists(p)) missing.Add(p);
        };

        _library.ResetArt(new[] { t });

        Assert.Empty(missing);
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
