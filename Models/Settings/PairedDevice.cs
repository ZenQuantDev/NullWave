using System;

namespace NullWave.Models;

/// <summary>What a paired device may do on this one. Default is the safest; a missing value in old prefs.json loads as ReadOnly.</summary>
public enum DeviceAccess { ReadOnly, Ask, Full }

/// <summary>A device paired over LAN. KeyHash (full SHA-256 of its public key) is the identity; Name is its own claim.</summary>
public sealed record PairedDevice(string Name, string KeyHash, DateTime PairedUtc, DeviceAccess Access = DeviceAccess.ReadOnly)
{
    /// <summary>The user's own device; otherwise a friend's, which may do less. Devices saved by 0.7.0 count as a friend's.</summary>
    public bool IsMine { get; init; }

    /// <summary>Where it was reached before, "192.168.1.20:53318", best first. They prove nothing: the key is checked on every connection.</summary>
    public string[] Addresses { get; init; } = [];

    public DateTime? LastSeenUtc { get; init; }

    /// <summary>The other device removed this one. Pairing again clears it.</summary>
    public bool EndedByPeer { get; init; }
}
