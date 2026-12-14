using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace NullWave.Views.Controls;

/// <summary>
/// Draws an image like <see cref="Image"/>, except that in cover mode (UniformToFill) the part cut off is not always
/// split evenly: FocalX/FocalY (0 to 1) say how far along the cut-off part to slide, 0.5 being the usual centre.
/// </summary>
public sealed class FocalImage : Control
{
    public static readonly StyledProperty<IImage?> SourceProperty = AvaloniaProperty.Register<FocalImage, IImage?>(nameof(Source));
    public static readonly StyledProperty<Stretch> StretchProperty = AvaloniaProperty.Register<FocalImage, Stretch>(nameof(Stretch), Stretch.UniformToFill);
    public static readonly StyledProperty<double> FocalXProperty = AvaloniaProperty.Register<FocalImage, double>(nameof(FocalX), 0.5);
    public static readonly StyledProperty<double> FocalYProperty = AvaloniaProperty.Register<FocalImage, double>(nameof(FocalY), 0.5);

    static FocalImage()
    {
        AffectsRender<FocalImage>(SourceProperty, StretchProperty, FocalXProperty, FocalYProperty);
        IsHitTestVisibleProperty.OverrideDefaultValue<FocalImage>(false);
    }

    public IImage? Source { get => GetValue(SourceProperty); set => SetValue(SourceProperty, value); }
    public Stretch Stretch { get => GetValue(StretchProperty); set => SetValue(StretchProperty, value); }
    public double FocalX { get => GetValue(FocalXProperty); set => SetValue(FocalXProperty, value); }
    public double FocalY { get => GetValue(FocalYProperty); set => SetValue(FocalYProperty, value); }

    /// <summary>Where the image goes inside a view of this size. Pure, so it can be tested without drawing.</summary>
    public static Rect Destination(Size view, Size image, Stretch stretch, double focalX, double focalY)
    {
        if (view.Width <= 0 || view.Height <= 0 || image.Width <= 0 || image.Height <= 0) return default;
        if (stretch == Stretch.UniformToFill)
        {
            var scale = System.Math.Max(view.Width / image.Width, view.Height / image.Height);
            var size = new Size(image.Width * scale, image.Height * scale);
            return new Rect(-(size.Width - view.Width) * Clamp01(focalX), -(size.Height - view.Height) * Clamp01(focalY), size.Width, size.Height);
        }
        var fitted = stretch == Stretch.Fill
            ? view
            : image * stretch.CalculateScaling(view, image, StretchDirection.Both);
        return new Rect((view.Width - fitted.Width) / 2, (view.Height - fitted.Height) / 2, fitted.Width, fitted.Height);
    }

    private static double Clamp01(double v) => double.IsNaN(v) ? 0.5 : System.Math.Clamp(v, 0, 1);

    public override void Render(DrawingContext context)
    {
        if (Source is not { } source) return;
        var view = Bounds.Size;
        var destination = Destination(view, source.Size, Stretch, FocalX, FocalY);
        if (destination.Width <= 0) return;
        using (context.PushClip(new Rect(view)))
            context.DrawImage(source, new Rect(source.Size), destination);
    }
}
