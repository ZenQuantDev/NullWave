using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NullWave.Tests.Support;
using Xunit;

namespace NullWave.Tests;

/// <summary>NullWave has one font, the packed Inter. It is the default of the theme, so no file names a font: a name that is not found quietly becomes Segoe UI.</summary>
[Collection("Database")]
public sealed class OneFontTests
{
    private const string Packed = "compositefont:fonts:Inter#Inter";

    [Fact]
    public void No_file_names_a_font()
    {
        var offenders = new[] { "Views", "Themes", "Helpers", "ViewModels", "Services" }
            .SelectMany(d => Directory.EnumerateFiles(Path.Combine(RepoFiles.Root, d), "*.*", SearchOption.AllDirectories))
            .Append(Path.Combine(RepoFiles.Root, "App.axaml"))
            .Where(f => f.EndsWith(".axaml") || f.EndsWith(".cs"))
            .Where(f => File.ReadAllText(f).Contains("FontFamily"))
            .Select(Path.GetFileName);
        Assert.Empty(offenders);
    }

    [Fact]
    public Task Text_uses_the_packed_font_everywhere() => SettingsViewBindingTests.Session.Dispatch(() =>
    {
        var button = new Button { Content = "Button" };
        var window = new Window { Content = new StackPanel { Children = { new TextBlock { Text = "Text" }, button, new TextBox { Text = "Box" }, new SelectableTextBlock { Text = "Code" } } } };
        window.Show();
        var popup = new Flyout { Content = new TextBlock { Text = "Flyout" } };
        popup.ShowAt(button);
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        try
        {
            var texts = window.GetVisualDescendants().OfType<TextBlock>().Append((TextBlock)popup.Content).ToList();
            Assert.True(texts.Count >= 4);
            Assert.All(texts, t => Assert.StartsWith(Packed, t.FontFamily.Key?.Source.OriginalString));
            // Digits of one width: a running clock must not move the text beside it.
            Assert.All(window.GetVisualDescendants().OfType<TextBlock>(), t => Assert.Contains(t.FontFeatures ?? [], x => x is { Tag: "tnum", Value: 1 }));
            Assert.StartsWith(Packed, window.GetVisualDescendants().OfType<TextBox>().Single().FontFamily.Key?.Source.OriginalString);
        }
        finally { popup.Hide(); window.Close(); }
    }, default);
}
