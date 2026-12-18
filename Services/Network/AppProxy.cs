using System;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Helpers;
using NullWave.Models;

namespace NullWave.Services;

public enum ProxyMode { Off, System, Custom }

/// <summary>
/// The one proxy setting (D7). <see cref="Install"/> makes it <see cref="HttpClient.DefaultProxy"/>, so every handler
/// that does not set its own proxy (NullWave's clients, plugins' host.Http, in-process plugin clients) asks it on each
/// request and follows settings changes without being recreated. yt-dlp gets the same proxy through <see cref="ForYtDlp"/>.
/// Loopback is never proxied, so local AI servers stay direct in every mode.
/// </summary>
public sealed class AppProxy : IWebProxy
{
    public const string DefaultBypass = "localhost;127.0.0.1;::1";
    // .NET 10 SocketsHttpHandler accepts exactly these (its NotSupportedException lists them); yt-dlp's requests handler too.
    public static readonly string[] Schemes = ["http", "https", "socks4", "socks4a", "socks5", "socks5h"];
    /// <summary>Keystore name part for the proxy password: "Proxy:ProxyUrl".</summary>
    public const string PasswordPref = nameof(Preferences.ProxyUrl);
    public const string TestUrl = "https://api.github.com/repos/ZenQuantDev/NullWave/releases?per_page=1";

    private readonly Func<Preferences> _prefs;
    private readonly IWebProxy _system;
    private Tuple<string, WebProxy>? _custom; // one reference, so request threads never see a torn pair

    public AppProxy(Func<Preferences> prefs, IWebProxy system)
    {
        _prefs = prefs;
        _system = system;
    }

    /// <summary>Call before the first HTTP request: handlers read DefaultProxy once, on their first send.</summary>
    public static void Install(PreferencesService prefs)
    {
        if (HttpClient.DefaultProxy is AppProxy) return;
        HttpClient.DefaultProxy = new AppProxy(() => prefs.Current, HttpClient.DefaultProxy);
    }

    /// <summary>The OS proxy as .NET saw it before <see cref="Install"/>.</summary>
    public static IWebProxy SystemProxy => HttpClient.DefaultProxy is AppProxy a ? a._system : HttpClient.DefaultProxy;

    /// <summary>Reads the proxy mode from the preferences; unknown text falls back to System.</summary>
    public static ProxyMode ModeOf(Preferences p) =>
        Enum.TryParse<ProxyMode>(p.ProxyMode, ignoreCase: true, out var m) && Enum.IsDefined(m) ? m : ProxyMode.System;

    /// <summary>The proxy to use for a destination, or null for a direct connection.</summary>
    public Uri? GetProxy(Uri destination) => Route(destination);
    /// <summary>True when this host is connected to directly.</summary>
    public bool IsBypassed(Uri host) => Route(host) == null;

    /// <summary>Proxy login: from the custom proxy or the system proxy, none otherwise.</summary>
    public ICredentials? Credentials
    {
        get
        {
            var p = _prefs();
            return ModeOf(p) switch
            {
                ProxyMode.Custom => CustomProxy(p)?.Credentials,
                ProxyMode.System => _system.Credentials,
                _ => null,
            };
        }
        set { }
    }

    /// <summary>The proxy for this destination, or null for a direct connection.</summary>
    public Uri? Route(Uri destination)
    {
        if (destination.IsLoopback) return null;
        var p = _prefs();
        switch (ModeOf(p))
        {
            case ProxyMode.Off:
                return null;
            case ProxyMode.Custom:
                var proxy = CustomProxy(p);
                return proxy == null || IsInBypassList(destination, p.ProxyBypass) ? null : proxy.Address;
            default:
                if (_system.IsBypassed(destination)) return null;
                var sys = _system.GetProxy(destination);
                return sys == null || sys == destination ? null : sys;
        }
    }

    /// <summary>"none", "system", "system (direct)" or "custom", for the Test result and diagnostics.</summary>
    public string SourceFor(Uri destination) => ModeOf(_prefs()) switch
    {
        ProxyMode.Off => "none",
        ProxyMode.Custom => Route(destination) == null ? "custom (bypassed)" : "custom",
        _ => Route(destination) is { } u ? $"system ({u.Authority})" : "system (direct)",
    };

    private WebProxy? CustomProxy(Preferences p)
    {
        var url = (p.ProxyUrl ?? string.Empty).Trim();
        if (url.Length == 0 || Validate(url) != null) return null;
        var full = ProxyCredentials.Resolve(PasswordPref, url);
        if (_custom is { } cached && cached.Item1 == full) return cached.Item2;

        var uri = new Uri(full);
        var proxy = new WebProxy(new UriBuilder(uri) { UserName = string.Empty, Password = string.Empty }.Uri);
        if (uri.UserInfo.Length > 0)
        {
            var parts = uri.UserInfo.Split(':', 2);
            proxy.Credentials = new NetworkCredential(Uri.UnescapeDataString(parts[0]),
                parts.Length > 1 ? Uri.UnescapeDataString(parts[1]) : string.Empty);
        }
        _custom = Tuple.Create(full, proxy);
        return proxy;
    }

    /// <summary>Entries split on comma, semicolon or space; "example.com", ".example.com" and "*.example.com" all match sub-domains.</summary>
    public static bool IsInBypassList(Uri destination, string? bypassList)
    {
        var host = destination.IdnHost.Trim('[', ']');
        foreach (var raw in (bypassList ?? string.Empty).Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var entry = raw.TrimStart('*').Trim('[', ']').TrimStart('.');
            if (entry.Length == 0) continue;
            if (host.Equals(entry, StringComparison.OrdinalIgnoreCase) ||
                host.EndsWith("." + entry, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    /// <summary>Null when the URL is empty or usable; otherwise the reason (English, shown with a localized prefix).</summary>
    public static string? Validate(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return null;
        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri) || uri.Host.Length == 0)
            return "expected scheme://host:port";
        if (!Schemes.Contains(uri.Scheme))
            return $"scheme '{uri.Scheme}' is not supported (use {string.Join(", ", Schemes)})";
        if (uri.Port <= 0) return "a port is required";
        if (uri.AbsolutePath != "/" || uri.Query.Length > 0 || uri.Fragment.Length > 0)
            return "the URL must not have a path or query";
        return null;
    }

    /// <summary>
    /// The proxy for yt-dlp, password included: "" forces a direct connection (--proxy "" becomes "__noproxy__" in
    /// YoutubeDL.proxies, which also ignores HTTP(S)_PROXY), null leaves yt-dlp on its own defaults.
    /// shortcut: yt-dlp has no bypass flag, so the bypass list applies to NullWave's own HTTP only.
    /// </summary>
    public static string? ForYtDlp(Preferences p, IWebProxy? system = null)
    {
        switch (ModeOf(p))
        {
            case ProxyMode.Off:
                return string.Empty;
            case ProxyMode.Custom:
                var url = (p.ProxyUrl ?? string.Empty).Trim();
                return url.Length == 0 || Validate(url) != null ? string.Empty : ProxyCredentials.Resolve(PasswordPref, url);
            default:
                // yt-dlp reads env vars and the registry ProxyServer (urllib getproxies) but not PAC or auto-detect,
                // so on Windows pass what .NET resolved. Elsewhere .NET and yt-dlp read the same env vars.
                if (!OperatingSystem.IsWindows()) return null;
                var probe = new Uri("https://www.youtube.com/");
                var sys = system ?? SystemProxy;
                if (sys.IsBypassed(probe) || sys.GetProxy(probe) is not { } u || u == probe) return null;
                return u.GetLeftPart(UriPartial.Authority);
        }
    }

    public sealed record TestResult(bool Ok, long Milliseconds, string Source, string? Error);

    /// <summary>One HTTPS request through the proxy the given settings describe (GitHub releases API, already used by update checks).</summary>
    public static async Task<TestResult> TestAsync(Preferences p, CancellationToken ct = default)
    {
        var proxy = new AppProxy(() => p, SystemProxy);
        var target = new Uri(TestUrl);
        var source = proxy.SourceFor(target);
        using var http = new HttpClient(new SocketsHttpHandler { Proxy = proxy, UseProxy = true })
        {
            Timeout = TimeSpan.FromSeconds(10),
        };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("NullWave-ProxyTest");
        var sw = Stopwatch.StartNew();
        try
        {
            using var response = await http.GetAsync(target, HttpCompletionOption.ResponseHeadersRead, ct);
            sw.Stop();
            return response.IsSuccessStatusCode
                ? new TestResult(true, sw.ElapsedMilliseconds, source, null)
                : new TestResult(false, sw.ElapsedMilliseconds, source, $"HTTP {(int)response.StatusCode} {response.ReasonPhrase}");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or NotSupportedException)
        {
            var message = ex is TaskCanceledException ? "timed out after 10 s" : ex.Message;
            return new TestResult(false, sw.ElapsedMilliseconds, source, message);
        }
    }
}
