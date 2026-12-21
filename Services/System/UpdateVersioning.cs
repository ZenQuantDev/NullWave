using System;
using System.Text.Json;
using NullWave.Helpers;

namespace NullWave.Services;

public static class UpdateVersioning
{
    /// <summary>Whether a scheduled update check is due: Startup always, Daily after 24 hours, Weekly after 7 days, anything else (Never) not at all.</summary>
    public static bool IsCheckDue(string? schedule, DateTime? lastCheckUtc, DateTime nowUtc) => schedule switch
    {
        "Startup" => true,
        "Daily" => lastCheckUtc is not { } last || nowUtc - last >= TimeSpan.FromHours(24),
        "Weekly" => lastCheckUtc is not { } last || nowUtc - last >= TimeSpan.FromDays(7),
        _ => false
    };

    /// <summary>The version without build metadata after "+"; "0.0.0" when empty.</summary>
    public static string Display(string? info) =>
        string.IsNullOrWhiteSpace(info) ? "0.0.0" : info.Split('+')[0];

    /// <summary>True when the version has a pre-release part such as "-beta.1".</summary>
    public static bool IsPreRelease(string? info) => Display(info).Contains('-');

    /// <summary>SemVer precedence: true if <paramref name="candidate"/> is newer (0.6.5 &gt; 0.6.5-beta.2 &gt; 0.6.5-beta.1).</summary>
    public static bool IsNewer(string candidate, string current)
    {
        var a = Display(candidate.TrimStart('v')).Split('-', 2);
        var b = Display(current.TrimStart('v')).Split('-', 2);
        var core = CompareIds(a[0], b[0]);
        if (core != 0) return core > 0;
        if (a.Length == 1 || b.Length == 1) return a.Length < b.Length; // a release beats its pre-releases
        return CompareIds(a[1], b[1]) > 0;
    }

    private static int CompareIds(string a, string b)
    {
        var x = a.Split('.');
        var y = b.Split('.');
        for (var i = 0; i < Math.Max(x.Length, y.Length); i++)
        {
            if (i >= x.Length) return -1;
            if (i >= y.Length) return 1;
            var c = int.TryParse(x[i], out var xn) && int.TryParse(y[i], out var yn)
                ? xn.CompareTo(yn) : string.CompareOrdinal(x[i], y[i]);
            if (c != 0) return Math.Sign(c);
        }
        return 0;
    }

    /// <summary>The newest published release in a GitHub /releases response (drafts never; pre-releases only when asked).</summary>
    public static (string Version, string Url)? PickLatestRelease(JsonElement releases, bool includePreRelease)
    {
        (string Version, string Url)? best = null;
        foreach (var r in releases.EnumerateArray())
        {
            if (r.TryGetProperty("draft", out var d) && d.ValueKind == JsonValueKind.True) continue;
            if (!includePreRelease && r.TryGetProperty("prerelease", out var p) && p.ValueKind == JsonValueKind.True) continue;
            var version = r.TryGetProperty("tag_name", out var t) ? t.GetString()?.TrimStart('v') : null;
            if (string.IsNullOrWhiteSpace(version)) continue;
            if (best is null || IsNewer(version, best.Value.Version))
                best = (version, r.TryGetProperty("html_url", out var u) ? u.GetString() ?? "" : "");
        }
        return best;
    }

    /// <summary>English status line for an update check result.</summary>
    public static string StatusText(UpdateCheckResult r) => r switch
    {
        { Failed: true }            => "Couldn't check for updates (offline or rate-limited)",
        { IsUpdateAvailable: true, Source: InstallSource.Flatpak } => $"Update available: v{r.LatestVersion}. Updates come from Flathub.",
        { IsUpdateAvailable: true, Source: InstallSource.Aur } => $"Update available: v{r.LatestVersion}. Updates come from your package manager.",
        { IsUpdateAvailable: true, NotInstalled: true } => $"Update available: v{r.LatestVersion}. This copy can't update itself: download it from GitHub.",
        { IsUpdateAvailable: true } => $"Update available: v{r.LatestVersion}",
        _                           => $"You are up to date (v{r.CurrentVersion})"
    };

    /// <summary>Translated status line for an update check result.</summary>
    public static string StatusText(UpdateCheckResult r, Func<string, string> loc)
    {
        static string F(string format, string value) => string.Format(System.Globalization.CultureInfo.InvariantCulture, format, value);
        return r switch
        {
            { Failed: true }            => loc("Settings_Updates_Status_CheckFailed"),
            { IsUpdateAvailable: true, Source: InstallSource.Flatpak } => F(loc("Settings_Updates_Status_AvailableFlatpak"), r.LatestVersion),
            { IsUpdateAvailable: true, Source: InstallSource.Aur } => F(loc("Settings_Updates_Status_AvailablePackage"), r.LatestVersion),
            { IsUpdateAvailable: true, NotInstalled: true } => F(loc("Settings_Updates_Status_AvailableManual"), r.LatestVersion),
            { IsUpdateAvailable: true } => F(loc("Settings_Updates_Status_Available"), r.LatestVersion),
            _                           => F(loc("Settings_Updates_Status_UpToDate"), r.CurrentVersion)
        };
    }
}