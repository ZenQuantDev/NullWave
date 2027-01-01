using System;
using System.Linq;
using NullWave.Models;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

public class LookFileTests
{
    private static readonly string[] NoUnlocks = Array.Empty<string>();

    private static Look Read(string json, out System.Collections.Generic.List<string> dropped) =>
        LookFile.Parse(json, NoUnlocks, out dropped)!;

    [Fact]
    public void A_picture_of_the_largest_size_still_fits_in_a_readable_file()
    {
        var image = new byte[LookFile.MaxImageBytes];
        new Random(1).NextBytes(image);

        var json = LookFile.Export(new Preferences { WallpaperStyle = "Custom" }, image);

        Assert.True(System.Text.Encoding.UTF8.GetByteCount(json) <= LookFile.MaxFileBytes);
        Assert.Equal("Custom", Read(json, out _).WallpaperStyle);
    }

    [Fact]
    public void A_picture_that_is_too_large_is_made_smaller()
    {
        using var noise = new SkiaSharp.SKBitmap(2600, 1300);
        var bytes = new byte[noise.ByteCount];
        new Random(1).NextBytes(bytes);
        System.Runtime.InteropServices.Marshal.Copy(bytes, 0, noise.GetPixels(), bytes.Length);
        using var png = noise.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100);
        var large = png.ToArray();
        Assert.True(large.Length > LookFile.MaxImageBytes);

        var small = LookFile.Shrink(large)!;

        Assert.InRange(small.Length, 1, LookFile.MaxImageBytes);
        using var back = SkiaSharp.SKBitmap.Decode(small);
        Assert.Equal(2d, back.Width / (double)back.Height, 2);
        Assert.Null(LookFile.Shrink(new byte[100])); // not a picture
    }

    [Fact]
    public void Round_trip_keeps_every_setting()
    {
        var p = new Preferences
        {
            ThemeMode = "Dark", AccentColor = "Teal", TrackRowStyle = "Cozy", FontScale = "Large", CompactMode = true,
            SidebarWidth = "Wide", WallpaperStyle = "Scene", WallpaperSceneId = "dusk", WallpaperOpacity = 70, WallpaperBlur = 30, WallpaperFit = "Fit",
        };
        var look = Read(LookFile.Export(p, null), out var dropped);

        Assert.Empty(dropped);
        Assert.Empty(LookFile.Changes(look, p));
        Assert.Equal(("Dark", "Teal", "Scene", "dusk", 3), (look.ThemeMode, look.Accent, look.WallpaperStyle, look.SceneId, look.Softness));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("{\"Version\": 2}")]
    [InlineData("{\"Version\": 0}")]
    [InlineData("{}")] // a renamed settings file: no version, not a look
    public void Rejects_what_is_not_a_look(string json) =>
        Assert.Null(LookFile.Parse(json, NoUnlocks, out _));

    [Fact]
    public void Unknown_values_are_kept_as_is_and_named()
    {
        var look = Read("{\"Version\":1,\"ThemeMode\":\"Neon\",\"WallpaperStyle\":\"Scene\",\"SceneId\":\"volcano\",\"Opacity\":500,\"Accent\":\"teal\"}", out var dropped);

        Assert.Null(look.ThemeMode);
        Assert.Null(look.SceneId);
        Assert.Null(look.WallpaperStyle); // a Scene style without a known scene would show nothing
        Assert.Equal(100, look.Opacity);
        Assert.Equal("Teal", look.Accent); // case fixed to the real name
        Assert.Equal(new[] { "SceneId", "ThemeMode", "WallpaperStyle" }, dropped.OrderBy(d => d, StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("")] // no style in the file: nothing would apply the scene
    [InlineData(",\"WallpaperStyle\":\"None\"")]
    public void Scene_is_listed_only_when_the_look_shows_a_scene(string style)
    {
        var look = Read("{\"Version\":1,\"SceneId\":\"dusk\"" + style + "}", out _);
        Assert.DoesNotContain(LookFile.Changes(look, new Preferences { WallpaperSceneId = "aurora" }), c => c.Field == "SceneId");
    }

    [Fact]
    public void Locked_painting_is_not_applied()
    {
        var json = "{\"Version\":1,\"WallpaperStyle\":\"BuiltIn\",\"BuiltInId\":\"" + WallpaperBuiltIns.StarryNight.Id + "\"}";
        Assert.Null(Read(json, out _).WallpaperStyle);
        Assert.Equal("BuiltIn", LookFile.Parse(json, new[] { WallpaperBuiltIns.StarryNight.Id }, out _)!.WallpaperStyle);
    }

    [Fact]
    public void Image_over_5_MB_or_not_base64_is_dropped()
    {
        var big = Convert.ToBase64String(new byte[LookFile.MaxImageBytes + 1]);
        Assert.False(LookFile.TryImage(big, out _));
        Assert.False(LookFile.TryImage("%%%", out _));
        Assert.True(LookFile.TryImage(Convert.ToBase64String(new byte[] { 1, 2, 3 }), out var bytes));
        Assert.Equal(3, bytes.Length);

        Assert.Null(Read("{\"Version\":1,\"WallpaperStyle\":\"Custom\",\"Image\":\"%%%\"}", out var dropped).WallpaperStyle);
        Assert.Contains("Image", dropped);
    }

    [Fact]
    public void Custom_without_image_exports_as_none()
    {
        var p = new Preferences { WallpaperStyle = "Custom", WallpaperPath = "C:/x.png" };
        var look = Read(LookFile.Export(p, null), out _);
        Assert.Equal("None", look.WallpaperStyle);
        Assert.Null(look.Image);
    }
}
