# User and developer guide

> Merged from separate files on 14-Dec-2026. Contents:

- [Installation](#installation)
- [Sources & API keys](#sources--api-keys)
- [Smart Sorting / Mood Mix](#smart-sorting--mood-mix)
- [Architecture](#architecture)
- [Troubleshooting](#troubleshooting)
- [Dev control channel and start-up flags](#dev-control-channel-and-start-up-flags)

---

## Installation

NullWave ships as a Windows installer (Velopack) plus cross-platform builds from the release matrix.
It needs **yt-dlp** for downloads and, on Linux, **VLC** for playback (the Windows installers include it); both are auto-probed at first run.

### Requirements

- **.NET 10 Desktop Runtime**: required only for the `fx` (framework-dependent) installer; the
  `full` installer bundles it.
- **VLC**: `PlaybackService` initializes LibVLC from the registry location (Windows) or
  the system's `libvlc.so.5` (Linux; no symlinks or development package needed). Without it, local playback and radio are unavailable.
- **yt-dlp**: downloads from YouTube/SoundCloud/Bandcamp/Audiomack/Archive.org/Mixcloud. The app
  probes the version and can stage an update; on Windows it will not silently fall back to winget.
- **ffmpeg**: optional; improves transcode/demux coverage.
- **OS**: Windows 10/11 (x64 + ARM64), Linux (x64 + ARM64). There is no macOS build.

### Windows

Run the installer:

- **`full`**: self-contained, bundles the .NET runtime. Largest, zero prerequisites.
- **`fx`**: framework-dependent, fetches the .NET 10 Desktop Runtime. Smaller.

ARM64 PCs (Snapdragon / Surface Pro X) use the `-arm64` files of the same two installers; they run
natively and follow their own update channels (`full-arm64`, `fx-arm64`). Every build comes from
`build-release.ps1` (`.\build-release.ps1 -Rid win-x64` or `-Rid win-arm64`). Each release also
lists `SHA256SUMS-<target>.txt` to verify a download. Bundled LibVLC is
pruned to an audio-only plugin set, so **local `.webm`/`.mka` files are not supported in release
builds** (use the dev `dotnet run` build, which keeps the full plugin set).

First run shows an onboarding wizard (data directory, API keys, theme). API keys are **optional**:
a missing key disables that provider (e.g. OpenWeather mood hints) without affecting the library.

### Linux

Each release ships two self-contained Linux builds per architecture (`x64` and `arm64`, e.g.
Raspberry Pi 5 or ARM laptops), from `build-release.ps1 -Rid linux-x64` / `-Rid linux-arm64`:

- **`NullWave-<version>-linux-<arch>.AppImage`**: make it executable (`chmod +x`) and run it.
  Updates itself through the Velopack `linux` (x64) or `linux-arm64` channel.
- **`NullWave-<version>-linux-<arch>-Portable.tar.gz`**: extract and run `NullWave`. No updater.

Both play audio through the system VLC (`libvlc`), so install VLC from your distribution first (Fedora: `sudo dnf install vlc-libs`;
Debian/Ubuntu: `sudo apt install vlc`). The ordinary package is enough: NullWave finds `libvlc.so.5` itself.
An AppImage needs FUSE 2 (Fedora: `fuse-libs`, Ubuntu 22.04+: `libfuse2`); without it run it with
`./NullWave-*.AppImage --appimage-extract-and-run`.

The default data directory is `~/.nullwave/`, containing keys, profile data, the library,
downloads, artwork, and logs:

```text
~/.nullwave/
├── keys.enc
├── profile.json
├── avatar.png
├── library.db
├── downloads/
├── art/
└── logs/
```

Set `NULLWAVE_HOME` to relocate the data directory. 

### Data directory

All state (library DB, art cache, plugins, prefs, logs, wallpapers) lives under the platform data
directory, overridable with `NULLWAVE_HOME`. The support bundle (Settings → DevTools) redacts local
paths and secrets before export.

`backups/` holds the library copies, each with a `.settings.zip` beside it (settings, profile, badges, shortcuts, profile
pictures, chosen covers; never keys). Restore takes both and keeps what it replaced as `before-restore-*`.

### Troubleshooting

Encrypted (EFS) or locked files show a lock badge and refuse playback up front (one toast, no
auto-next cascade). Radio streams self-heal on failure via their `radiobrowser:<uuid>` tag. See
[TROUBLESHOOTING.md](#troubleshooting) for the full matrix.

---

## Sources & API keys

NullWave downloads from many sites through a single **yt-dlp** provider, takes tags and artist info from
**MusicBrainz**, **ListenBrainz** and **Wikipedia**, and can send your plays to Last.fm, ListenBrainz or Libre.fm. External radio comes from radio plugins: **Radio Browser**, SomaFM, laut.fm or any other from the store. The source
chips in the sidebar are driven by `SupportedSites`, so what you see reflects what's registered.

### What needs a key, and what happens without one

A missing key **disables that provider; it never crashes the app.** The startup log proves it:
`Key: YouTube → missing`, `Key: LastFm → missing`, and `[com.nullwave.openweather] OpenWeather API key not
configured` → the plugin reports `state=Unavailable` and is simply inactive. Your local library,
keyless radio browsing, and already-downloaded tracks keep working. Configure keys in
**Settings → Integrations**.

| Provider | Needs a key | Covers |
| -------- | ----------- | ------ |
| yt-dlp (download) | no (the binary is probed, not a key) | YouTube, SoundCloud, Bandcamp, Audiomack, Archive.org, Mixcloud |
| MusicBrainz, ListenBrainz tags, Wikipedia | **no** | tags, album, cover, length, similar artists, artist text and photo |
| Last.fm (scrobble + metadata) | yes | scrobbles a track once it's >50% played, free with a key made before 1 Dec 2026; its tags and artist info need Last.fm Pro |
| YouTube Data API | optional | richer metadata; falls back to yt-dlp embedded metadata on a BadRequest |
| Spotify | **no** | a link to one song: name and artist from its public page, then the song from YouTube |
| OpenWeather (mood hints) | yes | powers the Smart-Sorting weather→mood pipeline |
| Radio Browser (radio) | **no** | live station search + top stations, no account |

### Radio Browser (the first external plugin)

Ships as a separate assembly referenced only against `NullWave.Plugins.Contracts`. Imported
stations carry a `radiobrowser:<uuid>` tag. On playback failure the current URL is re-resolved
**click-free** and playback retries; a **Maintenance** action previews and repairs all stations in
bulk. Stations missing from the directory are tagged `radio:dead` and **never deleted**. Auto-repair
is a persisted preference. Stations from another radio plugin carry that plugin's id (`somafm:<id>`) and are not repaired.

### How plugins load (and why they appear late)

External plugins load from `<data>/plugins/<name>/plugin.json` in **isolated `AssemblyLoadContext`**
instances, after the first frame, with manifest validation, a path-traversal guard, an 8 s
per-plugin timeout, and a `minHostVersion` gate. They appear in Settings → Integrations with their
real version/author/kind once loading finishes, and your on/off choice persists. A plugin you add
yourself waits for your approval (its declared permissions are shown first) and is asked about
again if its files change. (Isolation is an
`AssemblyLoadContext`, **not** an OS process sandbox; see the Architecture section below.)

---
*Sources: startup logs (`Registered provider: yt-dlp (…)`, `OpenWeather … state=Unavailable`),
`Services/FileSystem`/`SupportedSites`, the v0.6.5-beta.2 changelog (Radio Browser, plugin
discovery guards), `PRIVACY.md`/`SECURITY.md`.*

---

## Smart Sorting / Mood Mix

Mood Mix turns the current weather and time of day into a ranked playlist from the local library.

### Pipeline

`Weather + time of day` → `mood tags` → `library candidate filter` → `local AI ranking` → `playlist`

### Components

- `WeatherService` obtains optional weather context.
- `WeatherMoodMap` maps weather and time context to mood tags.
- `LastFmEnrichmentService` fills missing tags, which the mood matching needs, from the metadata sources that are on (MusicBrainz and ListenBrainz without a key; the name is from earlier).
- `MoodPlaylistService` filters library candidates and creates the Mood Mix playlist.
- `LocalAIService` performs local ranking and playlist selection.
- `HardwareDetector` checks whether a local model is practical on the current machine.

### Optional services

OpenWeather is optional. A missing API key disables weather-based mood hints; it does not crash the
app or prevent normal library and playlist operations.

Ollama is the local AI host. Hardware detection considers available RAM, AVX/AVX2 CPU support, and
NVIDIA or AMD GPU information where available. Model fallback is allowed when a configured model is
missing, subject to the fallback settings exposed by the app.

### Playlist behavior

AI Playlists persist as real playlists in the library under the `AI Playlists` folder.

The smart-playlist definitions are:

- **Recently Added**: tracks in the last 30 days.
- **Most Played**: tracks ordered by play activity.
- **Forgotten Favorites**: favorites that have not received recent plays.

### Troubleshooting

#### Empty mood playlist

Check that the library has playable candidates and that your songs have tags
(Settings > Maintenance > "Re-sync metadata"). Weather mood hints can be unavailable while local music-based Mood Mix remains usable.

#### Ollama connection refused

Start Ollama and confirm its local host and port are reachable from the app. Then verify that the
configured model exists or allow the app to use its supported model fallback.

#### Weather unavailable

Add an OpenWeather key through Settings if weather context is desired. If the key is missing or
weather lookup fails, Mood Mix continues without weather mood hints.

#### Missing tags

Missing tags reduce mood ranking quality. Confirm that MusicBrainz is on (Settings > Integrations) and that the
network is available; the app may still rank the filtered library with locally available metadata.

---

## Architecture

NullWave is a single desktop application (`net10.0`, Avalonia 12.2.2) split into a core app,
shared plugin contracts, bundled plugins, and a test suite. This page maps the real tree, not an
ideal one; every claim cites the file it comes from.

### Repository layout

| Path | Responsibility |
| ---- | -------------- |
| `Program.cs` | Entry point: single-instance lock, platform render options, `StartWithClassicDesktopLifetime`. |
| `App.axaml.cs` | Avalonia lifecycle bootstrap: merges theme dictionaries (incl. `Themes/Motion.axaml`), localization init, anti-crash handlers. |
| `NullWave.csproj` | Main project: NuGet refs (Central Package Management via `Directory.Packages.props`), bundled-plugin copy targets, banned-API analyzer gate. |
| `Services/` | Business logic: `Library`, `Database`, `Audio` (PlaybackService/LibVLC), `FileSystem` (FileBrowserService, FileOperationJournal), `Plugins`, `Security` (KeyStoreService), `System` (Toast, Dialog, Localization, EffectsTier), `Metadata`, `Integration`, `Radio`, `P2P`, `SmartSorting`, `Download`. No loose files at the top of `Services/`. Namespaces are per layer (`NullWave.Services`), not per folder. |
| `ViewModels/` | MVVM state: `Shell` (Main/Navigation/FileBrowser/Playlist), `Playback`, `Library`, `Settings`, `Tools`, `Base` (NotifyBase/ViewModelBase). |
| `Views/` | Avalonia XAML + code-behind: `Controls/` (Sidebar, TrackList, MiniPlayer, …), `Settings/` tabs, `Dialogs/` (every dialog), `Windows/` (Onboarding, Profile, Settings, WhatsNew), `Menus/`; `MainWindow` stays at the top. Code-behind only wires the view; state lives in `ViewModels/`. |
| `Models/` | Data shapes: `Library` (Track, Playlist, …), `FileSystem` (FileSystemNode), enums (`TrackSource`, `MediaType`, `SortField`). |
| `Helpers/` | Cross-cutting: `Localization` (Locales.cs/.ru.cs, LocExtension), `Diagnostics` (DiagnosticsRedactor, CrashHandler), `Converters`, `Attached` (AsyncImage, PixelShift, SmoothScroll, PseudoClass), `Logging` (NullActionLogger), `Imaging`. |
| `Themes/` | Design system: `Colors`, `Typography`, `Shapes`, `ControlStyles`, `Motion` (timing tokens). |
| `plugins/NullWave.Plugins.Contracts/` | The public plugin API (`IPlugin`, `IPluginHost`, `PluginManifest`, `ProviderKind`, `PluginState`); packageable, no host dependency. |
| `plugins/NullWave.Plugins.*/` | NullWave's own plugins, referenced only against Contracts. They come with the app or from the plugin store (`BundlePlugins` in `NullWave.csproj`). |
| `tests/` | `NullWave.Tests` (xUnit) + `FakeYtDlp` harness. |
| `tools/BadgeIssuer/` | Offline badge-signing utility (KeyId rotation). Key from `--key-file` or `NULLWAVE_BADGE_KEY`, never argv; new badges bind to the full public-key hash (`v3`). |

### Lifecycle: synchronous core, deferred heavy work

Critical services build **synchronously** so the window has data on first paint; hardware detection,
plugin discovery, and playback warm-up run **after the first-frame callback** (startup logs:
*First frame ~1.7 s*, *Plugins initialized ~2.3 s* with 5,000 songs and 60 playlists on a laptop, 26-Dec-2026). This is why a slow Ollama model or a cold
radio catalog never blocks the UI.

1. `Program.Main` → single-instance lock → render options → `App.Initialize` (theme dictionaries,
   localization, global exception boundaries) → `MainWindow` constructed → first frame.
2. Post-first-frame: `HardwareDetector` (background thread, RAM/AVX gates) → `PluginDiscovery`
   (loads `<data>/plugins/<name>/plugin.json` in **isolated `AssemblyLoadContext`** instances, with
   manifest validation, a path-traversal guard, an 8 s per-plugin timeout, and a `minHostVersion`
   gate) → `PlaybackService` LibVLC init → `BitmapPrewarm`.
3. Providers register in `ProviderRegistry` (`yt-dlp` built in; NullWave's own plugins `lastfm`, `openweather`, `ollama`, `radiobrowser`, and, off until switched on, the [other providers](PLUGINS.md#bundled-providers)).
   Downloads (every path, through `DownloadService.DownloadsAllowed`) and metadata enrichment
   follow the active provider per kind chosen in Settings → Integrations. A user plugin loads only
   if `PluginTrust` finds a matching approval (SHA-256 of the plugin folder); otherwise it waits
   for the permission prompt. A missing API
   key marks that provider *inactive* rather than crashing (logs: `OpenWeather API key not
   configured` → `state=Unavailable`).
4. Shutdown: flush Serilog sinks, stop plugins once, unload the AI model.

> **Honest caveat:** plugin isolation is an `AssemblyLoadContext`, **not** an OS process sandbox.
> A misbehaving plugin can still affect the host process; true process isolation is deferred.
> Store plugins run in a child process. On Windows it is confined in an AppContainer and a Job Object (no network, no files outside its folders, no other processes); elsewhere it is crash isolation only: [research 13](RESEARCH.md#13-plugin-sandboxing-analysis-and-plan-12-dec-2026).

### Data layer

`DatabaseService` (split into focused partials) owns SQLite in **WAL mode** with a `user_version`
schema and ordered, run-once migrations (current schema v13). `LibraryService` keeps an in-memory
**O(1) identity index** for duplicate detection, normalizes tracks through a single
`TrackNormalizer`, and enforces **strict UTC** everywhere (a Roslyn `BannedSymbols` analyzer rejects
`DateTime.Now` at build time). Playlist/folder/queue cascades are reversible via an undo capture.

### Motion contract

`Themes/Motion.axaml` is the single source for transition durations; consumers reference tokens via
`{DynamicResource …}` (never literals, never `StaticResource`, so `ThemeService` can rewrite them at
runtime for reduce-motion / effects-tier). Easings are uniformly `CubicEaseOut`. `EffectsTierResolver.Shared`
gates the `effects-minimal` tier (instant swaps, no fades). The Library filter-switch uses a
seq-guarded dip (`DurationDip`, floored opacity) so it reads like the page crossfade without a blank
frame; search and sort stay instant by design.

### Privacy & security surface

`KeyStoreService` stores API credentials AES-256-GCM (v2 keystore format; Linux also clears the
Secret Service entry on delete). `DiagnosticsRedactor` strips local paths and secrets from crash
reports, copied logs, and support bundles **before anything leaves the machine**. Profile badges are
v2-signed with KeyId rotation. See `PRIVACY.md` / `SECURITY.md` at the repo root.

---
*Sources: `Program.cs`, `App.axaml.cs`, `NullWave.csproj`, `Directory.Packages.props`,
`Services/Database/*`, `Services/Library/LibraryService.cs`, `Services/FileSystem/FileBrowserService.cs`,
`Services/Security/KeyStoreService.cs`, `Helpers/Diagnostics/DiagnosticsRedactor.cs`,
`Themes/Motion.axaml`, `plugins/NullWave.Plugins.Contracts/*`, startup logs.*

---

## Troubleshooting

### A file won't play / shows a lock badge

Encrypted (EFS) or locked audio files show a **lock badge with a clear reason**, and playback
**refuses unreadable local files up front**: one toast, no auto-next cascade. Crossfade no longer
consumes a queued track whose file is unreadable. In the logs this surfaces as
`[FileBrowser] Tag read failed for <path>` with `System.UnauthorizedAccessException: Access to the
path '…' is denied` (common on secondary drives, phone-mounts, and network paths with non-ASCII
names). The fix is permissions/decryption on the file itself, not a NullWave setting.

### Copy your songs to a phone

1. In NullWave: File > Send to phone, choose the folder (default `Music\NullWave for phone`) and start.
2. Connect the phone by USB. On the phone, tap the USB notification and choose file transfer
   (Samsung: "Transferring files").
3. Copy the folder into the phone's `Music` folder. Any music app then shows the songs by artist and the playlists.

Export to the same folder again later: only new songs are copied.

### NullWave is closed but songs were still downloading

They continue at the next start. Songs that failed are listed in the download window with the reason and a retry button.

### A radio station went silent

Imported Radio Browser stations self-heal: on failure the current URL is re-resolved from the
station's `radiobrowser:<uuid>` tag and playback retries, click-free. Use **Maintenance → repair
radio streams** to preview and fix all stations in bulk. Stations gone from the directory are tagged
`radio:dead` and never deleted; a directory that times out or errors is skipped, not counted as dead. Auto-repair is a persisted preference.

### Linux: keys or the pairing identity are not kept between runs

NullWave stores its master key in the desktop keyring through `secret-tool` (package `libsecret-tools` or `libsecret`).
Check it with `secret-tool lookup application dev.nullwave.keystore purpose availability-probe`: it must print nothing and
exit 1 (not found); an error text means no keyring is running. Without one, keys stay in memory for the session and the
log says "No OS secret store". Since 2026-12-11 the check no longer uses `--version` (which `secret-tool` does not have).

### "Saved keys can't be read"

The keys were saved through the system key store (Linux: GNOME Keyring or KWallet) and it is not reachable now. The
file `keys.enc` is left as it is. Unlock or start the keyring and restart NullWave.

### A short cut when Mono is switched during a track

VLC restarts its audio output to change the mode (about half a second, twice). Tracks that start with Mono already on
have no cut.

### Linux: the AppImage does not start, or "audio engine unavailable"

- `dlopen(): error loading libfuse.so.2`: AppImages need FUSE 2. Fedora: `sudo dnf install fuse-libs`; Ubuntu 22.04+:
  `sudo apt install libfuse2`. Without it, run `./NullWave-*.AppImage --appimage-extract-and-run`.
- "Audio engine unavailable ... Install VLC": install the ordinary VLC library (`sudo dnf install vlc-libs`,
  `sudo apt install libvlc5 vlc-plugin-base`). No symlinks are needed since v0.6.6; NullWave looks for `libvlc.so.5` in
  `/usr/lib64`, `/usr/lib/x86_64-linux-gnu` and similar folders. The start-up log line `[STARTUP] VLC` shows the version found.

### Linux: sound plays on the wrong output device

Choose the device in Settings, Audio, Output. Before v0.6.6 a saved device was forgotten after a restart (VLC drops a
device set before the first track); that is fixed. If PipeWire still sends VLC streams to a device you removed or
renamed, play something once on the output you want; the system remembers the last target per application.

### Linux: yt-dlp is "not found" although the command exists

Run `yt-dlp --version` in a terminal. A leftover launcher in `~/.local/bin` whose Python module was removed fails with
`ModuleNotFoundError`, and NullWave then reports it as missing. `python3 -m pip install --user yt-dlp` repairs it.

### Local `.webm` / `.mka` don't play in a release build

Release builds prune bundled LibVLC to an **audio-only plugin set**, so Matroska/WebM containers
aren't demuxed there. The dev build (`dotnet run`) keeps the full plugin set and plays them. This is
a deliberate release trade-off (smaller installer), documented in the README.

### A provider/mood feature is missing

A missing API key marks that provider inactive (see `SOURCES.md`); it does not break the library.
OpenWeather specifically: no key → no weather-based mood hints, everything else unaffected.

### No tags or artist info, log says "Lookups paused"

Last.fm refused the API key 5 times in a row. The log line carries Last.fm's own reason (a wrong or suspended key,
or "Pro Required"). Your plays are still sent. Tags and artist info come from MusicBrainz, ListenBrainz and Wikipedia
without a key; for those of Last.fm, fix the key in Settings and save it again.

### Getting logs / a support bundle

**Settings → DevTools** exports a support bundle (preferences + recent logs). Run with `--dev` (or
`NULLWAVE_DEV=1`) to enable dev overlays and the full log detail.

#### About redaction: read this before trusting "paths are redacted"

Crash reports, copied diagnostics, clipboard diagnostics, and exported support-bundle
`prefs.json` are run through `DiagnosticsRedactor`. Redaction covers Windows absolute paths,
UNC paths, Unix home paths, Windows bare paths, and likely secret/path fields in preferences
JSON.

If preferences JSON redaction fails, the original `prefs.json` is withheld rather than copied
into the support bundle.

On-disk local Serilog logs may still contain raw paths. The redaction guarantee applies to
exported/copied diagnostics, not to every log already stored locally.

Before sharing a bundle, verify it in **Settings → DevTools**:

1. Export a support bundle.
2. Inspect `prefs.json` and the included logs for usernames, absolute paths, UNC paths, and secrets.
3. Withhold the bundle if prefs redaction fails or unexpected sensitive values remain.

```powershell
Select-String -Path Helpers\Diagnostics\DiagnosticsRedactor.cs -Pattern 'Regex|Replace|Users|home|Redact' |
  Select-Object LineNumber, Line
```

Sources: `Helpers/Diagnostics/DiagnosticsRedactor.cs`, Settings → DevTools support-bundle export,
and local Serilog configuration.

---

## Dev control channel and start-up flags

A local control channel so scripts and tools (e.g. the MCP server `tools/NullWave.DevMcp`, below) can drive a running NullWave:
navigate, read state, change settings, play, take screenshots, read logs.

Code: `Services/DevControl/` (`DevControlServer.cs` transport + protocol, `DevControlCommands.cs` dispatch,
`DevControlHost.cs` start-up and flags). Tests: `tests/NullWave.Tests/DevControlTests.cs`.

### Enabling

Dev mode only: start with `--dev` or set `NULLWAVE_DEV=1` (the same rule as the Developer tab, `Helpers/DevMode.cs`).
Without dev mode nothing listens and no file is written.

The channel starts when the main window has opened and stops when the app exits.

### Discovery

On start the app writes `<data dir>/dev-control.json` and deletes it on exit:

```json
{"pipe":"nullwave-dev-12345","pid":12345,"version":"0.6.6","startedUtc":"2026-12-06T16:49:17.70Z"}
```

`<data dir>` is `NULLWAVE_HOME` (or `--home`) if set, else the normal data folder (`%APPDATA%\NullWave`,
`~/.nullwave`; Debug builds `~/NullWaveDev`). A stale file can remain after a crash: check that `pid` is alive.

### Transport

- Named pipe `nullwave-dev-<pid>`, created with `PipeOptions.CurrentUserOnly`: only the same OS user can connect
  (on Linux .NET maps it to a Unix domain socket in the temp dir).
- One client at a time; the next client is accepted when the current one disconnects. A client that drops
  mid-request does not affect the app.
- Newline-delimited UTF-8 JSON, one request per line, one response line per request, in order.
- Max message size 1 MB. A larger line gets `{"id":null,"ok":false,"error":"message too large ..."}` and the
  connection is closed.

### Protocol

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

### Commands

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
| `screenshot` | `path?`, `window?`, `scale?` | `{path, width, height, window}`. Renders the main window (or an open window by type name, e.g. `SettingsWindow`, or title) to PNG at its current size and DPI (`scale` 1 to 3 gives more pixels, but at a scale other than the screen's own the sidebar icons are missing). On Linux the image can miss icons the real window shows (seen: the sidebar). Waits for the UI queue and fades to settle first. Default path `<data dir>/dev-screenshots/<utc timestamp>.png`. `path` must end in `.png` and lie under the data dir or the system temp dir. |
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

### Safety rules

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

### Start-up flags

| flag | dev mode needed | effect |
|---|---|---|
| `--dev` | - | turns on dev mode (Developer tab, binding errors in the log, control channel) |
| `--home <dir>` | no | sets `NULLWAVE_HOME` to `<dir>` (made absolute) as the first thing in `Main`, before any path is resolved |
| `--page <Page[/Tab]>` | yes | navigates after start-up, same names as `navigate` (e.g. `Settings/General`) |
| `--seed <N>` | yes | seeds N fake tracks after start-up; refused (logged warning) without a scratch home |
| `--screenshot <png>` | yes | after start-up settles (`wait_idle`, 1 s, `wait_idle`), saves a PNG. Renders the Settings/Profile window if `--page` opened one, else the main window. Any path is allowed here (you typed it). |
| `--exit` | yes | exits cleanly after the above (alone: after start-up work settles) |

`--release-view` next to `--dev` hides the features that are still held back, to test what users see.

Unknown flags are ignored. Without dev mode `--page/--seed/--screenshot/--exit` are ignored with a log warning.

Example (CI-style screenshot of a settings tab in a throwaway home):

```powershell
NullWave.exe --dev --home "$env:TEMP\nw-shot" --page Settings/General --screenshot "$env:TEMP\general.png" --exit
```

A fresh home shows the onboarding and What's New windows on first start; they do not block the channel or
screenshots of other windows (`click` `SkipButton` closes onboarding).

### Example client (PowerShell)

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

### Example client (C#)

```csharp
var info = JsonDocument.Parse(File.ReadAllText(Path.Combine(home, "dev-control.json"))).RootElement;
using var pipe = new NamedPipeClientStream(".", info.GetProperty("pipe").GetString()!, PipeDirection.InOut, PipeOptions.Asynchronous);
await pipe.ConnectAsync(5000);
using var reader = new StreamReader(pipe, Encoding.UTF8);
using var writer = new StreamWriter(pipe, new UTF8Encoding(false)) { AutoFlush = true };
await writer.WriteLineAsync("""{"id":1,"cmd":"state"}""");
Console.WriteLine(await reader.ReadLineAsync());
```

### MCP server (`tools/NullWave.DevMcp`)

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

### Testing without anyone at the keyboard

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
