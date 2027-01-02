using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace NullWave.Taskbar;

/// <summary>
/// Every animation goes through here. Times and curves are Microsoft's: learn.microsoft.com/windows/apps/design/signature-experiences/motion.
/// Each one ends and lets go of its property, so nothing is drawn afterwards.
/// </summary>
internal static class Motion
{
    // Milliseconds: a small change, something that goes, something that comes, one colour into another.
    public const int Fade = 83, Leave = 167, Come = 250, Blend = 333;
    // Coming: fast, then slower to its place. Even: the same speed all the way, for what only fades.
    public static readonly KeySpline Coming = new(0, 0, 0, 1), Even = new(0, 0, 1, 1);

    private static double _slower = 1; // 0 = off

    /// <summary>"normal", "slow" or "off", from the settings.</summary>
    public static void Choose(string? speed) => _slower = speed switch { "off" => 0, "slow" => 2, _ => 1 };

    /// <summary>Nobody can see it just now: screen off, full-screen program, battery saver.</summary>
    public static bool Still { get; set; }

    /// <summary>The user wants movement, here and in Windows.</summary>
    public static bool Wanted => _slower > 0 && SystemParameters.ClientAreaAnimation;

    /// <summary>Something may move now.</summary>
    public static bool On => Wanted && !Still;

    /// <summary>One of the times above, longer when the user chose "slow".</summary>
    public static TimeSpan Time(int ms) => TimeSpan.FromMilliseconds(ms * _slower);

    /// <summary>Moves a number to its new value, or sets it at once when movement is off. done comes in both cases.</summary>
    public static void To<T>(T target, DependencyProperty property, double to, int ms, KeySpline? curve = null, double? from = null, Action? done = null)
        where T : DependencyObject, IAnimatable
    {
        var now = from ?? (double)target.GetValue(property);
        target.BeginAnimation(property, null);
        target.SetValue(property, to);
        if (!On) { done?.Invoke(); return; }
        var way = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
        way.KeyFrames.Add(new DiscreteDoubleKeyFrame(now, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        way.KeyFrames.Add(new SplineDoubleKeyFrame(to, KeyTime.FromTimeSpan(Time(ms)), curve ?? Coming));
        if (done != null) way.Completed += (_, _) => done();
        target.BeginAnimation(property, way);
    }

    /// <summary>The same for a colour.</summary>
    public static void To(SolidColorBrush brush, Color to, int ms)
    {
        if ((Color)brush.GetAnimationBaseValue(SolidColorBrush.ColorProperty) == to) return; // there, or on the way
        var now = brush.Color;
        brush.BeginAnimation(SolidColorBrush.ColorProperty, null);
        brush.Color = to;
        if (On && ms > 0) brush.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(now, to, Time(ms)) { FillBehavior = FillBehavior.Stop });
    }
}
