using System;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;

namespace NullWave.Views.Controls;

/// <summary>
/// A TextBlock that slides its new text in from below when the text changes (a counter that "rolls").
/// Uses the app's DurationFast, so it follows the animation-speed setting and does nothing when animations are off.
/// The first text (and a change while the control is not on screen) is shown without motion.
/// </summary>
public sealed class RollingText : TextBlock
{
    private readonly TranslateTransform _shift = new();
    private bool _shown;

    public RollingText() => RenderTransform = _shift;

    protected override Type StyleKeyOverride => typeof(TextBlock);

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _shown = true;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != TextProperty || !_shown || change.OldValue is null) return;
        _ = RollAsync();
    }

    private async System.Threading.Tasks.Task RollAsync()
    {
        var duration = Application.Current?.TryGetResource("DurationFast", null, out var d) == true && d is TimeSpan t ? t : TimeSpan.Zero;
        if (duration <= TimeSpan.Zero) return;
        var roll = new Animation
        {
            Duration = duration,
            Easing = new CubicEaseOut(),
            Children =
            {
                new KeyFrame { Cue = new Cue(0), Setters = { new Setter(OpacityProperty, 0.0), new Setter(TranslateTransform.YProperty, 6.0) } },
                new KeyFrame { Cue = new Cue(1), Setters = { new Setter(OpacityProperty, 1.0), new Setter(TranslateTransform.YProperty, 0.0) } },
            }
        };
        try { await roll.RunAsync(this); }
        catch (OperationCanceledException) { }
    }
}
