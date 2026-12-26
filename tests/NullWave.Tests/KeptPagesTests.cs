using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NullWave.Views.Controls;
using Xunit;

namespace NullWave.Tests;

/// <summary>A page that comes back must not leave the logical tree in between: Avalonia would apply every style in it again (about 150 ms per change of the page).</summary>
[Collection("Database")]
public sealed class KeptPagesTests
{
    [Fact]
    public Task Pages_that_come_back_stay_in_the_tree() => SettingsViewBindingTests.Session.Dispatch(() =>
    {
        var host = new KeptPages { PageTransition = null };
        var window = new Window { Width = 400, Height = 300, Content = host, DataContext = "window" };
        TextBlock first = new() { Text = "first" }, second = new() { Text = "second" };
        var left = 0;
        first.DetachedFromLogicalTree += (_, _) => left++;
        window.Show();
        try
        {
            void Open(Control page)
            {
                host.Show(page);
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
            }

            Open(first);
            Assert.Equal("window", first.DataContext); // what a page gets from its window still arrives
            Open(second);
            Assert.DoesNotContain(first, window.GetVisualDescendants());
            Open(first);
            Assert.Equal(0, left);
            Assert.Contains(first, window.GetVisualDescendants());
            Assert.DoesNotContain(second, window.GetVisualDescendants());
            Assert.Equal(host.Bounds.Size, first.Bounds.Size); // a page fills the room, as before
            Assert.True(first.Bounds.Width > 0);
        }
        finally { window.Close(); }
        Assert.Equal(1, left); // closing the window lets everything go
    }, default);

    // Avalonia ends an endless animation when its control leaves the screen, and only applying the styles again would start it.
    [Fact]
    public Task A_loading_bar_still_moves_on_a_page_that_comes_back() => SettingsViewBindingTests.Session.Dispatch(() =>
    {
        var host = new KeptPages { PageTransition = null };
        var window = new Window { Width = 400, Height = 300, Content = host };
        var bar = new ProgressBar { IsIndeterminate = true, Width = 200, Height = 4 };
        var loading = new StackPanel { Children = { bar } };
        window.Show();
        try
        {
            void Open(Control page)
            {
                host.Show(page);
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
            }
            bool Moves()
            {
                var seen = new HashSet<string>();
                for (var i = 0; i < 100 && seen.Count < 3; i++)
                {
                    Thread.Sleep(20);
                    AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                    Dispatcher.UIThread.RunJobs();
                    seen.Add(string.Join("|", bar.GetVisualDescendants().Select(v => v.RenderTransform?.Value.ToString())));
                }
                return seen.Count == 3;
            }

            Open(loading);
            Assert.True(Moves(), "the bar never moved: the test looks at the wrong thing");
            Open(new TextBlock { Text = "other" });
            Open(loading);
            Assert.True(Moves(), "the bar stands still");
            Assert.True(bar.IsIndeterminate);
        }
        finally { window.Close(); }
    }, default);
}
