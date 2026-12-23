using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using NullWave.Helpers;
using NullWave.Helpers.Logging;
using NullWave.Models;
using NullWave.Services.Security;

namespace NullWave.Services;

/// <summary>
/// Runs at application startup and logs a diagnostic summary block.
///
/// Logged output example:
///   [STARTUP] ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
///   [STARTUP] NullWave v0.6.3 | .NET 8.0.x | OS: Windows 10.0.x (X64)
///   [STARTUP] Library: 42 tracks | DB: ...\library.db | Load: 18ms
///   [STARTUP] Key: YouTube      → loaded
///   [STARTUP] Key: LastFm       → loaded
///   [STARTUP] Key: SoundCloud   → missing
///   [STARTUP] VLC               → 3.0.23
///   [STARTUP] yt-dlp            → 2026.08.19
///   [STARTUP] ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
///
/// Nothing here contacts the network. It used to send a request to last.fm on every launch, even
/// for people who never configured Last.fm, which does not fit a local-first app. If a connection
/// test is wanted, make it a button the user presses.
/// </summary>
public class StartupDiagnosticsService
{
    private readonly KeyStoreService _keyStore;
    private readonly LibraryService _library;

    private static readonly string[] KeyNames =
        { "YouTube", "LastFm", "SoundCloud", "Spotify:ClientId" };

    public StartupDiagnosticsService(KeyStoreService keyStore, LibraryService library)
    {
        _keyStore = keyStore;
        _library = library;
    }

    /// <summary>Writes a summary of the system, tools and library to the log at start.</summary>
    public async Task RunAsync()
    {
        var sep = new string('━', 51);
        NullActionLogger.StartupLine(sep);

        //  1. App identity
        var version = Assembly.GetExecutingAssembly()
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()
            ?.InformationalVersion ?? "unknown";

        var runtime = RuntimeInformation.FrameworkDescription;
        var os      = $"{RuntimeInformation.OSDescription.Trim()} " +
                      $"({RuntimeInformation.OSArchitecture})";

        NullActionLogger.StartupLine(
            $"NullWave v{version} | {runtime} | OS: {os}");

        //  2. Library load
        var sw = Stopwatch.StartNew();
        var allTracks = _library.GetAll().Where(t => t.MediaType == MediaType.Music).ToList();
        sw.Stop();

        var dbPath = NullWavePaths.DatabasePath;

        NullActionLogger.StartupLine(
            $"Library: {allTracks.Count} tracks | DB: {dbPath} | Load: {sw.ElapsedMilliseconds}ms");

        //  3. API key status
        foreach (var key in KeyNames)
        {
            string status;
            try
            {
                var val = _keyStore.GetKey(key);
                status = string.IsNullOrWhiteSpace(val) ? "missing" : "loaded";
            }
            catch (Exception ex)
            {
                status = $"decryption_failed ({ex.GetType().Name})";
            }

            NullActionLogger.StartupLine($"Key: {key,-20}→ {status}");
        }

        //  4. Tool versions (no network; no process on Windows)
        NullActionLogger.StartupLine($"{"VLC",-20}→ {await GetVlcVersionAsync() ?? "not found"}");
        NullActionLogger.StartupLine($"{"yt-dlp",-20}→ {await ToolVersionProbe.GetVersionAsync("yt-dlp") ?? "not found"}");

        var ffmpegExists = await ProcessRunner.CheckExistsAsync("ffmpeg", new[] { "-version" }, 2000);
        NullActionLogger.StartupLine($"{"ffmpeg",-20}→ {(ffmpegExists ? "installed" : "not found")}");
        NullActionLogger.StartupLine($"{"JS Runtime",-20}→ {GetJsRuntimeName()}");

        NullActionLogger.StartupLine(sep);
    }

    private static string GetJsRuntimeName()
    {
        var path = Environment.GetEnvironmentVariable("PATH") ?? "";
        string? OnPath(string name) {
            var exe = OperatingSystem.IsWindows() ? name + ".exe" : name;
            foreach (var dir in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
                try { if (File.Exists(Path.Combine(dir.Trim(), exe))) return name; } catch { }
            return null;
        }
        return OnPath("deno") ?? OnPath("node") ?? OnPath("bun") ?? "not found";
    }

    private static async Task<string?> GetVlcVersionAsync()
    {
        // VLC on Windows allocates its own console when printing --version, so never run it.
        // Read file properties instead. A bundled LibVLC has no vlc.exe, so fall back to libvlc.dll.
        if (NullWavePaths.IsWindows)
        {
            var resolution = VlcLocator.Current;
            if (resolution.Chosen == null) return null;

            try
            {
                var exe = Path.Combine(resolution.Chosen.Directory, "vlc.exe");
                var file = File.Exists(exe) ? exe : Path.Combine(resolution.Chosen.Directory, "libvlc.dll");
                var info = FileVersionInfo.GetVersionInfo(file);
                var version = info.FileVersion ?? info.ProductVersion ?? "unknown";
                return $"{version} ({resolution.Chosen.Source})";
            }
            catch
            {
                return resolution.Chosen.Source.ToString();
            }
        }

        // On Linux the app uses libvlc, not the vlc program, so ask the library first.
        return NullWave.Services.LinuxLibVlcResolver.LibraryVersion() ?? await ToolVersionProbe.GetVersionAsync("vlc");
    }
}