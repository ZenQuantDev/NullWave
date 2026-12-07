using System;

namespace NullWave.Models;

/// <summary>A device paired over LAN. KeyHash (full SHA-256 of its public key) is the identity; Name is its own claim.</summary>
public sealed record PairedDevice(string Name, string KeyHash, DateTime PairedUtc);
