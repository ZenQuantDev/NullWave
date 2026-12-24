using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace NullWave.Plugins.Contracts;

public enum PluginAvailability { Installed, Installable, Planned }

/// <summary>
/// Metadata describing a plugin's identity, capabilities, and requirements.
/// </summary>
public sealed record PluginManifest(
    string Id,
    string Name,
    string Author,
    string Version,
    string Description,
    ProviderKind[] Kinds,
    bool BuiltIn,
    PluginAvailability Availability)
{
    [JsonPropertyName("entryPoint")]
    public string EntryPoint { get; init; } = string.Empty;

    [JsonPropertyName("permissions")]
    public PluginPermissions Permissions { get; init; } = new();

    /// <summary>Contracts version the plugin was built against ("1.0"). Missing means 1.0.</summary>
    [JsonPropertyName("apiVersion")]
    public string? ApiVersion { get; init; }

    [JsonPropertyName("icon")]
    public string? Icon { get; init; }

    [JsonPropertyName("homepage")]
    public string? Homepage { get; init; }

    [JsonPropertyName("minHostVersion")]
    public string? MinHostVersion { get; init; }

    [JsonPropertyName("license")]
    public string? License { get; init; }

    /// <summary>Whether the plugin starts switched on before the user ever toggled it. Bundled extras ship off.</summary>
    [JsonPropertyName("enabledByDefault")]
    public bool EnabledByDefault { get; init; } = true;

    /// <summary>User-facing settings, rendered under the plugin's row in Settings → Integrations.</summary>
    [JsonPropertyName("settings")]
    public IReadOnlyList<PluginSettingField> Settings { get; init; } = Array.Empty<PluginSettingField>();
}

public sealed record PluginPermissions
{
    [JsonPropertyName("network")]
    public bool Network { get; init; }

    [JsonPropertyName("readLibrary")]
    public bool ReadLibrary { get; init; }

    [JsonPropertyName("writeLibrary")]
    public bool WriteLibrary { get; init; }

    [JsonPropertyName("executeProcesses")]
    public bool ExecuteProcesses { get; init; }

    [JsonPropertyName("accessApiKeys")]
    public bool AccessApiKeys { get; init; }

    [JsonPropertyName("apiKeys")]
    public IReadOnlyList<string> ApiKeys { get; init; } = Array.Empty<string>();

    [JsonPropertyName("allowedDomains")]
    public IReadOnlyList<string> AllowedDomains { get; init; } = Array.Empty<string>();
}

public interface IPluginCatalog
{
    IReadOnlyList<PluginManifest> StoreEntries { get; }
}

/// <summary>
/// The list of planned plugins from before the store. NullWave does not use it any more (the store reads a signed list);
/// it stays because contracts 1.x only add members.
/// </summary>
public sealed class StaticPluginCatalog : IPluginCatalog
{
    public IReadOnlyList<PluginManifest> StoreEntries { get; } = new[]
    {
        new PluginManifest(
            "radiobrowser", "Radio Browser", "NullWave", "—",
            "Browse and import community radio stations from the Radio Browser directory",
            new[] { ProviderKind.Radio }, false, PluginAvailability.Planned),

        new PluginManifest(
            "librivox", "LibriVox", "NullWave", "—",
            "Free public-domain audiobooks from the LibriVox archive",
            new[] { ProviderKind.Radio }, false, PluginAvailability.Planned),

        new PluginManifest(
            "spotify", "Spotify", "NullWave", "—",
            "Import playlists and fetch metadata from Spotify (Premium account required)",
            new[] { ProviderKind.Metadata, ProviderKind.PlaylistImport }, false, PluginAvailability.Planned),

        new PluginManifest(
            "soundcloud", "SoundCloud", "NullWave", "—",
            "Search and import tracks from SoundCloud",
            new[] { ProviderKind.Search, ProviderKind.Download }, false, PluginAvailability.Planned),

        new PluginManifest(
            "bandcamp", "Bandcamp", "NullWave", "—",
            "Browse artists and import albums from Bandcamp",
            new[] { ProviderKind.Search, ProviderKind.Download }, false, PluginAvailability.Planned),
    };
}