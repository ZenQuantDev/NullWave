using Avalonia;
using NullWave.Helpers;
using Xunit;
using static NullWave.Helpers.NowPlayingShape;

namespace NullWave.Tests;

public class NowPlayingLayoutTests
{
    [Theory]
    [InlineData(1920, 1080, true, Wide)]
    [InlineData(1920, 1080, false, CoverOnly)]
    [InlineData(1080, 1920, true, Tall)]  // an upright screen
    [InlineData(1080, 1920, false, CoverOnly)]
    [InlineData(899, 700, true, Tall)]    // too narrow for two halves
    [InlineData(900, 700, true, Wide)]
    public void The_shape_follows_the_window_and_the_lyrics(double width, double height, bool lyrics, NowPlayingShape expected) =>
        Assert.Equal(expected, NowPlayingLayout.Shape(new Size(width, height), lyrics));

    [Fact]
    public void A_small_cover_grows_to_twice_its_own_pixels_at_most()
    {
        var small = new Size(480, 360);
        Assert.Equal(new Size(960, 720), NowPlayingLayout.Cover(small, new Size(3840, 2160), Wide, 1));
        Assert.Equal(new Size(480, 360), NowPlayingLayout.Cover(small, new Size(1920, 1080), Wide, 2)); // the same screen at 200 %
    }

    [Theory]
    [InlineData(1920, 1080, Wide, 648)]       // 60 % of the height
    [InlineData(1920, 1080, CoverOnly, 648)]
    [InlineData(1280, 720, Wide, 400)]        // room for the title and the controls comes first
    [InlineData(1080, 1920, Tall, 768)]       // 40 %, so that the lyrics fit below
    [InlineData(1000, 1080, Wide, 428)]       // half of the width without the margins
    public void A_large_cover_fits_its_part_of_the_window(double width, double height, NowPlayingShape shape, double side) =>
        Assert.Equal(new Size(side, side), NowPlayingLayout.Cover(new Size(3000, 3000), new Size(width, height), shape, 1));

    [Fact]
    public void A_wide_cover_keeps_its_form_and_no_cover_leaves_a_square()
    {
        Assert.Equal(new Size(888, 499.5), NowPlayingLayout.Cover(new Size(1920, 1080), new Size(1920, 1080), Wide, 1));
        Assert.Equal(new Size(648, 648), NowPlayingLayout.Cover(null, new Size(1920, 1080), Wide, 1));
    }

    [Fact]
    public void A_tiny_window_still_gives_a_size()
    {
        var size = NowPlayingLayout.Cover(new Size(500, 500), new Size(60, 100), Tall, 1);
        Assert.True(size.Width > 0 && size.Height > 0);
    }
}
