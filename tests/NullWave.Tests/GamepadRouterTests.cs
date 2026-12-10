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
    public Task Back_closes_a_secondary_window_unless_something_inside_uses_it() => SettingsViewBindingTests.Session.Dispatch(() =>
    {
        var box = new TextBox { Width = 100 };
        var window = new Window { Width = 300, Height = 200, Content = box };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var escapeUsed = true;
        box.KeyDown += (_, e) => { if (e.Key == Avalonia.Input.Key.Escape) e.Handled = escapeUsed; };
        box.Focus();

        GamepadRouter.Apply(PadNav.Back, window, null);
        Assert.True(window.IsVisible); // the box took Escape (like an open dropdown)

        escapeUsed = false;
        GamepadRouter.Apply(PadNav.Back, window, null);
        Assert.False(window.IsVisible);
    }, CancellationToken.None);

    [Fact]
    public Task Shoulders_switch_tabs_in_a_window_with_tabs() => SettingsViewBindingTests.Session.Dispatch(() =>
    {
        var tabs = new TabControl { ItemsSource = new[] { "one", "two", "three" } };
        var window = new Window { Width = 300, Height = 200, Content = tabs };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        tabs.SelectedIndex = 0;

        GamepadRouter.Apply(PadNav.NextSection, window, null);
        Assert.Equal(1, tabs.SelectedIndex);
        GamepadRouter.Apply(PadNav.PreviousSection, window, null);
        GamepadRouter.Apply(PadNav.PreviousSection, window, null);
        Assert.Equal(2, tabs.SelectedIndex); // wraps around
        window.Close();
    }, CancellationToken.None);

    [Fact]
    public void Hints_always_say_what_B_does() =>
        Assert.Contains(NullWave.Views.Controls.GamepadHintBar.HintsFor(null), h => h.StartsWith("B|", System.StringComparison.Ordinal));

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

    [Fact]
    public Task First_press_lands_on_the_selected_row_of_the_biggest_list() => SettingsViewBindingTests.Session.Dispatch(() =>
    {
        var small = new ListBox { ItemsSource = new[] { "x" }, Height = 40 };
        var big = new ListBox { ItemsSource = new[] { "a", "b", "c" }, Height = 150, SelectedIndex = 2 };
        var window = new Window { Width = 300, Height = 220, Content = new StackPanel { Children = { small, big } } };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.True(GamepadRouter.FocusMainList(window));
        Assert.Same(big.ContainerFromIndex(2), window.FocusManager?.GetFocusedElement());
        window.Close();
    }, CancellationToken.None);

    [Fact]
    public void Legend_names_the_focused_item()
    {
        var label = NullWave.Views.Controls.GamepadHintBar.FocusLabel;
        Assert.Equal("Song", label(new ListBoxItem { DataContext = new NullWave.Models.Track { Title = "Song" } }));
        var named = new Button { Content = "text" };
        Avalonia.Automation.AutomationProperties.SetName(named, "Play");
        Assert.Equal("Play", label(named)); // accessible name wins over content
        Assert.Equal("text", label(new Button { Content = "text" }));
        Assert.Null(label(new Border()));
    }
}
