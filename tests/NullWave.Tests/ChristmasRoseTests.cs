using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia.Media;
using NullWave.Helpers;
using NullWave.Helpers.Imaging;
using NullWave.Models;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

/// <summary>The Christmas Rose edition (FUTURE-DESIGN 18): palette contrast, accent maths, surface choice and the logo egg.</summary>
public class ChristmasRoseTests
{
    private static readonly string[] TextKeys =
    {
        "ColorTextPrimary", "ColorTextSecondary", "ColorTextMuted", "ColorRed", "ColorBlue",
        "ColorAmber", "ColorGreen", "ColorShuffle", "ColorShuffleSmart", "ColorInlineCode",
    };

    private static readonly string[] BackgroundKeys = { "ColorBase", "ColorSurface", "ColorSurface2", "ColorElevated", "ColorHover" };

    public static TheoryData<bool> BothModes() => new() { false, true };

    private static IReadOnlyDictionary<string, string> Palette(bool light) =>
        light ? ThemeService.ChristmasRoseLight : ThemeService.ChristmasRoseDark;

    private static Color C(IReadOnlyDictionary<string, string> p, string key) => Color.Parse(p[key]);

    [Theory, MemberData(nameof(BothModes))]
    public void Every_text_colour_keeps_4_5_to_1_on_every_background(bool light)
    {
        var p = Palette(light);
        var fails = from fg in TextKeys
                    from bg in BackgroundKeys
                    let ratio = AccentPalette.ContrastRatio(C(p, fg), C(p, bg))
                    where ratio < 4.5
                    select $"{fg} on {bg}: {ratio:F2}";
        Assert.Empty(fails);
    }

    [Theory, MemberData(nameof(BothModes))]
    public void Accent_text_measured_on_the_edition_hover_keeps_4_5_to_1_everywhere(bool light)
    {
        var p = Palette(light);
        var accent = ThemeService.CodenameAccent;
        var palette = AccentPalette.Compute(accent.PrimaryColor, accent.SecondaryColor,
            light ? ThemeKind.Light : ThemeKind.Dark, C(p, "ColorHover"));

        foreach (var bg in BackgroundKeys)
            Assert.True(AccentPalette.ContrastRatio(palette.AccentText, C(p, bg)) >= 4.5, $"AccentText on {bg}");
        Assert.True(AccentPalette.ContrastRatio(palette.TextOnAccent, palette.Accent) >= 4.5);
    }

    [Fact]
    public void Existing_accents_compute_exactly_as_before_when_no_page_is_given()
    {
        // The default pages are the constants Compute used before it took a page.
        Assert.Equal(Color.Parse("#1C2333"), AccentPalette.DefaultPage(ThemeKind.Dark));
        Assert.Equal(Colors.White, AccentPalette.DefaultPage(ThemeKind.Light));
        Assert.Equal(Colors.Black, AccentPalette.DefaultPage(ThemeKind.TrueBlack));

        var others = ThemeService.BaseAccents.Concat(ThemeService.DuotoneAccents);
        foreach (var a in others)
        {
            foreach (var kind in new[] { ThemeKind.Dark, ThemeKind.TrueBlack, ThemeKind.Light })
            {
                Assert.Equal(AccentPalette.Compute(a.PrimaryColor, a.SecondaryColor, kind, AccentPalette.DefaultPage(kind)),
                             AccentPalette.Compute(a.PrimaryColor, a.SecondaryColor, kind));
            }
            // No page is passed for them: they get no edition surfaces in any mode.
            foreach (var mode in new[] { "Dark", "Light", "System" })
                Assert.Null(ThemeService.SurfacePaletteFor(mode, a.Name, light: mode == "Light"));
        }
    }

    [Fact]
    public void Surfaces_follow_mode_and_accent_and_true_black_wins()
    {
        var rose = ThemeService.CodenameAccent.Name;
        Assert.Same(ThemeService.ChristmasRoseDark, ThemeService.SurfacePaletteFor("Dark", rose, light: false));
        Assert.Same(ThemeService.ChristmasRoseLight, ThemeService.SurfacePaletteFor("Light", rose, light: true));
        Assert.Same(ThemeService.ChristmasRoseLight, ThemeService.SurfacePaletteFor("System", rose, light: true));
        Assert.Same(ThemeService.ChristmasRoseDark, ThemeService.SurfacePaletteFor("System", rose, light: false));
        Assert.NotSame(ThemeService.ChristmasRoseDark, ThemeService.SurfacePaletteFor("TrueBlack", rose, light: false));
        Assert.NotNull(ThemeService.SurfacePaletteFor("TrueBlack", "Oxeye Daisy", light: false));
    }

    [Fact]
    public void Edition_keys_exist_in_the_xaml_theme_so_removing_them_restores_it()
    {
        Assert.Equal(ThemeService.ChristmasRoseDark.Keys.OrderBy(k => k), ThemeService.ChristmasRoseLight.Keys.OrderBy(k => k));
        var xaml = File.ReadAllText(Path.Combine(FindRepoRoot(), "Themes", "Colors.axaml"));
        var missing = ThemeService.ChristmasRoseDark.Keys.Where(k => !xaml.Contains($"x:Key=\"{k}\"", StringComparison.Ordinal));
        Assert.Empty(missing);
    }

    [Fact]
    public void Accent_names_are_unique_and_oxeye_daisy_stays_available()
    {
        var names = new[] { ThemeService.CodenameAccent }.Concat(ThemeService.BaseAccents).Concat(ThemeService.DuotoneAccents)
            .Select(a => a.Name).ToList();
        Assert.Equal(names.Count, names.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Equal("Christmas Rose", ThemeService.CodenameAccent.Name);
        Assert.Contains(ThemeService.OxeyeDaisyAccent, ThemeService.BaseAccents);
    }

    [Theory]
    [InlineData("Christmas Rose")]
    [InlineData("Oxeye Daisy")]
    public void A_look_file_with_either_signature_accent_imports_cleanly(string accent)
    {
        var json = LookFile.Export(new Preferences { AccentColor = accent }, null);
        var look = LookFile.Parse(json, Array.Empty<string>(), out var dropped)!;
        Assert.Equal(accent, look.Accent);
        Assert.DoesNotContain("Accent", dropped);
    }

    [Fact]
    public void Frost_scene_and_preset_exist()
    {
        Assert.NotNull(WallpaperScenes.Find("frost"));
        var preset = ThemeService.AppearancePresets.Single(p => p.Id == "ChristmasRose");
        Assert.Equal(ThemeService.CodenameAccent.Name, preset.AccentColor);
        Assert.Equal("frost", preset.SceneId);
    }

    [Fact]
    public void The_dot_of_the_edition_shows_its_own_two_colours_whatever_accent_is_in_use() =>
        Assert.Same(ThemeService.CodenameAccent.SplitGradient, ThemeService.CodenameAccent.Swatch);

    // Logo Easter egg (FUTURE-DESIGN 18f)
    private static readonly DateTime T0 = new(2026, 12, 21, 12, 0, 0, DateTimeKind.Utc);

    private static bool ClickTimes(ChristmasLogoEgg egg, int month, params double[] seconds) =>
        seconds.Select(s => egg.Click(T0.AddSeconds(s), month)).ToList()[^1]; // ToList: every click must run, not only the last

    [Fact]
    public void Five_quick_clicks_in_december_turn_on_the_logo()
    {
        var egg = new ChristmasLogoEgg();
        Assert.False(ClickTimes(egg, 12, 0, 0.3, 0.6, 0.9));
        Assert.True(egg.Click(T0.AddSeconds(1.2), 12));
    }

    [Fact]
    public void Nothing_happens_outside_december_with_four_clicks_or_too_slowly()
    {
        Assert.False(ClickTimes(new ChristmasLogoEgg(), 11, 0, 0.3, 0.6, 0.9, 1.2));
        Assert.False(ClickTimes(new ChristmasLogoEgg(), 12, 0, 0.3, 0.6, 0.9));
        Assert.False(ClickTimes(new ChristmasLogoEgg(), 12, 0, 1, 2, 3, 4));
        // A slow start still counts once the last five clicks are quick.
        Assert.True(ClickTimes(new ChristmasLogoEgg(), 12, 0, 10, 10.3, 10.6, 10.9, 11.2));
    }

    [Fact]
    public void Christmas_logo_is_readable_and_never_saved()
    {
        var logo = LogoPalette.ChristmasRose;
        Assert.Equal(Color.Parse("#1A1D22"), logo.Ink);
        Assert.True(AccentPalette.ContrastRatio(logo.Ink, logo.Bottom) >= 4.5);
        Assert.DoesNotContain(typeof(Preferences).GetProperties(), p => p.Name.Contains("Christmas", StringComparison.OrdinalIgnoreCase));
    }

    private static string FindRepoRoot()
    {
        for (var dir = AppContext.BaseDirectory; dir != null; dir = Path.GetDirectoryName(dir))
            if (File.Exists(Path.Combine(dir, "NullWave.csproj"))) return dir;
        throw new InvalidOperationException("Could not find repo root.");
    }

    [Fact]
    public void A_new_NullWave_starts_with_the_colour_of_its_release_and_an_unknown_name_gives_the_same()
    {
        Assert.Equal(ThemeService.CodenameAccent.Name, new Preferences().AccentColor);
        Assert.Same(ThemeService.CodenameAccent, ThemeService.Lookup("No such accent"));
        Assert.Same(ThemeService.CodenameAccent, ThemeService.Lookup("christmas rose"));
    }
}
