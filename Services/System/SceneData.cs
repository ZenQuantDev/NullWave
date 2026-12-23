using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Avalonia.Media;

namespace NullWave.Services;

/// <summary>One layer of a data scene. Colours are "accent", "accent2" or "#RRGGBB" / "#AARRGGBB".</summary>
public sealed record SceneLayer(
    string Type,        // gradient | radial | blobs | stars
    string Color,
    string Color2,      // gradient end; empty = fades to transparent
    double Angle,       // gradient: degrees, 0 = top to bottom, 90 = left to right
    int Count,          // blobs, stars
    double Size,        // blobs: radius, radial: radius (both as a share of the window's longer side); stars: size in pixels
    double Opacity,     // 0..1
    int Seed,
    double X, double Y, // radial centre, 0..1
    double Drift,       // 0..1: how far it wanders when scene motion is on
    double Reactive,    // 0..1: how much the music level changes its opacity when scenes react to music
    bool Full);         // drawn on the Full effects tier only

/// <summary>
/// A wallpaper scene described by data (W9) instead of XAML, so a new look is a small JSON file. The model is validated and
/// clamped here: a user file can be wrong or hostile, and an over-large one must not stall the window.
/// </summary>
public sealed record SceneData(string Id, string Name, bool OledSafe, string Background, IReadOnlyList<SceneLayer> Layers)
{
    public const int MaxLayers = 12, MaxBlobs = 40, MaxStars = 400, MaxFileBytes = 64 * 1024;
    private static readonly Regex IdPattern = new("^[a-z][a-z0-9_-]{1,31}$", RegexOptions.Compiled);
    private static readonly string[] Types = ["gradient", "radial", "blobs", "stars"];

    public bool HasMotion => Layers.Any(l => l.Drift > 0);
    public bool IsReactive => Layers.Any(l => l.Reactive > 0);

    /// <summary>Reads a scene. Returns null (with the reason) when the text is not a usable scene.</summary>
    public static SceneData? Parse(string json, out string? error)
    {
        error = null;
        try
        {
            if (json.Length > MaxFileBytes) { error = "file too large"; return null; }
            using var doc = JsonDocument.Parse(json, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) { error = "not an object"; return null; }

            var id = Str(root, "id");
            if (!IdPattern.IsMatch(id)) { error = "id must be 2-32 lowercase letters, digits, - or _, starting with a letter"; return null; }
            if (!root.TryGetProperty("layers", out var layersEl) || layersEl.ValueKind != JsonValueKind.Array) { error = "no layers"; return null; }

            var layers = new List<SceneLayer>();
            foreach (var el in layersEl.EnumerateArray().Take(MaxLayers))
            {
                if (el.ValueKind != JsonValueKind.Object) continue;
                var type = Str(el, "type").ToLowerInvariant();
                if (!Types.Contains(type)) { error = $"unknown layer type \"{type}\""; return null; }
                var color = Str(el, "color", "accent");
                var color2 = Str(el, "color2");
                if (!IsColor(color) || (color2.Length > 0 && !IsColor(color2))) { error = "bad colour"; return null; }
                var maxCount = type == "stars" ? MaxStars : MaxBlobs;
                layers.Add(new SceneLayer(type, color, color2,
                    Num(el, "angle", 0, -360, 360),
                    (int)Num(el, "count", type == "stars" ? 80 : 5, 0, maxCount),
                    Num(el, "size", type == "stars" ? 1.5 : 0.4, 0.001, type == "stars" ? 8 : 2),
                    Num(el, "opacity", 0.6, 0, 1),
                    (int)Num(el, "seed", 1, 0, 100000),
                    Num(el, "x", 0.5, 0, 1), Num(el, "y", 0.5, 0, 1),
                    Num(el, "drift", 0, 0, 1), Num(el, "reactive", 0, 0, 1),
                    el.TryGetProperty("full", out var f) && f.ValueKind == JsonValueKind.True));
            }
            if (layers.Count == 0) { error = "no usable layers"; return null; }

            var background = Str(root, "background");
            if (background.Length > 0 && !IsColor(background)) { error = "bad background colour"; return null; }
            var name = Str(root, "name", id);
            return new SceneData(id, name.Length > 40 ? name[..40] : name, root.TryGetProperty("oledSafe", out var o) && o.ValueKind == JsonValueKind.True, background, layers);
        }
        catch (JsonException ex) { error = ex.Message; return null; }
    }

    private static string Str(JsonElement el, string name, string fallback = "") =>
        el.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()?.Trim() ?? fallback : fallback;

    private static double Num(JsonElement el, string name, double fallback, double min, double max)
    {
        var value = el.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetDouble(out var d) && double.IsFinite(d) ? d : fallback;
        return Math.Clamp(value, min, max);
    }

    /// <summary>True for a colour code, or "accent" and "accent2" for the colours of the theme.</summary>
    public static bool IsColor(string token) =>
        token is "accent" or "accent2" || Avalonia.Media.Color.TryParse(token, out _);

    /// <summary>A colour token as a colour; accent tokens use the theme's current accents.</summary>
    public static Color Resolve(string token, Color accent, Color accent2) => token switch
    {
        "accent" => accent,
        "accent2" => accent2,
        _ => Avalonia.Media.Color.TryParse(token, out var c) ? c : Colors.Transparent
    };

    /// <summary>The same colour, made more see-through.</summary>
    public static Color WithOpacity(Color c, double opacity) =>
        Color.FromArgb((byte)Math.Clamp(Math.Round(c.A * opacity), 0, 255), c.R, c.G, c.B);

    /// <summary>The same points for the same seed on every run and machine (x, y in 0..1, and a 0..1 random "phase").</summary>
    public static IReadOnlyList<(double X, double Y, double Phase)> Points(int seed, int count)
    {
        var state = (uint)seed * 2654435761u + 0x9E3779B9u;
        double Next()
        {
            state ^= state << 13; state ^= state >> 17; state ^= state << 5;   // xorshift32
            return (state & 0xFFFFFF) / (double)0x1000000;
        }
        var points = new List<(double, double, double)>(count);
        for (var i = 0; i < count; i++) points.Add((Next(), Next(), Next()));
        return points;
    }

    /// <summary>The share of a layer's drift at time t: a slow loop, different for each point.</summary>
    public static (double Dx, double Dy) Wander(double seconds, double phase, double drift) =>
        (Math.Sin(seconds * 0.07 + phase * 6.283) * drift * 0.04, Math.Cos(seconds * 0.05 + phase * 6.283) * drift * 0.04);
}
