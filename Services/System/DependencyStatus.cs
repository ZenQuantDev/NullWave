using System;
using System.Globalization;

namespace NullWave.Services;

public enum DependencyState { Unknown, Checking, Missing, Ready, UpToDate, UpdateAvailable, Busy, Failed }

public static class DependencyStatus
{
    /// <summary>Missing, Ready (no known latest version), or UpToDate / UpdateAvailable by comparing the installed version with the latest.</summary>
    public static DependencyState ClassifyYtDlp(DependencyInfo info)
    {
        if (!info.IsInstalled) return DependencyState.Missing;
        var latest = info.LatestVersion;
        if (string.IsNullOrWhiteSpace(latest) || latest == "unknown") return DependencyState.Ready;
        if (Version.TryParse(info.InstalledVersion, out var have) && Version.TryParse(latest, out var want))
            return have >= want ? DependencyState.UpToDate : DependencyState.UpdateAvailable;
        return string.Equals(info.InstalledVersion, latest, StringComparison.OrdinalIgnoreCase)
            ? DependencyState.UpToDate : DependencyState.UpdateAvailable;
    }

    /// <summary>An FFmpeg git build such as "N-127043-g5a54fcf75e-20260930" reads as "build 2026-09-30"; any other version is kept as it is.</summary>
    public static string Tidy(string? version)
    {
        var m = System.Text.RegularExpressions.Regex.Match(version ?? "", @"^N-\d+-g[0-9a-f]+-(\d{4})(\d{2})(\d{2})$");
        return m.Success ? $"build {m.Groups[1].Value}-{m.Groups[2].Value}-{m.Groups[3].Value}" : version ?? string.Empty;
    }

    /// <summary>The status line shown for a tool in Settings, built from its state and versions.</summary>
    public static string Text(DependencyState state, string? version, string? latest, Func<string, string> loc)
    {
        static string F(string format, params object?[] args) => string.Format(CultureInfo.InvariantCulture, format, args);
        return state switch
        {
            DependencyState.Checking => loc("Settings_Updates_Dep_Checking"),
            DependencyState.Missing => loc("Settings_Updates_Dep_Missing"),
            DependencyState.Ready => Tidy(version),
            DependencyState.UpToDate => F(loc("Settings_Updates_Dep_UpToDate"), version),
            DependencyState.UpdateAvailable => F(loc("Settings_Updates_Dep_UpdateAvailable"), version, latest),
            DependencyState.Busy => loc("Settings_Updates_Dep_Busy"),
            DependencyState.Failed => string.IsNullOrEmpty(version)
                ? loc("Settings_Updates_Dep_Failed") : F(loc("Settings_Updates_Dep_FailedWith"), version),
            _ => string.Empty
        };
    }

    /// <summary>yt-dlp can go back to a release by its date version (2026.12.12). Nightly and odd version texts cannot be targeted safely.</summary>
    public static bool IsRollbackable(string? version) =>
        version != null && System.Text.RegularExpressions.Regex.IsMatch(version, @"^\d{4}\.\d{2}\.\d{2}$");

    /// <summary>Remember the old version only when an update really changed it.</summary>
    public static bool ShouldRecordRollback(string? before, string? after) =>
        IsRollbackable(before) && !string.IsNullOrEmpty(after) && !string.Equals(before, after, StringComparison.Ordinal);
}
