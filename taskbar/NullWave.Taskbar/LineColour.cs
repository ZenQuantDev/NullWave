using System;

namespace NullWave.Taskbar;

/// <summary>Keeps the line visible: covers and accents can be as dark as a dark taskbar, or as light as a light one.</summary>
public static class LineColour
{
    private const double Least = 3; // WCAG 2.2, 1.4.11: what is no text needs 3 : 1

    /// <summary>The same colour when it can be seen, else only as much lighter (darker on a light taskbar) as needed.</summary>
    public static (byte R, byte G, byte B) Readable((byte R, byte G, byte B) colour, bool light)
    {
        var (end, now) = (light ? 0 : 255, colour);
        byte Mix(byte from, double part) => (byte)Math.Round(from + (end - from) * part);
        for (var part = 0.05; part <= 1 && Contrast(now, light) < Least; part += 0.05)
            now = (Mix(colour.R, part), Mix(colour.G, part), Mix(colour.B, part));
        return now;
    }

    /// <summary>Against Windows' own taskbar colour: a see-through one shows the wallpaper, which nobody can know.</summary>
    public static double Contrast((byte R, byte G, byte B) colour, bool light)
    {
        var (a, b) = (Bright(colour) + 0.05, Bright(light ? ((byte)0xF3, (byte)0xF3, (byte)0xF3) : ((byte)0x2B, (byte)0x2B, (byte)0x2B)) + 0.05);
        return Math.Max(a, b) / Math.Min(a, b);
    }

    private static double Bright((byte R, byte G, byte B) c)
    {
        static double Part(byte value) => value / 255.0 is var v && v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
        return 0.2126 * Part(c.R) + 0.7152 * Part(c.G) + 0.0722 * Part(c.B);
    }
}
