using System.Threading;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Threading;
using NullWave.Helpers;
using NullWave.Views;
using Xunit;

namespace NullWave.Tests;

[Collection("Database")]
public sealed class GamepadRouterTests
{
    [Fact]
    public Task Pad_moves_focus_and_activates_the_focused_button() => SettingsViewBindingTests.Session.Dispatch(() =>
    {
        var clicks = 0;
        var first = new Button { Content = "one", Width = 100, Height = 40 };
        var second = new Button { Content = "two", Width = 100, Height = 40 };
        second.Click += (_, _) => clicks++;
        var window = new Window { Width = 400, Height = 300, Content = new StackPanel { Orientation = Orientation.Vertical, Children = { first, second } } };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        GamepadRouter.Apply(PadNav.Down, window, null); // nothing focused yet: takes the first control
        Assert.True(first.IsFocused);
        GamepadRouter.Apply(PadNav.Down, window, null);
        Assert.True(second.IsFocused);
        GamepadRouter.Apply(PadNav.Activate, window, null);
        Assert.Equal(1, clicks);
        window.Close();
    }, CancellationToken.None);
}
