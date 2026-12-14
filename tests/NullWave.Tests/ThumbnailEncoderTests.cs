using NullWave.Helpers;
using SkiaSharp;
using Xunit;

namespace NullWave.Tests;

public class ThumbnailEncoderTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"nw-thumb-{Guid.NewGuid():N}");

    public ThumbnailEncoderTests() => Directory.CreateDirectory(_dir);
    public void Dispose() { try { Directory.Delete(_dir, true); } catch { } }

    private string Make(string name, int w, int h, SKEncodedImageFormat format)
    {
        var path = Path.Combine(_dir, name);
        using var bmp = new SKBitmap(w, h);
        bmp.Erase(SKColors.Teal);
        using var data = bmp.Encode(format, 90);
        File.WriteAllBytes(path, data.ToArray());
        return path;
    }

    [Fact]
    public void Large_cover_is_shrunk_to_the_chosen_long_side_keeping_its_shape()
    {
        var path = Make("a.jpg", 1600, 800, SKEncodedImageFormat.Jpeg);

        Assert.True(ThumbnailEncoder.Apply(path, 640));

        using var after = SKBitmap.Decode(path);
        Assert.Equal((640, 320), (after.Width, after.Height));
    }

    [Fact]
    public void Small_cover_is_never_enlarged_and_is_left_untouched()
    {
        var path = Make("b.jpg", 300, 300, SKEncodedImageFormat.Jpeg);
        var before = File.ReadAllBytes(path);

        Assert.False(ThumbnailEncoder.Apply(path, 640));
        Assert.Equal(before, File.ReadAllBytes(path));
    }

    [Fact]
    public void A_webp_name_gets_webp_content_and_original_keeps_the_source_extension()
    {
        var path = Make("c.webp", 100, 100, SKEncodedImageFormat.Png); // PNG bytes under a .webp name

        Assert.True(ThumbnailEncoder.Apply(path, 0));

        using var codec = SKCodec.Create(path);
        Assert.Equal(SKEncodedImageFormat.Webp, codec.EncodedFormat);
        Assert.Equal(".webp", ThumbnailEncoder.Extension("webp", ".png"));
        Assert.Equal(".png", ThumbnailEncoder.Extension("original", ".png"));
        Assert.Equal(".jpg", ThumbnailEncoder.Extension("jpeg", ".png"));
    }
}
