using System;
using Avalonia;
using Avalonia.Controls;

namespace NullWave.Helpers;

/// <summary>Keeps a window inside the part of the screen the taskbar leaves free, so its title bar can always be reached.</summary>
internal static class ScreenFit
{
    private const double Gap = 16;

    /// <summary>Shrinks the window if it is too big for its screen and puts it in the middle.</summary>
    public static void Apply(Window window, bool onlyWhenTooBig = false)
    {
        if (window.WindowState != WindowState.Normal || window.Screens.ScreenFromWindow(window)?.WorkingArea is not { } area) return;
        var scale = window.RenderScaling;
        var client = window.ClientSize;
        var frame = window.FrameSize ?? client;
        // Linux measures the title bar only after the window opened: leave room for one, or the player bar ends below the screen.
        if (OperatingSystem.IsLinux() && frame.Height <= client.Height) frame = client.WithHeight(client.Height + 40);
        if (onlyWhenTooBig && frame.Width * scale <= area.Width && frame.Height * scale <= area.Height) return;
        var (size, position) = Place(area, scale, client, frame);
        // A screen with less room than the smallest size: a slightly cramped window is better than one without its close button.
        window.MinWidth = Math.Min(window.MinWidth, size.Width);
        window.MinHeight = Math.Min(window.MinHeight, size.Height);
        window.Width = size.Width;
        window.Height = size.Height;
        window.Position = position;
    }

    /// <summary>The size without the frame, and where the frame's top left corner goes. <paramref name="area"/> is in screen pixels.</summary>
    internal static (Size Size, PixelPoint Position) Place(PixelRect area, double scale, Size client, Size frame)
    {
        var (borderX, borderY) = (Math.Max(0, frame.Width - client.Width), Math.Max(0, frame.Height - client.Height));
        var size = new Size(Math.Min(client.Width, area.Width / scale - borderX - Gap), Math.Min(client.Height, area.Height / scale - borderY - Gap));
        return (size, new PixelPoint(
            area.X + Math.Max(0, (int)((area.Width - (size.Width + borderX) * scale) / 2)),
            area.Y + Math.Max(0, (int)((area.Height - (size.Height + borderY) * scale) / 2))));
    }
}
