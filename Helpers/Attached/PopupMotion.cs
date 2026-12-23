using System;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.Styling;

namespace NullWave.Helpers.Attached;

/// <summary>
/// Menus, flyouts and dropdowns grow out of their top-left corner (where they open in nearly every placement)
/// with a short fade, instead of appearing at full size. Uses DurationFast, so it follows the animation-speed setting.
/// </summary>
public static class PopupMotion
{
    /// <summary>Menus and flyouts grow in softly from now on. With animations off they open at once.</summary>
    public static void Install() =>
        Control.LoadedEvent.AddClassHandler<PopupRoot>((popup, e) =>
        {
            if (popup.Content is not Control content) return;
            var duration = Application.Current?.TryGetResource("DurationFast", null, out var d) == true && d is TimeSpan t ? t : TimeSpan.Zero;
            if (duration <= TimeSpan.Zero) return;
            content.RenderTransformOrigin = RelativePoint.TopLeft;
            content.RenderTransform = new ScaleTransform(0.97, 0.97);
            var open = new Animation
            {
                Duration = duration,
                Easing = new CubicEaseOut(),
                FillMode = FillMode.Forward,
                Children =
                {
                    new KeyFrame { Cue = new Cue(0), Setters = { new Setter(Visual.OpacityProperty, 0.0), new Setter(ScaleTransform.ScaleXProperty, 0.97), new Setter(ScaleTransform.ScaleYProperty, 0.97) } },
                    new KeyFrame { Cue = new Cue(1), Setters = { new Setter(Visual.OpacityProperty, 1.0), new Setter(ScaleTransform.ScaleXProperty, 1.0), new Setter(ScaleTransform.ScaleYProperty, 1.0) } },
                }
            };
            _ = open.RunAsync(content);
        });
}
