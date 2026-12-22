using System;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using NullWave.Views.Controls;
using Xunit;

namespace NullWave.Tests;

[Collection("Database")]
public sealed class FoldPanelTests
{
    [Fact]
    public Task It_takes_the_room_of_the_part_that_shows() => SettingsViewBindingTests.Session.Dispatch(() =>
    {
        var row = new Border { Height = 100 };
        var fold = new FoldPanel { Child = row };
        double Height() { fold.Measure(Size.Infinity); return fold.DesiredSize.Height; }

        Assert.Equal(100, Height());
        fold.Fraction = 0.5; // half way through the animation
        Assert.Equal(50, Height());
        fold.IsOpen = false;
        Assert.Equal(0, Height());
        Assert.False(row.IsVisible); // not reachable with Tab
        fold.IsOpen = true;
        Assert.Equal(100, Height());
        Assert.True(row.IsVisible);
    }, CancellationToken.None);

    [Fact]
    public Task It_stays_folded_after_the_animation() => SettingsViewBindingTests.Session.Dispatch(async () =>
    {
        var fold = new FoldPanel { Child = new Border { Height = 100 } };
        fold.Transitions = [new DoubleTransition { Property = FoldPanel.FractionProperty, Duration = TimeSpan.FromMilliseconds(60) }];
        var window = new Window { Content = new StackPanel { Children = { fold } } };
        window.Show();
        async Task Wait()
        {
            for (var i = 0; i < 30; i++) { await Task.Delay(10); AvaloniaHeadlessPlatform.ForceRenderTimerTick(); Dispatcher.UIThread.RunJobs(); }
        }
        try
        {
            await Wait();
            fold.IsOpen = false;
            await Wait();
            Assert.Equal(0, fold.Bounds.Height);
            fold.IsOpen = true;
            await Wait();
            Assert.Equal(100, fold.Bounds.Height);
        }
        finally { window.Close(); }
        return true;
    }, CancellationToken.None);
}
