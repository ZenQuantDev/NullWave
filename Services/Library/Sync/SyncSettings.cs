using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using NullWave.Models;

namespace NullWave.Services.Sync;

/// <summary>The few settings that are synced, in groups that belong together. Checked like a settings file (<see cref="SettingsFile"/>), so nothing else can come in.</summary>
public static class SyncSettings
{
    public static readonly IReadOnlyDictionary<string, string[]> Groups = new Dictionary<string, string[]>
    {
        ["look"] = [nameof(Preferences.ThemeMode), nameof(Preferences.AccentColor)],
        ["transitions"] = [nameof(Preferences.CrossfadeEnabled), nameof(Preferences.CrossfadeDurationSeconds), nameof(Preferences.GaplessEnabled)],
        ["equalizer"] = [nameof(Preferences.EqualizerEnabled), nameof(Preferences.EqualizerPreset), nameof(Preferences.EqualizerPreamp), nameof(Preferences.EqualizerBands)],
        ["loudness"] = [nameof(Preferences.ReplayGainMode), nameof(Preferences.LoudnessLeveling)],
    };

    private static string Take(JsonObject all, string group) =>
        new JsonObject(Groups[group].Where(all.ContainsKey).Select(n => KeyValuePair.Create(n, all[n]?.DeepClone()))).ToJsonString();

    /// <summary>The groups as they are now.</summary>
    public static Dictionary<string, SyncSetting> Read(Preferences prefs)
    {
        var (now, usual) = (JsonNode.Parse(SettingsFile.Write(prefs))!.AsObject(), JsonNode.Parse(SettingsFile.Write(new Preferences()))!.AsObject());
        return Groups.Keys.Select(g => (Group: g, Value: Clean(g, Take(now, g)), Usual: Clean(g, Take(usual, g)))).Where(g => g.Value != null)
            .ToDictionary(g => g.Group, g => new SyncSetting(g.Value!, g.Value == g.Usual)); // in the form Clean gives, or two devices would correct each other for ever
    }

    /// <summary>The valid settings of a group; null when there are none or the group is unknown.</summary>
    public static IReadOnlyDictionary<string, object?>? Parse(string group, string? value)
    {
        if (value is not { Length: <= 2000 } || !Groups.TryGetValue(group, out var names)) return null;
        try
        {
            if (JsonNode.Parse(value) is not JsonObject sent) return null;
            var file = JsonNode.Parse(Take(sent, group))!.AsObject();
            file["NullWaveSettings"] = 1;
            return SettingsFile.Read(file.ToJsonString()) is { } values && names.All(values.ContainsKey) ? values : null;
        }
        catch (Exception ex) when (ex is System.Text.Json.JsonException or InvalidOperationException or ArgumentException) { return null; }
    }

    internal static string? Clean(string group, string? value) => Parse(group, value) is { } values
        ? new JsonObject(Groups[group].Select(n => KeyValuePair.Create(n, System.Text.Json.JsonSerializer.SerializeToNode(values[n])))).ToJsonString() : null;
}
