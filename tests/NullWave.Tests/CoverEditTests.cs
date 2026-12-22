using System;
using System.IO;
using NullWave.Helpers;
using SkiaSharp;
using Xunit;

namespace NullWave.Tests;

public class CoverEditTests
{
    // 80x40: red left half, blue right half.
    private static SKBitmap TwoColours()
    {
        var bmp = new SKBitmap(80, 40);
        using var canvas = new SKCanvas(bmp);
        canvas.Clear(SKColors.Red);
        using var paint = new SKPaint { Color = SKColors.Blue };
        canvas.DrawRect(new SKRect(40, 0, 80, 40), paint);
        return bmp;
    }

    private static bool IsRed(SKColor c) => c.Red > 200 && c.Blue < 60;
    private static bool IsBlue(SKColor c) => c.Blue > 200 && c.Red < 60;

    [Fact]
    public void Nothing_edited_gives_the_same_picture()
    {
        using var source = TwoColours();
        using var result = new CoverEdit().Render(source);

        Assert.Equal((80, 40), (result.Width, result.Height));
        Assert.True(IsRed(result.GetPixel(10, 20)));
    }

    [Fact]
    public void Turning_right_puts_the_left_side_on_top()
    {
        using var source = TwoColours();
        using var result = new CoverEdit().TurnRight().Render(source);

        Assert.Equal((40, 80), (result.Width, result.Height));
        Assert.True(IsRed(result.GetPixel(20, 10)));
        Assert.True(IsBlue(result.GetPixel(20, 70)));
    }

    [Fact]
    public void Mirroring_after_a_turn_works_on_what_is_on_screen()
    {
        using var source = TwoColours();
        // Turned right: red on top. Upside down: blue on top. Turned right again: blue on the right.
        using var result = new CoverEdit().TurnRight().MirrorVertical().TurnRight().Render(source);

        Assert.Equal((80, 40), (result.Width, result.Height));
        Assert.True(IsBlue(result.GetPixel(70, 20)));
        using var mirrored = new CoverEdit().MirrorHorizontal().Render(source);
        Assert.True(IsBlue(mirrored.GetPixel(10, 20)));
    }

    [Fact]
    public void The_crop_stays_on_the_same_part_of_the_picture_when_turned_or_mirrored()
    {
        var edit = new CoverEdit { Crop = new CropRect(0, 0, 0.5, 1) }; // the red half
        using var source = TwoColours();
        foreach (var changed in new[] { edit.TurnRight(), edit.TurnLeft(), edit.MirrorHorizontal(), edit.MirrorVertical() })
        {
            using var result = changed.Render(source);
            Assert.True(IsRed(result.GetPixel(result.Width / 2, result.Height / 2)));
            Assert.Equal(1600, result.Width * result.Height);
        }
    }

    [Theory]
    [InlineData(10)]
    [InlineData(-15)]
    public void Straightening_leaves_no_empty_corners(double degrees)
    {
        using var source = new SKBitmap(200, 120);
        source.Erase(SKColors.Red);

        using var result = new CoverEdit { Straighten = degrees }.Render(source);

        Assert.Equal((200, 120), (result.Width, result.Height));
        foreach (var (x, y) in new[] { (0, 0), (199, 0), (0, 119), (199, 119) })
            Assert.True(IsRed(result.GetPixel(x, y)), $"corner {x},{y} is {result.GetPixel(x, y)}");
    }

    [Fact]
    public void Borders_are_found_and_a_plain_picture_has_none()
    {
        using var framed = new SKBitmap(640, 480);
        using (var canvas = new SKCanvas(framed))
        {
            canvas.Clear(SKColors.Black);
            using var paint = new SKPaint { Color = SKColors.SkyBlue };
            canvas.DrawRect(new SKRect(140, 60, 500, 420), paint);
        }

        var crop = CoverEdit.FindBorders(framed);
        using var result = new CoverEdit { Crop = crop }.Render(framed);

        Assert.Equal((360, 360), (result.Width, result.Height));
        using var plain = TwoColours();
        Assert.Equal(CropRect.Full, CoverEdit.FindBorders(plain));
    }

    [Fact]
    public void A_blurred_edge_row_between_the_frame_and_the_picture_is_trimmed_too()
    {
        using var framed = new SKBitmap(640, 480);
        using (var canvas = new SKCanvas(framed))
        {
            canvas.Clear(SKColors.Black);
            using var paint = new SKPaint { Color = SKColors.SkyBlue };
            canvas.DrawRect(new SKRect(140, 60, 500, 420), paint);
            paint.Color = new SKColor(0, 10, 27); // what video compression leaves between black and blue
            canvas.DrawRect(new SKRect(140, 59, 500, 60), paint);
            canvas.DrawRect(new SKRect(140, 420, 500, 421), paint);
        }

        using var result = new CoverEdit { Crop = CoverEdit.FindBorders(framed) }.Render(framed);

        Assert.Equal((360, 360), (result.Width, result.Height));
    }

    [Fact]
    public void Uneven_dark_columns_beside_the_side_bars_are_trimmed_too()
    {
        using var framed = new SKBitmap(640, 480);
        using (var canvas = new SKCanvas(framed))
        {
            canvas.Clear(SKColors.Black);
            using var paint = new SKPaint { Color = SKColors.SkyBlue };
            canvas.DrawRect(new SKRect(140, 60, 500, 420), paint);
            // Half black, half a picture that changes from top to bottom: dark but not one colour.
            for (var y = 60; y < 420; y++)
            {
                paint.Color = new SKColor((byte)(y % 24), (byte)(y % 20), (byte)(10 + y % 30));
                canvas.DrawRect(new SKRect(139, y, 140, y + 1), paint);
                canvas.DrawRect(new SKRect(500, y, 501, y + 1), paint);
            }
        }

        using var result = new CoverEdit { Crop = CoverEdit.FindBorders(framed) }.Render(framed);

        Assert.Equal((360, 360), (result.Width, result.Height));
    }

    [Fact]
    public void The_long_side_is_limited_and_never_enlarged()
    {
        using var source = TwoColours();
        using var small = new CoverEdit { MaxSide = 20 }.Render(source);
        using var same = new CoverEdit { MaxSide = 600 }.Render(source);

        Assert.Equal((20, 10), (small.Width, small.Height));
        Assert.Equal((80, 40), (same.Width, same.Height));
    }

    [Theory]
    [InlineData("jpeg", ".jpg", SKEncodedImageFormat.Jpeg)]
    [InlineData("png", ".png", SKEncodedImageFormat.Png)]
    [InlineData("webp", ".webp", SKEncodedImageFormat.Webp)]
    public void The_chosen_format_is_written(string format, string extension, SKEncodedImageFormat expected)
    {
        var edit = new CoverEdit { Format = format };
        using var source = TwoColours();

        var bytes = edit.Encode(source);

        using var data = SKData.CreateCopy(bytes);
        using var codec = SKCodec.Create(data);
        Assert.Equal(expected, codec!.EncodedFormat);
        Assert.Equal(extension, edit.Extension);
    }

    [Theory]
    [InlineData(1, 0, 0.25, 0.5)]    // square out of a wide picture: centred, full height
    [InlineData(2, 0, 0, 1)]         // already that shape
    public void A_fixed_shape_is_the_largest_centred_one(double ratio, int top, double left, double width)
    {
        var crop = CropRect.Centred(80, 40, ratio);

        Assert.Equal((left, (double)top, width, 1.0), (crop.Left, crop.Top, crop.Width, crop.Height));
    }

    private static (double, double, double, double) Round(CropRect r) =>
        (Math.Round(r.Left, 3), Math.Round(r.Top, 3), Math.Round(r.Width, 3), Math.Round(r.Height, 3));

    [Fact]
    public void Dragging_moves_and_resizes_the_crop_without_leaving_the_picture()
    {
        var crop = new CropRect(0.2, 0.2, 0.5, 0.5);

        Assert.Equal((0.5, 0.0, 0.5, 0.5), Round(crop.Drag(0, 0, 0.9, -0.9)));      // move, stopped by the edges
        Assert.Equal((0.2, 0.2, 0.8, 0.5), Round(crop.Drag(1, 0, 0.9, 0.4)));       // right edge: width only
        Assert.Equal((0.0, 0.3, 0.7, 0.4), Round(crop.Drag(-1, -1, -0.5, 0.1)));    // top left corner
        Assert.Equal((0.65, 0.2, 0.05, 0.5), Round(crop.Drag(-1, 0, 0.9, 0)));      // never thinner than a sliver
    }

    [Theory]
    [InlineData(1, 1, 0.9, 0.0)]
    [InlineData(1, 0, 0.9, 0.0)]
    [InlineData(0, -1, 0.0, -0.9)]
    [InlineData(-1, -1, -0.1, -0.6)]
    public void A_fixed_shape_keeps_its_shape_and_stays_inside(int x, int y, double dx, double dy)
    {
        var result = new CropRect(0.3, 0.3, 0.3, 0.3).Drag(x, y, dx, dy, ratio: 1);

        Assert.Equal(result.Width, result.Height, 3);
        Assert.InRange(result.Left, 0, 1);
        Assert.InRange(result.Top, 0, 1);
        Assert.InRange(result.Left + result.Width, 0, 1.0001);
        Assert.InRange(result.Top + result.Height, 0, 1.0001);
    }

    [Fact]
    public void Undo_and_redo_walk_the_changes_and_a_slider_drag_counts_once()
    {
        var history = new EditHistory<int>(0);
        history.Change(1);
        history.Change(2, "slider");
        history.Change(3, "slider");

        Assert.Equal(3, history.Current);
        Assert.True(history.Undo());
        Assert.Equal(1, history.Current);
        Assert.True(history.Redo());
        Assert.Equal(3, history.Current);
        history.Undo();
        history.Change(7);
        Assert.False(history.CanRedo);
        history.Undo();
        history.Undo();
        Assert.Equal(0, history.Current);
        Assert.False(history.Undo());
    }
}
