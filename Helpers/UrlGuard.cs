using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Threading.Tasks;

namespace NullWave.Helpers;

/// <summary>
/// Gate for addresses that come from somebody else (tags, playlists, downloaded metadata) before the app fetches them.
/// Only http(s) to a public host passes: no loopback, private, link-local or unique-local address, and no "localhost".
/// shortcut: checks the literal host only; a name that resolves to a private address (DNS rebinding) is not caught.
/// Upgrade to a connect-time check (SocketsHttpHandler.ConnectCallback) if the app ever runs as a server for others.
/// </summary>
public static class UrlGuard
{
    /// <summary>True for a web address on the internet, not on this PC or in the home network.</summary>
    public static bool IsPublicHttp(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && IsPublicHttp(uri);

    /// <summary>The same check for an address that is already parsed. It looks at the written address only; a name is not looked up.</summary>
    public static bool IsPublicHttp(Uri uri)
    {
        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) return false;
        var host = uri.IdnHost.TrimEnd('.'); // "localhost." is localhost
        if (string.IsNullOrEmpty(host)) return false;
        if (host.Equals("localhost", StringComparison.OrdinalIgnoreCase) || host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".local", StringComparison.OrdinalIgnoreCase) || host.EndsWith(".internal", StringComparison.OrdinalIgnoreCase)) return false;
        if (!IPAddress.TryParse(host, out var ip)) return true; // a normal name
        if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
        return !IsPrivate(ip);
    }

    /// <summary>A client for <see cref="GetPublicBytesAsync"/>: redirects are left to it, so each hop is checked.</summary>
    public static HttpClient CreateImageClient() => new(new SocketsHttpHandler { AllowAutoRedirect = false })
    {
        Timeout = TimeSpan.FromSeconds(8),
        MaxResponseContentBufferSize = 10 * 1024 * 1024, // a picture is far smaller
        DefaultRequestHeaders = { { "User-Agent", AppVersionInfo.UserAgent } } // Wikimedia refuses pictures without one
    };

    /// <summary>
    /// Downloads from a public address, following up to five redirects by hand. Null when any hop is not public http(s),
    /// goes from https down to http, or there are too many. Other failures throw, as GetByteArrayAsync does.
    /// </summary>
    public static async Task<byte[]?> GetPublicBytesAsync(HttpClient http, string url)
    {
        using var response = await GetPublicAsync(http, url, HttpCompletionOption.ResponseContentRead);
        return response == null ? null : await response.Content.ReadAsByteArrayAsync();
    }

    /// <summary>
    /// True when the address answers with a running radio stream: a station's "icy-" headers, or sound without an end (no length).
    /// Only the headers are read. False when it cannot be reached.
    /// </summary>
    public static async Task<bool> IsLiveStreamAsync(HttpClient http, string url)
    {
        try
        {
            using var response = await GetPublicAsync(http, url, HttpCompletionOption.ResponseHeadersRead);
            return response != null && (response.Headers.Any(h => h.Key.StartsWith("icy-", StringComparison.OrdinalIgnoreCase))
                || (response.Content.Headers.ContentLength == null
                    && response.Content.Headers.ContentType?.MediaType?.StartsWith("audio/", StringComparison.OrdinalIgnoreCase) == true));
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or UriFormatException)
        {
            return false;
        }
    }

    /// <summary>The address a public link ends at after its redirects. Only the headers are read. Null when a hop is not public.</summary>
    public static async Task<Uri?> FinalAddressAsync(HttpClient http, string url)
    {
        using var response = await GetPublicAsync(http, url, HttpCompletionOption.ResponseHeadersRead);
        return response?.RequestMessage?.RequestUri;
    }

    private static async Task<HttpResponseMessage?> GetPublicAsync(HttpClient http, string url, HttpCompletionOption completion)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return null;
        for (var hop = 0; hop <= 5; hop++)
        {
            if (!IsPublicHttp(uri)) return null;
            var response = await http.GetAsync(uri, completion);
            if ((int)response.StatusCode is 301 or 302 or 303 or 307 or 308 && response.Headers.Location is { } location)
            {
                response.Dispose();
                var next = new Uri(uri, location.OriginalString); // as text: on Linux a parsed "/path" counts as a file address
                if (uri.Scheme == Uri.UriSchemeHttps && next.Scheme == Uri.UriSchemeHttp) return null;
                uri = next;
                continue;
            }
            try { return response.EnsureSuccessStatusCode(); }
            catch { response.Dispose(); throw; }
        }
        return null;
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
