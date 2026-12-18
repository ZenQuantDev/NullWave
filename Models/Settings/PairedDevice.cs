using System;

namespace NullWave.Models;

/// <summary>What a paired device may do on this one. Default is the safest; a missing value in old prefs.json loads as ReadOnly.</summary>
public enum DeviceAccess { ReadOnly, Ask, Full }

/// <summary>A device paired over LAN. KeyHash (full SHA-256 of its public key) is the identity; Name is its own claim.</summary>
public sealed record PairedDevice(string Name, string KeyHash, DateTime PairedUtc, DeviceAccess Access = DeviceAccess.ReadOnly);
