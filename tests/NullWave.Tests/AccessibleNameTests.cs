using System.Threading;
using System.Threading.Tasks;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Threading;
using Xunit;

namespace NullWave.Tests;

[Collection("Database")] // the headless app must not run beside tests that read Application.Current
public sealed class AccessibleNameTests
{
    [Fact]
    public Task Only_buttons_without_text_take_their_tooltip_as_the_name() => SettingsViewBindingTests.Session.Dispatch(() =>
    {
        var icon = new Button { Content = new Border() };
        var text = new Button { Content = "Install" };
        var named = new Button { Content = new Border() };
        AutomationProperties.SetName(named, "Own name");
        foreach (var b in new[] { icon, text, named }) ToolTip.SetTip(b, "Tip");
        var window = new Window { Content = new StackPanel { Children = { icon, text, named } } };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal("Tip", AutomationProperties.GetName(icon));
        Assert.Null(AutomationProperties.GetName(text));
        Assert.Equal("Own name", AutomationProperties.GetName(named));
        ToolTip.SetTip(icon, "Новый");
        Assert.Equal("Новый", AutomationProperties.GetName(icon));
        window.Close();
    }, CancellationToken.None);
}
