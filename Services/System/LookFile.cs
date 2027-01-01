using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using SkiaSharp;
using NullWave.Helpers;
using NullWave.Models;

namespace NullWave.Services;

/// <summary>W8: a saved look, as read from a .nwlook file. Every field is checked; null means
/// "missing or not valid here, keep what the user has".</summary>
public sealed class Look
{
    public int Version { get; set; } // missing in the file = 0 = not a look
    public string? ThemeMode { get; set; }
    public string? Accent { get; set; }
    public string? RowStyle { get; set; }
    public string? FontScale { get; set; }
    public bool? Compact { get; set; }
    public string? SidebarWidth { get; set; }
    public string? WallpaperStyle { get; set; }
    public string? SceneId { get; set; }
    public string? BuiltInId { get; set; }
    public int? Opacity { get; set; }
    public int? Softness { get; set; }
    public string? Fit { get; set; }
    /// <summary>The custom image (PNG/JPEG/WebP), base64; only when WallpaperStyle is Custom.</summary>
    public string? Image { get; set; }
}

public static class LookFile
{
    public const int Version = 1;
    public const string Extension = ".nwlook";
    public const int MaxImageBytes = 5 * 1024 * 1024;
    /// <summary>Largest file read: a 5 MB image as base64 plus the settings.</summary>
    public const long MaxFileBytes = MaxImageBytes / 3 * 4 + 64 * 1024;

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true, PropertyNameCaseInsensitive = true,
        // The default writes every '+' of the base64 image as six characters, which pushed a 5 MB image over MaxFileBytes.
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>The look of these preferences as file text. <paramref name="image"/> is the custom image's bytes,
    /// or null to leave it out (then a Custom style is saved as None).</summary>
    public static string Export(Preferences p, byte[]? image)
    {
        var custom = p.WallpaperStyle == "Custom";
        var look = new Look
        {
            Version = Version,
            ThemeMode = p.ThemeMode, Accent = p.AccentColor, RowStyle = p.TrackRowStyle, FontScale = p.FontScale,
            Compact = p.CompactMode, SidebarWidth = p.SidebarWidth,
            WallpaperStyle = custom && image == null ? "None" : p.WallpaperStyle,
            SceneId = p.WallpaperSceneId, BuiltInId = p.WallpaperBuiltInId,
            Opacity = p.WallpaperOpacity, Softness = WallpaperGuard.SoftnessForBlur(p.WallpaperBlur), Fit = p.WallpaperFit,
            Image = custom && image != null ? Convert.ToBase64String(image) : null,
        };
        return JsonSerializer.Serialize(look, Json);
    }

    /// <summary>Reads and checks a look. Null when the text is not a look at all or is from a newer version.
    /// <paramref name="dropped"/> names fields that were present but not valid here (unknown scene, locked painting…).</summary>
    public static Look? Parse(string json, IEnumerable<string> unlockedPaintings, out List<string> dropped)
    {
        dropped = new();
        Look? look;
        try { look = JsonSerializer.Deserialize<Look>(json, Json); }
        catch (JsonException) { return null; }
        if (look == null || look.Version < 1 || look.Version > Version) return null;

        var d = dropped;
        if (string.IsNullOrWhiteSpace(look.SceneId)) look.SceneId = null;      // empty = not set, not invalid
        if (string.IsNullOrWhiteSpace(look.BuiltInId)) look.BuiltInId = null;
        string? OneOf(string? v, string field, params string[] allowed)
        {
            if (v == null) return null;
            var hit = allowed.FirstOrDefault(a => string.Equals(a, v, StringComparison.OrdinalIgnoreCase));
            if (hit == null) d.Add(field);
            return hit;
        }

        look.ThemeMode = OneOf(look.ThemeMode, "ThemeMode", "Dark", "Light", "TrueBlack", "System");
        var accents = new[] { ThemeService.CodenameAccent }.Concat(ThemeService.BaseAccents).Concat(ThemeService.DuotoneAccents).Select(a => a.Name).ToArray();
        look.Accent = OneOf(look.Accent, "Accent", accents);
        look.RowStyle = OneOf(look.RowStyle, "RowStyle", "Comfortable", "Compact", "Cozy");
        look.FontScale = OneOf(look.FontScale, "FontScale", "Small", "Medium", "Large");
        look.SidebarWidth = OneOf(look.SidebarWidth, "SidebarWidth", "Narrow", "Normal", "Wide");
        look.Fit = OneOf(look.Fit, "Fit", "Fill", "Fit", "Stretch");
        if (look.Opacity is { } o) look.Opacity = Math.Clamp(o, 0, 100);
        if (look.Softness is { } s) look.Softness = Math.Clamp(s, 0, 5);

        if (look.SceneId != null)
        {
            look.SceneId = WallpaperScenes.Find(look.SceneId)?.Id;
            if (look.SceneId == null) d.Add("SceneId");
        }
        if (look.BuiltInId != null)
        {
            var painting = WallpaperBuiltIns.Find(look.BuiltInId);
            if (painting == null || !WallpaperBuiltIns.IsUnlocked(painting, unlockedPaintings)) { d.Add("BuiltInId"); look.BuiltInId = null; }
            else look.BuiltInId = painting.Id;
        }

        if (look.Image != null && !TryImage(look.Image, out _)) { d.Add("Image"); look.Image = null; }
        look.WallpaperStyle = OneOf(look.WallpaperStyle, "WallpaperStyle", "None", "Custom", "AccentGlow", "Scene", "BuiltIn", "NowPlaying", "Auto");
        if ((look.WallpaperStyle == "Custom" && look.Image == null) || (look.WallpaperStyle == "Scene" && look.SceneId == null)
            || (look.WallpaperStyle == "BuiltIn" && look.BuiltInId == null))
        {
            d.Add("WallpaperStyle"); // its picture did not survive the checks above
            look.WallpaperStyle = null;
        }
        if (look.WallpaperStyle != "Custom") look.Image = null; // an image without the Custom style is never used
        return look;
    }

    /// <summary>True when the embedded image is the custom wallpaper already in use (same bytes).</summary>
    private static bool SameImage(string base64, Preferences p)
    {
        if (p.WallpaperStyle != "Custom" || !System.IO.File.Exists(p.WallpaperPath) || !TryImage(base64, out var bytes)) return false;
        try { return System.IO.File.ReadAllBytes(p.WallpaperPath).AsSpan().SequenceEqual(bytes); }
        catch (System.IO.IOException) { return false; }
    }

    /// <summary>Decodes the embedded image; false when it is not base64 or is over 5 MB. The format itself is checked on import.</summary>
    public static bool TryImage(string base64, out byte[] bytes)
    {
        bytes = Array.Empty<byte>();
        if (base64.Length > MaxImageBytes / 3 * 4 + 4) return false;
        try { bytes = Convert.FromBase64String(base64); }
        catch (FormatException) { return false; }
        return bytes.Length is > 0 and <= MaxImageBytes;
    }

    /// <summary>A picture over 5 MB as a smaller JPEG that fits; null when it is not a picture.</summary>
    public static byte[]? Shrink(byte[] image)
    {
        using var full = ImageLoad.Upright(image, SKColors.Black);
        if (full == null) return null;
        foreach (var side in (int[])[3840, 2560, 1920, 1280])
        {
            var k = Math.Min(1, (double)side / Math.Max(full.Width, full.Height));
            using var small = full.Resize(new SKImageInfo(Math.Max(1, (int)Math.Round(full.Width * k)), Math.Max(1, (int)Math.Round(full.Height * k))),
                new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
            using var jpeg = small?.Encode(SKEncodedImageFormat.Jpeg, 90);
            if (jpeg is { Size: > 0 and <= MaxImageBytes }) return jpeg.ToArray();
        }
        return null;
    }

    /// <summary>What applying the look would change, as (field, now, after); fields the look keeps are left out.</summary>
    public static List<(string Field, string Now, string After)> Changes(Look look, Preferences p)
    {
        var list = new List<(string, string, string)>();
        void Add(string field, string now, string? after)
        {
            if (after != null && !string.Equals(now, after, StringComparison.Ordinal)) list.Add((field, now, after));
        }
        Add("ThemeMode", p.ThemeMode, look.ThemeMode);
        Add("Accent", p.AccentColor, look.Accent);
        Add("RowStyle", p.TrackRowStyle, look.RowStyle);
        Add("FontScale", p.FontScale, look.FontScale);
        Add("Compact", p.CompactMode.ToString(), look.Compact?.ToString());
        Add("SidebarWidth", p.SidebarWidth, look.SidebarWidth);
        Add("WallpaperStyle", p.WallpaperStyle, look.WallpaperStyle);
        if (look.WallpaperStyle == "Scene") Add("SceneId", p.WallpaperSceneId, look.SceneId);
        if (look.WallpaperStyle is "BuiltIn") Add("BuiltInId", p.WallpaperBuiltInId, look.BuiltInId);
        if (look.Image != null && !SameImage(look.Image, p)) list.Add(("Image", "", ""));
        Add("Opacity", p.WallpaperOpacity.ToString(), look.Opacity?.ToString());
        Add("Softness", WallpaperGuard.SoftnessForBlur(p.WallpaperBlur).ToString(), look.Softness?.ToString());
        Add("Fit", p.WallpaperFit, look.Fit);
        return list;
    }
}
