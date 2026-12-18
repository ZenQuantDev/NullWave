using System;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Helpers;
using NullWave.Plugins.Contracts;
using Serilog;

namespace NullWave.Services.Plugins;

/// <summary>
/// Sits under every plugin's <see cref="IPluginHost.Http"/>: refuses requests without the "network" permission or to
/// hosts outside "allowedDomains", adds the User-Agent, and runs each request through a circuit breaker per plugin and
/// host (after repeated failures the host is skipped for a while instead of being hammered).
/// </summary>
public sealed class PluginHttpHandler : DelegatingHandler
{
    // Redirects are followed here, not by the socket handler, so every hop is checked against allowedDomains.
    private static readonly SocketsHttpHandler Shared = new() { PooledConnectionLifetime = TimeSpan.FromMinutes(5), AllowAutoRedirect = false };
    private const int MaxRedirects = 5;

    private readonly PluginManifest _manifest;
    private readonly string _userAgent;

    public PluginHttpHandler(PluginManifest manifest, string hostVersion, HttpMessageHandler? inner = null)
        : base(inner ?? Shared)
    {
        _manifest = manifest;
        _userAgent = $"NullWave/{hostVersion} ({manifest.Id}; +https://github.com/ZenQuantDev/NullWave)";
    }

    /// <summary>One HttpClient per plugin over the shared connection pool. Disposing it must not dispose the pool
    /// (DelegatingHandler disposes its inner handler), or one plugin would break every plugin's requests.</summary>
    public static HttpClient CreateClient(PluginManifest manifest, string hostVersion, HttpMessageHandler? inner = null) =>
        new(new PluginHttpHandler(manifest, hostVersion, inner), disposeHandler: false) { Timeout = TimeSpan.FromSeconds(15) };

    /// <summary>True when the host is one of the allowed domains or a sub-domain of one.</summary>
    public static bool IsAllowed(PluginManifest manifest, Uri uri) =>
        manifest.Permissions.Network &&
        (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp) &&
        manifest.Permissions.AllowedDomains.Any(domain =>
            uri.Host.Equals(domain, StringComparison.OrdinalIgnoreCase) ||
            uri.Host.EndsWith("." + domain, StringComparison.OrdinalIgnoreCase));

    /// <summary>Sends a plugin's request and follows redirects itself (so every hop is checked against the allowed domains): at most a fixed number of hops, never from HTTPS to HTTP, a 303 (or POST on 301/302) becomes GET, and login headers are dropped when the host changes.</summary>
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        for (var hop = 0; ; hop++)
        {
            var response = await SendCheckedAsync(request, ct);
            if (RedirectTarget(request.RequestUri!, response) is not { } next) return response;

            var status = (int)response.StatusCode;
            response.Dispose();
            if (hop >= MaxRedirects) throw new HttpRequestException($"{next.Host} redirected too many times.");

            // Same rules as the platform handler: 303 (and POST on 301/302) becomes GET; credentials never follow to another host.
            if (status == 303 || (status is 301 or 302 && request.Method == HttpMethod.Post))
            {
                request.Method = HttpMethod.Get;
                request.Content = null;
            }
            if (!next.Host.Equals(request.RequestUri!.Host, StringComparison.OrdinalIgnoreCase)) request.Headers.Authorization = null;
            request.RequestUri = next;
        }
    }

    private static Uri? RedirectTarget(Uri current, HttpResponseMessage response)
    {
        if ((int)response.StatusCode is not (301 or 302 or 303 or 307 or 308) || response.Headers.Location is not { } location) return null;
        var next = new Uri(current, location);
        // Never from HTTPS down to plain HTTP.
        return current.Scheme == Uri.UriSchemeHttps && next.Scheme == Uri.UriSchemeHttp ? null : next;
    }

    private async Task<HttpResponseMessage> SendCheckedAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var uri = request.RequestUri ?? throw new HttpRequestException("The request has no URL.");
        if (!IsAllowed(_manifest, uri))
        {
            // Host only: the full URL can carry API keys.
            Log.Warning("[PluginHost] Plugin {PluginId} was refused a request to {Host} (not in its allowedDomains or no network permission)",
                _manifest.Id, uri.Host);
            throw new HttpRequestException($"Plugin '{_manifest.Id}' may not contact {uri.Host}: add it to allowedDomains in plugin.json.");
        }

        if (!request.Headers.UserAgent.Any()) request.Headers.TryAddWithoutValidation("User-Agent", _userAgent);

        var breaker = CircuitBreakerRegistry.Get($"plugin:{_manifest.Id}:{uri.Host}");
        return await breaker.ExecuteHttpAsync(() => base.SendAsync(request, ct), ct)
               ?? throw new RequestsPausedException($"{uri.Host} is failing or rate-limiting; NullWave paused requests to it for a while.");
    }
}

/// <summary>Not a new failure: the circuit breaker is holding requests back, and has logged why.</summary>
public sealed class RequestsPausedException(string message) : System.Net.Http.HttpRequestException(message);
