using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;

namespace NullWave.Views.Controls;

/// <summary>
/// Cards in as many equal columns as fit (each at least <see cref="MinColumnWidth"/> wide); each card drops into
/// the shortest column, so cards of different heights pack without gaps. One column on narrow windows;
/// never more columns than cards. With <see cref="GroupSections"/>, a "section-label" heading and everything
/// after it up to the next heading move together as one block, so a settings page needs no extra markup; settings cards
/// that follow each other in a block are drawn as one box with a line between them.
/// With <see cref="EqualRows"/> cards go row by row instead: all in a row get the same height, and a few cards keep
/// the width they would have in a full row.
/// </summary>
public sealed class AutoFitPanel : Panel
{
    public static readonly StyledProperty<double> MinColumnWidthProperty =
        AvaloniaProperty.Register<AutoFitPanel, double>(nameof(MinColumnWidth), 360);
    public static readonly StyledProperty<double> SpacingProperty =
        AvaloniaProperty.Register<AutoFitPanel, double>(nameof(Spacing), 16);
    public static readonly StyledProperty<bool> GroupSectionsProperty =
        AvaloniaProperty.Register<AutoFitPanel, bool>(nameof(GroupSections));
    public static readonly StyledProperty<bool> EqualRowsProperty =
        AvaloniaProperty.Register<AutoFitPanel, bool>(nameof(EqualRows));

    static AutoFitPanel() => AffectsMeasure<AutoFitPanel>(MinColumnWidthProperty, SpacingProperty, GroupSectionsProperty, EqualRowsProperty);

    public double MinColumnWidth { get => GetValue(MinColumnWidthProperty); set => SetValue(MinColumnWidthProperty, value); }
    public double Spacing { get => GetValue(SpacingProperty); set => SetValue(SpacingProperty, value); }
    public bool GroupSections { get => GetValue(GroupSectionsProperty); set => SetValue(GroupSectionsProperty, value); }
    public bool EqualRows { get => GetValue(EqualRowsProperty); set => SetValue(EqualRowsProperty, value); }

    // Never more columns than cards, so two cards share the width instead of leaving empty columns (CSS auto-fit).
    internal static int ColumnsFor(double width, double minColumn, double spacing, int count = int.MaxValue) =>
        double.IsInfinity(width) || minColumn <= 0 ? 1 : Math.Clamp((int)((width + spacing) / (minColumn + spacing)), 1, Math.Max(1, count));

    /// <summary>Visible children as blocks: one each, or one per section heading when grouping.</summary>
    internal static List<List<T>> Blocks<T>(IEnumerable<T> children, Func<T, bool> isHeading, bool group)
    {
        var blocks = new List<List<T>>();
        foreach (var c in children)
        {
            if (!group || blocks.Count == 0 || isHeading(c)) blocks.Add([]);
            blocks[^1].Add(c);
        }
        return blocks;
    }

    private List<List<Control>> Blocks()
    {
        var shown = new List<Control>();
        foreach (var c in Children) if (c.IsVisible) shown.Add(c);
        return Blocks(shown, c => c.Classes.Contains("section-label"), GroupSections);
    }

    // The looks are in ControlStyles.axaml (Border.settings-card.joined-above / .joined-below).
    private static void JoinCards(List<List<Control>> blocks)
    {
        // An ItemsControl puts each card in a presenter.
        static Control? Card(Control c) => (c is ContentPresenter p ? p.Child : c) is Border b && b.Classes.Contains("settings-card") ? b : null;
        foreach (var block in blocks)
        {
            var cards = block.ConvertAll(Card);
            for (var i = 0; i < cards.Count; i++)
            {
                cards[i]?.Classes.Set("joined-above", i > 0 && cards[i - 1] != null);
                cards[i]?.Classes.Set("joined-below", i + 1 < cards.Count && cards[i + 1] != null);
            }
        }
    }

    protected override Size MeasureOverride(Size available)
    {
        var blocks = Blocks();
        // Items that collapse to nothing (a template whose content is hidden) take no column.
        // Measured at the width they will most likely get, not at a trial width: a second width in the same pass costs the whole
        // layout twice, and Avalonia then forgets to place rows again whose text has changed (texts were cut off after a language change).
        var (_, trial) = Columns(available.Width, blocks.Count);
        foreach (var b in blocks) foreach (var c in b) c.Measure(new Size(trial, double.PositiveInfinity));
        blocks.RemoveAll(b => b.TrueForAll(c => c.DesiredSize.Height <= 0));
        if (GroupSections) JoinCards(blocks);
        return Layout(blocks, available.Width, arrange: false);
    }

    protected override Size ArrangeOverride(Size final)
    {
        var blocks = Blocks();
        blocks.RemoveAll(b => b.TrueForAll(c => c.DesiredSize.Height <= 0));
        foreach (var c in Children) if (!c.IsVisible || c.DesiredSize.Height <= 0) c.Arrange(default);
        Layout(blocks, final.Width, arrange: true);
        return final;
    }

    private (int Count, double Width) Columns(double width, int blocks)
    {
        var cols = ColumnsFor(width, MinColumnWidth, Spacing, EqualRows ? int.MaxValue : blocks);
        return (cols, double.IsInfinity(width) ? MinColumnWidth : (width - Spacing * (cols - 1)) / cols);
    }

    private Size Layout(List<List<Control>> blocks, double width, bool arrange)
    {
        var (cols, colWidth) = Columns(width, blocks.Count);
        if (EqualRows) return LayoutRows(blocks, width, cols, colWidth, arrange);
        var heights = new double[cols];
        var used = new bool[cols];
        foreach (var block in blocks)
        {
            var col = 0;
            for (var i = 1; i < cols; i++) if (heights[i] < heights[col]) col = i;
            // A heading's top margin spaces it from the block above; at the top of a column it would only misalign the columns.
            var y = GroupSections ? used[col] ? heights[col] : -block[0].Margin.Top : used[col] ? heights[col] + Spacing : 0;
            foreach (var c in block)
            {
                if (!arrange) c.Measure(new Size(colWidth, double.PositiveInfinity));
                else c.Arrange(new Rect(col * (colWidth + Spacing), y, colWidth, c.DesiredSize.Height));
                y += c.DesiredSize.Height;
            }
            heights[col] = y;
            used[col] = true;
        }
        var total = 0.0;
        foreach (var h in heights) total = Math.Max(total, h);
        return new Size(double.IsInfinity(width) ? colWidth : width, total);
    }

    private Size LayoutRows(List<List<Control>> blocks, double width, int cols, double colWidth, bool arrange)
    {
        var y = 0.0;
        for (var start = 0; start < blocks.Count; start += cols)
        {
            var row = blocks.GetRange(start, Math.Min(cols, blocks.Count - start)).ConvertAll(b => b[0]); // one card per block without GroupSections
            if (!arrange) foreach (var c in row) c.Measure(new Size(colWidth, double.PositiveInfinity));
            var height = 0.0;
            foreach (var c in row) height = Math.Max(height, c.DesiredSize.Height);
            if (start > 0) y += Spacing;
            if (arrange) for (var i = 0; i < row.Count; i++) row[i].Arrange(new Rect(i * (colWidth + Spacing), y, colWidth, height));
            y += height;
        }
        return new Size(double.IsInfinity(width) ? colWidth : width, y);
    }
}
