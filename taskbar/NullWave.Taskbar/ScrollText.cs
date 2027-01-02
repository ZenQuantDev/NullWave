using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace NullWave.Taskbar;

/// <summary>One line of text. Too long for its room: cut with "…", and it scrolls there and back once when asked.</summary>
internal sealed class ScrollText : Decorator
{
    private readonly double _wait, _speed; // seconds before it moves, points a second
    private readonly TextBlock _text = new() { TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly TranslateTransform _move = new();
    private double _full; // how wide the whole text is
    private bool _moving;
    private object? _way; // the newest movement; an older one that ends says nothing

    public ScrollText(double wait = 1.5, double speed = 30)
    {
        (_wait, _speed) = (wait, speed);
        ClipToBounds = true;
        _text.RenderTransform = _move;
        Child = _text;
    }

    /// <summary>The user wants it, and it can be seen.</summary>
    public bool Allowed { get; set; }

    public string? Text
    {
        set
        {
            if (_text.Text == (value ?? "")) return;
            Rest();
            _text.Text = value ?? "";
            InvalidateMeasure(); // the text itself is always measured without an end
            Run();
        }
    }

    /// <summary>Does nothing when the text fits, or while it already moves.</summary>
    public void Run() => Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => // its room is known only after the layout
    {
        var hidden = _full - ActualWidth;
        if (!Allowed || !Motion.On || _moving || !IsVisible || ActualWidth <= 0 || hidden < 1) return;
        _moving = true;
        InvalidateMeasure();
        var (wait, there) = (TimeSpan.FromSeconds(_wait), TimeSpan.FromSeconds(hidden / _speed));
        var way = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
        way.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        way.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, KeyTime.FromTimeSpan(wait)));
        way.KeyFrames.Add(new LinearDoubleKeyFrame(-hidden, KeyTime.FromTimeSpan(wait + there)));
        way.KeyFrames.Add(new DiscreteDoubleKeyFrame(-hidden, KeyTime.FromTimeSpan(wait + there + wait)));
        way.KeyFrames.Add(new SplineDoubleKeyFrame(0, KeyTime.FromTimeSpan(wait + there + wait + Motion.Time(Motion.Blend)), Motion.Coming));
        Timeline.SetDesiredFrameRate(way, 30);
        _way = way;
        way.Completed += (_, _) => { if (_way == way) Rest(); };
        _move.BeginAnimation(TranslateTransform.XProperty, way);
    });

    /// <summary>Back to the start, cut with "…" again.</summary>
    public void Rest()
    {
        if (!_moving) return;
        _moving = false;
        _move.BeginAnimation(TranslateTransform.XProperty, null);
        InvalidateMeasure();
    }

    protected override Size MeasureOverride(Size room)
    {
        _text.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        _full = _text.DesiredSize.Width;
        if (_full > room.Width && !_moving) _text.Measure(room); // this cuts it
        return new Size(Math.Min(_full, room.Width), _text.DesiredSize.Height);
    }

    protected override Size ArrangeOverride(Size room)
    {
        _text.Arrange(new Rect(0, 0, _moving ? _full : room.Width, room.Height));
        return room;
    }
}
