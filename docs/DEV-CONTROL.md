# Dev control channel and start-up flags

A local control channel so scripts and tools (e.g. the MCP server `tools/NullWave.DevMcp`, below) can drive a running NullWave:
navigate, read state, change settings, play, take screenshots, read logs.

Code: `Services/DevControl/` (`DevControlServer.cs` transport + protocol, `DevControlCommands.cs` dispatch,
`DevControlHost.cs` start-up and flags). Tests: `tests/NullWave.Tests/DevControlTests.cs`.

## Enabling

Dev mode only: start with `--dev` or set `NULLWAVE_DEV=1` (the same rule as the Developer tab, `Helpers/DevMode.cs`).
Without dev mode nothing listens and no file is written.

The channel starts when the main window has opened and stops when the app exits.

## Discovery

On start the app writes `<data dir>/dev-control.json` and deletes it on exit:

```json
{"pipe":"nullwave-dev-12345","pid":12345,"version":"0.6.6","startedUtc":"2026-12-06T16:49:17.70Z"}
```

`<data dir>` is `NULLWAVE_HOME` (or `--home`) if set, else the normal data folder (`%APPDATA%\NullWave`,
`~/.nullwave`; Debug builds `~/NullWaveDev`). A stale file can remain after a crash: check that `pid` is alive.

## Transport

- Named pipe `nullwave-dev-<pid>`, created with `PipeOptions.CurrentUserOnly`: only the same OS user can connect
  (on Linux/macOS .NET maps it to a Unix domain socket in the temp dir).
- One client at a time; the next client is accepted when the current one disconnects. A client that drops
  mid-request does not affect the app.
- Newline-delimited UTF-8 JSON, one request per line, one response line per request, in order.
- Max message size 1 MB. A larger line gets `{"id":null,"ok":false,"error":"message too large ..."}` and the
  connection is closed.

## Protocol

Request:

```json
{"id": 1, "cmd": "navigate", "args": {"page": "Settings/General"}}
```

`id` (int) is echoed back; `args` is optional. Responses:

```json
{"id": 1, "ok": true,  "result": { ... }}
{"id": 1, "ok": false, "error": "unknown command 'foo'"}
```

- Every command has a timeout of 15 s. If `args.timeoutMs` is given (e.g. `wait_idle`), the timeout is that plus 1 s
  (max 10 min). On timeout: `"error":"timeout after N ms"`.
- All view-model and control work runs on the Avalonia UI thread.
- Errors from bad JSON, a missing `cmd`, or an unknown command are normal error responses; the connection stays open.

## Commands

| cmd | args | result |
|---|---|---|
| `ping` | - | `{version, pid, devMode, home}` |
| `state` | - (also reports `activeDownloads`, `backfillRunning`) | `{page, settingsPage, windows[], nowPlaying:{title, artist, position, duration, isPlaying} or null, volume (percent), queueLength, libraryCount, toasts:[{type,title,message}]}`. `settingsPage` is null unless the Settings window is open. Times in seconds. |
| `listening_stats` | - | `{current, longest, shields, freezesUsed, repairableStreak, todaySeconds, totalSeconds, distribution:[{bucket, days}], days:[{day, seconds}]}`. Measured listening per 04:00-based day key, newest first (up to 400); used to tune the streak thresholds. |
| `navigate` | `page`, `settingsTab?` | `{page, settingsPage}`. Pages: `Library`, `Playlists`, `Radio`, `Audiobooks`, `FileBrowser`, `Profile`, `Settings`. Settings tab via `settingsTab` or `"Settings/<Tab>"`: `General`, `Appearance`, `Audio`, `Downloads`, `Integrations`, `ApiKeys`, `SmartFeatures`, `Maintenance`, `Updates`, `About`, `Help`, `DevTools`. Uses the app's own navigation commands; opens the Settings window if it is closed. Case-insensitive. |
| `list_settings` | - | `[{name, type, value, options}]` for every public read/write `SettingsViewModel` property of type bool, int, double, float, string, enum (or nullable). `type` is `bool`/`int`/`double`/`float`/`string`/`enum:<Name>` (`?` suffix if nullable); `options` lists enum names. Secret-looking names show `"<hidden>"`. |
| `get_setting` | `name` | `{name, type, value}` |
| `set_setting` | `name`, `value` | `{name, value}` (value read back after the set). Goes through the property setter, so the same logic runs as the UI control. JSON must match the type: `true`, `42`, `0.5`, `"text"`, enum as name (case-insensitive) or number, `null` for nullable. |
| `import_url` | `url` | `{accepted, source}`. Same path as pasting into the Add box and pressing Add (`TrackInputViewModel.InputUrl` + `AddTrackCommand`). Error if the Add box rejects the URL. Returns when the add has started, not finished. |
| `play` / `pause` / `toggle` | - (`play` also takes `id`: play that library track) | `{isPlaying}` or `{playing}` |
| `next` / `previous` | - | `{executed:true}` |
| `seek` | `seconds` | `{position, duration}`. Error if nothing seekable is playing. |
| `volume` | `percent` (0-100) | `{percent}` |
| `search` | `query`, `limit?` (50, max 1000) | `{total, tracks:[{id, title, artist, album, duration}]}` (title/artist match, like the library search) |
| `list_tracks` | `limit?` (50, max 1000), `offset?` | same shape as `search` |
| `invoke` | `path`, `parameter?` | `{executed: path}`. Runs an `ICommand` reached by property path from `MainViewModel`, e.g. `"Player.NextTrackCommand"`, `"Settings.CheckAIConnectionCommand"`. `parameter` may be string/number/bool/null. Error if `CanExecute` is false. Async toolkit commands are awaited. |
| `click` | `automationId` or `name` | `{clicked, type}`. Takes `button?`: `left`, `right` (context menu) or `double`. Finds a visible control in any open window or menu by `AutomationProperties.AutomationId`, then `x:Name`, then `AutomationProperties.Name`, then its visible text; invokes it through its automation peer (invoke, toggle, then select, so a `TabItem` or list item can be picked), else runs its `Command`. |
| `scroll` | `automationId` or `name`, `delta` (px, + = down) | `{offsetY, maxY}`. Uses the control if it is a `ScrollViewer`, else the first one inside it, else the nearest one around it. |
| `key` | `gesture`, `window?`, `focus?` | `{gesture, window, target, targetName, handled}`. Raises `KeyDown` then `KeyUp` on the focused element of the main window (or the named window, as for `screenshot`; or the window itself if nothing there has focus). They are routed events with tunnel + bubble routing, so window tunnel handlers, the focused control and the window handler see them in real-input order. `gesture` is Avalonia `KeyGesture` text (`Space`, `N`, `Ctrl+L`, `Alt+Up`, `Ctrl+Shift+Tab`). `focus` (AutomationId or x:Name, as for `click`) is focused first. Modifier keys are not sent on their own, and nothing reaches the OS (no text input). |
| `screenshot` | `path?`, `window?` | `{path, width, height, window}`. Renders the main window (or an open window by type name, e.g. `SettingsWindow`, or title) to PNG at its current size and DPI. On Linux the image can miss icons the real window shows (seen: the sidebar). Default path `<data dir>/dev-screenshots/<utc timestamp>.png`. `path` must end in `.png` and lie under the data dir or the system temp dir. |
| `logs` | `lines?` (100, max 2000), `level?` | `{lines[], buffered}`. Last lines of the in-app log buffer (`InAppLogSink`, holds the last 500), optionally only at or above `level` (`Verbose`, `Debug`, `Information`, `Warning`, `Error`, `Fatal`). Lines are already key-redacted by the logger. |
| `controls` | `kind?` (`interactive`, `text`, `image`, `all`), `filter?`, `window?`, `limit?` | `{total, controls:[{type, name, automation, text, tooltip, enabled, isChecked, window, bounds, hasSource}]}`, open menus included. Text of password and key boxes is `<hidden>`. |
| `set_text` | `automationId` or `name`, `text` | `{target, text}`. Refused for boxes that may hold a secret. |
| `window` | `state?` (`normal`, `maximized`, `close`), `width?`, `height?`, `window?` | the size after the change |
| `pick` | `paths` (array) | The next file or folder picker returns these instead of opening the OS dialog; `[]` = cancel. Paths must be under the data dir or temp. |
| `problems` | `reset?` | `{count, problems:[{level, times, message}]}`: distinct warnings and errors since start or the last reset. |
| `wait_idle` | `timeoutMs?` (10000) | `{idle, waitedMs}`. Waits until two Background-priority posts to the UI dispatcher run back to back quickly. There is no maintenance/backfill busy flag, so this is dispatcher idle only. |
| `seed` | `count?` (100, 1-10000) | `{seeded, libraryCount}`. Adds synthetic tracks tagged `dev-seed` (same event as the Developer tab button). Destructive: scratch home only. |
| `remove_seeded` | - | `{libraryCount}`. Removes the `dev-seed` tracks. Destructive: scratch home only. |
| `exit` | - | `{exiting:true}`; the app then shuts down cleanly (same as File > Exit). |

## Safety rules

- Pipe is current-user-only; dev mode only; nothing runs in normal use.
- Secret values are never returned. A setting counts as secret if `DiagnosticsRedactor.IsSecretName` matches
  or its name contains `Key`, `Secret`, `Token`, `Password` or `Proxy` (case-insensitive). `list_settings` shows
  `"<hidden>"`; `get_setting`/`set_setting` refuse with `refused: '<name>' looks like a secret`.
- Destructive commands (`seed`, `remove_seeded`, and `invoke` of any path containing Delete, Remove, Purge, Clear,
  Reset, Wipe, Sweep, Seed, Uninstall or Restore) need a scratch home: `NULLWAVE_HOME` set to a folder that is not one
  of the real data folders (`NullWavePaths.DefaultDataDirs`). Otherwise:
  `refused: destructive command needs a scratch NULLWAVE_HOME`. Other `invoke` commands are not checked: use a
  scratch home for anything risky.
- Screenshot paths are limited to the data dir and the temp dir.
- The log records each command name; `set_setting` logs name and value cut to 200 characters. Request args are not
  logged otherwise.

## Start-up flags

| flag | dev mode needed | effect |
|---|---|---|
| `--dev` | - | turns on dev mode (Developer tab, binding errors in the log, control channel) |
| `--home <dir>` | no | sets `NULLWAVE_HOME` to `<dir>` (made absolute) as the first thing in `Main`, before any path is resolved |
| `--page <Page[/Tab]>` | yes | navigates after start-up, same names as `navigate` (e.g. `Settings/General`) |
| `--seed <N>` | yes | seeds N fake tracks after start-up; refused (logged warning) without a scratch home |
| `--screenshot <png>` | yes | after start-up settles (`wait_idle`, 1 s, `wait_idle`), saves a PNG. Renders the Settings/Profile window if `--page` opened one, else the main window. Any path is allowed here (you typed it). |
| `--exit` | yes | exits cleanly after the above (alone: after start-up work settles) |

Unknown flags are ignored. Without dev mode `--page/--seed/--screenshot/--exit` are ignored with a log warning.

Example (CI-style screenshot of a settings tab in a throwaway home):

```powershell
NullWave.exe --dev --home "$env:TEMP\nw-shot" --page Settings/General --screenshot "$env:TEMP\general.png" --exit
```

A fresh home shows the onboarding and What's New windows on first start; they do not block the channel or
screenshots of other windows (`click` `SkipButton` closes onboarding).

## Example client (PowerShell)

```powershell
$home_ = "$env:TEMP\nw-scratch"   # the NULLWAVE_HOME the app was started with
$info  = Get-Content "$home_\dev-control.json" -Raw | ConvertFrom-Json
$pipe  = [System.IO.Pipes.NamedPipeClientStream]::new('.', $info.pipe, [System.IO.Pipes.PipeDirection]::InOut)
$pipe.Connect(5000)
$enc = [System.Text.UTF8Encoding]::new($false)
$w = [System.IO.StreamWriter]::new($pipe, $enc); $w.AutoFlush = $true
$r = [System.IO.StreamReader]::new($pipe, $enc)
$w.WriteLine('{"id":1,"cmd":"navigate","args":{"page":"Settings/Audio"}}'); $r.ReadLine()
$w.WriteLine('{"id":2,"cmd":"screenshot","args":{"window":"SettingsWindow"}}'); $r.ReadLine()
$pipe.Dispose()
```

## Example client (C#)

```csharp
var info = JsonDocument.Parse(File.ReadAllText(Path.Combine(home, "dev-control.json"))).RootElement;
using var pipe = new NamedPipeClientStream(".", info.GetProperty("pipe").GetString()!, PipeDirection.InOut, PipeOptions.Asynchronous);
await pipe.ConnectAsync(5000);
using var reader = new StreamReader(pipe, Encoding.UTF8);
using var writer = new StreamWriter(pipe, new UTF8Encoding(false)) { AutoFlush = true };
await writer.WriteLineAsync("""{"id":1,"cmd":"state"}""");
Console.WriteLine(await reader.ReadLineAsync());
```

## MCP server (`tools/NullWave.DevMcp`)

A dev-only stdio MCP server (official C# SDK `ModelContextProtocol` 2.4.1) that forwards MCP tool calls to the pipe,
so Claude Code and other agents can drive the app. It is not referenced by `NullWave.csproj` (which also has
`Compile Remove="tools/**"`) and release builds publish `NullWave.csproj` only, so it never ships. Logs go to stderr;
stdout is the MCP channel.

Build: `dotnet build tools/NullWave.DevMcp` (exe: `tools/NullWave.DevMcp/bin/Debug/net10.0/NullWave.DevMcp.exe`).

Finding the app: `--home <dir>` argument, else `NULLWAVE_HOME` of the MCP process, else the default data dirs
(`~/NullWaveDev`, `%APPDATA%\NullWave`, `~/.nullwave`); the first `dev-control.json` whose `pid` is alive wins. The
discovery file is re-read on every call, so an app restart is picked up (the connection is reopened). Calls time out
after 20 s (`wait_idle`: its `timeoutMs` + 5 s). If no app runs, tools say how to start one.

Register with Claude Code (from the repo root):

```powershell
claude mcp add nullwave-dev -- dotnet run --project tools/NullWave.DevMcp
# or the built exe, pinned to a scratch home:
claude mcp add nullwave-dev -- "tools/NullWave.DevMcp/bin/Debug/net10.0/NullWave.DevMcp.exe" --home "$env:TEMP\nw-scratch"
```

Or in `.mcp.json` (the repo has one):

```json
{
  "mcpServers": {
    "nullwave-dev": {
      "command": "dotnet",
      "args": ["run", "--project", "tools/NullWave.DevMcp", "--", "--home", "C:/Users/me/AppData/Local/Temp/nw-scratch"]
    }
  }
}
```

Tools (one per command above, same args and results; results come back as JSON text, app errors as MCP tool
errors): `ping`, `state`, `navigate`, `list_settings`, `get_setting`, `set_setting`, `import_url`, `play`, `pause`,
`toggle`, `next`, `previous`, `seek`, `volume`, `search`, `list_tracks`, `invoke`, `click`, `scroll`, `key`, `screenshot`
(also returns the PNG as image content when it is 2 MB or less), `logs`, `wait_idle`, `seed`, `remove_seeded`, `exit`,
plus:

- `launch {home?, args?, real?}`: builds the current code into `bin/mcp` (or uses `NULLWAVE_EXE`), starts it with
  `--dev --home <home>` and returns `ping`. Default home: a new folder under the system temp dir. `real: true` uses
  your own `~/NullWaveDev` (real tracks and keys) after copying `library.db` and `prefs.json` into
  `backups/mcp-<time>/`. Real data dirs are refused without it, and so is starting while another NullWave runs.
  On real data the app refuses destructive commands, `key Delete`, and clicks whose command name or English/Russian
  label says delete, remove, clear or reset. This is a best effort, not a guarantee. A smoke run there also sends
  Last.fm a "now playing" for its 3-second play and starts the usual start-up tag lookup.
- `smoke`: every page, side panel and settings tab, normal and maximized, in English and Russian, plus one
  3-second playback. Returns the failures, warnings and screenshot paths. Restores the language and window size.

## Testing without anyone at the keyboard

```powershell
dotnet run --project tools/NullWave.DevMcp -- --smoke            # your dev data; exit code 1 on failures
dotnet run --project tools/NullWave.DevMcp -- --smoke --scratch  # an empty folder (playback step fails: no tracks)
```

Close your own NullWave first, or the run attaches to it and tests that build.

What still needs a person: high contrast, unplugging a drive, going offline, drag and drop, a real gamepad,
two-PC pairing, a clean machine, and judging how something looks.

Safety notes:

- Everything the channel enforces still applies (dev mode only, current user only, no secrets, destructive commands
  need a scratch home). The MCP server adds no permissions of its own.
- `seed`, `remove_seeded`, `invoke` and `exit` are marked destructive in their descriptions and MCP annotations.
  Point the server at a scratch home (`--home` or `launch`), never at your real library.
- `set_setting` and `invoke` change and save real settings of whatever home the app runs on.
