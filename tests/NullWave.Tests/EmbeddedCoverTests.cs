using NullWave.Services;
using SkiaSharp;
using Xunit;

namespace NullWave.Tests;

public class EmbeddedCoverTests
{
    [Fact]
    public void The_picture_for_the_file_follows_the_setting()
    {
        using var bitmap = new SKBitmap(800, 400);
        using var data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        var picture = data.ToArray();

        Assert.Null(LibraryService.FitCover(picture, -1));
        Assert.Same(picture, LibraryService.FitCover(picture, 0));
        Assert.Same(picture, LibraryService.FitCover(picture, 1200)); // never enlarged
        using var small = SKBitmap.Decode(LibraryService.FitCover(picture, 600)!);
        Assert.Equal((600, 300), (small.Width, small.Height));
    }
}
