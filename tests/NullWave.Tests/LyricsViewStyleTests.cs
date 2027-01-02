using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Headless;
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

    // The owner never saw them: a style for "UserControl" does not reach LyricsView, and nothing said where to point.
    [Theory]
    [InlineData(false, 1, 1)]
    [InlineData(true, 0, 1)] // the full-screen player: only with the pointer over the lyrics
    public Task The_timing_buttons_can_be_seen(bool stage, double alone, double pointedAt) => SettingsViewBindingTests.Session.Dispatch(() =>
    {
        var view = new LyricsView { IsStage = stage };
        var window = new Window { Width = 500, Height = 600, Content = view };
        window.Show();
        var row = view.FindControl<StackPanel>("TimingRow")!;
        row.Transitions = null;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(alone, row.Opacity);

        window.MouseMove(new Avalonia.Point(250, 300));
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(pointedAt, row.Opacity);
        window.Close();
    }, CancellationToken.None);

    // Every view has its own type, so "UserControl.x" matches none of them and the style does nothing, without a warning.
    [Fact]
    public void No_style_asks_for_a_plain_UserControl()
    {
        var bad = new[] { "Views", "Themes" }.SelectMany(d => System.IO.Directory.EnumerateFiles(System.IO.Path.Combine(NullWave.Tests.Support.RepoFiles.Root, d), "*.axaml", System.IO.SearchOption.AllDirectories))
            .Where(f => System.Text.RegularExpressions.Regex.IsMatch(System.IO.File.ReadAllText(f), "Selector=\"([^\"]*[ ,])?UserControl[.:#\\[ \"]"));
        Assert.Empty(bad);
    }

    // Without a type in front, Avalonia watches every control above each control the style could be for; opening a page took a quarter longer.
    [Fact]
    public void No_style_watches_every_control_above()
    {
        var bad = new[] { "Views", "Themes" }.SelectMany(d => System.IO.Directory.EnumerateFiles(System.IO.Path.Combine(NullWave.Tests.Support.RepoFiles.Root, d), "*.axaml", System.IO.SearchOption.AllDirectories))
            .SelectMany(f => System.Text.RegularExpressions.Regex.Matches(System.IO.File.ReadAllText(f), "Selector=\"([^\"]+)\"")
                .SelectMany(m => m.Groups[1].Value.Split(',')).Select(s => s.Trim())
                .Where(s => System.Text.RegularExpressions.Regex.IsMatch(s, @"^(\.|:is\(Control\))\S* +[^>/\s]"))
                .Select(s => System.IO.Path.GetFileName(f) + ": " + s));
        Assert.Empty(bad);
    }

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
