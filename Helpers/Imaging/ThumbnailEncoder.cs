using System;
using System.IO;
using Serilog;
using SkiaSharp;

namespace NullWave.Helpers;

/// <summary>The user's choice for saved covers: which file format and how large. The defaults leave covers as downloaded.</summary>
public static class ThumbnailEncoder
{
    public const string Original = "original", Jpeg = "jpeg", WebP = "webp";

    /// <summary>The file extension a cover gets: the chosen format's, else <paramref name="sourceExt"/> from the URL.</summary>
    public static string Extension(string? format, string sourceExt) => format switch
    {
        Jpeg => ".jpg",
        WebP => ".webp",
        _ => sourceExt
    };

    /// <summary>Shrinks the cover so its long side is at most <paramref name="maxSide"/> (0 = keep the size) and writes it in
    /// the format of the file's extension. Never enlarges. Returns true when the file was rewritten.</summary>
    public static bool Apply(string path, int maxSide)
    {
        var tmp = path + ".enc.tmp";
        try
        {
            if (!File.Exists(path)) return false;
            var ext = Path.GetExtension(path).ToLowerInvariant();
            var format = ext switch { ".webp" => SKEncodedImageFormat.Webp, ".png" => SKEncodedImageFormat.Png, _ => SKEncodedImageFormat.Jpeg };
            using var src = ImageLoad.Upright(path, format == SKEncodedImageFormat.Jpeg ? SKColors.White : null);
            if (src == null) return false;

            var longSide = Math.Max(src.Width, src.Height);
            bool sameFormat;
            using (var codec = SKCodec.Create(path)) sameFormat = codec?.EncodedFormat == format; // closed before the file is replaced
            var shrink = maxSide > 0 && longSide > maxSide;
            if (!shrink && sameFormat) return false; // already what was asked for

            var bitmap = src;
            SKBitmap? scaled = null;
            if (shrink)
            {
                var k = (double)maxSide / longSide;
                scaled = src.Resize(new SKImageInfo(Math.Max(1, (int)Math.Round(src.Width * k)), Math.Max(1, (int)Math.Round(src.Height * k))),
                    new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
                if (scaled != null) bitmap = scaled;
            }
            using (scaled)
            using (var data = bitmap.Encode(format, 90))
            using (var fs = File.Create(tmp))
                data.SaveTo(fs);
            File.Move(tmp, path, overwrite: true);
            return true;
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[ThumbnailEncoder] Could not convert {Path}", path);
            try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
            return false;
        }
    }
}
