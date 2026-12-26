using System;

namespace NullWave.Plugins.Contracts;

/// <summary>Version of this contracts assembly. Minor versions only add members, so a plugin runs on the same major
/// and an equal or newer minor; a plugin built for a newer minor may use members this host does not have.</summary>
public static class ContractsInfo
{
    public const string ApiVersion = "1.4"; // 1.1: ILyricsProvider. 1.2: IPlaylistImportProvider, IDiscoveryProvider. 1.3: allowsHost. 1.4: TrackDetails.Duration, MetadataCapabilities.Releases

    /// <summary>True when a manifest's apiVersion ("1.0", missing = 1.0) can run on this host.</summary>
    public static bool IsCompatible(string? apiVersion)
    {
        if (string.IsNullOrWhiteSpace(apiVersion)) return true;
        var host = Version.Parse(ApiVersion);
        return Version.TryParse(apiVersion.Contains('.') ? apiVersion : apiVersion + ".0", out var wanted)
               && wanted.Major == host.Major && wanted.Minor <= host.Minor;
    }
}
