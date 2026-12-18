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

    /// <summary>Held back until v0.7.0 and visible in dev mode only: the lyrics view and lyrics plugin, equalizer,
    /// ReplayGain, output device and mono. Settable for tests.</summary>
    public static bool ShowV07Features { get; set; } = IsEnabled;

    /// <summary>True for a plugin that only serves a held-back feature, so it gets no row.</summary>
    public static bool IsHidden(NullWave.Plugins.Contracts.PluginManifest? manifest) =>
        !ShowV07Features && manifest is { Kinds.Length: > 0 }
        && NullWave.Services.Plugins.PluginTrust.BuiltInIds.Contains(manifest.Id) // a user's plugin stays removable
        && manifest.Kinds.All(k => k == NullWave.Plugins.Contracts.ProviderKind.Lyrics);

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
