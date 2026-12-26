using System;
using System.Diagnostics;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace NullWave.Views.Controls;

/// <summary>
/// OneUI/Material-You squiggle as FILLED shapes: thin groove, translucent tall
/// back-wave, slim solid front-wave (all flat-bottomed), big centred thumb.
/// Crest heights AND spacings vary (AM + FM components); flattens when paused.
/// </summary>
public class WaveSeekBar : RangeBase
{
    public static readonly StyledProperty<bool> IsPlayingProperty =
        AvaloniaProperty.Register<WaveSeekBar, bool>(nameof(IsPlaying));
    public static readonly StyledProperty<bool> AnimateProperty =
        AvaloniaProperty.Register<WaveSeekBar, bool>(nameof(Animate), true);
    public static readonly StyledProperty<IBrush?> WaveBrushProperty =
        AvaloniaProperty.Register<WaveSeekBar, IBrush?>(nameof(WaveBrush));
    public static readonly StyledProperty<IBrush?> GrooveBrushProperty =
        AvaloniaProperty.Register<WaveSeekBar, IBrush?>(nameof(GrooveBrush));
    public static readonly StyledProperty<IBrush?> ThumbBrushProperty =
        AvaloniaProperty.Register<WaveSeekBar, IBrush?>(nameof(ThumbBrush));

    public bool IsPlaying { get => GetValue(IsPlayingProperty); set => SetValue(IsPlayingProperty, value); }
    public bool Animate { get => GetValue(AnimateProperty); set => SetValue(AnimateProperty, value); }
    public IBrush? WaveBrush { get => GetValue(WaveBrushProperty); set => SetValue(WaveBrushProperty, value); }
    public IBrush? GrooveBrush { get => GetValue(GrooveBrushProperty); set => SetValue(GrooveBrushProperty, value); }
    public IBrush? ThumbBrush { get => GetValue(ThumbBrushProperty); set => SetValue(ThumbBrushProperty, value); }
    public static readonly StyledProperty<int> FrameIntervalMsProperty =
    AvaloniaProperty.Register<WaveSeekBar, int>(nameof(FrameIntervalMs), 33);

    public int FrameIntervalMs
    {
        get => GetValue(FrameIntervalMsProperty);
        set => SetValue(FrameIntervalMsProperty, value);
    }

    // --- Geometry: slim band, tall crests, clear echo ---
    private const double ThumbR       = 7.5;
    private const double BaseHeight   = 5.0;   // slim flat band
    private const double StrokeGroove = 3.0;   // thinner than the band
    private const double MaxAmp       = 7.5;   // crest rise above the band
    private const double EchoAmpMult  = 1.50;  // back-wave crests hover above front
    private const double EchoAlpha    = 0.45;  // visible on dark themes
    private const double EchoPhaseOff = 1.25;

    // --- Wave components: 3 carriers + AM envelope + FM wobble => organic ---
    // v7: shorter carriers => ~3 visible humps at half played, ~5 at full,
    // ~2 on short spans. Still broad enough to read as a ribbon, not a zigzag.
    private const double L1 = 62.0,  L2 = 38.0,  L3 = 98.0;           // carrier wavelengths
    private const double L4 = 155.0, L5 = 128.0;                      // FM / AM modulators
    private const double S1 = 0.34,  S2 = 0.60,  S3 = 0.23;           // drift speeds (cycles/s)
    private const double S4 = 0.14,  S5 = 0.09;
    private const double W1 = 0.55,  W2 = 0.25,  W3 = 0.20;

    private readonly DispatcherTimer _timer;
    private Window? _window;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private long _lastTicks;
    private double _p1, _p2, _p3, _p4, _p5;
    private double _amp;
    private bool _dragging;
    private double _dragValue;
    private DateTime _spellUntil;   // Konami egg: while in the future the bar draws NULL instead of the wave

    /// <summary>The value was set from the keyboard or a screen reader (a drag ends with PointerReleased instead).</summary>
    public event EventHandler? Committed;

    static WaveSeekBar() => FocusableProperty.OverrideDefaultValue<WaveSeekBar>(true);

    /// <summary>Exposes the bar to screen readers as a slider.</summary>
    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    // Steps are shares of the range: it is 0..1 for seek and volume and 100..2000 for a fade time.
    /// <summary>Keyboard control: arrows move 5% of the range, Page Up/Down 20%, Home and End jump to the ends. Only without modifier keys.</summary>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        var range = Maximum - Minimum;
        double? next = e.Key switch
        {
            Key.Right or Key.Up => Value + range / 20,
            Key.Left or Key.Down => Value - range / 20,
            Key.PageUp => Value + range / 5,
            Key.PageDown => Value - range / 5,
            Key.Home => Minimum,
            Key.End => Maximum,
            _ => null,
        };
        if (next is { } value && e.KeyModifiers == KeyModifiers.None) { Commit(value); e.Handled = true; }
        base.OnKeyDown(e);
    }

    private void Commit(double value)
    {
        Value = Math.Clamp(value, Minimum, Maximum);
        Committed?.Invoke(this, EventArgs.Empty);
    }

    private sealed class Peer(WaveSeekBar bar) : RangeBaseAutomationPeer(bar), Avalonia.Automation.Provider.IRangeValueProvider
    {
        void Avalonia.Automation.Provider.IRangeValueProvider.SetValue(double value) => bar.Commit(value);
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Slider;
    }

    public WaveSeekBar()
    {
        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(33), DispatcherPriority.Render, OnTick);
        Cursor = new Cursor(StandardCursorType.Hand);
    }

    /// <summary>Updates the timer interval, starts or stops the animation when play, animate or visibility change, and redraws when the value, range or brushes change.</summary>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        
        if (change.Property == FrameIntervalMsProperty)
        {
            _timer.Interval = TimeSpan.FromMilliseconds(FrameIntervalMs);
        }
        
        if (change.Property == IsPlayingProperty || change.Property == AnimateProperty || change.Property == IsVisibleProperty)
            UpdateTimer();

        // While dragging, the reports of the running song must not pull the bar away from the pointer.
        if (change.Property == ValueProperty && _dragging && Math.Abs(Value - _dragValue) > 1e-6) Value = _dragValue;

        if (change.Property == ValueProperty || change.Property == MinimumProperty ||
            change.Property == MaximumProperty || change.Property == WaveBrushProperty ||
            change.Property == GrooveBrushProperty || change.Property == ThumbBrushProperty)
            InvalidateVisual();
    }

    /// <summary>Starts the redraw timer when the bar appears on screen.</summary>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _window = TopLevel.GetTopLevel(this) as Window;
        if (_window != null) _window.PropertyChanged += OnWindowChanged;
        UpdateTimer();
    }

    /// <summary>Stops the redraw timer when the bar leaves the screen.</summary>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        if (_window != null) _window.PropertyChanged -= OnWindowChanged;
        _window = null;
        _timer.Stop();
    }

    private void OnWindowChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == Window.WindowStateProperty) UpdateTimer();
    }

    private void UpdateTimer()
    {
        // A hidden parent does not count: nothing tells when it is shown again. OnTick draws nothing meanwhile.
        if (!Animate || !IsVisible || !this.IsAttachedToVisualTree() || _window?.WindowState == WindowState.Minimized)
        {
            _timer.Stop();
            if (!Animate) { _amp = 0; InvalidateVisual(); }
            return;
        }
        if ((IsPlaying || _amp > 0.02) && !_timer.IsEnabled)
        {
            _lastTicks = _clock.ElapsedTicks;
            _timer.Start();
        }
    }

    // 5x7 dot letters for the Konami egg (FUTURE-DESIGN 8).
    private static readonly string[] NullGlyphs =
    [
        "10001 11001 10101 10011 10001 10001 10001",
        "10001 10001 10001 10001 10001 10001 01110",
        "10000 10000 10000 10000 10000 10000 11111",
        "10000 10000 10000 10000 10000 10000 11111",
    ];

    /// <summary>Draws NULL on the bar for about three seconds, then the wave returns by itself.</summary>
    public void SpellNull()
    {
        _spellUntil = DateTime.UtcNow.AddSeconds(3);
        InvalidateVisual();
        DispatcherTimer.RunOnce(InvalidateVisual, TimeSpan.FromSeconds(3.1));
    }

    private void DrawNull(DrawingContext ctx, IBrush brush, double w, double h)
    {
        double cell = Math.Max(1.5, Math.Min(h - 4, 21) / 7);
        double letterW = 5 * cell, gap = cell * 2;
        double total = 4 * letterW + 3 * gap, x = (w - total) / 2, y = (h - 7 * cell) / 2;
        foreach (var glyph in NullGlyphs)
        {
            var rows = glyph.Split(' ');
            for (int r = 0; r < 7; r++)
                for (int c = 0; c < 5; c++)
                    if (rows[r][c] == '1') ctx.DrawRectangle(brush, null, new Rect(x + c * cell, y + r * cell, cell - 0.5, cell - 0.5));
            x += letterW + gap;
        }
    }

    private void OnTick(object? sender, EventArgs e)
    {
        var now = _clock.ElapsedTicks;
        var dt = Math.Min(0.1, (now - _lastTicks) / (double)Stopwatch.Frequency);
        _lastTicks = now;

        if (IsPlaying)
        {
            _p1 = (_p1 + dt * Math.PI * 2 * S1) % (Math.PI * 2);
            _p2 = (_p2 + dt * Math.PI * 2 * S2) % (Math.PI * 2);
            _p3 = (_p3 + dt * Math.PI * 2 * S3) % (Math.PI * 2);
            _p4 = (_p4 + dt * Math.PI * 2 * S4) % (Math.PI * 2);
            _p5 = (_p5 + dt * Math.PI * 2 * S5) % (Math.PI * 2);
        }

        var target = IsPlaying ? MaxAmp : 0.0;
        _amp += (target - _amp) * Math.Min(1, dt * (IsPlaying ? 6 : 8)); // ~0.35s flatten on pause

        if (!IsPlaying && _amp < 0.02) { _amp = 0; _timer.Stop(); } // flat + idle: stop repaints
        if (IsEffectivelyVisible) InvalidateVisual();
    }

    /// <summary>Crest height (0..amp) at x: 3 carriers, FM-wobbled spacing, AM-varied heights.</summary>
    private double WaveHeight(double x, double amp, double phOff, double wavelengthScale)
    {
        double fm = 0.45 * Math.Sin(2 * Math.PI * x / (L4 * wavelengthScale) + _p4 + phOff * 0.5);
        double n = W1 * Math.Sin(2 * Math.PI * x / (L1 * wavelengthScale) + _p1 + phOff + fm)
                 + W2 * Math.Sin(2 * Math.PI * x / (L2 * wavelengthScale) + _p2 + phOff * 1.7 + fm * 0.6)
                 + W3 * Math.Sin(2 * Math.PI * x / (L3 * wavelengthScale) + _p3 + phOff * 0.6);
        // AM floor raised to 0.40 so "suppressed" crests stay visible as short humps
        double am = 0.70 + 0.30 * Math.Sin(2 * Math.PI * x / (L5 * wavelengthScale) + _p5 + phOff * 1.3);
        double s = 0.5 + 0.5 * n;
        return amp * am * Math.Pow(s, 1.1);
    }

    /// <summary>Draws a flat groove for the unplayed part, two layered animated waves for the played part (tapered to a flat band at both ends), and the thumb knob (larger while dragging).</summary>
    public override void Render(DrawingContext ctx)
    {
        double w = Bounds.Width, h = Bounds.Height;
        if (w <= 0 || h <= 0) return;

        ctx.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, h)); // hit-test surface

        var range = Maximum - Minimum;
        var frac = range > 0 ? Math.Clamp((Value - Minimum) / range, 0, 1) : 0;
        double x0 = ThumbR, x1 = w - ThumbR;
        double midY = h / 2;
        double yBottom = midY + BaseHeight / 2.0;   // ALWAYS-FLAT bottom edge
        double px = x0 + (x1 - x0) * frac;

        var wave   = WaveBrush   ?? Brushes.White;
        var groove = GrooveBrush ?? Brushes.Gray;
        var thumb  = ThumbBrush  ?? wave;

        if (DateTime.UtcNow < _spellUntil) { DrawNull(ctx, wave, w, h); return; }

        // Layer 1: unplayed groove
        if (px < x1)
            ctx.DrawLine(new Pen(groove, StrokeGroove, lineCap: PenLineCap.Round),
                         new Point(px, midY), new Point(x1, midY));

        // Layers 2+3: filled waves, tapered to the flat band at both ends.
        // Wavelength scales with played width (clamped) so short spans still show humps.
        if (px - x0 > 1)
        {
            double played = px - x0;
            double wScale = Math.Clamp(played / 240.0, 0.50, 1.0);
            FillWave(ctx, wave, EchoAlpha, x0, px, yBottom, _amp * EchoAmpMult, EchoPhaseOff, wScale);
            FillWave(ctx, wave, 1.0,       x0, px, yBottom, _amp,              0.0,         wScale);
            double capR = BaseHeight / 2.0;
            ctx.DrawEllipse(wave, null, new Rect(x0 - capR, midY - capR, capR * 2, capR * 2));
        }
        else if (px - x0 > 0)
        {
            double capR = BaseHeight / 2.0;
            ctx.DrawEllipse(wave, null, new Rect(x0 - capR, midY - capR, capR * 2, capR * 2));
        }

        // Thumb knob on the baseline
        var r = _dragging ? ThumbR + 2 : ThumbR;
        ctx.DrawEllipse(thumb, null, new Rect(px - r, midY - r, r * 2, r * 2));
    }

    /// <summary>Fills the region between the flat bottom edge and a wavy top edge.</summary>
    private void FillWave(DrawingContext ctx, IBrush brush, double opacity,
                          double xa, double xb, double yBottom, double amp, double phOff, double wScale)
    {
        var geo = new StreamGeometry();
        using (var g = geo.Open())
        {
            double width = xb - xa;
            int steps = Math.Max((int)(width / 2.5), 16); // finer sampling for shorter waves

            g.BeginFigure(new Point(xa, yBottom - BaseHeight), true);
            for (int i = 1; i <= steps; i++)
            {
                double t = (double)i / steps;
                double x = xa + width * t;
                double taper = Math.Sin(Math.PI * t);          // 0 at both ends -> flat joins
                double y = yBottom - BaseHeight - WaveHeight(x, amp, phOff, wScale) * taper;
                g.LineTo(new Point(x, y));
            }
            g.LineTo(new Point(xb, yBottom));                  // right edge down to flat bottom
            g.LineTo(new Point(xa, yBottom));                  // flat bottom edge back to start
            g.EndFigure(true);
        }

        if (opacity >= 1.0)
        {
            ctx.DrawGeometry(brush, null, geo);
        }
        else
        {
            using (ctx.PushOpacity(opacity))
                ctx.DrawGeometry(brush, null, geo);
        }
    }

    private void SetFromX(double x)
    {
        var track = Math.Max(1, Bounds.Width - ThumbR * 2);
        Value = _dragValue = Minimum + Math.Clamp((x - ThumbR) / track, 0, 1) * (Maximum - Minimum);
    }

    /// <summary>Left button down: starts a drag and sets the value from the pointer position.</summary>
    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        e.Pointer.Capture(this);
        SetFromX(e.GetPosition(this).X); // not marked handled: MiniPlayerView.OnSeekPressed still fires
        _dragging = true;
        InvalidateVisual();
    }

    /// <summary>While dragging, follows the pointer.</summary>
    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_dragging) SetFromX(e.GetPosition(this).X);
    }

    /// <summary>Ends the drag and releases the pointer capture.</summary>
    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_dragging) e.Pointer.Capture(null);
        _dragging = false;
        InvalidateVisual();
    }

    /// <summary>Ends the drag if the pointer was taken away.</summary>
    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        _dragging = false;
        InvalidateVisual();
    }
}