using System;
using System.IO;
using System.Linq;

namespace NullWave.Helpers;

/// <summary>Dev-mode gate shared by the dev tools (same rule as SettingsViewModel.CheckDevAccess).</summary>
public static class DevMode
{
    public static bool IsEnabled =>
        Environment.GetEnvironmentVariable("NULLWAVE_DEV") == "1" ||
        HasDevFlag(Environment.GetCommandLineArgs().Skip(1).ToArray());

    /// <summary>A nullwave: link can smuggle extra arguments, so the flag does not count next to one.</summary>
    public static bool HasDevFlag(string[] args) => UriSchemeRegistrar.SanitizeArgs(args).Contains("--dev");

    /// <summary>Features still held back, visible in dev mode only: cover editor, splitting long mixes,
    /// cutting non-music parts, the "Finish setting up" card and access levels for paired devices.
    /// "--release-view" next to "--dev" hides them too, to test what users see. Settable for tests.</summary>
    public static bool ShowV07Features { get; set; } = IsEnabled && !Environment.GetCommandLineArgs().Contains("--release-view");

    /// <summary>Features built ahead for a later version (docs/guides). Visible in dev mode only; "--release-view" hides them. Settable for tests.</summary>
    public static bool ShowFutureFeatures { get; set; } = IsEnabled && !Environment.GetCommandLineArgs().Contains("--release-view");

    /// <summary>True when NULLWAVE_HOME points at a folder that is not one of the real data folders.</summary>
    public static bool IsScratchHome => IsScratchHomePath(Environment.GetEnvironmentVariable("NULLWAVE_HOME"));

    /// <summary>True when the given data folder is not one of the real default data folders, so it is safe to treat as scratch data.</summary>
    public static bool IsScratchHomePath(string? home)
    {
        if (string.IsNullOrWhiteSpace(home)) return false;
        var full = Normalize(home);
        return !NullWavePaths.DefaultDataDirs.Any(d => string.Equals(Normalize(d), full, StringComparison.OrdinalIgnoreCase));
    }

    private static string Normalize(string path) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
}
