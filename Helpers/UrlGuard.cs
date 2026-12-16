using System;
using System.Net;
using System.Net.Sockets;

namespace NullWave.Helpers;

/// <summary>
/// Gate for addresses that come from somebody else (tags, playlists, downloaded metadata) before the app fetches them.
/// Only http(s) to a public host passes: no loopback, private, link-local or unique-local address, and no "localhost".
/// shortcut: checks the literal host only; a name that resolves to a private address (DNS rebinding) is not caught.
/// Upgrade to a connect-time check (SocketsHttpHandler.ConnectCallback) if the app ever runs as a server for others.
/// </summary>
public static class UrlGuard
{
    public static bool IsPublicHttp(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && IsPublicHttp(uri);

    public static bool IsPublicHttp(Uri uri)
    {
        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) return false;
        var host = uri.IdnHost;
        if (string.IsNullOrEmpty(host)) return false;
        if (host.Equals("localhost", StringComparison.OrdinalIgnoreCase) || host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".local", StringComparison.OrdinalIgnoreCase) || host.EndsWith(".internal", StringComparison.OrdinalIgnoreCase)) return false;
        if (!IPAddress.TryParse(host, out var ip)) return true; // a normal name
        if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
        return !IsPrivate(ip);
    }

    private static bool IsPrivate(IPAddress ip)
    {
        if (IPAddress.IsLoopback(ip) || ip.Equals(IPAddress.Any) || ip.Equals(IPAddress.IPv6Any)) return true;
        if (ip.AddressFamily == AddressFamily.InterNetwork)
        {
            var b = ip.GetAddressBytes();
            return b[0] == 10 || b[0] == 0 || b[0] >= 224
                || (b[0] == 172 && b[1] is >= 16 and <= 31)
                || (b[0] == 192 && b[1] == 168)
                || (b[0] == 169 && b[1] == 254)
                || (b[0] == 100 && b[1] is >= 64 and <= 127); // carrier-grade NAT
        }
        if (ip.AddressFamily == AddressFamily.InterNetworkV6)
        {
            var b = ip.GetAddressBytes();
            return ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal || ip.IsIPv6Multicast || (b[0] & 0xFE) == 0xFC; // fc00::/7
        }
        return true;
    }
}
