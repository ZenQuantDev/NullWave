using System;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using NullWave.Helpers.Imaging;
using NullWave.Services;

namespace NullWave.Views.Controls;

/// <summary>
/// The NullWave logo, drawn from vectors at any size: a squircle tile, a few water lines (Swell) and
/// the row of capsules that make the sound wave. Colours come from <see cref="LogoPalette"/> and follow
/// the accent and the logo look in the settings. The same shape is in tools/logo/make-logo.mjs.
/// </summary>
public sealed class LogoMark : Control
{
    /// <summary>Force a look ("Graphite" or "White") regardless of settings; used by the preview in Settings.</summary>
    public static readonly StyledProperty<string?> LookProperty = AvaloniaProperty.Register<LogoMark, string?>(nameof(Look));
    public string? Look { get => GetValue(LookProperty); set => SetValue(LookProperty, value); }

    private static readonly double[] Heights = { 3, 6, 10, 8, 14, 11, 18, 12, 9, 6, 3 };
    private static readonly StreamGeometry Tile = BuildTile();
    private static readonly StreamGeometry Swell1 = BuildSwell(new[] { 38.0, 44 }, 1.2, 0.5, 18, 7);
    private static readonly StreamGeometry Swell2 = BuildSwell(new[] { 50.0, 56, 62 }, 2.0, 0.5, 16, 5, 3);
    private static readonly StreamGeometry Capsules = BuildCapsules();
    // Small master (under 36 px): five fat capsules, no water lines. Same numbers as tools/logo/make-logo.mjs.
    private static readonly StreamGeometry SmallCapsules = BuildSmallCapsules();
    public const double SmallBelow = 36;

    static LogoMark()
    {
        AffectsRender<LogoMark>(LookProperty);
    }

    /// <summary>Starts listening to theme changes so the logo is redrawn when the accent or logo look changes.</summary>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        ThemeService.Instance.PropertyChanged += OnTheme;
    }

    /// <summary>Stops listening to theme changes.</summary>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        ThemeService.Instance.PropertyChanged -= OnTheme;
        base.OnDetachedFromVisualTree(e);
    }

    private void OnTheme(object? s, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ThemeService.LogoVersion)) InvalidateVisual();
    }

    /// <summary>Makes the logo a square: the width (40 if unset), limited by the height.</summary>
    protected override Size MeasureOverride(Size availableSize)
    {
        var side = double.IsNaN(Width) ? 40 : Width;
        if (!double.IsNaN(Height)) side = Math.Min(side, Height);
        return new Size(side, side);
    }

    /// <summary>Draws the logo using its own Look if set, otherwise the app's current logo colours.</summary>
    public override void Render(DrawingContext context)
    {
        var side = Math.Min(Bounds.Width, Bounds.Height);
        if (side <= 0) return;
        var colors = Look is { Length: > 0 } look
            ? LogoPalette.Resolve(look, null)
            : ThemeService.Instance.LogoColors;
        Paint(context, side, colors);
        if (ThemeService.Instance.MoonLogo && Look is null or "" && side >= SmallBelow)
            using (context.PushTransform(Matrix.CreateScale(side / 64.0, side / 64.0)))
                context.DrawGeometry(new SolidColorBrush(colors.Ink), null, Moon);
    }

    // Night Owl egg (FUTURE-DESIGN 8): a crescent in the top right corner, above the wave.
    private static readonly Geometry Moon = new CombinedGeometry(GeometryCombineMode.Exclude,
        new EllipseGeometry(new Rect(46, 7, 11, 11)), new EllipseGeometry(new Rect(43, 5.5, 10, 10)));

    /// <summary>Draws the logo into a <paramref name="side"/> square at the origin. Also used to make the window icon.</summary>
    public static void Paint(DrawingContext context, double side, LogoColors colors)
    {
        var k = side / 64.0;
        using var _ = context.PushTransform(Matrix.CreateScale(k, k));
        var fill = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
            GradientStops = { new GradientStop(colors.Top, 0), new GradientStop(colors.Bottom, 1) },
        };
        // A white tile needs a hairline, or it melts into a light window.
        var edge = colors.Top == Colors.White ? new Pen(new SolidColorBrush(colors.Ink, 0.22), 1.1) : null;
        context.DrawGeometry(fill, edge, Tile);

        var small = side < SmallBelow;
        if (!small)
        {
            using (context.PushGeometryClip(Tile))
            {
                context.DrawGeometry(null, new Pen(new SolidColorBrush(colors.Ink, 0.2), 0.9, lineCap: PenLineCap.Round), Swell1);
                context.DrawGeometry(null, new Pen(new SolidColorBrush(colors.Ink, 0.36), 1.1, lineCap: PenLineCap.Round), Swell2);
            }
        }
        context.DrawGeometry(null, new Pen(new SolidColorBrush(colors.Ink), small ? 7 : 3.8, lineCap: PenLineCap.Round), small ? SmallCapsules : Capsules);
    }

    // Superellipse n=5: the "continuous corner" rounded square.
    private static StreamGeometry BuildTile()
    {
        var g = new StreamGeometry();
        using var c = g.Open();
        const int n = 160;
        for (var i = 0; i < n; i++)
        {
            var t = i / (double)n * Math.PI * 2;
            var cs = Math.Cos(t); var sn = Math.Sin(t);
            var p = new Point(32 + 32 * Math.Sign(cs) * Math.Pow(Math.Abs(cs), 0.4), 32 + 32 * Math.Sign(sn) * Math.Pow(Math.Abs(sn), 0.4));
            if (i == 0) c.BeginFigure(p, true); else c.LineTo(p);
        }
        c.EndFigure(true);
        return g;
    }

    private static StreamGeometry BuildSwell(double[] ys, double amp0, double ampStep, double wl, double phStep, double phBase = 0)
    {
        var g = new StreamGeometry();
        using var c = g.Open();
        for (var i = 0; i < ys.Length; i++)
        {
            var amp = amp0 + i * ampStep; var ph = i * phStep + phBase;
            for (double x = -4; x <= 68; x += 2)
            {
                var p = new Point(x, ys[i] + amp * Math.Sin((x + ph) / wl * Math.PI * 2));
                if (x == -4) c.BeginFigure(p, false); else c.LineTo(p);
            }
            c.EndFigure(false);
        }
        return g;
    }

    private static StreamGeometry BuildSmallCapsules()
    {
        var g = new StreamGeometry();
        using var c = g.Open();
        double[] h = { 9, 15, 22, 13, 7 };
        for (var i = 0; i < h.Length; i++)
        {
            var x = 32 + (i - 2) * 9.2;
            c.BeginFigure(new Point(x, 32 - h[i]), false);
            c.LineTo(new Point(x, 32 + h[i]));
            c.EndFigure(false);
        }
        return g;
    }

    private static StreamGeometry BuildCapsules()
    {
        var g = new StreamGeometry();
        using var c = g.Open();
        const double gap = 4.3;
        for (var i = 0; i < Heights.Length; i++)
        {
            var x = 32 - gap * 5 + i * gap;
            c.BeginFigure(new Point(x, 32 - Heights[i]), false);
            c.LineTo(new Point(x, 32 + Heights[i]));
            c.EndFigure(false);
        }
        return g;
    }
}
