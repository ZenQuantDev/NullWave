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
}
