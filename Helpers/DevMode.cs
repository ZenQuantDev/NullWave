using System;
using System.IO;
using System.Linq;

namespace NullWave.Helpers;

/// <summary>Dev-mode gate shared by the dev tools (same rule as SettingsViewModel.CheckDevAccess).</summary>
public static class DevMode
{
    public static bool IsEnabled =>
        Environment.GetEnvironmentVariable("NULLWAVE_DEV") == "1" ||
        Environment.GetCommandLineArgs().Contains("--dev");

    /// <summary>True when NULLWAVE_HOME points at a folder that is not one of the real data folders.</summary>
    public static bool IsScratchHome => IsScratchHomePath(Environment.GetEnvironmentVariable("NULLWAVE_HOME"));

    public static bool IsScratchHomePath(string? home)
    {
        if (string.IsNullOrWhiteSpace(home)) return false;
        var full = Normalize(home);
        return !NullWavePaths.DefaultDataDirs.Any(d => string.Equals(Normalize(d), full, StringComparison.OrdinalIgnoreCase));
    }

    private static string Normalize(string path) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
}
