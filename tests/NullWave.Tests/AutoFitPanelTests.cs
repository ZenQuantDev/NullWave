using NullWave.Views.Controls;
using Xunit;

namespace NullWave.Tests;

public class AutoFitPanelTests
{
    [Theory]
    [InlineData(300, 1)]   // narrower than one column still gets one
    [InlineData(816, 2)]   // exactly two 400 px columns + 16 gap
    [InlineData(1231, 2)]
    [InlineData(1232, 3)]
    [InlineData(double.PositiveInfinity, 1)]
    public void Columns_are_as_many_as_fit(double width, int columns) =>
        Assert.Equal(columns, AutoFitPanel.ColumnsFor(width, 400, 16));

    [Fact]
    public void Two_cards_share_a_wide_row_instead_of_leaving_empty_columns() =>
        Assert.Equal(2, AutoFitPanel.ColumnsFor(1800, 400, 16, count: 2));

    [Fact]
    public void Equal_rows_share_the_height_and_a_single_card_keeps_the_column_width()
    {
        AutoFitPanel Laid(params double[] heights)
        {
            var panel = new AutoFitPanel { MinColumnWidth = 100, Spacing = 10, EqualRows = true };
            foreach (var h in heights) panel.Children.Add(new Avalonia.Controls.Border { Child = new Avalonia.Controls.Border { Height = h } });
            panel.Measure(new Avalonia.Size(320, double.PositiveInfinity));
            panel.Arrange(new Avalonia.Rect(panel.DesiredSize));
            return panel;
        }

        Assert.Equal(new Avalonia.Rect(0, 0, 100, 20), Laid(20).Children[0].Bounds);
        var four = Laid(20, 50, 30, 40);
        Assert.All(four.Children.Take(3), c => Assert.Equal(50, c.Bounds.Height));
        Assert.Equal(new Avalonia.Rect(0, 60, 100, 40), four.Children[3].Bounds);
        Assert.Equal(100, four.DesiredSize.Height);
    }

    [Fact]
    public void A_heading_and_the_cards_under_it_move_as_one_block()
    {
        var blocks = AutoFitPanel.Blocks(["intro", "#A", "a1", "a2", "#B", "b1"], s => s.StartsWith("#"), group: true);
        Assert.Equal(["intro", "#A a1 a2", "#B b1"], blocks.Select(b => string.Join(" ", b)));
        Assert.Equal(6, AutoFitPanel.Blocks(["intro", "#A", "a1", "a2", "#B", "b1"], s => s.StartsWith("#"), group: false).Count);
    }
}
