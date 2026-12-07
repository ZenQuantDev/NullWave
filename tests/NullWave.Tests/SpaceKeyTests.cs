using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input;
using NullWave.Views;
using Xunit;

namespace NullWave.Tests;

// D12: Space plays/pauses even on a focused control; only a menu or dropdown item keeps it.
[Collection("Database")]
public sealed class SpaceKeyTests
{
    [Fact]
    public Task Only_menus_and_dropdowns_keep_space() => SettingsViewBindingTests.Session.Dispatch(() =>
    {
        Assert.False(MainWindow.ControlOwnsKey(new Button(), Key.Space));
        Assert.False(MainWindow.ControlOwnsKey(new ListBoxItem(), Key.Space));
        Assert.False(MainWindow.ControlOwnsKey(new ComboBox(), Key.Space));
        Assert.True(MainWindow.ControlOwnsKey(new ComboBoxItem(), Key.Space));
        Assert.True(MainWindow.ControlOwnsKey(new MenuItem(), Key.Space));
        Assert.True(MainWindow.ControlOwnsKey(new Slider(), Key.Left));
    }, CancellationToken.None);
}
