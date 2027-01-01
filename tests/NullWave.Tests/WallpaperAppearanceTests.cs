using Avalonia.Media;
using NullWave.Helpers;
using NullWave.Helpers.Localization;
using NullWave.Models;
using NullWave.Services;

namespace NullWave.Tests;

[Collection("Database")]
public class WallpaperAppearanceTests : IDisposable
{
    public void Dispose() => WallpaperService.Instance.ApplyFrom(new Preferences());

    [Theory]
    [InlineData("Fill", Stretch.UniformToFill)]
    [InlineData("Fit", Stretch.Uniform)]
    [InlineData("Stretch", Stretch.Fill)]
    [InlineData("Unknown", Stretch.UniformToFill)]
    public void Wallpaper_fit_maps_to_expected_stretch(string fit, Stretch expected)
    {
        WallpaperService.Instance.ApplyFrom(new Preferences { WallpaperFit = fit });

        Assert.Equal(expected, WallpaperService.Instance.Stretch);
    }

    [Theory]
    [InlineData(0, 1920)]
    [InlineData(10, 960)]
    [InlineData(30, 480)]
    [InlineData(50, 320)]
    [InlineData(500, 160)]
    public void Blur_maps_to_baked_decode_width(int blur, int expectedWidth)
        => Assert.Equal(expectedWidth, WallpaperService.DecodeWidthForBlur(blur));

    [Theory]
    [InlineData(0, 1920)]        // no window yet: the old default
    [InlineData(1366, 1440)]     // floor laptop: rounded up to a 480 px step
    [InlineData(1920, 1920)]
    [InlineData(1921, 2400)]
    [InlineData(2560, 2880)]     // 1440p
    [InlineData(3840, 3840)]     // 4K
    [InlineData(7680, 3840)]     // capped
    [InlineData(500, 960)]       // small window: floor
    public void Window_width_maps_to_decode_width(double pixels, int expected)
        => Assert.Equal(expected, WallpaperService.TargetDecodeWidth(pixels));

    [Fact]
    public void Recent_list_moves_the_used_image_to_the_front_and_keeps_eight()
    {
        var recent = Enumerable.Range(1, 8).Select(i => $"w{i}.png").ToList();
        Assert.Equal(new[] { "w3.png", "w1.png", "w2.png", "w4.png" }, WallpaperService.PushRecent(recent, "W3.png".ToLowerInvariant()).Take(4));
        var pushed = WallpaperService.PushRecent(recent, "new.png");
        Assert.Equal(8, pushed.Count);
        Assert.Equal("new.png", pushed[0]);
        Assert.DoesNotContain("w8.png", pushed); // the oldest drops out
        Assert.Equal(new[] { "a.png" }, WallpaperService.PushRecent(new[] { "", "a.png" }, "a.png"));
    }

    [Fact]
    public void Importing_the_same_picture_twice_keeps_one_copy()
    {
        var dir = Path.Combine(Path.GetTempPath(), "nw-wp-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var first = Path.Combine(dir, "wallpaper-1.png");
            var second = Path.Combine(dir, "wallpaper-2.png");
            File.WriteAllText(first, "same bytes");
            File.WriteAllText(second, "same bytes");
            var a = WallpaperService.KeepOneCopy(first);
            var b = WallpaperService.KeepOneCopy(second);
            Assert.Equal(a, b);
            Assert.StartsWith("wallpaper-", Path.GetFileName(a));
            Assert.Single(Directory.GetFiles(dir));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void Blur_divides_the_window_width()
        => Assert.Equal(1440, WallpaperService.DecodeWidthForBlur(10, 2880));

    [Fact]
    public void Softness_three_decodes_album_art_at_a_quarter_width()
        => Assert.Equal(480, WallpaperService.DecodeWidthForBlur(WallpaperGuard.BlurForSoftness(3)));

    [Fact]
    public void Wallpaper_guard_skips_decode_only_for_same_nonempty_path_and_width()
    {
        Assert.True(WallpaperGuard.ShouldSkipDecode("C:\\img.webp", 1920, "C:\\img.webp", 1920));
        Assert.True(WallpaperGuard.ShouldSkipDecode("C:\\IMG.webp", 1920, "C:\\img.webp", 1920));
        Assert.False(WallpaperGuard.ShouldSkipDecode("C:\\old.webp", 1920, "C:\\new.webp", 1920));
        Assert.False(WallpaperGuard.ShouldSkipDecode("C:\\img.webp", 1920, "C:\\img.webp", 960));
        Assert.False(WallpaperGuard.ShouldSkipDecode(null, 0, "C:\\img.webp", 1920));
        Assert.True(WallpaperGuard.ShouldSkipDecode("C:\\img.webp", 1920, "", 1920));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 10)]
    [InlineData(3, 30)]
    [InlineData(5, 50)]
    [InlineData(-1, 0)]
    [InlineData(8, 50)]
    public void Wallpaper_softness_steps_preserve_the_legacy_blur_scale(int softness, int expectedBlur)
    {
        Assert.Equal(expectedBlur, WallpaperGuard.BlurForSoftness(softness));
        Assert.InRange(WallpaperGuard.SoftnessForBlur(expectedBlur), 0, 5);
    }

    [Fact]
    public void Missing_custom_wallpaper_normalizes_to_none()
    {
        Assert.Equal("None", WallpaperGuard.NormalizeStyle("Custom", "C:\\missing.webp", fileExists: false));
        Assert.Equal("Custom", WallpaperGuard.NormalizeStyle("Custom", "C:\\exists.webp", fileExists: true));
        Assert.Equal("AccentGlow", WallpaperGuard.NormalizeStyle("AccentGlow", "", fileExists: false));
    }

    [Fact]
    public void Appearance_translations_have_english_and_russian_entries()
    {
        var keys = new[]
        {
            "Settings_Appearance_Section_Wallpaper",
            "Settings_Appearance_Section_Presets",
            "Settings_Appearance_Reset",
            "Settings_Appearance_Wallpaper_Browse",
            "Settings_Appearance_Wallpaper_Off",
            "Settings_Appearance_Wallpaper_ActiveFmt",
            "Settings_Appearance_Wallpaper_Source_Title",
            "Settings_Appearance_Wallpaper_Mode_None",
            "Settings_Appearance_Wallpaper_Mode_Custom",
            "Settings_Appearance_Wallpaper_Mode_AccentGlow",
            "Settings_Appearance_Wallpaper_Mode_Scene",
            "Settings_Appearance_Wallpaper_Mode_BuiltIn",
            "Settings_Appearance_Wallpaper_Mode_Scene",
            "Settings_Appearance_Scenes_Title",
            "Settings_Appearance_Scenes_LowPowerHint",
            "Settings_Appearance_BuiltIns_Title",
            "BuiltIn_starrynight",
            "BuiltIn_starrynight_Desc",
            "Settings_Appearance_BuiltIn_Locked",
            "Settings_Appearance_BuiltIn_UnlockToast",
            "Settings_About_Tap14",
            "Settings_Appearance_Wallpaper_Mode_AlbumArt",
            "Settings_Appearance_Wallpaper_Opacity",
            "Settings_Appearance_Wallpaper_OpacityTooltip",
            "Settings_Appearance_Wallpaper_Blur",
            "Settings_Appearance_Wallpaper_Blur_Desc",
            "Settings_Appearance_Wallpaper_Missing",
            "Settings_Appearance_Scenes_Title",
            "Settings_Appearance_Preset_WallpaperSkipped",
            "Settings_Appearance_Wallpaper_AlbumArt_Tip",
            "Settings_Appearance_Wallpaper_Fit",
            "Settings_Appearance_Wallpaper_Set",
            "Settings_Appearance_Wallpaper_TrueBlackWarn",
            "Settings_Appearance_Wallpaper_Error_TooLarge",
            "Settings_Appearance_Wallpaper_Error_Format",
            "Settings_Appearance_Wallpaper_Error_Decode",
            "Settings_Appearance_Wallpaper_Error_Unknown",
            "Settings_Appearance_Theme_Dark_Desc",
            "Settings_Appearance_Theme_TrueBlack_Desc",
            "Settings_Appearance_Theme_Light_Desc",
            "Settings_Appearance_Theme_System_Desc",
            "Settings_Appearance_Preset_OxeyeClassic",
            "Settings_Appearance_Preset_OxeyeClassic_Desc",
            "Settings_Appearance_Preset_MidnightOled",
            "Settings_Appearance_Preset_MidnightOled_Desc",
            "Settings_Appearance_Preset_StudioLight",
            "Settings_Appearance_Preset_StudioLight_Desc",
            "Settings_Appearance_Preset_FocusMinimal",
            "Settings_Appearance_Preset_FocusMinimal_Desc",
            "Settings_Appearance_Preset_WallpaperSkipped",
        };

        Assert.All(keys, key =>
        {
            Assert.True(Locales.English.ContainsKey(key), $"Missing English key: {key}");
            Assert.True(Locales.Russian.ContainsKey(key), $"Missing Russian key: {key}");
        });
    }

    [Fact]
    public void Appearance_presets_have_unique_ids()
    {
        Assert.Equal(5, ThemeService.AppearancePresets.Count);
        Assert.Equal(ThemeService.AppearancePresets.Count, ThemeService.AppearancePresets.Select(preset => preset.Id).Distinct().Count());
    }

    [Theory]
    [InlineData("TrueBlack", "Custom", false, true)]
    [InlineData("TrueBlack", "AccentGlow", false, true)]
    [InlineData("TrueBlack", "Scene", true, false)]
    [InlineData("TrueBlack", "Scene", false, true)]
    [InlineData("TrueBlack", "BuiltIn", false, true)]
    [InlineData("TrueBlack", "BuiltIn", true, false)]
    [InlineData("TrueBlack", "Auto", false, true)]
    [InlineData("TrueBlack", "NowPlaying", false, true)]
    [InlineData("TrueBlack", "None", false, false)]
    [InlineData("Dark", "Scene", false, false)]
    public void TrueBlack_warning_follows_the_oled_safe_table(string mode, string style, bool oledSafe, bool expected)
        => Assert.Equal(expected, WallpaperGuard.TrueBlackWarning(mode, style, oledSafe));

    [Theory]
    [InlineData("None", "spotlight", false, PresetWallpaperAction.ApplyScene)]
    [InlineData("AccentGlow", "dusk", false, PresetWallpaperAction.ApplyScene)]
    [InlineData("Scene", "aurora", false, PresetWallpaperAction.ApplyScene)]
    [InlineData("Custom", "aurora", false, PresetWallpaperAction.Keep)]
    [InlineData("Custom", "none", false, PresetWallpaperAction.Keep)]
    [InlineData("Scene", "none", false, PresetWallpaperAction.TurnOff)]
    [InlineData("AccentGlow", "none", false, PresetWallpaperAction.TurnOff)]
    [InlineData("None", "none", false, PresetWallpaperAction.Keep)]
    [InlineData("None", "spotlight", true, PresetWallpaperAction.Skip)]
    [InlineData("None", null, false, PresetWallpaperAction.Keep)]
    public void Preset_wallpaper_action_respects_custom_and_tier(string current, string? sceneId, bool minimal, PresetWallpaperAction expected)
        => Assert.Equal(expected, WallpaperGuard.PresetWallpaperAction(current, sceneId, minimal));

    [Fact]
    public void Every_preset_scene_id_exists_in_the_registry()
    {
        foreach (var preset in ThemeService.AppearancePresets)
        {
            if (preset.SceneId == null || preset.SceneId == "none") continue;
            Assert.NotNull(WallpaperScenes.Find(preset.SceneId));
        }
    }

    [Theory]
    [InlineData("None", "", false)]
    [InlineData("AccentGlow", "", true)]
    [InlineData("Custom", "missing-wallpaper.png", false)]
    public void Active_wallpaper_requires_a_renderable_mode(string style, string path, bool expected)
    {
        var wallpaperPath = path == "missing-wallpaper.png"
            ? Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".png")
            : path;

        WallpaperService.Instance.ApplyFrom(new Preferences
        {
            WallpaperStyle = style,
            WallpaperPath = wallpaperPath,
        });

        Assert.Equal(expected, WallpaperService.Instance.HasActiveWallpaper);
    }

    [Fact]
    public void Missing_custom_wallpaper_is_normalized_to_none()
    {
        WallpaperService.Instance.ApplyFrom(new Preferences
        {
            WallpaperStyle = "Custom",
            WallpaperPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".png"),
        });

        Assert.Equal("None", WallpaperService.Instance.Style);
        Assert.False(WallpaperService.Instance.HasActiveWallpaper);
    }

    [Fact]
    public void A_slideshow_goes_on_when_its_shown_image_was_deleted()
    {
        var dir = Directory.CreateTempSubdirectory("nw-show-").FullName;
        try
        {
            var left = Path.Combine(dir, "b.png");
            File.WriteAllBytes(left, Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg=="));
            var prefs = new Preferences { WallpaperStyle = "Custom", WallpaperPath = Path.Combine(dir, "a.png"), WallpaperSlideshowFolder = dir };

            WallpaperService.Instance.ApplyFrom(prefs);

            Assert.Equal("Custom", prefs.WallpaperStyle);
            Assert.Equal(left, prefs.WallpaperPath);
        }
        finally { try { Directory.Delete(dir, true); } catch (IOException) { } } // the decode may still hold the file
    }

    [Fact]
    public void Custom_wallpaper_source_keeps_chrome_active_before_decode_completes()
    {
        var path = Path.Combine(Path.GetTempPath(), "nw-wall-" + Guid.NewGuid().ToString("N") + ".png");
        // A real image: with junk bytes the background decode fails and (correctly) clears "ready" on the UI thread, which can land before the assert.
        File.WriteAllBytes(path, Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg=="));
        try
        {
            WallpaperService.Instance.ApplyFrom(new Preferences { WallpaperStyle = "Custom", WallpaperPath = path });

            Assert.True(WallpaperService.Instance.HasActiveWallpaper);
        }
        finally { try { File.Delete(path); } catch (IOException) { } } // the decode may still hold the file
    }

    [Fact]
    public void Reserve_cache_path_does_not_return_an_existing_file()
    {
        var first = WallpaperService.ReserveCachePath(".jpg");
        File.WriteAllText(first, "occupied");
        try
        {
            var second = WallpaperService.ReserveCachePath(".jpg");

            Assert.NotEqual(first, second);
        }
        finally
        {
            File.Delete(first);
        }
    }

    [Fact]
    public void Wallpaper_status_uses_the_selected_scene_name()
    {
        var status = WallpaperStatus.Describe("Scene", "Aurora", null);

        Assert.Equal("Settings_Appearance_Wallpaper_ActiveFmt", status.FormatKey);
        Assert.Equal("Aurora", status.Arg);
    }

    [Fact]
    public async Task Wallpaper_import_rejects_bad_images_and_removes_failed_decode()
    {
        var unsupported = await WallpaperImport.ImportAsync(
            new MemoryStream(new byte[] { 1, 2, 3 }),
            _ => throw new Xunit.Sdk.XunitException("Unsupported input must not reserve a destination"),
            _ => true);
        Assert.Equal(WallpaperImportStatus.UnsupportedFormat, unsupported.Status);

        var destination = Path.Combine(Path.GetTempPath(), "nw-wallpaper-import-" + Guid.NewGuid().ToString("N") + ".png");
        var pngHeader = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0 };
        var decodeFailure = await WallpaperImport.ImportAsync(
            new MemoryStream(pngHeader),
            _ => destination,
            _ => false);

        Assert.Equal(WallpaperImportStatus.DecodeFailed, decodeFailure.Status);
        Assert.False(File.Exists(destination));
    }

    [Fact]
    public async Task Wallpaper_import_copies_a_decodable_image_using_its_detected_extension()
    {
        var bytes = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0 };
        var destination = Path.Combine(Path.GetTempPath(), "nw-wallpaper-import-" + Guid.NewGuid().ToString("N") + ".png");
        string? extension = null;
        try
        {
            var result = await WallpaperImport.ImportAsync(
                new MemoryStream(bytes),
                ext => { extension = ext; return destination; },
                _ => true);

            Assert.True(result.Ok);
            Assert.Equal(".png", extension);
            Assert.Equal(bytes, await File.ReadAllBytesAsync(destination));
        }
        finally
        {
            File.Delete(destination);
        }
    }

    [Fact]
    public async Task Wallpaper_import_rejects_oversized_input_before_reserving_a_destination()
    {
        var bytes = new byte[32];
        new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }.CopyTo(bytes, 0);
        var reserved = false;
        var result = await WallpaperImport.ImportAsync(
            new MemoryStream(bytes),
            _ => { reserved = true; return Path.GetTempFileName(); },
            _ => true,
            maxBytes: 16);

        Assert.Equal(WallpaperImportStatus.TooLarge, result.Status);
        Assert.False(reserved);
    }

    [Fact]
    public void Prune_wallpaper_cache_keeps_only_the_active_wallpaper()
    {
        var keep = WallpaperService.ReserveCachePath(".png");
        var legacy = Path.Combine(NullWavePaths.ArtCacheDir, "wallpaper.jpg");
        var old = Path.Combine(NullWavePaths.ArtCacheDir, "wallpaper-1.png");
        var unrelated = Path.Combine(NullWavePaths.ArtCacheDir, "yt_cache.jpg");
        File.WriteAllText(keep, "keep");
        File.WriteAllText(legacy, "old");
        File.WriteAllText(old, "old");
        File.WriteAllText(unrelated, "row art");
        try
        {
            WallpaperService.PruneWallpaperCache(keep);

            Assert.True(File.Exists(keep));
            Assert.False(File.Exists(legacy));
            Assert.False(File.Exists(old));
            Assert.True(File.Exists(unrelated));
        }
        finally
        {
            WallpaperService.PruneWallpaperCache(string.Empty);
        }
    }
}