using System;
using Avalonia.Media;

namespace NullWave.Services;

public enum ThemeKind { Dark, TrueBlack, Light }

public record AccentPalette(
    Color Accent,
    Color AccentHover,
    Color AccentDim,
    Color AccentGlow,
    Color Accent2,
    Color Accent2Dim,
    Color Accent2Glow,
    Color TextOnAccent)
{
    /// <summary>The accent as a text or icon colour: pushed toward the page colour of the theme until it has 4.5:1 contrast (WCAG AA).</summary>
    public Color AccentText { get; init; } = Colors.Transparent;

    /// <summary>Derives the whole accent set (hover, dim, glow, text colours) from the two chosen colours for the light, dark or true-black theme.
    /// <paramref name="page"/> is the background the accent text must stay readable on; null keeps the theme's default page.</summary>
    public static AccentPalette Compute(Color primary, Color secondary, ThemeKind kind, Color? page = null)
    {
        var light = kind == ThemeKind.Light;
        var mixTarget = kind switch
        {
            ThemeKind.Light => Colors.White,
            ThemeKind.TrueBlack => Colors.Black,
            _ => Color.Parse("#111827")
        };

        var textOnAccent = ContrastRatio(Colors.White, primary) >= ContrastRatio(Colors.Black, primary)
            ? Colors.White
            : Colors.Black;

        var accentText = EnsureContrast(primary, page ?? DefaultPage(kind), 5.0, light ? Colors.Black : Colors.White);

        return new AccentPalette(
            Accent: primary,
            AccentHover: light ? Mix(primary, Colors.Black, 0.15) : Mix(primary, Colors.White, 0.22),
            AccentDim: Mix(primary, mixTarget, light ? 0.85 : 0.72),
            AccentGlow: Mix(primary, mixTarget, light ? 0.65 : 0.55),
            Accent2: light ? Mix(secondary, Colors.Black, 0.35) : secondary,
            Accent2Dim: Mix(secondary, mixTarget, light ? 0.85 : 0.72),
            Accent2Glow: Mix(secondary, mixTarget, light ? 0.65 : 0.55),
            TextOnAccent: textOnAccent) { AccentText = accentText };
    }

    /// <summary>The page each theme measured accent text against before pages could be passed in.</summary>
    internal static Color DefaultPage(ThemeKind kind) =>
        kind switch { ThemeKind.Light => Colors.White, ThemeKind.TrueBlack => Colors.Black, _ => Color.Parse("#1C2333") };

    /// <summary>Mixes <paramref name="fg"/> toward <paramref name="toward"/> in 5% steps until it reaches <paramref name="ratio"/> against <paramref name="bg"/>.</summary>
    internal static Color EnsureContrast(Color fg, Color bg, double ratio, Color toward)
    {
        for (var i = 0; i <= 20; i++)
        {
            var c = Mix(fg, toward, i * 0.05);
            if (ContrastRatio(c, bg) >= ratio) return c;
        }
        return toward;
    }

    /// <summary>Blends two colours; t = 0 gives a, t = 1 gives b.</summary>
    internal static Color Mix(Color a, Color b, double t) => new Color(255,
        (byte)Math.Round(a.R + (b.R - a.R) * t),
        (byte)Math.Round(a.G + (b.G - a.G) * t),
        (byte)Math.Round(a.B + (b.B - a.B) * t));

    /// <summary>Relative brightness of a colour as defined by WCAG (0 black to 1 white).</summary>
    internal static double Luminance(Color color)
    {
        static double Channel(byte value)
        {
            var srgb = value / 255.0;
            return srgb <= 0.03928 ? srgb / 12.92 : Math.Pow((srgb + 0.055) / 1.055, 2.4);
        }

        return 0.2126 * Channel(color.R) + 0.7152 * Channel(color.G) + 0.0722 * Channel(color.B);
    }

    /// <summary>WCAG contrast between two colours, from 1 (same) to 21 (black on white).</summary>
    internal static double ContrastRatio(Color a, Color b)
    {
        var luminanceA = Luminance(a);
        var luminanceB = Luminance(b);
        var (higher, lower) = luminanceA >= luminanceB
            ? (luminanceA, luminanceB)
            : (luminanceB, luminanceA);
        return (higher + 0.05) / (lower + 0.05);
    }
}