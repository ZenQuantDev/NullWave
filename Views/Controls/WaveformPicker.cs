using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

namespace NullWave.Views.Controls;

/// <summary>
/// The track editor's time picker: draws a waveform with marks on it. A left click reports the time under the pointer, a right click
/// the same with <c>secondary</c> set. It only reports; the dialog decides what a click means.
/// </summary>
public sealed class WaveformPicker : Control
{
    public static readonly StyledProperty<IReadOnlyList<float>?> PeaksProperty = AvaloniaProperty.Register<WaveformPicker, IReadOnlyList<float>?>(nameof(Peaks));
    public static readonly StyledProperty<TimeSpan> DurationProperty = AvaloniaProperty.Register<WaveformPicker, TimeSpan>(nameof(Duration));
    public static readonly StyledProperty<IReadOnlyList<TimeSpan>?> MarksProperty = AvaloniaProperty.Register<WaveformPicker, IReadOnlyList<TimeSpan>?>(nameof(Marks));

    public static readonly StyledProperty<(TimeSpan From, TimeSpan To)?> RegionProperty = AvaloniaProperty.Register<WaveformPicker, (TimeSpan From, TimeSpan To)?>(nameof(Region));

    static WaveformPicker() => AffectsRender<WaveformPicker>(PeaksProperty, DurationProperty, MarksProperty, RegionProperty);

    public WaveformPicker() => ActualThemeVariantChanged += (_, _) => InvalidateVisual();

    /// <summary>The part that will be kept, shaded behind the waveform.</summary>
    public (TimeSpan From, TimeSpan To)? Region { get => GetValue(RegionProperty); set => SetValue(RegionProperty, value); }

    private IBrush ThemeBrush(string key) => this.TryFindResource(key, ActualThemeVariant, out var v) && v is IBrush b ? b : Brushes.Gray;

    public IReadOnlyList<float>? Peaks { get => GetValue(PeaksProperty); set => SetValue(PeaksProperty, value); }
    public TimeSpan Duration { get => GetValue(DurationProperty); set => SetValue(DurationProperty, value); }
    public IReadOnlyList<TimeSpan>? Marks { get => GetValue(MarksProperty); set => SetValue(MarksProperty, value); }

    /// <summary>A click: the time under the pointer and whether it was the right button.</summary>
    public event Action<TimeSpan, bool>? Picked;

    /// <summary>The time at x pixels of a view <paramref name="width"/> wide, kept inside the track.</summary>
    public static TimeSpan TimeAt(double x, double width, TimeSpan duration) =>
        width <= 0 ? TimeSpan.Zero : duration * Math.Clamp(x / width, 0, 1);

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (Duration <= TimeSpan.Zero) return;
        var point = e.GetCurrentPoint(this);
        if (!point.Properties.IsLeftButtonPressed && !point.Properties.IsRightButtonPressed) return;
        Picked?.Invoke(TimeAt(point.Position.X, Bounds.Width, Duration), point.Properties.IsRightButtonPressed);
        e.Handled = true;
    }

    public override void Render(DrawingContext context)
    {
        var w = Bounds.Width;
        var h = Bounds.Height;
        context.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, h));   // so the whole area takes clicks
        var mid = h / 2;
        if (Region is { } region && Duration > TimeSpan.Zero)
        {
            var left = Math.Clamp(region.From / Duration, 0, 1) * w;
            var right = Math.Clamp(region.To / Duration, 0, 1) * w;
            if (right > left) context.DrawRectangle(ThemeBrush("BrushAccentDim"), null, new Rect(left, 0, right - left, h));
        }
        var wave = new Pen(ThemeBrush("BrushAccent"), 1);
        if (Peaks is { Count: > 0 } peaks && w > 0)
        {
            for (var x = 0; x < (int)w; x++)
            {
                var amp = peaks[Math.Min(peaks.Count - 1, (int)((long)x * peaks.Count / w))] * (mid - 2);
                context.DrawLine(wave, new Point(x + 0.5, mid - amp), new Point(x + 0.5, mid + amp + 1));
            }
        }
        else context.DrawLine(new Pen(ThemeBrush("BrushTextMuted"), 1), new Point(0, mid), new Point(w, mid));
        if (Marks is { } marks && Duration > TimeSpan.Zero)
        {
            var markPen = new Pen(ThemeBrush("BrushRed"), 2);
            foreach (var m in marks)
            {
                var x = Math.Clamp(m / Duration, 0, 1) * w;
                context.DrawLine(markPen, new Point(x, 0), new Point(x, h));
            }
        }
    }
}
