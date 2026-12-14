using Avalonia;
using Avalonia.Media;
using NullWave.Views.Controls;

namespace NullWave.Tests;

public class FocalImageTests
{
    private static readonly Size View = new(1000, 500);
    private static readonly Size Wide = new(2000, 500);   // twice as wide as the view: cropped left and right
    private static readonly Size Tall = new(500, 500);    // scaled to 1000x1000: cropped top and bottom

    [Fact]
    public void Centred_focus_cuts_the_same_from_both_sides()
    {
        var r = FocalImage.Destination(View, Tall, Stretch.UniformToFill, 0.5, 0.5);
        Assert.Equal(new Rect(0, -250, 1000, 1000), r);
    }

    [Fact]
    public void Focus_at_the_top_keeps_the_top_and_at_the_bottom_keeps_the_bottom()
    {
        Assert.Equal(0, FocalImage.Destination(View, Tall, Stretch.UniformToFill, 0.5, 0).Y);                 // top edge of the picture at the top of the view
        Assert.Equal(-500, FocalImage.Destination(View, Tall, Stretch.UniformToFill, 0.5, 1).Y);              // bottom edge of the picture at the bottom
        Assert.Equal(0, FocalImage.Destination(View, Wide, Stretch.UniformToFill, 0, 0.5).X);
        Assert.Equal(-1000, FocalImage.Destination(View, Wide, Stretch.UniformToFill, 1, 0.5).X);
    }

    [Fact]
    public void The_picture_always_covers_the_view_whatever_the_focus()
    {
        foreach (var fx in new[] { 0.0, 0.3, 1.0 })
            foreach (var fy in new[] { 0.0, 0.7, 1.0 })
            {
                var r = FocalImage.Destination(View, new Size(800, 1200), Stretch.UniformToFill, fx, fy);
                Assert.True(r.X <= 0 && r.Y <= 0 && r.Right >= View.Width - 1e-9 && r.Bottom >= View.Height - 1e-9, $"{fx},{fy}: {r}");
            }
    }

    [Fact]
    public void Out_of_range_or_missing_focus_is_kept_inside_the_picture()
    {
        Assert.Equal(FocalImage.Destination(View, Tall, Stretch.UniformToFill, 0.5, 1), FocalImage.Destination(View, Tall, Stretch.UniformToFill, 0.5, 7));
        Assert.Equal(FocalImage.Destination(View, Tall, Stretch.UniformToFill, 0.5, 0.5), FocalImage.Destination(View, Tall, Stretch.UniformToFill, 0.5, double.NaN));
    }

    [Fact]
    public void Fit_and_Stretch_ignore_the_focus()
    {
        Assert.Equal(new Rect(250, 0, 500, 500), FocalImage.Destination(View, Tall, Stretch.Uniform, 0, 0));
        Assert.Equal(new Rect(0, 0, 1000, 500), FocalImage.Destination(View, Tall, Stretch.Fill, 1, 1));
    }

    [Fact]
    public void An_empty_view_or_image_draws_nothing()
    {
        Assert.Equal(default, FocalImage.Destination(new Size(0, 100), Tall, Stretch.UniformToFill, 0.5, 0.5));
        Assert.Equal(default, FocalImage.Destination(View, new Size(0, 0), Stretch.UniformToFill, 0.5, 0.5));
    }
}
