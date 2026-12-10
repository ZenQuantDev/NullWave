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
    public void A_heading_and_the_cards_under_it_move_as_one_block()
    {
        var blocks = AutoFitPanel.Blocks(["intro", "#A", "a1", "a2", "#B", "b1"], s => s.StartsWith("#"), group: true);
        Assert.Equal(["intro", "#A a1 a2", "#B b1"], blocks.Select(b => string.Join(" ", b)));
        Assert.Equal(6, AutoFitPanel.Blocks(["intro", "#A", "a1", "a2", "#B", "b1"], s => s.StartsWith("#"), group: false).Count);
    }
}
