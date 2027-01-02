using Avalonia.Controls;
using Avalonia.Input;
using NullWave.Views;
using NullWave.Views.Controls;
using Xunit;

namespace NullWave.Tests;

[Collection("Database")]
public sealed class WaveSeekBarKeyTests
{
    [Fact]
    public System.Threading.Tasks.Task Keys_move_the_bar_by_a_share_of_its_range() => SettingsViewBindingTests.Session.Dispatch(() =>
    {
        var bar = new WaveSeekBar { Minimum = 0, Maximum = 1, Value = 0.5 };
        var commits = 0;
        bar.Committed += (_, _) => commits++;
        void Press(Key key) => bar.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = key });

        Press(Key.Right);
        Assert.Equal(0.55, bar.Value, 6);
        Press(Key.PageDown);
        Assert.Equal(0.35, bar.Value, 6);
        Press(Key.End);
        Press(Key.Up);
        Assert.Equal(1, bar.Value);
        Assert.Equal(4, commits);

        // Arrows are the bar's only after it was reached by keyboard; after a click they still seek the song.
        Assert.False(MainWindow.ControlOwnsKey(bar, Key.Left));
        ((IPseudoClasses)bar.Classes).Add(":focus-visible");
        Assert.True(MainWindow.ControlOwnsKey(bar, Key.Left));
    }, System.Threading.CancellationToken.None);

    [Fact]
    public System.Threading.Tasks.Task The_wave_is_slower_while_another_window_is_used() => SettingsViewBindingTests.Session.Dispatch(() =>
    {
        var bar = new WaveSeekBar { Width = 200, Height = 28 };
        var window = new Window { Content = bar };
        var timer = (Avalonia.Threading.DispatcherTimer)typeof(WaveSeekBar)
            .GetField("_timer", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(bar)!;
        window.Show();
        window.Activate();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        Assert.Equal(33, timer.Interval.TotalMilliseconds);
        // The headless platform never takes the focus away by itself.
        typeof(WindowBase).GetMethod("HandleDeactivated", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(window, null);
        Assert.False(window.IsActive);
        Assert.Equal(66, timer.Interval.TotalMilliseconds);
        window.Activate();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        Assert.Equal(33, timer.Interval.TotalMilliseconds);
        window.Close();
    }, System.Threading.CancellationToken.None);

    // The full-screen player hides the main window's bar; a song that starts meanwhile must still move it afterwards.
    [Fact]
    public System.Threading.Tasks.Task The_wave_moves_again_when_its_page_comes_back() => SettingsViewBindingTests.Session.Dispatch(() =>
    {
        var bar = new WaveSeekBar { Width = 200, Height = 28 };
        var page = new Panel { Children = { bar }, IsVisible = false };
        var window = new Window { Content = page };
        window.Show();
        var timer = (Avalonia.Threading.DispatcherTimer)typeof(WaveSeekBar)
            .GetField("_timer", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(bar)!;
        try
        {
            bar.IsPlaying = true;
            page.IsVisible = true;
            Assert.True(timer.IsEnabled);
            page.Children.Clear();
            Assert.False(timer.IsEnabled); // gone for good: no timer stays behind
        }
        finally { window.Close(); }
    }, System.Threading.CancellationToken.None);
}
