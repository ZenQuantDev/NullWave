using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using NullWave.Helpers;

namespace NullWave.Taskbar;

/// <summary>NullWave's seek bar, drawn with WPF. The shape comes from WaveShape, which the main window uses too.</summary>
internal sealed class Wave : FrameworkElement
{
    private readonly WaveShape _shape = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly DispatcherTimer _timer;
    private readonly Action<double> _seek;
    private readonly bool _slim;
    private readonly double _thumb, _band, _rise; // the knob, the height of the line, the part of the shape's own height
    private double _value, _length;     // the place in the song, 0 to 1, and its length in seconds
    private double? _dragged, _level;   // shown instead of _value: the place under the mouse, or the volume
    private bool _playing, _still, _flat;

    /// <summary>slim: in the taskbar, low on the lower edge behind the names, with a knob only under the mouse and without the keyboard.</summary>
    public Wave(Action<double> seek, bool slim)
    {
        (_seek, _slim) = (seek, slim);
        (_thumb, _band, _rise) = slim ? (3.5, 2.5, 0.5) : (6, WaveShape.BaseHeight, 1);
        Focusable = !slim;
        Cursor = Cursors.Hand;
        FocusVisualStyle = null; // the knob grows instead
        MouseEnter += (_, _) => InvalidateVisual();
        MouseLeave += (_, _) => InvalidateVisual();
        IsKeyboardFocusedChanged += (_, _) => InvalidateVisual();
        // 15 pictures a second, as NullWave does on weak PCs: this one runs all day.
        _timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(66) };
        _timer.Tick += (_, _) =>
        {
            var seconds = Math.Min(0.2, _clock.Elapsed.TotalSeconds);
            _clock.Restart();
            if (!_shape.Advance(seconds, _playing)) _timer.Stop();
            if (_playing && _length > 0) _value = Math.Min(1, _value + seconds / _length); // NullWave says the place only once a second
            InvalidateVisual();
        };
        IsVisibleChanged += (_, _) => Run();
        Unloaded += (_, _) => _timer.Stop();
    }

    /// <summary>What NullWave says, about once a second; in between the line moves on by itself (see the timer above).</summary>
    public void Show(double value, bool playing, double length)
    {
        value = Math.Max(0, Math.Min(1, value));
        _value = _timer.IsEnabled ? WaveShape.Follow(_value, value, length) : value;
        (_playing, _length) = (playing, length);
        Run();
        InvalidateVisual();
    }

    // The played part, the wave behind it, and the part that is still to come.
    private readonly SolidColorBrush _full = new(Colors.White), _echo = new(Colors.White) { Opacity = WaveShape.EchoAlpha }, _rest = new(Colors.White) { Opacity = 0.25 };

    /// <summary>All three parts take the colour; they differ only in how much shines through.</summary>
    public void Colour(Color colour) { foreach (var brush in new[] { _full, _echo, _rest }) Motion.To(brush, colour, Motion.Blend); }

    /// <summary>The volume, shown in place of the song for a moment; null: the song again.</summary>
    public double? Level { set { if (_level == value) return; _level = value; InvalidateVisual(); } }

    /// <summary>A plain line; it moves only when NullWave says so.</summary>
    public bool Flat { set { if (_flat == value) return; _flat = value; Run(); InvalidateVisual(); } }

    /// <summary>Nobody can see it just now (a full-screen game): do not move.</summary>
    public bool Still { set { if (_still == value) return; _still = value; Run(); } }

    protected override AutomationPeer OnCreateAutomationPeer() => new FrameworkElementAutomationPeer(this);

    /// <summary>Starts or stops the pictures. Only while something moves and can be seen.</summary>
    private void Run()
    {
        if (_flat || !Motion.Wanted) _shape.Flatten();
        var run = IsVisible && !_still && !_flat && Motion.Wanted && (_playing || _shape.Amp > 0);
        if (run && !_timer.IsEnabled) _clock.Restart();
        _timer.IsEnabled = run;
    }

    protected override void OnRender(DrawingContext drawing)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w <= 2 * _thumb) return;
        drawing.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, h)); // the whole height can be clicked
        double x0 = _thumb, x1 = w - _thumb, now = x0 + (x1 - x0) * (_dragged ?? _level ?? _value), y = _slim ? h - _thumb : h / 2, top = y - _band / 2;
        var line = new Pen(_rest, _slim ? 2 : 3) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        if (now < x1) drawing.DrawLine(line, new Point(now, y), new Point(x1, y));
        if (now - x0 > 1)
        {
            var amp = _level != null && _dragged == null ? 0 : _shape.Amp * _rise;
            Fill(drawing, _echo, x0, now, top, amp * WaveShape.EchoAmpMult, WaveShape.EchoPhaseOff);
            Fill(drawing, _full, x0, now, top, amp, 0);
        }
        drawing.DrawEllipse(_full, null, new Point(x0, y), _band / 2, _band / 2);
        var knob = _slim && !IsMouseOver && _dragged == null ? _band / 2 : IsKeyboardFocused ? _thumb + 2 : _thumb;
        drawing.DrawEllipse(_full, null, new Point(now, y), knob, knob);
    }

    /// <summary>One wave between two places: crests above, a straight edge below, flat at both ends so that it joins the line.</summary>
    private void Fill(DrawingContext drawing, Brush brush, double from, double to, double top, double amp, double phase)
    {
        var shape = new StreamGeometry();
        using (var g = shape.Open())
        {
            var (width, scale) = (to - from, Math.Max(0.5, Math.Min(1, (to - from) / 240)));
            var steps = Math.Max((int)(width / 2.5), 16);
            g.BeginFigure(new Point(from, top), true, true);
            for (var i = 1; i <= steps; i++)
            {
                var (part, x) = ((double)i / steps, from + width * i / steps);
                g.LineTo(new Point(x, top - _shape.Height(x, amp, phase, scale) * Math.Sin(Math.PI * part)), false, false);
            }
            g.LineTo(new Point(to, top + _band), false, false);
            g.LineTo(new Point(from, top + _band), false, false);
        }
        drawing.DrawGeometry(brush, null, shape);
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        if (_level != null) return; // it shows the volume now: the song must not jump
        e.Handled = CaptureMouse();
        Drag(e);
    }

    protected override void OnMouseMove(MouseEventArgs e) { if (IsMouseCaptured) Drag(e); }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if (!IsMouseCaptured) return;
        e.Handled = true;
        var value = _dragged;
        ReleaseMouseCapture();
        if (value is { } at) Seek(at);
    }

    protected override void OnLostMouseCapture(MouseEventArgs e) => _dragged = null;

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key is not (Key.Left or Key.Right)) return;
        e.Handled = true;
        Seek(Math.Max(0, Math.Min(1, _value + (e.Key == Key.Right ? 0.05 : -0.05))));
    }

    private void Drag(MouseEventArgs e)
    {
        _dragged = Math.Max(0, Math.Min(1, (e.GetPosition(this).X - _thumb) / Math.Max(1, ActualWidth - 2 * _thumb)));
        InvalidateVisual();
    }

    private void Seek(double at)
    {
        _value = at; // until NullWave answers
        InvalidateVisual();
        _seek(at);
    }
}
