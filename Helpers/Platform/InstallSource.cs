using System;
using System.IO;
using Serilog;
using Velopack;

namespace NullWave.Helpers;

/// <summary>How this copy of NullWave was installed (docs/FUTURE-DESIGN.md 12a).</summary>
public enum InstallSource { Velopack, PortableZip, AppImage, TarGz, Flatpak, Aur, Dev }

public static class InstallSourceInfo
{
    /// <summary>The package named in the "install-source" file a distro package (AUR, deb...) puts next to the executable; null when there is none.</summary>
    public static string? PackageName { get; } = ReadPackageName(AppContext.BaseDirectory);

    /// <summary>Detected once at start.</summary>
    public static InstallSource Current { get; } = DetectCurrent();

    /// <summary>"Aur (aur)" style text for diagnostics.</summary>
    public static string DiagnosticsText => PackageName is { } p ? $"{Current} ({p})" : Current.ToString();

    /// <summary>Copies built by Velopack update themselves: the installer, the AppImage and the Windows Portable.zip.</summary>
    public static bool CanSelfUpdate(InstallSource source) =>
        source is InstallSource.Velopack or InstallSource.AppImage or InstallSource.PortableZip;

    /// <summary>Flatpak and distro packages get updates from their own package manager.</summary>
    public static bool IsPackageManaged(InstallSource source) => source is InstallSource.Flatpak or InstallSource.Aur;

    /// <summary>Order: Flatpak, a package's "install-source" file, AppImage, Velopack (portable zip or installer), dev build, plain folder.</summary>
    public static InstallSource Detect(Func<string, string?> env, Func<string, bool> fileExists, string? packageName,
        string baseDir, bool isWindows, bool velopackInstalled, bool velopackPortable)
    {
        if (!string.IsNullOrEmpty(env("FLATPAK_ID")) || fileExists("/.flatpak-info")) return InstallSource.Flatpak;
        if (!string.IsNullOrEmpty(packageName)) return InstallSource.Aur;
        // Checked before Velopack: a Velopack AppImage also reports itself as installed.
        if (!string.IsNullOrEmpty(env("APPIMAGE"))) return InstallSource.AppImage;
        if (velopackInstalled) return velopackPortable ? InstallSource.PortableZip : InstallSource.Velopack;
        if (IsBuildOutput(baseDir, fileExists)) return InstallSource.Dev;
        return isWindows ? InstallSource.PortableZip : InstallSource.TarGz;
    }

    /// <summary>First line of the "install-source" file next to the executable, or null.</summary>
    public static string? ReadPackageName(string baseDir)
    {
        try
        {
            var path = Path.Combine(baseDir, "install-source");
            if (!File.Exists(path)) return null;
            using var reader = new StreamReader(path);
            var name = reader.ReadLine()?.Trim();
            return string.IsNullOrEmpty(name) ? null : name[..Math.Min(name.Length, 40)];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warning("[InstallSource] Could not read install-source: {Message}", ex.Message);
            return null;
        }
    }

    private static InstallSource DetectCurrent()
    {
        bool installed = false, portable = false;
        try
        {
            // The same feed UpdateService uses; nothing is fetched here, Velopack only looks at the local install.
            var manager = new UpdateManager("https://github.com/ZenQuantDev/NullWave");
            installed = manager.IsInstalled;
            portable = installed && manager.IsPortable;
        }
        catch (Exception ex)
        {
            Log.Warning("[InstallSource] Velopack state unknown: {Message}", ex.Message);
        }
        return Detect(Environment.GetEnvironmentVariable, File.Exists, PackageName, AppContext.BaseDirectory,
            OperatingSystem.IsWindows(), installed, portable);
    }

    // dotnet run, IDE and dev-tool builds run from <project>/bin/...; a portable copy has no NullWave.csproj above it.
    private static bool IsBuildOutput(string baseDir, Func<string, bool> fileExists)
    {
        for (var dir = new DirectoryInfo(baseDir); dir?.Parent != null; dir = dir.Parent)
            if (dir.Name.Equals("bin", StringComparison.OrdinalIgnoreCase)
                && fileExists(Path.Combine(dir.Parent.FullName, "NullWave.csproj")))
                return true;
        return false;
    }
}
