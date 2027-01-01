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
/// Menus, flyouts and dropdowns grow out of the button that opened them (a right-click menu: out of its top-left corner)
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
            content.RenderTransformOrigin = OriginOf(popup);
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

    private static RelativePoint OriginOf(PopupRoot popup)
    {
        if (popup.Parent is not Popup { Placement: not PlacementMode.Pointer } owner
            || (owner.PlacementTarget ?? owner.Parent as Control) is not { } button || TopLevel.GetTopLevel(button) is not { } window) return RelativePoint.TopLeft;
        return Origin(new PixelRect(button.PointToScreen(default), PixelSize.FromSize(button.Bounds.Size, window.RenderScaling)),
            new PixelRect(popup.PointToScreen(default), PixelSize.FromSize(popup.ClientSize, popup.RenderScaling)));
    }

    /// <summary>The point of the popup that is nearest to the middle of its button.</summary>
    internal static RelativePoint Origin(PixelRect button, PixelRect popup) => new(
        Math.Clamp((button.X + button.Width / 2d - popup.X) / Math.Max(1, popup.Width), 0, 1),
        Math.Clamp((button.Y + button.Height / 2d - popup.Y) / Math.Max(1, popup.Height), 0, 1), RelativeUnit.Relative);
}
