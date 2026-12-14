using System.Linq;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

public class WallpaperRulesTests
{
    private static byte[] Fill(int pixels, byte r, byte g, byte b) =>
        Enumerable.Range(0, pixels).SelectMany(_ => new[] { b, g, r, (byte)255 }).ToArray();

    [Theory]
    [InlineData(true, "Playlists", false, "cover.jpg", "cover.jpg")]
    [InlineData(false, "Playlists", false, "cover.jpg", null)]   // option off
    [InlineData(true, "Library", false, "cover.jpg", null)]      // another page gets the chosen wallpaper back
    [InlineData(true, "Playlists", true, "cover.jpg", null)]     // smart playlists have no cover of their own
    [InlineData(true, "Playlists", false, "", null)]             // playlist without art
    [InlineData(true, "Playlists", false, null, null)]
    public void Playlist_cover_is_the_wallpaper_only_on_its_own_page(bool on, string page, bool smart, string? art, string? expected) =>
        Assert.Equal(expected, WallpaperRules.PageArt(on, page, smart, art));

    [Fact]
    public void Scrim_is_zero_when_text_already_reads()
    {
        // Dark theme, dark painting at 40%: white text keeps its contrast.
        Assert.Equal(0, WallpaperRules.ScrimFor(0.05, 0.4, 0.01, 0.9));
    }

    [Fact]
    public void Bright_image_on_dark_theme_gets_a_scrim_that_restores_contrast()
    {
        var scrim = WallpaperRules.ScrimFor(0.9, 0.9, 0.01, 0.9);
        Assert.InRange(scrim, 0.05, WallpaperRules.MaxScrim);
        var shown = 0.01 * 0.1 + (0.9 * (1 - scrim) + 0.01 * scrim) * 0.9;
        Assert.True(scrim == WallpaperRules.MaxScrim || WallpaperRules.Contrast(0.9, shown) >= 4.5);
    }

    [Fact]
    public void Mean_luminance_of_white_and_black()
    {
        Assert.Equal(1, WallpaperRules.MeanLuminance(Fill(4, 255, 255, 255)), 3);
        Assert.Equal(0, WallpaperRules.MeanLuminance(Fill(4, 0, 0, 0)), 3);
        Assert.Equal(0, WallpaperRules.MeanLuminance([]));
    }

    [Theory]
    [InlineData(6, null, "horizon")]
    [InlineData(12, null, "aurora")]
    [InlineData(18, null, "dusk")]
    [InlineData(23, null, "spotlight")]
    [InlineData(2, null, "spotlight")]
    [InlineData(12, "light rain", "seaside")]
    [InlineData(12, "clear sky", "bloom")]
    [InlineData(23, "clear sky", "spotlight")] // weather only changes daytime
    public void Auto_scene_by_hour_and_weather(int hour, string? weather, string expected)
        => Assert.Equal(expected, WallpaperRules.AutoScene(hour, weather));

    [Fact]
    public void Auto_scenes_all_exist()
    {
        foreach (var id in new[] { "horizon", "aurora", "dusk", "spotlight", "seaside", "bloom" })
            Assert.NotNull(WallpaperScenes.Find(id));
    }

    [Fact]
    public void Dominant_colour_prefers_colour_over_a_larger_grey_area()
    {
        var pixels = Fill(70, 128, 128, 128).Concat(Fill(30, 200, 40, 40)).ToArray();
        var c = WallpaperRules.DominantColor(pixels);
        Assert.NotNull(c);
        Assert.True(c!.Value.R > c.Value.G && c.Value.R > c.Value.B); // red wins
    }

    [Fact]
    public void Grey_cover_gives_no_colour_and_lightness_is_clamped()
    {
        Assert.Null(WallpaperRules.DominantColor(Fill(10, 120, 120, 120)));
        var pale = WallpaperRules.DominantColor(Fill(10, 255, 230, 230))!.Value; // very light pink
        var l = (System.Math.Max(pale.R, System.Math.Max(pale.G, pale.B)) + System.Math.Min(pale.R, System.Math.Min(pale.G, pale.B))) / 2.0 / 255;
        Assert.InRange(l, 0.34, 0.66);
    }
}

[Collection("Database")]
public class WallpaperHighContrastTests
{
    [Fact]
    public void High_contrast_hides_every_layer_and_keeps_the_choice()
    {
        var service = WallpaperService.Instance;
        service.ApplyFrom(new Preferences { WallpaperStyle = "AccentGlow" });
        try
        {
            Assert.True(service.HasActiveWallpaper);
            service.HighContrast = true;
            Assert.False(service.ShowGlow);
            Assert.False(service.HasActiveWallpaper);
            Assert.Equal("AccentGlow", service.Style); // the user's choice is kept
            service.HighContrast = false;
            Assert.True(service.HasActiveWallpaper);
        }
        finally
        {
            service.HighContrast = false;
            service.ApplyFrom(new Preferences());
        }
    }

    [Fact]
    public void Album_art_style_is_kept_and_a_missing_cover_changes_nothing()
    {
        Assert.Equal("NowPlaying", WallpaperGuard.NormalizeStyle("NowPlaying", "", fileExists: false));
        Assert.Equal("Auto", WallpaperGuard.NormalizeStyle("Auto", "", fileExists: false));
        Assert.Equal(("Settings_Appearance_Wallpaper_AutoActiveFmt", (string?)"Dusk"), WallpaperStatus.Describe("Auto", "Dusk", null));
        Assert.Equal(("Settings_Appearance_Wallpaper_AlbumArtActive", (string?)null), WallpaperStatus.Describe("NowPlaying", null, null));
        var service = WallpaperService.Instance;
        service.ApplyFrom(new Preferences { WallpaperStyle = "NowPlaying" });
        try
        {
            service.SetNowPlayingArt(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "no-such-cover.jpg"));
            service.SetNowPlayingArt(null);
            Assert.Equal("NowPlaying", service.Style);
            Assert.False(service.ShowImage); // nothing decoded yet: plain background, no error
        }
        finally { service.ApplyFrom(new Preferences()); }
    }
}
