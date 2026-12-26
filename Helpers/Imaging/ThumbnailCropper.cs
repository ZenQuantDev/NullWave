using System;
using System.IO;
using Serilog;
using SkiaSharp;

namespace NullWave.Helpers;

/// <summary>
/// Normalizes thumbnails. Trims baked-in letterbox/pillarbox bars (black, maroon,
/// dark-grey - any flat dark band) but PRESERVES source aspect ratio: UI controls
/// crop visually via UniformToFill where they want to, and the detail view mats.
/// The legacy square center-crop was REMOVED: it destroyed side pixels on 16:9
/// sources ("zoomed/cut" covers). Aspect-preserving trim + UI-side cropping is
/// the only supported normalization now.
/// </summary>
public static class ThumbnailCropper
{
    private const int SampleStep = 4;        // scan every Nth pixel for speed
    internal const int FlatTolerance = 14;    // max per-channel deviation inside a bar band
    private const int EdgeLines = 3;         // blurred lines looked for beside a bar
    private const int DimLuma = 40;
    private const double FlatRatio = 0.985;  // sampled pixels that must be uniform
    private const int MaxBarLuma = 140;      // bars are dark; protects white/light-bg art

    /// <summary>Trims letterbox/pillarbox bars in place, keeping the original aspect. Returns true if rewritten.
    /// With <paramref name="onlyToSquare"/> the file is left alone unless what remains is square.</summary>
    public static bool TrimLetterboxInPlace(string path, bool onlyToSquare = false)
    {
        try
        {
            // A cover the user picked or edited is shown as they left it.
            if (!File.Exists(path) || NullWavePaths.IsUserArt(path)) return false;

            using var src = ImageLoad.Upright(path, SKColors.White);
            if (src == null || src.Width < 8 || src.Height < 8) return false;

            var content = SquareIfNearly(ContentBounds(src));
            if (content.Width >= src.Width && content.Height >= src.Height) return false; // nothing to trim
            if (onlyToSquare && content.Width != content.Height) return false;

            using var cropped = new SKBitmap(content.Width, content.Height);
            using (var canvas = new SKCanvas(cropped))
            {
                canvas.DrawBitmap(src,
                    new SKRect(content.Left, content.Top, content.Right, content.Bottom),
                    new SKRect(0, 0, content.Width, content.Height));
            }

            var tmp = path + ".crop.tmp";
            using (var data = cropped.Encode(SKEncodedImageFormat.Jpeg, 90))
            using (var fs = File.Create(tmp))
            {
                data.SaveTo(fs);
            }
            File.Move(tmp, path, overwrite: true);
            return true;
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[ThumbnailCropper] Failed to trim {Path}", path);
            try { if (File.Exists(path + ".crop.tmp")) File.Delete(path + ".crop.tmp"); } catch { }
            return false;
        }
    }

    // A square cover inside a video frame keeps a few uneven dark lines that no bar test accepts. Wide art is far from square.
    private static SKRectI SquareIfNearly(SKRectI r)
    {
        int side = Math.Min(r.Width, r.Height);
        if (Math.Max(r.Width, r.Height) - side > side / 50) return r;
        int left = r.Left + (r.Width - side) / 2, top = r.Top + (r.Height - side) / 2;
        return new SKRectI(left, top, left + side, top + side);
    }

    /// <summary>The part of the picture without the plain bars around it.</summary>
    internal static SKRectI ContentBounds(SKBitmap bmp, int tolerance = FlatTolerance)
    {
        int top = 0, bottom = bmp.Height - 1;
        while (top < bottom && IsBarRow(bmp, top, tolerance)) top++;
        while (bottom > top && IsBarRow(bmp, bottom, tolerance)) bottom--;

        int left = 0, right = bmp.Width - 1;
        while (left < right && IsBarColumn(bmp, left, top, bottom, tolerance)) left++;
        while (right > left && IsBarColumn(bmp, right, top, bottom, tolerance)) right--;

        // Where a bar meets the picture, video compression leaves a dark, uneven line. Only a few, and only
        // beside bars that were accepted: further in, a dark band belongs to the artwork.
        var sides = (left > 0 || right < bmp.Width - 1) && right - left + 1 >= bmp.Width * 0.50;
        if (sides)
        {
            for (var i = 0; i < EdgeLines && left < right && IsDim(bmp, left, left, top, bottom); i++) left++;
            for (var i = 0; i < EdgeLines && right > left && IsDim(bmp, right, right, top, bottom); i++) right--;
        }
        if (sides || top > 0 || bottom < bmp.Height - 1)
        {
            for (var i = 0; i < EdgeLines && top < bottom && IsDim(bmp, left, right, top, top); i++) top++;
            for (var i = 0; i < EdgeLines && bottom > top && IsDim(bmp, left, right, bottom, bottom); i++) bottom--;
        }

        int h = bottom - top + 1;
        int w = right - left + 1;

        // Per-axis safety: genuinely dark artwork must not be mistaken for bars.
        // Accept a trim only if at least half of that axis remains.
        if (h < bmp.Height * 0.50) { top = 0; bottom = bmp.Height - 1; }
        if (w < bmp.Width  * 0.50) { left = 0; right = bmp.Width - 1; }

        return new SKRectI(left, top, right + 1, bottom + 1);
    }

    private static bool IsBarRow(SKBitmap bmp, int y, int tolerance)
    {
        var refPix = bmp.GetPixel(0, y);
        int matched = 0, sampled = 0;
        for (int x = 0; x < bmp.Width; x += SampleStep)
        {
            var p = bmp.GetPixel(x, y);
            if (sampled == 0) refPix = p;
            sampled++;
            if (Math.Abs(p.Red - refPix.Red) <= tolerance &&
                Math.Abs(p.Green - refPix.Green) <= tolerance &&
                Math.Abs(p.Blue - refPix.Blue) <= tolerance) matched++;
        }
        if (sampled == 0 || matched / (double)sampled < FlatRatio) return false;
        return Luma(refPix) <= MaxBarLuma;
    }

    private static bool IsBarColumn(SKBitmap bmp, int x, int top, int bottom, int tolerance)
    {
        // From the middle: a dark edge line along the frame's top would otherwise stand for the whole column.
        var refPix = bmp.GetPixel(x, (top + bottom) / 2);
        int matched = 0, sampled = 0;
        for (int y = top; y <= bottom; y += SampleStep)
        {
            var p = bmp.GetPixel(x, y);
            sampled++;
            if (Math.Abs(p.Red - refPix.Red) <= tolerance &&
                Math.Abs(p.Green - refPix.Green) <= tolerance &&
                Math.Abs(p.Blue - refPix.Blue) <= tolerance) matched++;
        }
        if (sampled == 0 || matched / (double)sampled < FlatRatio) return false;
        return Luma(refPix) <= MaxBarLuma;
    }

    /// <summary>Nearly every sampled pixel of this strip is dark.</summary>
    private static bool IsDim(SKBitmap bmp, int left, int right, int top, int bottom)
    {
        int dark = 0, sampled = 0;
        for (int y = top; y <= bottom; y += SampleStep)
            for (int x = left; x <= right; x += SampleStep)
            {
                sampled++;
                if (Luma(bmp.GetPixel(x, y)) <= DimLuma) dark++;
            }
        return sampled > 0 && dark / (double)sampled >= FlatRatio;
    }

    private static int Luma(SKColor c) => (c.Red * 299 + c.Green * 587 + c.Blue * 114) / 1000;
}