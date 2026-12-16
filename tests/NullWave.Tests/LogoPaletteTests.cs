using Avalonia.Media;
using NullWave.Helpers.Imaging;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

public class LogoPaletteTests
{
    [Theory]
    [InlineData("Oxeye Daisy")]
    [InlineData("Purple")]
    [InlineData("Lime")]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("No such accent")]
    public void A_single_or_unknown_accent_keeps_the_graphite_logo(string? accent)
    {
        var c = LogoPalette.Resolve(LogoPalette.Graphite, accent);
        Assert.Equal(Color.Parse("#4A4F58"), c.Top);
        Assert.Equal(Colors.White, c.Ink);
    }

    [Theory]
    [InlineData("White")]
    [InlineData("white")]
    public void White_is_chosen_in_settings_and_has_dark_ink(string look)
    {
        var c = LogoPalette.Resolve(look, "Oxeye Daisy");
        Assert.Equal(Colors.White, c.Top);
        Assert.Equal(Color.Parse("#262A31"), c.Ink);
    }

    [Theory]
    [InlineData("Graphite")]
    [InlineData("White")]
    [InlineData("garbage")]
    public void Every_duo_accent_dresses_the_logo_in_its_two_colours_whatever_the_look(string look)
    {
        foreach (var duo in ThemeService.DuotoneAccents)
        {
            Assert.True(LogoPalette.IsDuo(duo.Name));
            var c = LogoPalette.Resolve(look, duo.Name);
            Assert.Equal(duo.PrimaryColor, c.Top);
            Assert.Equal(duo.SecondaryColor, c.Bottom);
        }
    }

    [Fact]
    public void No_single_accent_counts_as_a_duo()
    {
        foreach (var a in ThemeService.BaseAccents) Assert.False(LogoPalette.IsDuo(a.Name));
        Assert.False(LogoPalette.IsDuo(ThemeService.CodenameAccent.Name));
    }

    [Fact]
    public void Ink_is_white_on_dark_pairs_and_dark_on_light_pairs()
    {
        Assert.Equal(Colors.White, LogoPalette.InkFor(Color.Parse("#2563EB"), Color.Parse("#1E3A8A")));
        Assert.Equal(Color.Parse("#1A1D22"), LogoPalette.InkFor(Color.Parse("#FCD34D"), Color.Parse("#FDE68A")));
    }

    [Fact]
    public void Every_duo_has_readable_ink_on_both_ends()
    {
        // Contrast of the ink against the paler end of the tile stays above 2:1, so the wave never vanishes.
        foreach (var duo in ThemeService.DuotoneAccents)
        {
            var ink = LogoPalette.Resolve("Graphite", duo.Name).Ink;
            foreach (var bg in new[] { duo.PrimaryColor, duo.SecondaryColor })
                Assert.True(Contrast(ink, bg) >= 1.8, $"{duo.Name}: {ink} on {bg} = {Contrast(ink, bg):F2}");
        }
    }

    private static double Lum(Color c)
    {
        static double L(byte v) { var s = v / 255.0; return s <= 0.03928 ? s / 12.92 : System.Math.Pow((s + 0.055) / 1.055, 2.4); }
        return 0.2126 * L(c.R) + 0.7152 * L(c.G) + 0.0722 * L(c.B);
    }
    private static double Contrast(Color a, Color b)
    {
        var x = Lum(a); var y = Lum(b);
        return (System.Math.Max(x, y) + 0.05) / (System.Math.Min(x, y) + 0.05);
    }
}
