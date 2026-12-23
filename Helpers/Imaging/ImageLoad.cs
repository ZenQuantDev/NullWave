using System;
using System.IO;
using SkiaSharp;

namespace NullWave.Helpers;

/// <summary>Reads pictures the way they are meant to be shown: camera rotation applied and, on request,
/// see-through areas filled (JPEG has no transparency and would turn them black).</summary>
public static class ImageLoad
{
    /// <summary>Loads a picture the right way up; null when the file is missing or not a picture.</summary>
    public static SKBitmap? Upright(string path, SKColor? background = null) =>
        File.Exists(path) ? Upright(File.ReadAllBytes(path), background) : null;

    /// <summary>Decodes a picture and turns it the way the camera marked it; null when it is not a picture.</summary>
    public static SKBitmap? Upright(byte[] bytes, SKColor? background = null)
    {
        using var data = SKData.CreateCopy(bytes);
        using var codec = SKCodec.Create(data);
        if (codec == null) return null;
        var origin = codec.EncodedOrigin;
        var decoded = SKBitmap.Decode(bytes);
        if (decoded == null) return null;

        var flatten = background != null && decoded.AlphaType != SKAlphaType.Opaque;
        if (origin == SKEncodedOrigin.TopLeft && !flatten) return decoded;

        using (decoded)
        {
            var sideways = origin >= SKEncodedOrigin.LeftTop;
            int w = sideways ? decoded.Height : decoded.Width, h = sideways ? decoded.Width : decoded.Height;
            var result = new SKBitmap(w, h);
            using var canvas = new SKCanvas(result);
            canvas.Clear(background ?? SKColors.Transparent);
            // Matrix from stored pixels to the upright picture, one per EXIF orientation.
            var m = origin switch
            {
                SKEncodedOrigin.TopRight    => new SKMatrix(-1, 0, w, 0, 1, 0, 0, 0, 1),
                SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, w, 0, -1, h, 0, 0, 1),
                SKEncodedOrigin.BottomLeft  => new SKMatrix(1, 0, 0, 0, -1, h, 0, 0, 1),
                SKEncodedOrigin.LeftTop     => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
                SKEncodedOrigin.RightTop    => new SKMatrix(0, -1, w, 1, 0, 0, 0, 0, 1),
                SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, w, -1, 0, h, 0, 0, 1),
                SKEncodedOrigin.LeftBottom  => new SKMatrix(0, 1, 0, -1, 0, h, 0, 0, 1),
                _                           => SKMatrix.Identity,
            };
            canvas.SetMatrix(m);
            canvas.DrawBitmap(decoded, 0, 0);
            return result;
        }
    }
}
