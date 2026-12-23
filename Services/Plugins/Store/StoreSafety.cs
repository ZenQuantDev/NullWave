using System;
using System.Security.Cryptography;

namespace NullWave.Services.Plugins;

/// <summary>Two small checks for the plugin store. <see cref="ConsentKey"/> waits for unverified plugins and is not used yet.</summary>
public static class StoreSafety
{
    /// <summary>
    /// A store index with a lower serial than the one already seen is an old, possibly vulnerable copy replayed by a mirror: refuse it.
    /// Equal is fine (same index fetched again). Needs a "Serial" number in the signed index; the first fetch has nothing saved (null).
    /// </summary>
    public static bool IsRollback(long? savedSerial, long incomingSerial) => savedSerial is { } saved && incomingSerial < saved;

    /// <summary>
    /// Key for "the person accepted the warning for this unverified plugin": id plus SHA-256 of its manifest file. A changed manifest
    /// (a new version, new hosts) gives a new key, so the warning shows again.
    /// </summary>
    public static string ConsentKey(string pluginId, byte[] manifestBytes) =>
        pluginId.ToLowerInvariant() + ":" + Convert.ToHexString(SHA256.HashData(manifestBytes));
}
