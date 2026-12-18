using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Sockets;

namespace NullWave.Services.P2P;

/// <summary>
/// nullwave://pair?v=1&amp;h={ip}[,{more ips}]&amp;p={port}&amp;k={sha256 of host public key}&amp;t={one-time token}&amp;e={unix expiry}
/// Carries a secret (the token): never log it.
/// </summary>
public sealed record PairingInvite(IPAddress Host, int Port, string KeyHash, string Token, DateTimeOffset Expires)
{
    private const string Prefix = "nullwave://pair?";
    private const int MaxHosts = 4;

    /// <summary>More ways to reach the host (a Tailscale address next to the LAN one). Tried after <see cref="Host"/>.</summary>
    public IReadOnlyList<IPAddress> OtherHosts { get; init; } = Array.Empty<IPAddress>();

    public IEnumerable<IPAddress> AllHosts => new[] { Host }.Concat(OtherHosts);

    /// <summary>The invite as a link text: protocol version, host addresses, port, key hash, one-time token and expiry.</summary>
    public override string ToString() => string.Create(CultureInfo.InvariantCulture,
        $"{Prefix}v={PeerProtocol.Version}&h={string.Join(',', AllHosts)}&p={Port}&k={KeyHash}&t={Token}&e={Expires.ToUnixTimeSeconds()}");

    /// <summary>True when the text starts with the invite prefix.</summary>
    public static bool LooksLikeInvite(string? input) =>
        input?.Trim().StartsWith(Prefix, StringComparison.OrdinalIgnoreCase) == true;

    /// <summary>An invite from a NullWave that speaks another protocol version.</summary>
    public static bool IsOtherVersion(string? input) =>
        LooksLikeInvite(input) && input!.Trim()[Prefix.Length..].Split('&')
            .Any(p => p.StartsWith("v=", StringComparison.Ordinal) && p != $"v={PeerProtocol.Version}");

    /// <summary>100.64.0.0/10: the shared address space that Tailscale and similar VPNs hand out. Not routable on the internet.</summary>
    public static bool IsVpnAddress(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        if (address.AddressFamily != AddressFamily.InterNetwork) return false;
        var b = address.GetAddressBytes();
        return b[0] == 100 && b[1] is >= 64 and <= 127;
    }

    /// <summary>IPv4 loopback, private, link-local or VPN. An invite must not send the app to an internet host.</summary>
    public static bool IsLocalAddress(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        if (address.AddressFamily != AddressFamily.InterNetwork) return false;
        var b = address.GetAddressBytes();
        return b[0] is 127 or 10
            || (b[0] == 172 && b[1] is >= 16 and <= 31)
            || (b[0] == 192 && b[1] == 168)
            || (b[0] == 169 && b[1] == 254)
            || IsVpnAddress(address);
    }

    /// <summary>Reads an invite text (up to 512 characters). It must have this protocol version, at most the allowed number of local-network addresses, a valid port, key and token, otherwise false.</summary>
    public static bool TryParse(string? input, out PairingInvite? invite)
    {
        invite = null;
        if (!LooksLikeInvite(input) || input!.Length > 512) return false;

        var query = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var pair in input.Trim()[Prefix.Length..].Split('&'))
        {
            var kv = pair.Split('=', 2);
            if (kv.Length != 2 || !query.TryAdd(kv[0], kv[1])) return false;
        }

        if (query.GetValueOrDefault("v") != PeerProtocol.Version.ToString(CultureInfo.InvariantCulture)) return false;
        var hosts = (query.GetValueOrDefault("h") ?? "").Split(',');
        if (hosts.Length > MaxHosts) return false;
        var addresses = new List<IPAddress>();
        foreach (var text in hosts)
        {
            if (!IPAddress.TryParse(text, out var address) || !IsLocalAddress(address)) return false;
            addresses.Add(address);
        }
        if (!int.TryParse(query.GetValueOrDefault("p"), NumberStyles.None, CultureInfo.InvariantCulture, out var port)
            || port is < 1 or > 65535) return false;
        var key = query.GetValueOrDefault("k") ?? "";
        if (key.Length != 64 || !key.All(char.IsAsciiHexDigit)) return false;
        var token = query.GetValueOrDefault("t") ?? "";
        if (token.Length is < 16 or > 64) return false;
        if (!long.TryParse(query.GetValueOrDefault("e"), NumberStyles.None, CultureInfo.InvariantCulture, out var unix)
            || unix > 253402300799) return false;

        invite = new PairingInvite(addresses[0], port, key.ToLowerInvariant(), token, DateTimeOffset.FromUnixTimeSeconds(unix))
        {
            OtherHosts = addresses.Count > 1 ? addresses.Skip(1).ToArray() : Array.Empty<IPAddress>()
        };
        return true;
    }
}
