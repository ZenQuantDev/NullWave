using Avalonia.Media;
using NullWave.Services;

namespace NullWave.Helpers.Imaging;

/// <summary>The three colours of the logo tile: gradient top, gradient bottom and the ink of the wave.</summary>
public readonly record struct LogoColors(Color Top, Color Bottom, Color Ink);

/// <summary>
/// Which colours the NullWave logo wears. Graphite by default, White if the user picks it, and the
/// two colours of the chosen accent when that accent is one of the paired ("duo") ones.
/// </summary>
public static class LogoPalette
{
    public const string Graphite = "Graphite";
    public const string White = "White";

    private static readonly LogoColors GraphiteColors = new(Color.Parse("#4A4F58"), Color.Parse("#1A1D22"), Colors.White);
    private static readonly LogoColors WhiteColors = new(Color.Parse("#FFFFFF"), Color.Parse("#D5DAE1"), Color.Parse("#262A31"));

    /// <summary>The Christmas Rose logo (Easter egg, session only): petal top, rose bottom, ink by <see cref="InkFor"/>.</summary>
    public static readonly LogoColors ChristmasRose = new(Color.Parse("#F6E4EA"), Color.Parse("#C96F8A"), InkFor(Color.Parse("#F6E4EA"), Color.Parse("#C96F8A")));

    /// <summary>True when the accent is one of the two-colour (duotone) accents.</summary>
    public static bool IsDuo(string? accentName)
    {
        foreach (var a in ThemeService.DuotoneAccents)
            if (string.Equals(a.Name, accentName, System.StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    /// <summary>The logo colours: a duotone accent's own pair, otherwise the white or graphite look.</summary>
    public static LogoColors Resolve(string? logoLook, string? accentName)
    {
        if (accentName != null)
        {
            foreach (var a in ThemeService.DuotoneAccents)
            {
                if (!string.Equals(a.Name, accentName, System.StringComparison.OrdinalIgnoreCase)) continue;
                return new LogoColors(a.PrimaryColor, a.SecondaryColor, InkFor(a.PrimaryColor, a.SecondaryColor));
            }
        }
        return string.Equals(logoLook, White, System.StringComparison.OrdinalIgnoreCase) ? WhiteColors : GraphiteColors;
    }

    /// <summary>Dark ink on a light pair, white ink on a dark pair, by the mean relative luminance of the two colours.</summary>
    public static Color InkFor(Color a, Color b) => (Luma(a) + Luma(b)) / 2 > 0.55 ? Color.Parse("#1A1D22") : Colors.White;

    private static double Luma(Color c) => (0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B) / 255.0;
}
