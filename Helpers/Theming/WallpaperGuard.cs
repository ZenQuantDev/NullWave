using System;

namespace NullWave.Helpers;

public enum PresetWallpaperAction { Keep, ApplyScene, TurnOff, Skip }

internal static class WallpaperGuard
{
    /// <summary>Converts the 0-5 softness setting to a blur amount (0-50).</summary>
    public static int BlurForSoftness(int softness) => Math.Clamp(softness, 0, 5) * 10;

    /// <summary>Converts a blur amount back to the nearest softness step (0-5).</summary>
    public static int SoftnessForBlur(int blur) => Math.Clamp((blur + 5) / 10, 0, 5);

    /// <summary>Single gallery selection key: the active family's id, else the raw style.
    /// Pure so the unified gallery's active-ring logic is unit-testable.</summary>
    public static string SelectionKey(string style, string sceneId, string builtInId) =>
        string.Equals(style, "Scene", StringComparison.OrdinalIgnoreCase) ? sceneId :
        string.Equals(style, "BuiltIn", StringComparison.OrdinalIgnoreCase) ? builtInId :
        style;

    /// <summary>True when there is no new image, or it is the same file at the same width as the last decoded one, so decoding again is pointless.</summary>
    public static bool ShouldSkipDecode(string? lastPath, int lastWidth, string? newPath, int newWidth)
    {
        if (string.IsNullOrEmpty(newPath)) return true;
        if (string.IsNullOrEmpty(lastPath)) return false;

        return string.Equals(lastPath, newPath, StringComparison.OrdinalIgnoreCase) && lastWidth == newWidth;
    }

    /// <summary>Falls back to "None" for a missing custom image or an unknown style name.</summary>
    public static string NormalizeStyle(string style, string path, bool fileExists)
    {
        if (string.Equals(style, "Custom", StringComparison.OrdinalIgnoreCase) && !fileExists) return "None";
        return IsKnownStyle(style) ? style : "None";
    }

    private static bool IsKnownStyle(string style) =>
        string.Equals(style, "None", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(style, "Custom", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(style, "AccentGlow", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(style, "Scene", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(style, "BuiltIn", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(style, "NowPlaying", StringComparison.OrdinalIgnoreCase) || // W1: the playing track's cover
        string.Equals(style, "Auto", StringComparison.OrdinalIgnoreCase);         // W6: scene by time of day

    /// <summary>True when the wallpaper (a custom image, album art, accent glow, or a scene or painting that isn't OLED-safe) would make True Black mode show lit pixels.</summary>
    public static bool TrueBlackWarning(string themeMode, string style, bool sceneIsOledSafe)
    {
        if (!string.Equals(themeMode, "TrueBlack", StringComparison.OrdinalIgnoreCase)) return false;
        return style switch
        {
            "Custom" or "AccentGlow" or "NowPlaying" => true,
            "Scene" or "Auto" or "BuiltIn" => !sceneIsOledSafe,
            _ => false
        };
    }

    /// <summary>Decides what an appearance preset does to the wallpaper: keep it, turn it off, skip it on the Minimal effects tier, or apply the preset's scene.</summary>
    public static PresetWallpaperAction PresetWallpaperAction(string currentStyle, string? presetSceneId, bool minimalTier)
    {
        if (presetSceneId == null) return Helpers.PresetWallpaperAction.Keep;
        if (string.Equals(presetSceneId, "none", StringComparison.OrdinalIgnoreCase))
            return currentStyle is "Scene" or "AccentGlow"
                ? Helpers.PresetWallpaperAction.TurnOff
                : Helpers.PresetWallpaperAction.Keep;
        if (minimalTier) return Helpers.PresetWallpaperAction.Skip;
        return currentStyle is "None" or "AccentGlow" or "Scene"
            ? Helpers.PresetWallpaperAction.ApplyScene
            : Helpers.PresetWallpaperAction.Keep;
    }
}