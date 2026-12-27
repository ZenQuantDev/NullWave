using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NullWave.ViewModels;
using NullWave.Views.Controls;
using Xunit;

namespace NullWave.Tests;

[Collection("Database")]
public sealed class LyricsViewStyleTests
{
    [Theory]
    [InlineData(false, 1.18)]
    [InlineData(true, 1.08)] // the full-screen player
    public Task The_line_being_sung_is_larger_than_the_others(bool stage, double size) => SettingsViewBindingTests.Session.Dispatch(() =>
    {
        var view = new LyricsView { IsStage = stage };
        var window = new Window { Width = 500, Height = 600, Content = view };
        window.Show();
        var lines = view.FindControl<ItemsControl>("LinesList")!;
        var sung = new LyricsLineItem("sung");
        lines.ItemsSource = new[] { sung, new LyricsLineItem("other") };
        ((Control)lines.Parent!).IsVisible = true;
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();

        sung.IsCurrent = true;
        Dispatcher.UIThread.RunJobs();

        var texts = lines.GetVisualDescendants().OfType<TextBlock>().ToList();
        double Scale(string text) => texts.Single(t => t.Text == text).RenderTransform?.Value.M11 ?? 1;
        var t = texts.Single(x => x.Text == "sung");
        Assert.Equal((size, 1.0), (System.Math.Round(Scale("sung"), 3), System.Math.Round(Scale("other"), 3)));
        window.Close();
    }, CancellationToken.None);

    // An animation on TranslateTransform.Y made Avalonia give every control a transform of its own,
    // which no style could then change (the sung line, the pressed buttons).
    [Fact]
    public Task The_landed_row_animates_and_leaves_other_controls_to_their_styles() => SettingsViewBindingTests.Session.Dispatch(() =>
    {
        var row = new TextBlock { Text = "row", DataContext = "row", Classes = { "draggable-row" } };
        var other = new TextBlock { Text = "other" };
        var list = new StackPanel { Classes = { "motion" }, Children = { row, other } };
        var window = new Window { Width = 200, Height = 200, Content = list };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        Assert.Null(other.RenderTransform);

        new RowDrag(list).Land("row");
        Dispatcher.UIThread.RunJobs();
        Avalonia.Headless.AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();

        Assert.True(row.RenderTransform?.Value.M32 < 0, $"the row did not move: {row.RenderTransform?.Value}");
        window.Close();
    }, CancellationToken.None);
}
