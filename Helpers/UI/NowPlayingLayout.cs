using System;
using Avalonia;

namespace NullWave.Helpers;

/// <summary>How the full-screen player fills its window: cover beside the lyrics, cover above them, or the cover alone.</summary>
public enum NowPlayingShape { Wide, Tall, CoverOnly }

public static class NowPlayingLayout
{
    private const double Margins = 72;       // left and right of the cover
    private const double TextAndControls = 320;

    public static NowPlayingShape Shape(Size window, bool hasLyrics) =>
        !hasLyrics ? NowPlayingShape.CoverOnly
        : window.Width < 900 || window.Height > window.Width ? NowPlayingShape.Tall
        : NowPlayingShape.Wide;

    /// <summary>The size of the cover on the page: its own form, inside its part of the window, and at most twice
    /// its own pixels, so that a small picture does not turn to mush on a TV.</summary>
    /// <param name="picture">In pixels; null when there is no cover: a square for the placeholder.</param>
    public static Size Cover(Size? picture, Size window, NowPlayingShape shape, double scaling)
    {
        var width = Math.Max(1, (shape == NowPlayingShape.Wide ? window.Width / 2 : window.Width) - Margins);
        var height = shape == NowPlayingShape.Tall
            ? window.Height * 0.4
            : Math.Max(window.Height * 0.3, Math.Min(window.Height * 0.6, window.Height - TextAndControls));
        if (picture is not { Width: > 0, Height: > 0 } own) return new Size(Math.Min(width, height), Math.Min(width, height));
        var factor = Math.Min(Math.Min(width / own.Width, height / own.Height), 2 / scaling);
        return own * factor;
    }
}
