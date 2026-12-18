using System;
using System.Linq;
using NullWave.Models;

namespace NullWave.Services.Plugins;

/// <summary>
/// Persisted on/off state for plugins that have no dedicated preference flag.
/// Keyed by manifest Id in Preferences.PluginConfigs.
/// </summary>
public static class PluginEnabledState
{
    /// <summary>Whether the plugin is on: its saved setting, else the old pre-0.6.6 flag (Last.fm, OpenWeather, Ollama), else the default.</summary>
    public static bool Resolve(Preferences prefs, string pluginId, bool byDefault = true) =>
        prefs.PluginConfigs
            .FirstOrDefault(config => string.Equals(config.Name, pluginId, StringComparison.OrdinalIgnoreCase))
            ?.Enabled ?? LegacyFlag(prefs, pluginId) ?? byDefault;

    // Last.fm, OpenWeather and Ollama were built in before 0.6.6 and kept their switch in a Preferences flag.
    private static bool? LegacyFlag(Preferences prefs, string pluginId) => pluginId.ToLowerInvariant() switch
    {
        "lastfm" => prefs.EnableLastFm,
        "openweather" => prefs.EnableOpenWeather,
        "ollama" => prefs.EnableOllama,
        _ => null
    };

    /// <summary>Saves the plugin's on/off state.</summary>
    public static void Persist(Preferences prefs, string pluginId, bool enabled) => ConfigFor(prefs, pluginId).Enabled = enabled;

    /// <summary>The plugin's entry in Preferences.PluginConfigs, added when missing.</summary>
    public static PluginConfig ConfigFor(Preferences prefs, string pluginId, bool byDefault = true)
    {
        var config = prefs.PluginConfigs
            .FirstOrDefault(item => string.Equals(item.Name, pluginId, StringComparison.OrdinalIgnoreCase));
        if (config == null)
        {
            // Start from the current state, so storing a setting does not switch a plugin on.
            config = new PluginConfig { Name = pluginId, Enabled = Resolve(prefs, pluginId, byDefault) };
            prefs.PluginConfigs.Add(config);
        }
        return config;
    }
}
