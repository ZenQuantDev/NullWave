using System;
using System.IO;
using System.Runtime.InteropServices;

namespace NullWave.Helpers;

/// <summary>
/// Cross-platform helper for resolving native executables and library paths.
/// On Windows, searches common installation directories (Program Files, WinGet, etc.)
/// when tools are not in the system PATH.
/// </summary>
public static class PlatformHelper
{
    /// <summary>
    /// Resolves the full path to an executable. On Windows, checks common install locations
    /// before falling back to just the name (which relies on PATH).
    /// </summary>
    public static string ResolveExecutable(string name)
    {
        // Already resolved (callers often pass the result back in): appending ".exe" again would break it.
        if (Path.IsPathRooted(name) && File.Exists(name)) return name;

        // TEST HOOK: Allow tests to override tool paths via environment variables.
        // "yt-dlp" becomes "YT_DLP", matching the NULLWAVE_TOOL_YT_DLP env var set in tests.
        var envOverride = Environment.GetEnvironmentVariable($"NULLWAVE_TOOL_{name.ToUpperInvariant().Replace("-", "_")}");
        if (!string.IsNullOrWhiteSpace(envOverride)) return envOverride;

        if (NullWavePaths.IsWindows)
        {
            var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            var programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

            var candidates = new[]
            {
                // VLC
                Path.Combine(programFiles, "VideoLAN", "VLC", $"{name}.exe"),
                Path.Combine(programFilesX86, "VideoLAN", "VLC", $"{name}.exe"),
                
                // yt-dlp (WinGet installs to Links folder which is in PATH, but check anyway)
                Path.Combine(localAppData, "Microsoft", "WinGet", "Links", $"{name}.exe"),
                Path.Combine(localAppData, "Microsoft", "WinGet", "Packages", "yt-dlp.yt-dlp_Microsoft.Winget.Source_8wekyb3d8bbwe", $"{name}.exe"),
                Path.Combine(localAppData, "Programs", "yt-dlp", $"{name}.exe"),
                
                // FFmpeg
                Path.Combine(programFiles, "ffmpeg", "bin", $"{name}.exe"),
                Path.Combine(programFiles, "FFmpeg", "bin", $"{name}.exe"),
                Path.Combine(programFilesX86, "ffmpeg", "bin", $"{name}.exe"),
                
                // JS runtimes for yt-dlp (winget's Node installs here; Deno's installer uses ~/.deno/bin)
                Path.Combine(programFiles, "nodejs", $"{name}.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".deno", "bin", $"{name}.exe"),

                // Ollama
                Path.Combine(localAppData, "Programs", "Ollama", $"{name}.exe"),
                Path.Combine(programFiles, "Ollama", $"{name}.exe")
            };

            foreach (var path in candidates)
            {
                if (File.Exists(path)) return path;
            }
            
            // Fallback: append .exe and hope it's in PATH
            return $"{name}.exe";
        }

        // Linux/Mac: just return the name, OS will search PATH
        return name;
    }

    /// <summary>
    /// Resolves the directory containing LibVLC native libraries (libvlc.dll).
    /// Required for LibVLCSharp.Core.Initialize() on Windows.
    /// Returns null on Linux/Mac (LibVLCSharp finds it automatically there), and on Windows when no
    /// folder passes the checks in <see cref="VlcLocator"/> (then LibVLCSharp is left to find its own copy).
    /// The answer is looked up once and cached; call <see cref="VlcLocator.Invalidate"/> after installing VLC.
    /// </summary>
    public static string? ResolveVlcDirectory()
    {
        if (!NullWavePaths.IsWindows) return null;
        return VlcLocator.Current.Directory;
    }
}