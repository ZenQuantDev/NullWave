using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using Avalonia.Media;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

/// <summary>WCAG AA for the text colours of every theme: body text 4.5:1 against every surface it can sit on.</summary>
public class ThemeContrastTests
{
    private static readonly string Colors = File.ReadAllText(Path.Combine(FindRoot(), "Themes", "Colors.axaml"));

    private static string FindRoot()
    {
        var d = new DirectoryInfo(System.AppContext.BaseDirectory);
        while (d != null && !File.Exists(Path.Combine(d.FullName, "NullWave.csproj"))) d = d.Parent;
        return d!.FullName;
    }

    private static Dictionary<string, string> Dictionary(string key)
    {
        var block = Regex.Match(Colors, "<ResourceDictionary x:Key=\"" + key + "\">(.*?)</ResourceDictionary>", RegexOptions.Singleline).Groups[1].Value;
        var map = new Dictionary<string, string>();
        foreach (Match m in Regex.Matches(block, "<Color x:Key=\"(\\w+)\">(#[0-9A-Fa-f]{6})</Color>")) map[m.Groups[1].Value] = m.Groups[2].Value;
        return map;
    }

    private static Dictionary<string, string> TrueBlack() =>
        (Dictionary<string, string>)new Dictionary<string, string>((IReadOnlyDictionary<string, string>)
            typeof(ThemeService).GetField("TrueBlackPalette", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!);

    public static IEnumerable<object[]> Themes()
    {
        yield return new object[] { "Dark" };
        yield return new object[] { "Light" };
        yield return new object[] { "TrueBlack" };
    }

    [Theory]
    [MemberData(nameof(Themes))]
    public void Text_colours_reach_AA_on_every_surface(string theme)
    {
        var d = theme == "TrueBlack" ? TrueBlack() : Dictionary(theme);
        foreach (var text in new[] { "ColorTextPrimary", "ColorTextSecondary", "ColorTextMuted" })
            foreach (var surface in new[] { "ColorBase", "ColorSurface", "ColorSurface2" })
            {
                var ratio = AccentPalette.ContrastRatio(Color.Parse(d[text]), Color.Parse(d[surface]));
                Assert.True(ratio >= 4.5, $"{theme}: {text} {d[text]} on {surface} {d[surface]} = {ratio:F2}");
            }
    }

    // Status colours are used as text and icons: 4.5:1 against the page and against their own dim background.
    [Theory]
    [InlineData("Dark")]
    [InlineData("Light")]
    public void Status_colours_reach_AA_on_the_page_and_on_their_dim_background(string theme)
    {
        var d = Dictionary(theme);
        foreach (var name in new[] { "Red", "Green", "Amber", "Blue" })
        {
            var c = Color.Parse(d["Color" + name]);
            var onPage = AccentPalette.ContrastRatio(c, Color.Parse(d["ColorSurface2"]));
            var onDim = AccentPalette.ContrastRatio(c, Color.Parse(d["Color" + name + "Dim"]));
            Assert.True(onPage >= 4.5, $"{theme}: {name} on page = {onPage:F2}");
            Assert.True(onDim >= 4.5, $"{theme}: {name} on its dim = {onDim:F2}");
        }
    }
}
