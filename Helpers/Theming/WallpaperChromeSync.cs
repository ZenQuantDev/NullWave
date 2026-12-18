using System;
using System.ComponentModel;
using Avalonia.Controls;
using NullWave.Services;

namespace NullWave.Helpers;

/// <summary>
/// Activates translucent chrome only when a wallpaper can actually be rendered, and reports the window's
/// pixel width so the wallpaper is decoded sharp enough for it (W4).
/// Dialogs, onboarding windows, and toast surfaces intentionally remain opaque for focus and contrast.
/// </summary>
public static class WallpaperChromeSync
{
    /// <summary>Keeps a window in step with the wallpaper: toggles its "wallpaper-active" style and reports its pixel width to the wallpaper service, and detaches when the window closes.</summary>
    public static void Attach(Window window)
    {
        var service = WallpaperService.Instance;
        void Sync() => window.Classes.Set("wallpaper-active", service.HasActiveWallpaper);
        PropertyChangedEventHandler handler = (_, args) =>
        {
            if (args.PropertyName == nameof(WallpaperService.HasActiveWallpaper)) Sync();
        };
        service.PropertyChanged += handler;
        var key = new object();
        void ReportWidth() => service.ReportWindowWidth(key, window.Bounds.Width * window.RenderScaling);
        window.SizeChanged += (_, _) => ReportWidth();
        window.ScalingChanged += (_, _) => ReportWidth();
        window.Closed += (_, _) =>
        {
            service.PropertyChanged -= handler;
            service.ReportWindowWidth(key, 0);
        };
        Sync();
    }
}
