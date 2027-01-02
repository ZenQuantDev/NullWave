using System;
using System.Collections.Generic;
using System.Linq;

namespace NullWave.Taskbar;

/// <summary>Where the player fits between the taskbar's icons. All numbers are real pixels from the taskbar's left end.</summary>
public static class Placement
{
    private const int Margin = 8; // at 100%

    /// <summary>Wanted and least width at 100%, from the setting and the number of buttons. The names shrink first, then the whole player goes.</summary>
    public static (int Wanted, int Least) Widths(int setting, int buttons)
    {
        var least = Math.Max(120, 90 + 30 * buttons);
        return (Math.Max(setting, least), least);
    }

    /// <summary>No icons between the two places: it may glide there.</summary>
    public static bool SameSide((int Left, int AppsLeft, int AppsRight, int Tray) edges, int from, int to) => from < edges.AppsLeft == to < edges.AppsLeft;

    /// <summary>For the card on the desktop: the nearest place wholly inside one screen. Screens without their taskbars, in real pixels.</summary>
    public static (int X, int Y) OnScreen(int x, int y, int width, int height, IEnumerable<(int Left, int Top, int Right, int Bottom)> screens) => screens
        .Select(s => (X: Math.Max(s.Left, Math.Min(x, s.Right - width)), Y: Math.Max(s.Top, Math.Min(y, s.Bottom - height))))
        .OrderBy(p => Math.Abs((long)p.X - x) + Math.Abs((long)p.Y - y)).FirstOrDefault();

    /// <summary>The nearest place for the card where it covers no desktop icon. No such place: where it was wanted.</summary>
    public static (int X, int Y) Clear(int x, int y, int width, int height, int gap, IReadOnlyCollection<(int Left, int Top, int Right, int Bottom)> screens, IReadOnlyCollection<(int Left, int Top, int Right, int Bottom)> icons)
    {
        bool Free((int X, int Y) p) => !icons.Any(i => p.X < i.Right && p.X + width > i.Left && p.Y < i.Bottom && p.Y + height > i.Top);
        var wanted = OnScreen(x, y, width, height, screens);
        if (Free(wanted)) return wanted;
        // The nearest free place touches an icon or the edge of a screen, or is straight beside, above or below the wanted one.
        var xs = icons.SelectMany(i => new[] { i.Left - gap - width, i.Right + gap }).Concat(screens.SelectMany(s => new[] { s.Left, s.Right - width })).Append(wanted.X).Distinct().ToList();
        var ys = icons.SelectMany(i => new[] { i.Top - gap - height, i.Bottom + gap }).Concat(screens.SelectMany(s => new[] { s.Top, s.Bottom - height })).Append(wanted.Y).Distinct().ToList();
        return xs.SelectMany(left => ys.Select(top => (X: left, Y: top)))
            .Where(p => screens.Any(s => p.X >= s.Left && p.Y >= s.Top && p.X + width <= s.Right && p.Y + height <= s.Bottom))
            .OrderBy(p => Math.Abs((long)p.X - wanted.X) + Math.Abs((long)p.Y - wanted.Y))
            .Where(Free).Append(wanted).First();
    }

    /// <summary>The free places, from the taskbar's buttons. Null when the icons are not known: never guess over them.</summary>
    public static (int Left, int AppsLeft, int AppsRight, int Tray)? Edges(IEnumerable<(string Id, int Left, int Right)> buttons, int trayLeft)
    {
        var all = buttons.ToList();
        var tray = all.Where(b => b.Id == "SystemTrayIcon").Select(b => b.Left).Append(trayLeft).Min();
        var apps = all.Where(b => b.Id is not ("SystemTrayIcon" or "WidgetsButton") && b.Left < tray).ToList();
        if (apps.Count == 0) return null;
        var (left, appsLeft, appsRight) = (0, apps.Min(b => b.Left), apps.Max(b => b.Right));
        foreach (var widgets in all.Where(b => b.Id == "WidgetsButton"))
        {
            if (widgets.Left < appsLeft) left = Math.Max(left, widgets.Right);
            else tray = Math.Min(tray, widgets.Left);
        }
        return (left, appsLeft, appsRight, tray);
    }

    /// <summary>
    /// "at" is where the user wants it: 0 = left end, 1 = right end. It stays exactly there while it covers nothing; else it goes to
    /// the outer end of that side, where the icons reach it last, then to the other side. Null when both are full.
    /// </summary>
    public static (int X, int Width)? Place((int Left, int AppsLeft, int AppsRight, int Tray) edges, int barWidth, double scale, double at, (int Wanted, int Least) widths)
    {
        int Points(int points) => (int)Math.Round(points * scale);
        var (margin, wanted) = (Points(Margin), Points(widths.Wanted));
        var x = (int)Math.Round(at * (barWidth - wanted));
        bool Fits(int from, int to) => x >= from + margin && x + wanted <= to - margin;
        if (Fits(edges.Left, edges.AppsLeft) || Fits(edges.AppsRight, edges.Tray)) return (x, wanted);

        (int, int)? End(bool right)
        {
            var room = (right ? edges.Tray - edges.AppsRight : edges.AppsLeft - edges.Left) - 2 * margin;
            if (room < Points(widths.Least)) return null;
            var width = Math.Min(wanted, room);
            return (right ? edges.Tray - margin - width : edges.Left + margin, width);
        }
        return End(at > 0.5) ?? End(at <= 0.5);
    }
}
