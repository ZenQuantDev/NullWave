using System;
using SkiaSharp;

namespace NullWave.Helpers;

/// <summary>A part of a picture as fractions of its width and height, so it does not depend on the size.</summary>
public readonly record struct CropRect(double Left, double Top, double Width, double Height)
{
    public static readonly CropRect Full = new(0, 0, 1, 1);

    /// <summary>The largest centred part with the given width/height ratio of a picture of this size.</summary>
    public static CropRect Centred(int width, int height, double ratio)
    {
        var w = Math.Min(1, height * ratio / width);
        var h = Math.Min(1, width / ratio / height);
        return new CropRect((1 - w) / 2, (1 - h) / 2, w, h);
    }

    private const double Smallest = 0.05;

    /// <summary>The crop after dragging a handle. <paramref name="x"/>/<paramref name="y"/> say which: -1 left/top,
    /// 1 right/bottom, 0 neither; both 0 moves the whole crop. <paramref name="ratio"/> keeps Width/Height (fractions).</summary>
    public CropRect Drag(int x, int y, double dx, double dy, double? ratio = null)
    {
        if (x == 0 && y == 0)
            return this with { Left = Math.Clamp(Left + dx, 0, 1 - Width), Top = Math.Clamp(Top + dy, 0, 1 - Height) };

        double left = Left, top = Top, right = Left + Width, bottom = Top + Height;
        if (x < 0) left = Math.Clamp(left + dx, 0, Math.Max(0, right - Smallest));
        if (x > 0) right = Math.Clamp(right + dx, Math.Min(1, left + Smallest), 1);
        if (y < 0) top = Math.Clamp(top + dy, 0, Math.Max(0, bottom - Smallest));
        if (y > 0) bottom = Math.Clamp(bottom + dy, Math.Min(1, top + Smallest), 1);
        if (ratio is not { } shape) return new CropRect(left, top, right - left, bottom - top);

        // The dragged side decides the size; the opposite side (or the middle) stays where it is.
        double w = x != 0 ? right - left : (bottom - top) * shape, h = w / shape;
        double cx = Left + Width / 2, cy = Top + Height / 2;
        var roomW = x < 0 ? Left + Width : x > 0 ? 1 - Left : 2 * Math.Min(cx, 1 - cx);
        var roomH = y < 0 ? Top + Height : y > 0 ? 1 - Top : 2 * Math.Min(cy, 1 - cy);
        var fit = Math.Min(1, Math.Min(roomW / w, roomH / h));
        w *= fit;
        h *= fit;
        return new CropRect(
            x < 0 ? Left + Width - w : x > 0 ? Left : cx - w / 2,
            y < 0 ? Top + Height - h : y > 0 ? Top : cy - h / 2, w, h);
    }
}

/// <summary>
/// What the cover editor does to a picture. The result is always rendered from the untouched source in
/// this order: turn, mirror, straighten, crop, shrink. Crop and straighten refer to what is on screen.
/// </summary>
public sealed record CoverEdit
{
    public const int DefaultMaxSide = 1200, DefaultQuality = 90;

    /// <summary>Quarter turns to the right, 0-3, done before <see cref="Mirrored"/>.</summary>
    public int Turns { get; init; }
    public bool Mirrored { get; init; }
    public double Straighten { get; init; }
    public CropRect Crop { get; init; } = CropRect.Full;
    /// <summary>Longest side of the result; 0 keeps the size. Never enlarges.</summary>
    public int MaxSide { get; init; } = DefaultMaxSide;
    public string Format { get; init; } = ThumbnailEncoder.Jpeg;
    public int Quality { get; init; } = DefaultQuality;

    [System.Text.Json.Serialization.JsonIgnore]
    public string Extension => Format switch { "png" => ".png", ThumbnailEncoder.WebP => ".webp", _ => ".jpg" };

    // A turn on a mirrored picture runs the other way round underneath the mirror.
    public CoverEdit TurnRight() => this with { Turns = (Turns + (Mirrored ? 3 : 1)) % 4, Crop = new(1 - Crop.Top - Crop.Height, Crop.Left, Crop.Height, Crop.Width) };
    /// <summary>A quarter turn to the left; the crop turns with the picture.</summary>
    public CoverEdit TurnLeft() => this with { Turns = (Turns + (Mirrored ? 1 : 3)) % 4, Crop = new(Crop.Top, 1 - Crop.Left - Crop.Width, Crop.Height, Crop.Width) };
    /// <summary>Swaps left and right.</summary>
    public CoverEdit MirrorHorizontal() => this with { Mirrored = !Mirrored, Straighten = -Straighten, Crop = Crop with { Left = 1 - Crop.Left - Crop.Width } };
    /// <summary>Swaps top and bottom: a mirror plus a half turn.</summary>
    public CoverEdit MirrorVertical() => this with { Mirrored = !Mirrored, Turns = (Turns + 2) % 4, Straighten = -Straighten, Crop = Crop with { Top = 1 - Crop.Top - Crop.Height } };

    /// <summary>The picture after turn, mirror and straighten: what the crop is drawn on.</summary>
    public SKBitmap Orient(SKBitmap source)
    {
        var sideways = Turns % 2 != 0;
        int w = sideways ? source.Height : source.Width, h = sideways ? source.Width : source.Height;
        var result = new SKBitmap(w, h);
        using var canvas = new SKCanvas(result);
        canvas.Translate(w / 2f, h / 2f);
        if (Straighten != 0)
        {
            var angle = Math.Abs(Straighten) * Math.PI / 180;
            var zoom = (float)(Math.Cos(angle) + Math.Sin(angle) * Math.Max((double)w / h, (double)h / w));
            canvas.Scale(zoom);
            canvas.RotateDegrees((float)Straighten);
        }
        if (Mirrored) canvas.Scale(-1, 1);
        canvas.RotateDegrees(Turns * 90);
        using var image = SKImage.FromBitmap(source);
        // Smoothing is for tilted pictures only: otherwise it would blur edges that just move.
        var sampling = Straighten != 0 ? new SKSamplingOptions(SKCubicResampler.Mitchell) : new SKSamplingOptions(SKFilterMode.Nearest);
        canvas.DrawImage(image, -source.Width / 2f, -source.Height / 2f, sampling);
        return result;
    }

    /// <summary>Makes the edited picture from the original: turn, crop, then shrink to the size limit.</summary>
    public SKBitmap Render(SKBitmap source)
    {
        using var oriented = Orient(source);
        var area = Pixels(oriented.Width, oriented.Height);
        var scale = MaxSide > 0 ? Math.Min(1.0, (double)MaxSide / Math.Max(area.Width, area.Height)) : 1.0;
        int w = Math.Max(1, (int)Math.Round(area.Width * scale)), h = Math.Max(1, (int)Math.Round(area.Height * scale));
        var result = new SKBitmap(w, h);
        using var canvas = new SKCanvas(result);
        using var image = SKImage.FromBitmap(oriented);
        canvas.DrawImage(image, area, new SKRect(0, 0, w, h), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        return result;
    }

    /// <summary>The crop in whole pixels of a picture of this size.</summary>
    public SKRectI Pixels(int width, int height)
    {
        int left = Math.Clamp((int)Math.Round(Crop.Left * width), 0, width - 1);
        int top = Math.Clamp((int)Math.Round(Crop.Top * height), 0, height - 1);
        int right = Math.Clamp((int)Math.Round((Crop.Left + Crop.Width) * width), left + 1, width);
        int bottom = Math.Clamp((int)Math.Round((Crop.Top + Crop.Height) * height), top + 1, height);
        return new SKRectI(left, top, right, bottom);
    }

    /// <summary>The rendered picture as file bytes in the chosen format. JPEG has no transparency, so it goes on white.</summary>
    public byte[] Encode(SKBitmap rendered)
    {
        var format = Format switch { "png" => SKEncodedImageFormat.Png, ThumbnailEncoder.WebP => SKEncodedImageFormat.Webp, _ => SKEncodedImageFormat.Jpeg };
        using var flat = format == SKEncodedImageFormat.Jpeg && rendered.AlphaType != SKAlphaType.Opaque ? new SKBitmap(rendered.Width, rendered.Height) : null;
        if (flat != null)
        {
            using var canvas = new SKCanvas(flat);
            canvas.Clear(SKColors.White);
            canvas.DrawBitmap(rendered, 0, 0);
        }
        using var data = (flat ?? rendered).Encode(format, Quality);
        return data.ToArray();
    }

    /// <summary>The picture without the flat dark bars around it; <see cref="CropRect.Full"/> when it has none.</summary>
    public static CropRect FindBorders(SKBitmap picture, int tolerance = ThumbnailCropper.FlatTolerance)
    {
        if (picture.Width < 8 || picture.Height < 8) return CropRect.Full;
        var r = ThumbnailCropper.ContentBounds(picture, tolerance);
        return r.Width >= picture.Width && r.Height >= picture.Height
            ? CropRect.Full
            : new CropRect((double)r.Left / picture.Width, (double)r.Top / picture.Height, (double)r.Width / picture.Width, (double)r.Height / picture.Height);
    }
}

/// <summary>Undo and redo. Changes with the same <c>group</c> in a row (one slider drag) count as one step.</summary>
public sealed class EditHistory<T>(T start)
{
    private readonly System.Collections.Generic.Stack<T> _undo = new(), _redo = new();
    private string? _group;

    public T Current { get; private set; } = start;
    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;

    /// <summary>Sets a new value that can be undone. Steps with the same <paramref name="group"/>, such as one slider drag, count as one.</summary>
    public void Change(T next, string? group = null)
    {
        if (Equals(next, Current)) return;
        if (group == null || group != _group) _undo.Push(Current);
        _group = group;
        _redo.Clear();
        Current = next;
    }

    /// <summary>The next change starts a new step even in the same group.</summary>
    public void EndGroup() => _group = null;

    /// <summary>One step back; false when there is none.</summary>
    public bool Undo() => Step(_undo, _redo);
    /// <summary>One step forward again; false when there is none.</summary>
    public bool Redo() => Step(_redo, _undo);

    private bool Step(System.Collections.Generic.Stack<T> from, System.Collections.Generic.Stack<T> to)
    {
        if (from.Count == 0) return false;
        _group = null;
        to.Push(Current);
        Current = from.Pop();
        return true;
    }
}
