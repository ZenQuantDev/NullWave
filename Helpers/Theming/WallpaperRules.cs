using System;

namespace NullWave.Helpers;

/// <summary>
/// Pure wallpaper decisions, testable without a window: readability scrim (W7), Auto scene (W6) and the
/// accent colour taken from album art (W2). Pixels are BGRA bytes, as Avalonia's Bitmap.CopyPixels gives them.
/// </summary>
public static class WallpaperRules
{
    public const double MaxScrim = 0.85, MinContrast = 4.5;

    /// <summary>W14: the cover to show as wallpaper, or null. Only on the Playlists page, only for a normal playlist, only when the option is on.</summary>
    public static string? PageArt(bool enabled, string page, bool smartPlaylist, string? playlistArt) =>
        enabled && page == "Playlists" && !smartPlaylist && !string.IsNullOrEmpty(playlistArt) ? playlistArt : null;

    /// <summary>WCAG relative luminance of an sRGB colour (0..1).</summary>
    public static double Luminance(byte r, byte g, byte b)
    {
        static double Lin(byte c) { var s = c / 255.0; return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4); }
        return 0.2126 * Lin(r) + 0.7152 * Lin(g) + 0.0722 * Lin(b);
    }

    /// <summary>The WCAG contrast between two brightness values, from 1 (the same) to 21 (black on white).</summary>
    public static double Contrast(double a, double b) => (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);

    /// <summary>Mean luminance of BGRA pixels; 0 for none.</summary>
    public static double MeanLuminance(ReadOnlySpan<byte> bgra)
    {
        var count = bgra.Length / 4;
        if (count == 0) return 0;
        double sum = 0;
        for (var i = 0; i + 3 < bgra.Length; i += 4) sum += Luminance(bgra[i + 2], bgra[i + 1], bgra[i]);
        return sum / count;
    }

    /// <summary>
    /// W7: how much extra theme-coloured scrim to lay over the image so text keeps 4.5:1 against what shows
    /// through. The window background shows at (1 - opacity), the image (with the scrim over it) at opacity.
    /// Mixing luminance linearly is an approximation, fine for a mean over the whole image. Capped at 85%.
    /// </summary>
    public static double ScrimFor(double imageLuminance, double imageOpacity, double backgroundLuminance, double textLuminance)
    {
        for (var scrim = 0.0; scrim < MaxScrim; scrim += 0.05)
        {
            var image = imageLuminance * (1 - scrim) + backgroundLuminance * scrim;
            var shown = backgroundLuminance * (1 - imageOpacity) + image * imageOpacity;
            if (Contrast(textLuminance, shown) >= MinContrast) return Math.Round(scrim, 2);
        }
        return MaxScrim;
    }

    /// <summary>
    /// W6: the scene for this hour. Weather only changes the daytime scenes: a bright "clear sky" bloom at night
    /// would fight the dark scenes people expect then.
    /// </summary>
    public static string AutoScene(int hour, string? weather = null)
    {
        var daytime = hour is >= 8 and < 17;
        if (daytime && weather is { } w)
        {
            if (w.Contains("rain", StringComparison.OrdinalIgnoreCase) || w.Contains("drizzle", StringComparison.OrdinalIgnoreCase)) return "seaside";
            if (w.Contains("clear", StringComparison.OrdinalIgnoreCase)) return "bloom";
        }
        return hour switch
        {
            >= 5 and < 8 => "horizon",
            >= 8 and < 17 => "aurora",
            >= 17 and < 20 => "dusk",
            _ => "spotlight", // OLED-safe
        };
    }

    /// <summary>
    /// W2: the cover's main colour. Pixels are grouped into 4096 buckets (4 bits a channel); each bucket scores
    /// its pixel count × saturation, so a big grey area loses to a smaller coloured one. The winner's average
    /// is returned with its lightness kept in 0.35–0.65 so it reads on light and dark themes.
    /// Null when the cover is (nearly) grey: then the saved accent stays.
    /// </summary>
    public static (byte R, byte G, byte B)? DominantColor(ReadOnlySpan<byte> bgra)
    {
        var count = new int[4096];
        var sumR = new long[4096]; var sumG = new long[4096]; var sumB = new long[4096];
        for (var i = 0; i + 3 < bgra.Length; i += 4)
        {
            if (bgra[i + 3] < 128) continue; // transparent
            byte b = bgra[i], g = bgra[i + 1], r = bgra[i + 2];
            var k = (r >> 4) << 8 | (g >> 4) << 4 | (b >> 4);
            count[k]++; sumR[k] += r; sumG[k] += g; sumB[k] += b;
        }

        int best = -1; double bestScore = 0;
        for (var k = 0; k < 4096; k++)
        {
            if (count[k] == 0) continue;
            var (_, s, _) = ToHsl((byte)(sumR[k] / count[k]), (byte)(sumG[k] / count[k]), (byte)(sumB[k] / count[k]));
            var score = count[k] * s;
            if (score > bestScore) { bestScore = score; best = k; }
        }
        if (best < 0) return null;

        var (h, sat, l) = ToHsl((byte)(sumR[best] / count[best]), (byte)(sumG[best] / count[best]), (byte)(sumB[best] / count[best]));
        if (sat < 0.15) return null;
        return FromHsl(h, sat, Math.Clamp(l, 0.35, 0.65));
    }

    private static (double H, double S, double L) ToHsl(byte r, byte g, byte b)
    {
        double rf = r / 255.0, gf = g / 255.0, bf = b / 255.0;
        double max = Math.Max(rf, Math.Max(gf, bf)), min = Math.Min(rf, Math.Min(gf, bf)), l = (max + min) / 2;
        if (max - min < 1e-9) return (0, 0, l);
        var d = max - min;
        var s = l > 0.5 ? d / (2 - max - min) : d / (max + min);
        var h = max == rf ? (gf - bf) / d + (gf < bf ? 6 : 0) : max == gf ? (bf - rf) / d + 2 : (rf - gf) / d + 4;
        return (h / 6, s, l);
    }

    private static (byte, byte, byte) FromHsl(double h, double s, double l)
    {
        static double Hue(double p, double q, double t)
        {
            if (t < 0) t += 1; if (t > 1) t -= 1;
            return t < 1.0 / 6 ? p + (q - p) * 6 * t : t < 0.5 ? q : t < 2.0 / 3 ? p + (q - p) * (2.0 / 3 - t) * 6 : p;
        }
        var q = l < 0.5 ? l * (1 + s) : l + s - l * s;
        var p = 2 * l - q;
        static byte B(double v) => (byte)Math.Round(Math.Clamp(v, 0, 1) * 255);
        return (B(Hue(p, q, h + 1.0 / 3)), B(Hue(p, q, h)), B(Hue(p, q, h - 1.0 / 3)));
    }
}
