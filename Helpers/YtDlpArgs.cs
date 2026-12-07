using System;
using System.Collections.Generic;
using NullWave.Services;
using NullWave.Models;

namespace NullWave.Helpers;

internal static class YtDlpArgs
{
    /// <summary>
    /// Adds the shared network args. Returns environment variables for the yt-dlp process (pass them to
    /// ProcessRunner), or null. An authenticated proxy goes through HTTP(S)_PROXY instead of --proxy,
    /// because the command line is visible to other users in the process list.
    /// yt-dlp falls back to urllib.request.getproxies() when --proxy is not given (YoutubeDL.proxies).
    /// </summary>
    public static Dictionary<string, string>? AppendNetworkArgs(List<string> args, Preferences p)
    {
        // Force UTF-8 output to prevent dropping fullwidth/special characters on non-UTF-8 locales (e.g. cp1251)
        args.Add("--encoding");
        args.Add("utf-8");

        Dictionary<string, string>? env = null;
        // Unified proxy (D7): "" (Off) becomes --proxy "", which yt-dlp maps to "__noproxy__" and so also ignores env proxies.
        var proxy = AppProxy.ForYtDlp(p);
        if (proxy != null && ProxyCredentials.HasPassword(proxy))
        {
            env = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["HTTP_PROXY"] = proxy,
                ["HTTPS_PROXY"] = proxy,
            };
            if (!OperatingSystem.IsWindows())
            {
                env["http_proxy"] = proxy;
                env["https_proxy"] = proxy;
            }
        }
        else if (proxy != null)
        {
            args.Add("--proxy");
            args.Add(proxy);
        }

        // shortcut: yt-dlp has no env var for the geo proxy, so its password still goes on the command line.
        var geo = ProxyCredentials.Resolve(nameof(Preferences.YtDlpGeoProxy), p.YtDlpGeoProxy);
        if (geo.Length > 0)
        {
            args.Add("--geo-verification-proxy");
            args.Add(geo);
        }
        return env;
    }
}
