using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace NullWave.Views.Controls;

/// <summary>A row of rounded bars of varying height: NullWave's waveform motif (banner, pass footer).</summary>
public sealed class WaveBars : Control
{
    public static readonly StyledProperty<IBrush?> FillProperty = AvaloniaProperty.Register<WaveBars, IBrush?>(nameof(Fill));
    public static readonly StyledProperty<double> BarWidthProperty = AvaloniaProperty.Register<WaveBars, double>(nameof(BarWidth), 4);
    public static readonly StyledProperty<double> GapProperty = AvaloniaProperty.Register<WaveBars, double>(nameof(Gap), 4);

    // Relative heights, repeated across the width.
    private static readonly double[] Shape = [0.2, 0.32, 0.5, 0.72, 0.9, 0.64, 0.4, 0.56, 0.82, 1, 0.74, 0.5, 0.34, 0.56, 0.86, 0.68, 0.46, 0.28, 0.44, 0.66, 0.5, 0.34, 0.24, 0.4];

    static WaveBars() => AffectsRender<WaveBars>(FillProperty, BarWidthProperty, GapProperty);

    public IBrush? Fill { get => GetValue(FillProperty); set => SetValue(FillProperty, value); }
    public double BarWidth { get => GetValue(BarWidthProperty); set => SetValue(BarWidthProperty, value); }
    public double Gap { get => GetValue(GapProperty); set => SetValue(GapProperty, value); }

    public override void Render(DrawingContext context)
    {
        var step = BarWidth + Gap;
        if (Fill is null || step <= 0) return;
        var height = Bounds.Height;
        for (var (x, i) = (0.0, 0); x + BarWidth <= Bounds.Width; x += step, i++)
        {
            var h = System.Math.Max(BarWidth, Shape[i % Shape.Length] * height);
            context.DrawRectangle(Fill, null, new RoundedRect(new Rect(x, (height - h) / 2, BarWidth, h), BarWidth / 2));
        }
    }
}
