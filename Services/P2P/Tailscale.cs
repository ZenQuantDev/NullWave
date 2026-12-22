using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text.Json;

namespace NullWave.Services.P2P;

public sealed record TailscalePeer(string Name, IPAddress[] Addresses, bool Online);

/// <summary>
/// Foundation for finding paired devices over Tailscale (ROADMAP v0.7.0, not wired in yet). Pure parsing, so it is testable without
/// Tailscale installed. Trust never comes from here: the pinned key still decides.
/// </summary>
public static class Tailscale
{
    /// <summary>The first address in 100.64.0.0/10 among the local addresses, or null: "Tailscale connected".</summary>
    public static IPAddress? FindLocalAddress(IEnumerable<IPAddress> localAddresses) =>
        localAddresses.FirstOrDefault(PairingInvite.IsVpnAddress);

    /// <summary>Peers from the output of <c>tailscale status --json</c>. Bad or empty JSON gives an empty list, never an exception.</summary>
    public static IReadOnlyList<TailscalePeer> ParsePeers(string? statusJson)
    {
        var peers = new List<TailscalePeer>();
        try
        {
            using var doc = JsonDocument.Parse(statusJson ?? "");
            if (!doc.RootElement.TryGetProperty("Peer", out var map) || map.ValueKind != JsonValueKind.Object) return peers;
            foreach (var entry in map.EnumerateObject())
            {
                var p = entry.Value;
                var addresses = p.TryGetProperty("TailscaleIPs", out var ips) && ips.ValueKind == JsonValueKind.Array
                    ? ips.EnumerateArray().Select(i => IPAddress.TryParse(i.GetString(), out var a) ? a : null)
                        .OfType<IPAddress>().Where(PairingInvite.IsVpnAddress).ToArray()
                    : [];
                if (addresses.Length == 0) continue;
                var name = p.TryGetProperty("HostName", out var h) ? h.GetString() : null;
                peers.Add(new TailscalePeer(PeerProtocol.CleanName(name), addresses,
                    p.TryGetProperty("Online", out var o) && o.ValueKind == JsonValueKind.True));
            }
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException) { peers.Clear(); } // the second: valid JSON of another shape
        return peers;
    }
}
