using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace NullWave.Plugins.Contracts;

public enum PluginSettingKind { Bool, Number, Text, Url, Secret, Select }

/// <summary>
/// One user-facing setting, declared in plugin.json under "settings". NullWave renders it under the plugin's row in
/// Settings → Integrations and stores it; the plugin reads it with <see cref="IPluginHost.GetSetting{T}"/>.
/// Secret values are kept in the encrypted key store, never in preferences.
/// </summary>
public sealed record PluginSettingField(string Key, PluginSettingKind Kind, string Label)
{
    [JsonPropertyName("description")]
    public string? Description { get; init; }

    /// <summary>Value used until the user changes it, written the way the setting is stored (invariant culture).</summary>
    [JsonPropertyName("default")]
    public string? Default { get; init; }

    /// <summary>Number only.</summary>
    [JsonPropertyName("min")]
    public double? Min { get; init; }

    [JsonPropertyName("max")]
    public double? Max { get; init; }

    [JsonPropertyName("step")]
    public double? Step { get; init; }

    /// <summary>Select only: the allowed values.</summary>
    [JsonPropertyName("options")]
    public IReadOnlyList<string> Options { get; init; } = Array.Empty<string>();
}
