using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace NullWave.DevMcp;

/// <summary>One MCP tool per dev control command (docs/DEV-CONTROL.md). Each returns the command's JSON result as text.</summary>
[McpServerToolType]
public sealed class DevTools(PipeClient pipe)
{
    private const int MaxImageBytes = 2 * 1024 * 1024;

    private async Task<string> Call(string cmd, CancellationToken ct, Dictionary<string, object?>? args = null, TimeSpan? timeout = null)
    {
        try
        {
            // Optional parameters the agent left out are not sent, so the app applies its own defaults.
            var sent = args?.Where(kv => kv.Value != null).ToDictionary(kv => kv.Key, kv => kv.Value);
            return (await pipe.CallAsync(cmd, sent, timeout, ct)).GetRawText();
        }
        catch (DevControlException ex) { throw new McpException(ex.Message); }
    }

    [McpServerTool(Name = "ping", ReadOnly = true), Description("Check that a NullWave dev instance is reachable. Returns {version, pid, devMode, home}; home is the data dir the app runs on (a scratch dir when started with --home). Call this first; if it fails, use launch.")]
    public Task<string> Ping(CancellationToken ct) => Call("ping", ct);

    [McpServerTool(Name = "state", ReadOnly = true), Description("Snapshot of the app: {page, settingsPage, windows[], nowPlaying:{title, artist, position, duration, isPlaying} or null, volume (percent), queueLength, libraryCount, toasts:[{type,title,message}]}. settingsPage is null unless the Settings window is open. Times in seconds.")]
    public Task<string> State(CancellationToken ct) => Call("state", ct);

    [McpServerTool(Name = "listening_stats", ReadOnly = true), Description("Local listening-streak data: {current, longest, shields, freezesUsed, repairableStreak, todaySeconds, totalSeconds, distribution:[{bucket, days}], days:[{day, seconds}] newest first, up to 400}.")]
    public Task<string> ListeningStats(CancellationToken ct) => Call("listening_stats", ct);

    [McpServerTool(Name = "navigate", Destructive = false), Description("Go to a page using the app's own navigation. Opens the Settings window if needed. Returns {page, settingsPage}.")]
    public Task<string> Navigate(
        [Description("Library, Playlists, Radio, Audiobooks, FileBrowser, Profile or Settings; or \"Settings/<Tab>\", e.g. \"Settings/General\". Case-insensitive.")] string page,
        [Description("Settings tab when page is Settings: General, Appearance, Audio, Downloads, Integrations, ApiKeys, SmartFeatures, Maintenance, Updates, About, Help, DevTools.")] string? settingsTab = null,
        CancellationToken ct = default) =>
        Call("navigate", ct, new() { ["page"] = page, ["settingsTab"] = settingsTab });

    [McpServerTool(Name = "list_settings", ReadOnly = true), Description("All settings the app exposes: [{name, type, value, options}]. type is bool/int/double/float/string/enum:<Name> (? suffix if nullable); options lists enum names. Secret-looking settings show \"<hidden>\".")]
    public Task<string> ListSettings(CancellationToken ct) => Call("list_settings", ct);

    [McpServerTool(Name = "get_setting", ReadOnly = true), Description("Read one setting: {name, type, value}. Secret-looking names are refused.")]
    public Task<string> GetSetting([Description("Setting name as shown by list_settings, e.g. CompactMode.")] string name, CancellationToken ct = default) =>
        Call("get_setting", ct, new() { ["name"] = name });

    [McpServerTool(Name = "set_setting", Destructive = false), Description("Change one setting through its property setter (same logic as the UI control; the change is saved like a user change). Returns {name, value} read back. Secret-looking names are refused.")]
    public Task<string> SetSetting(
        [Description("Setting name as shown by list_settings.")] string name,
        [Description("New value as JSON of the setting's type: true, 42, 0.5, \"text\", enum name (case-insensitive) or number, null for nullable.")] JsonElement value,
        CancellationToken ct = default) =>
        Call("set_setting", ct, new() { ["name"] = name, ["value"] = value });

    [McpServerTool(Name = "import_url", Destructive = false, OpenWorld = true), Description("Paste a URL into the Add box and press Add (may download from the internet and add to the library). Returns {accepted, source} once the add has started, not finished.")]
    public Task<string> ImportUrl([Description("Track, playlist or stream URL.")] string url, CancellationToken ct = default) =>
        Call("import_url", ct, new() { ["url"] = url });

    [McpServerTool(Name = "play", Destructive = false), Description("Start or resume playback. Returns {isPlaying}.")]
    public Task<string> Play(CancellationToken ct) => Call("play", ct);

    [McpServerTool(Name = "pause", Destructive = false), Description("Pause playback. Returns {isPlaying}.")]
    public Task<string> Pause(CancellationToken ct) => Call("pause", ct);

    [McpServerTool(Name = "toggle", Destructive = false), Description("Toggle play/pause. Returns {isPlaying}.")]
    public Task<string> Toggle(CancellationToken ct) => Call("toggle", ct);

    [McpServerTool(Name = "next", Destructive = false), Description("Skip to the next track. Returns {executed:true}.")]
    public Task<string> Next(CancellationToken ct) => Call("next", ct);

    [McpServerTool(Name = "previous", Destructive = false), Description("Go to the previous track. Returns {executed:true}.")]
    public Task<string> Previous(CancellationToken ct) => Call("previous", ct);

    [McpServerTool(Name = "seek", Destructive = false), Description("Seek the current track. Returns {position, duration} in seconds. Error if nothing seekable is playing.")]
    public Task<string> Seek([Description("Position in seconds from the start.")] double seconds, CancellationToken ct = default) =>
        Call("seek", ct, new() { ["seconds"] = seconds });

    [McpServerTool(Name = "volume", Destructive = false), Description("Set the player volume. Returns {percent}.")]
    public Task<string> Volume([Description("0 to 100.")] double percent, CancellationToken ct = default) =>
        Call("volume", ct, new() { ["percent"] = percent });

    [McpServerTool(Name = "search", ReadOnly = true), Description("Search the library by title/artist like the library search box. Returns {total, tracks:[{id, title, artist, album, duration}]}.")]
    public Task<string> Search(
        [Description("Search text.")] string query,
        [Description("Max tracks to return (default 50, max 1000).")] int? limit = null,
        CancellationToken ct = default) =>
        Call("search", ct, new() { ["query"] = query, ["limit"] = limit });

    [McpServerTool(Name = "list_tracks", ReadOnly = true), Description("Page through the library. Returns {total, tracks:[{id, title, artist, album, duration}]}.")]
    public Task<string> ListTracks(
        [Description("Max tracks to return (default 50, max 1000).")] int? limit = null,
        [Description("Tracks to skip (default 0).")] int? offset = null,
        CancellationToken ct = default) =>
        Call("list_tracks", ct, new() { ["limit"] = limit, ["offset"] = offset });

    [McpServerTool(Name = "invoke", Destructive = true), Description("Run any ICommand reached by property path from MainViewModel, e.g. \"Player.NextTrackCommand\" or \"Settings.CheckAIConnectionCommand\". Returns {executed: path}; async commands are awaited; error if CanExecute is false. DESTRUCTIVE for paths containing Delete/Remove/Purge/Clear/Reset/Wipe/Sweep/Seed/Uninstall/Restore (the app refuses those unless it runs on a scratch home); other commands can still change data, so use a scratch home.")]
    public Task<string> Invoke(
        [Description("Property path to the command from MainViewModel.")] string path,
        [Description("Optional command parameter: string, number, bool or null.")] JsonElement? parameter = null,
        CancellationToken ct = default) =>
        Call("invoke", ct, new() { ["path"] = path, ["parameter"] = parameter });

    [McpServerTool(Name = "click", Destructive = false), Description("Click a visible control in any open window, found by AutomationId, then x:Name, then AutomationProperties.Name (e.g. \"SkipButton\" closes onboarding). Returns {clicked, type}. Give automationId or name.")]
    public Task<string> Click(
        [Description("AutomationProperties.AutomationId or x:Name of the control.")] string? automationId = null,
        [Description("AutomationProperties.Name of the control.")] string? name = null,
        CancellationToken ct = default) =>
        Call("click", ct, new() { ["automationId"] = automationId, ["name"] = name });

    [McpServerTool(Name = "scroll", Destructive = false), Description("Scroll the ScrollViewer that is, is inside, or surrounds the given control. Returns {offsetY, maxY}. Give automationId or name.")]
    public Task<string> Scroll(
        [Description("Pixels to scroll; positive = down.")] double delta,
        [Description("AutomationProperties.AutomationId or x:Name of the control.")] string? automationId = null,
        [Description("AutomationProperties.Name of the control.")] string? name = null,
        CancellationToken ct = default) =>
        Call("scroll", ct, new() { ["automationId"] = automationId, ["name"] = name, ["delta"] = delta });

    [McpServerTool(Name = "key", Destructive = false), Description("Press a key gesture: raises KeyDown then KeyUp (tunnel + bubble, like real input) on the focused element of the main window, or of the named window. Returns {gesture, window, target, targetName, handled}. Modifier keys are not sent on their own.")]
    public Task<string> Key(
        [Description("Avalonia KeyGesture text, e.g. \"Space\", \"N\", \"Ctrl+L\", \"Alt+Up\", \"Ctrl+Shift+Tab\", \"F1\".")] string gesture,
        [Description("Window type name (e.g. SettingsWindow) or title; default the main window.")] string? window = null,
        [Description("Focus this control first (AutomationId or x:Name, as for click).")] string? focus = null,
        CancellationToken ct = default) =>
        Call("key", ct, new() { ["gesture"] = gesture, ["window"] = window, ["focus"] = focus });

    [McpServerTool(Name = "screenshot", ReadOnly = true), Description("Render a window to PNG at its current size and DPI. Returns {path, width, height, window} plus the image itself (if under 2 MB). Default: the main window, saved under <data dir>/dev-screenshots/.")]
    public async Task<IEnumerable<ContentBlock>> Screenshot(
        [Description("Window type name (e.g. SettingsWindow) or title; default the main window.")] string? window = null,
        [Description("Output .png path; must lie under the app's data dir or the system temp dir.")] string? path = null,
        CancellationToken ct = default)
    {
        var json = await Call("screenshot", ct, new() { ["window"] = window, ["path"] = path });
        var blocks = new List<ContentBlock> { new TextContentBlock { Text = json } };
        var file = JsonDocument.Parse(json).RootElement.TryGetProperty("path", out var p) ? p.GetString() : null;
        if (file != null && File.Exists(file) && new FileInfo(file).Length <= MaxImageBytes)
            blocks.Add(ImageContentBlock.FromBytes(await File.ReadAllBytesAsync(file, ct), "image/png"));
        return blocks;
    }

    [McpServerTool(Name = "logs", ReadOnly = true), Description("Last lines of the in-app log buffer (holds the last 500; already key-redacted). Returns {lines[], buffered}.")]
    public Task<string> Logs(
        [Description("Number of lines (default 100, max 2000).")] int? lines = null,
        [Description("Minimum level: Verbose, Debug, Information, Warning, Error, Fatal.")] string? level = null,
        CancellationToken ct = default) =>
        Call("logs", ct, new() { ["lines"] = lines, ["level"] = level });

    [McpServerTool(Name = "wait_idle", ReadOnly = true), Description("Wait until the UI dispatcher is idle (use after navigate/click/set_setting before screenshot). UI idle only: background work such as downloads may still run. Returns {idle, waitedMs}.")]
    public Task<string> WaitIdle([Description("Max wait in ms (default 10000, max 600000).")] int? timeoutMs = null, CancellationToken ct = default) =>
        Call("wait_idle", ct, new() { ["timeoutMs"] = timeoutMs }, TimeSpan.FromMilliseconds(Math.Clamp(timeoutMs ?? 10_000, 100, 600_000)) + TimeSpan.FromSeconds(5));

    [McpServerTool(Name = "seed", Destructive = true), Description("DESTRUCTIVE: add synthetic tracks tagged dev-seed to the library. The app refuses unless it runs on a scratch home (--home). Returns {seeded, libraryCount}.")]
    public Task<string> Seed([Description("Number of tracks, 1-10000 (default 100).")] int? count = null, CancellationToken ct = default) =>
        Call("seed", ct, new() { ["count"] = count });

    [McpServerTool(Name = "remove_seeded", Destructive = true), Description("DESTRUCTIVE: remove all dev-seed tracks from the library. The app refuses unless it runs on a scratch home. Returns {libraryCount}.")]
    public Task<string> RemoveSeeded(CancellationToken ct) => Call("remove_seeded", ct);

    [McpServerTool(Name = "exit", Destructive = true), Description("DESTRUCTIVE: shut the app down cleanly (same as File > Exit). Returns {exiting:true}; the app exits right after.")]
    public Task<string> Exit(CancellationToken ct) => Call("exit", ct);

    [McpServerTool(Name = "launch", Destructive = false), Description("Start bin\\Debug\\net10.0\\NullWave.exe (or env NULLWAVE_EXE) with --dev --home <home>, wait for it to come up (30 s) and return ping. If an app already runs on that home, just returns its ping. Later tools talk to this instance. Build the app first (dotnet build NullWave.csproj).")]
    public async Task<string> Launch(
        [Description("Scratch data dir for the app. Default: a new folder under the system temp dir. Never the real data dir.")] string? home = null,
        [Description("Extra start-up flags, e.g. [\"--page\", \"Settings/General\"] or [\"--seed\", \"100\"].")] string[]? args = null,
        CancellationToken ct = default)
    {
        home = Path.GetFullPath(home ?? Path.Combine(Path.GetTempPath(), "nullwave-dev-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")));
        var cmp = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (PipeClient.DefaultDataDirs.Any(d => string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(d)), Path.TrimEndingDirectorySeparator(home), cmp)))
            throw new McpException($"refused: '{home}' is a real NullWave data dir; launch only uses scratch homes");

        pipe.Home = home;
        if (PipeClient.ReadLiveDiscovery(home) != null) return await Call("ping", ct);

        var exe = FindExe() ?? throw new McpException("NullWave.exe not found: build it (dotnet build NullWave.csproj) or set NULLWAVE_EXE");
        Directory.CreateDirectory(home);
        var psi = new ProcessStartInfo(exe)
        {
            UseShellExecute = false,
            // Our stdin/stdout are the MCP channel: the child must not inherit them.
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
            WorkingDirectory = Path.GetDirectoryName(exe)!,
        };
        foreach (var a in (string[])["--dev", "--home", home, .. args ?? []]) psi.ArgumentList.Add(a);
        var proc = Process.Start(psi) ?? throw new McpException("could not start " + exe);
        proc.OutputDataReceived += (_, _) => { };
        proc.ErrorDataReceived += (_, _) => { };
        proc.BeginOutputReadLine();
        proc.BeginErrorReadLine();
        proc.StandardInput.Close();

        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (PipeClient.ReadLiveDiscovery(home)?.Pid != proc.Id)
        {
            if (proc.HasExited) throw new McpException($"NullWave exited during start-up (code {proc.ExitCode}); see {home}");
            if (DateTime.UtcNow > deadline) throw new McpException($"NullWave (pid {proc.Id}) did not open the dev channel within 30 s");
            await Task.Delay(250, ct);
        }
        return await Call("ping", ct);
    }

    private static string? FindExe()
    {
        var env = Environment.GetEnvironmentVariable("NULLWAVE_EXE");
        if (!string.IsNullOrWhiteSpace(env)) return File.Exists(env) ? Path.GetFullPath(env) : null;
        var name = OperatingSystem.IsWindows() ? "NullWave.exe" : "NullWave";
        // Walk up from this tool's output (tools/NullWave.DevMcp/bin/...) to the repo root.
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "NullWave.csproj")))
            {
                var exe = Path.Combine(dir.FullName, "bin", "Debug", "net10.0", name);
                return File.Exists(exe) ? exe : null;
            }
        return null;
    }
}
