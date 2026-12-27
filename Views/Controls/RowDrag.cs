using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NullWave.Models;
using NullWave.Services;

namespace NullWave.Views.Controls;

/// <summary>
/// Dragging rows of a list to a new place: the dragged rows fade, a line shows where they land, the list scrolls
/// at its edges, and the row settles in after the drop. A row is a control with the class "draggable-row"
/// (styles in ControlStyles.axaml) whose data context is the item.
/// </summary>
internal sealed class RowDrag
{
    private const double Edge = 48, MaxStep = 16; // pixels from the edge where scrolling starts, and pixels per frame at the edge itself

    // Run from code on the one row: in a style, the TranslateTransform.Y animator gives every control a
    // local transform, which then no style can change.
    private static readonly Animation Settle = new()
    {
        Duration = TimeSpan.FromMilliseconds(350),
        Easing = new CubicEaseOut(),
        Children =
        {
            new KeyFrame { Cue = new Cue(0), Setters = { new Setter(Visual.OpacityProperty, 0.2), new Setter(TranslateTransform.YProperty, -8.0) } },
            new KeyFrame { Cue = new Cue(1), Setters = { new Setter(Visual.OpacityProperty, 1.0), new Setter(TranslateTransform.YProperty, 0.0) } },
        },
    };

    private readonly Control _list;
    private readonly DispatcherTimer _scroll;
    private IReadOnlyList<object> _items = [];
    private Control? _dropRow;
    private double _step;

    public RowDrag(Control list)
    {
        _list = list;
        _scroll = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        _scroll.Tick += (_, _) => ScrollStep();
        list.AddHandler(DragDrop.DragOverEvent, OnDragOver, handledEventsToo: true);
        list.AddHandler(DragDrop.DragLeaveEvent, (_, _) => _step = 0, handledEventsToo: true);
    }

    /// <summary>What is being dragged; empty otherwise.</summary>
    public IReadOnlyList<object> Items => _items;

    /// <summary>Runs one drag from the press on the handle to the drop or cancel.</summary>
    public async Task RunAsync(PointerPressedEventArgs press, DataTransfer data, IReadOnlyList<object> items)
    {
        _list.Classes.Set("motion", EffectsTierResolver.Shared.Current != EffectsTier.Minimal);
        _items = items;
        FadeDragged();
        _scroll.Start();
        try { await DragDrop.DoDragDropAsync(press, data, DragDropEffects.Move); }
        finally
        {
            _scroll.Stop();
            _step = 0;
            _items = [];
            FadeDragged();
            Mark(null, false);
        }
    }

    // Cleared on entering another row, not on DragLeave: that also fires between a row's own children.
    /// <summary>Shows the line at the row the drop would land on; null hides it.</summary>
    public void Mark(Control? row, bool below)
    {
        _dropRow?.Classes.Remove("drop-above");
        _dropRow?.Classes.Remove("drop-below");
        _dropRow = row;
        row?.Classes.Add(below ? "drop-below" : "drop-above");
    }

    /// <summary>Plays the settling-in of the moved row, once the list shows it in its new place.</summary>
    public void Land(object item) => Dispatcher.UIThread.Post(() =>
    {
        if (Rows().FirstOrDefault(r => Equals(Item(r), item)) is not { } row) return;
        if (_list.Classes.Contains("motion")) _ = Settle.RunAsync(row);
    }, DispatcherPriority.Background);

    // A fixed row names itself in Tag; the others show the item they are bound to.
    private static object? Item(Control row) => row.Tag as string ?? row.DataContext;

    private IEnumerable<Control> Rows() => _list.GetVisualDescendants().OfType<Control>().Where(c => c.Classes.Contains("draggable-row"));

    // By item, not by control: a long list gives a scrolled-out row's controls to another item.
    private void FadeDragged()
    {
        foreach (var row in Rows()) row.Classes.Set("dragging", _items.Any(i => Equals(i, Item(row))));
    }

    private ScrollViewer? Scroller => _list.FindDescendantOfType<ScrollViewer>() ?? _list.FindAncestorOfType<ScrollViewer>();

    private void OnDragOver(object? sender, DragEventArgs e) =>
        _step = _items.Count > 0 && Scroller is { } s ? ScrollSpeed(e.GetPosition(s).Y, s.Bounds.Height) : 0;

    /// <summary>Pixels to scroll per frame for a pointer at <paramref name="y"/>: nothing in the middle, faster towards an edge, up is negative.</summary>
    internal static double ScrollSpeed(double y, double height)
    {
        var edge = Math.Min(Edge, height / 4); // a small list keeps a calm middle
        if (edge <= 0) return 0;
        if (y < edge) return -MaxStep * Math.Clamp((edge - y) / edge, 0, 1);
        if (y > height - edge) return MaxStep * Math.Clamp((y - height + edge) / edge, 0, 1);
        return 0;
    }

    internal void ScrollStep()
    {
        FadeDragged(); // every frame: after a scroll, also with the wheel, a row shows another item
        if (_step == 0 || Scroller is not { } s) return;
        var y = Math.Clamp(s.Offset.Y + _step, 0, Math.Max(0, s.Extent.Height - s.Viewport.Height));
        if (y == s.Offset.Y) return;
        s.Offset = new Vector(s.Offset.X, y);
    }
}
