using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace NullWave.Services;

/// <summary>A game that runs now. The id names the shop too: "steam:805550".</summary>
public sealed record RunningGame(string Id, string Name);

/// <summary>Says which game runs.</summary>
public interface IGameDetector
{
    RunningGame? Current();
}

/// <summary>The game Steam says is running. Only Steam's own number and its files are read, never the game's process.</summary>
/// <param name="appId">Steam's number of the running game, 0 for none.</param>
/// <param name="libraryFolders">The folders Steam installs games into.</param>
/// <param name="steamRuns">After a crash or a power cut the number stays behind.</param>
public sealed partial class SteamGames(Func<int> appId, Func<IEnumerable<string>> libraryFolders, Func<bool>? steamRuns = null) : IGameDetector
{
    // Wallpaper Engine, SteamVR, Steamworks Common Redistributables: they run "as a game" but are none.
    private static readonly HashSet<int> Tools = [431960, 250820, 228980];

    private RunningGame? _last;

    /// <summary>Steam on this computer.</summary>
    public static SteamGames OnThisPc() => new(ReadAppId, () => SteamFolders().SelectMany(LibrariesOf).Distinct(), SteamRuns);

    public RunningGame? Current()
    {
        var id = appId();
        if (id <= 0 || Tools.Contains(id) || steamRuns?.Invoke() == false) return null;
        var last = _last; // plays and the timer ask from different threads
        return last?.Id == $"steam:{id}" ? last : _last = new($"steam:{id}", NameOf(id) ?? $"Steam game {id}");
    }

    private string? NameOf(int id)
    {
        foreach (var folder in libraryFolders())
            if (Read(Path.Combine(folder, "steamapps", $"appmanifest_{id}.acf")) is { } manifest) return NameFrom(manifest);
        return null;
    }

    /// <summary>The "name" line of an appmanifest file.</summary>
    internal static string? NameFrom(string manifest) => Values(manifest, "name").FirstOrDefault(n => n.Length > 0);

    /// <summary>The "path" lines of libraryfolders.vdf.</summary>
    internal static IReadOnlyList<string> FoldersFrom(string vdf) => Values(vdf, "path").ToList();

    /// <summary>The game number in the command line of Steam's "reaper" ("…/reaper\0SteamLaunch\0AppId=1\0--\0…"), 0 when it has none.</summary>
    internal static int IdFrom(string commandLine)
    {
        var parts = commandLine.Split('\0');
        for (var i = 1; i + 1 < parts.Length; i++)
            if (parts[i] == "SteamLaunch") return parts[i + 1].StartsWith("AppId=", StringComparison.Ordinal) && int.TryParse(parts[i + 1]["AppId=".Length..], out var id) ? id : 0;
        return 0;
    }

    [GeneratedRegex("^\\s*\"(?<key>[^\"]+)\"\\s+\"(?<value>(?:\\\\.|[^\"\\\\])*)\"", RegexOptions.Multiline)]
    private static partial Regex Line();

    private static IEnumerable<string> Values(string text, string key) =>
        Line().Matches(text).Where(m => m.Groups["key"].Value == key).Select(m => Regex.Replace(m.Groups["value"].Value, @"\\(.)", "$1"));

    private static string? Read(string file)
    {
        try { return File.Exists(file) ? File.ReadAllText(file) : null; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }

    private static bool SteamRuns()
    {
        if (!OperatingSystem.IsWindows()) return true; // there the number comes from a running process
        var running = System.Diagnostics.Process.GetProcessesByName("steam");
        foreach (var process in running) process.Dispose();
        return running.Length > 0;
    }

    /// <summary>The game Steam holds open: Steam starts each one under a process "reaper" that stays as long as
    /// Steam shows the game as running. A program the game started elsewhere keeps its number, but is not that.</summary>
    /// <param name="proc">/proc, or a made-up one.</param>
    /// <param name="own">The number NullWave itself was started with, 0 for none.</param>
    internal static int IdUnder(string proc, int own)
    {
        foreach (var process in Directory.EnumerateDirectories(proc))
        {
            // The name first: it is cheap, and this runs at every counted play.
            if (!char.IsAsciiDigit(Path.GetFileName(process)[0]) || Read(Path.Combine(process, "comm"))?.TrimEnd() != "reaper") continue;
            if (Read(Path.Combine(process, "cmdline")) is { } line && IdFrom(line) is > 0 and var id && id != own && !Tools.Contains(id)) return id;
        }
        return 0;
    }

    private static int ReadAppId()
    {
        if (OperatingSystem.IsWindows()) return Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "RunningAppID", 0) as int? ?? 0;
        if (!OperatingSystem.IsLinux()) return 0;
        // NullWave itself may have been started from Steam; then its own number is in every program it starts.
        _ = int.TryParse(Environment.GetEnvironmentVariable("SteamAppId"), out var own);
        return IdUnder("/proc", own);
    }

    private static IEnumerable<string> SteamFolders()
    {
        if (OperatingSystem.IsWindows())
            return Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) is string path ? [path] : [];
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return new[] { ".local/share/Steam", ".steam/steam", ".var/app/com.valvesoftware.Steam/.local/share/Steam" }.Select(f => Path.Combine(home, f));
    }

    private static IEnumerable<string> LibrariesOf(string steam) =>
        Read(Path.Combine(steam, "steamapps", "libraryfolders.vdf")) is { } vdf ? FoldersFrom(vdf).Prepend(steam) : [steam];
}
