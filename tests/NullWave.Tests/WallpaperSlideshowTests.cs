using NullWave.Services;

namespace NullWave.Tests;

public sealed class WallpaperSlideshowTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "nw-show-" + Guid.NewGuid().ToString("N"));

    public WallpaperSlideshowTests() => Directory.CreateDirectory(_dir);
    public void Dispose() { try { Directory.Delete(_dir, true); } catch (IOException) { } }

    private string File_(string name, int bytes = 4)
    {
        var path = Path.Combine(_dir, name);
        File.WriteAllBytes(path, new byte[bytes]);
        return path;
    }

    [Fact]
    public void Only_image_files_in_this_folder_in_name_order_are_used()
    {
        var b = File_("b.PNG"); var a = File_("a.jpg"); File_("notes.txt"); File_("c.gif");
        Directory.CreateDirectory(Path.Combine(_dir, "sub")); File.WriteAllBytes(Path.Combine(_dir, "sub", "d.png"), [1]);

        Assert.Equal([a, b], WallpaperSlideshow.Images(_dir));
    }

    [Fact]
    public void Empty_and_oversized_files_are_skipped()
    {
        File_("zero.png", 0);
        var ok = File_("ok.png");
        var big = File_("big.png", 1);
        using (var fs = File.OpenWrite(big)) fs.SetLength(WallpaperImport.MaxBytes + 1);

        Assert.Equal([ok], WallpaperSlideshow.Images(_dir));
    }

    [Fact]
    public void Next_walks_the_list_and_wraps_round()
    {
        var a = File_("a.png"); var b = File_("b.png"); var c = File_("c.png");

        Assert.Equal(b, WallpaperSlideshow.Next(_dir, a));
        Assert.Equal(c, WallpaperSlideshow.Next(_dir, b));
        Assert.Equal(a, WallpaperSlideshow.Next(_dir, c));
        Assert.Equal(a, WallpaperSlideshow.Next(_dir, Path.Combine(_dir, "gone.png")));   // the shown file was removed: start again
        Assert.Equal(b, WallpaperSlideshow.Next(_dir, a.ToUpperInvariant()));              // paths compare ignoring case
    }

    [Fact]
    public void A_missing_or_empty_folder_gives_nothing_and_does_not_throw()
    {
        Assert.Empty(WallpaperSlideshow.Images(Path.Combine(_dir, "nope")));
        Assert.Null(WallpaperSlideshow.Next(_dir, null));
        Assert.Empty(WallpaperSlideshow.Images(""));
        Assert.Empty(WallpaperSlideshow.Images(null));
    }

    [Fact]
    public void One_image_stays_the_image()
    {
        var only = File_("only.webp");
        Assert.Equal(only, WallpaperSlideshow.Next(_dir, only));
    }
}
