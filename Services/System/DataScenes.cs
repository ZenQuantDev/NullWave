using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullWave.Helpers;
using Serilog;

namespace NullWave.Services;

/// <summary>
/// The scenes made from data (W9): a few built in, and any <c>*.json</c> the user puts in the data folder's <c>scenes</c>
/// folder. A file that is not a usable scene is skipped with a log line; it never stops the app or the other scenes.
/// </summary>
public static class DataScenes
{
    public const int MaxFiles = 50;

    private const string NightSky = """
    { "id": "nightsky", "name": "Night sky", "oledSafe": true, "background": "#05070D",
      "layers": [
        { "type": "radial", "color": "accent", "x": 0.5, "y": 1.1, "size": 0.9, "opacity": 0.35 },
        { "type": "stars", "color": "#FFFFFF", "count": 140, "size": 1.4, "opacity": 0.8, "seed": 7, "drift": 0.3, "reactive": 0.5, "full": true },
        { "type": "stars", "color": "accent2", "count": 30, "size": 2.2, "opacity": 0.7, "seed": 11, "drift": 0.6, "reactive": 0.8, "full": true }
      ] }
    """;

    // Still on purpose: no drift, so it costs nothing after the first drawing.
    private const string SnowyNight = """
    { "id": "snowynight", "name": "Snowy night", "oledSafe": false, "background": "#0B1518",
      "layers": [
        { "type": "radial", "color": "#B7C8D0", "x": 0.8, "y": 0.15, "size": 0.3, "opacity": 0.3 },
        { "type": "radial", "color": "#F3EEF0", "x": 0.8, "y": 0.15, "size": 0.04, "opacity": 0.8, "full": true },
        { "type": "radial", "color": "#B7C8D0", "x": 0.2, "y": 1.25, "size": 0.5, "opacity": 0.75 },
        { "type": "radial", "color": "#B7C8D0", "x": 0.85, "y": 1.3, "size": 0.55, "opacity": 0.6, "full": true },
        { "type": "stars", "color": "#FFFFFF", "count": 120, "size": 2.2, "opacity": 0.55, "seed": 12, "full": true },
        { "type": "stars", "color": "#FFFFFF", "count": 45, "size": 4.5, "opacity": 0.5, "seed": 25, "full": true }
      ] }
    """;

    private const string Embers = """
    { "id": "embers", "name": "Embers", "oledSafe": false,
      "layers": [
        { "type": "gradient", "color": "accent", "angle": 0, "opacity": 0.5 },
        { "type": "blobs", "color": "accent2", "count": 6, "size": 0.35, "opacity": 0.35, "seed": 3, "drift": 0.8, "reactive": 0.6, "full": true },
        { "type": "blobs", "color": "accent", "count": 4, "size": 0.5, "opacity": 0.25, "seed": 9, "drift": 0.5, "full": true }
      ] }
    """;

    private static IReadOnlyList<SceneDef>? _all;
    private static Dictionary<string, SceneData> _data = new();

    /// <summary>The data scenes, built in first. Loaded on first use; <see cref="Reload"/> picks up changed files.</summary>
    public static IReadOnlyList<SceneDef> All { get { EnsureLoaded(); return _all!; } }

    /// <summary>The name and texts of a scene, or null.</summary>
    public static SceneDef? Find(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;
        EnsureLoaded();
        return _all!.FirstOrDefault(s => string.Equals(s.Id, id, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The layers a scene is drawn from, or null.</summary>
    public static SceneData? Get(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;
        EnsureLoaded();
        return _data.TryGetValue(id.ToLowerInvariant(), out var d) ? d : null;
    }

    private static void EnsureLoaded() { if (_all == null) Reload(); }

    /// <summary>Reads the scene files of the user again.</summary>
    public static void Reload() => Load(NullWavePaths.ScenesDir);

    /// <summary>Loads the built-in scenes and the files of <paramref name="folder"/> (tests pass their own folder).</summary>
    internal static void Load(string folder)
    {
        var reserved = WallpaperScenes.All.Select(s => s.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var found = new Dictionary<string, SceneData>(StringComparer.OrdinalIgnoreCase);

        void Add(string json, string source)
        {
            var scene = SceneData.Parse(json, out var error);
            if (scene == null) { Log.Warning("[Scenes] {Source} is not a usable scene: {Error}", source, error); return; }
            if (reserved.Contains(scene.Id) || !found.TryAdd(scene.Id, scene))
                Log.Warning("[Scenes] {Source}: the id \"{Id}\" is already taken", source, scene.Id);
        }

        Add(NightSky, "built-in nightsky");
        Add(Embers, "built-in embers");
        Add(SnowyNight, "built-in snowynight");
        var builtIn = found.Keys.ToHashSet(StringComparer.OrdinalIgnoreCase);
        try
        {
            if (Directory.Exists(folder))
                foreach (var file in Directory.EnumerateFiles(folder, "*.json").OrderBy(f => f, StringComparer.OrdinalIgnoreCase).Take(MaxFiles))
                {
                    if (new FileInfo(file).Length > SceneData.MaxFileBytes) { Log.Warning("[Scenes] {File} is too large", file); continue; }
                    Add(File.ReadAllText(file), Path.GetFileName(file));
                }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Log.Warning(ex, "[Scenes] Could not read {Folder}", folder); }

        _data = found.ToDictionary(p => p.Key.ToLowerInvariant(), p => p.Value);
        // The built-in ones have translated texts; a user's file brings its own name.
        _all = found.Values.Select(d => builtIn.Contains(d.Id)
            ? new SceneDef(d.Id, (d.Name, d.Name), d.OledSafe) { NameKey = $"Scene_{d.Id}", DescriptionKey = $"Scene_{d.Id}_Desc", LiteralName = null, LiteralDescription = null }
            : new SceneDef(d.Id, (d.Name, d.Name), d.OledSafe)).ToList();
    }
}
