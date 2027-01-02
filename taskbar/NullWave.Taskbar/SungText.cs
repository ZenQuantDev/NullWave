using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace NullWave.Taskbar;

/// <summary>The line that is sung now. It never moves: what does not fit comes part by part, in the time the line is sung (SungParts).</summary>
internal sealed class SungText : Decorator
{
    private readonly TextBlock _text = new() { TextWrapping = TextWrapping.Wrap };
    private readonly Stopwatch _since = new(); // since the line began, without the time the music was paused
    private readonly DispatcherTimer _next = new();
    private SungLine _line = new();
    private List<string> _parts = [];
    private double _width = -1, _rowHeight; // the room the parts were made for
    private string? _shown;

    /// <summary>rows: as many rows of text it takes, always, so that nothing around it jumps.</summary>
    public SungText(int rows, bool centred)
    {
        Rows = rows;
        if (centred) _text.TextAlignment = TextAlignment.Center;
        ClipToBounds = true;
        Child = _text;
        _next.Tick += (_, _) => Part();
        Unloaded += (_, _) => _next.Stop();
    }

    public int Rows { get; }

    public void Show(SungLine line, bool playing)
    {
        if ((line.Line, line.Text) != (_line.Line, _line.Text)) // the number too: the same words may come twice in a row
        {
            _since.Reset();
            _width = -1;
            _shown = null;
            InvalidateMeasure();
        }
        _line = line;
        if (playing == _since.IsRunning) return;
        if (playing) _since.Start(); else _since.Stop();
        Part();
    }

    /// <summary>The part whose time it is, and a timer for the next one.</summary>
    private void Part()
    {
        _next.Stop();
        if (_parts.Count == 0) return; // not measured yet
        var (part, left) = SungParts.At(_parts, SungParts.Time(_line.Text ?? "", _line.Seconds), _since.Elapsed.TotalSeconds);
        _text.Text = _parts[part];
        if (_shown != _parts[part]) Motion.To(_text, OpacityProperty, 1, Motion.Come, Motion.Even, from: 0.2);
        _shown = _parts[part];
        if (left <= 0 || !_since.IsRunning) return;
        _next.Interval = TimeSpan.FromSeconds(left + 0.01);
        _next.Start();
    }

    protected override Size MeasureOverride(Size room)
    {
        if (room.Width != _width)
        {
            _width = room.Width;
            _rowHeight = HeightOf("X", room.Width);
            _parts = SungParts.Split(_line.Text ?? "", part => HeightOf(part, room.Width) < (Rows + 0.5) * _rowHeight);
            Part();
        }
        _text.Measure(new Size(room.Width, double.PositiveInfinity));
        return new Size(Math.Min(_text.DesiredSize.Width, room.Width), Rows * _rowHeight);
    }

    private double HeightOf(string text, double width)
    {
        _text.Text = text;
        _text.Measure(new Size(width, double.PositiveInfinity));
        return _text.DesiredSize.Height;
    }
}
