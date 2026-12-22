using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using NullWave.Views.Controls;
using Xunit;

namespace NullWave.Tests;

[Collection("Database")]
public sealed class MenuBarViewTests
{
    [Fact]
    public Task The_menu_bar_is_drawn() => SettingsViewBindingTests.Session.Dispatch(() =>
    {
        var menu = new MenuBarView();
        var window = new Window { Content = new StackPanel { Children = { menu } } };
        window.Show();
        try { Assert.True(menu.Bounds.Height > 10, $"height {menu.Bounds.Height}"); }
        finally { window.Close(); }
    }, CancellationToken.None);
}
