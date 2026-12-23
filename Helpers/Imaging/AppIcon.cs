using System;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using NullWave.Services;
using NullWave.Views.Controls;

namespace NullWave.Helpers.Imaging;

/// <summary>Gives every window the NullWave icon and redraws it when the accent or the logo look changes.</summary>
public static class AppIcon
{
    private static bool _installed;

    /// <summary>Gives every window the NullWave icon and draws it again when the logo changes.</summary>
    public static void Install()
    {
        if (_installed) return;
        _installed = true;
        Window.WindowOpenedEvent.AddClassHandler<Window>((w, _) => w.Icon = Build());
        ThemeService.Instance.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName != nameof(ThemeService.LogoVersion)) return;
            if (Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime d) return;
            var icon = Build();
            foreach (var w in d.Windows) w.Icon = icon;
        };
    }

    /// <summary>Draws the logo as an icon in the current colours; null when that fails.</summary>
    internal static WindowIcon? Build()
    {
        try
        {
            var m = new LogoMark { Width = 32, Height = 32 };
            m.Measure(new Size(32, 32));
            m.Arrange(new Rect(0, 0, 32, 32));
            var bmp = new RenderTargetBitmap(new PixelSize(64, 64), new Vector(192, 192));
            bmp.Render(m);
            return new WindowIcon(bmp);
        }
        catch (Exception ex)
        {
            Serilog.Log.Warning(ex, "[AppIcon] Could not draw the window icon");
            return null;
        }
    }
}
