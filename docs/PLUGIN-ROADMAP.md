# Plugin system: NullWave vs Nuclear, and the v0.6.6 plan

NullWave's provider registry is modelled on [Nuclear](https://github.com/nukeop/nuclear)
(`ProviderRegistry.cs`: "Nuclear-style provider registry"). This document compares the two as of
December 2026 and lists what NullWave can adopt, in order. It is the working plan for the v0.6.6
plugin focus.

**Which Nuclear?** The current app is the Tauri + React rewrite on `master` (`player@1.58.0`,
SDK `@nuclearplayer/plugin-sdk` 2.12.0, store at `NuclearPlayer/plugin-registry`, 31 plugins).
The classic Electron app is archived on `legacy/electron`; its user-plugin loader is stubbed
out there. Everything below refers to the rewrite unless marked "classic".

Legend: ✅ NullWave has it · 🟡 partial · ❌ missing · ➕ NullWave goes further than Nuclear.

---

## 1. Where NullWave stands (v0.6.5)

*History: this is the state before the v0.6.6 work. For today, see the status table in §4.*

| Area | State |
|---|---|
| Contracts SDK | `NullWave.Plugins.Contracts`: `IPlugin`, `IPluginHost`, `IRadioProvider`, `PluginManifest`, `ProviderKind` |
| Loading | Folder per plugin, `plugin.json`, collectible `AssemblyLoadContext`, path-traversal guard, 8 s init timeout, `minHostVersion`, user folder before bundled folder |
| Trust ➕ | Install from folder, uninstall, permission prompt before first run, SHA-256 fingerprint of the folder (changed plugin is asked about again) |
| Provider kinds | Download, Metadata, Search, PlaylistImport, Radio, Mood, Weather. **External plugins can only implement Radio**; the other interfaces live in the app, not in Contracts |
| Registry | One active provider per single-source kind, persisted; pairing; fallback on unregister. Downloads and metadata enrichment are routed through it (v0.6.5) |
| Host API | API keys (permission-gated, logged), log, toast, confirm dialog. `Get/SetSetting`, `GetLibraryTracks`, `DownloadToTempAsync`, `RunProcessAsync` throw `NotImplementedException` |
| UI | Settings → Integrations: list, search, category chips, enable toggle, Set up, Install from folder, Uninstall. Store tab is a static "Coming soon" preview |
| Isolation | In-process, no sandbox (documented in SECURITY.md) |

### Debt found while comparing (fix first, all small)

1. **Bundled OpenWeather plugin does nothing.** Its name collides with the built-in "OpenWeather"
   (`PluginManager.Register` dedupes by name), and it implements only `IPlugin`, no weather
   interface. Either make it the real weather provider or stop shipping it.
2. `ProviderCaller` (timeout + error isolation for provider calls) is not used by any caller.
3. `PluginManager.InitializeAllAsync` passes a `null!` host to plugins.
4. Manifest `capabilities` and `PluginConfig.Priority` are parsed but never read;
   `PluginLoadException` is never thrown.
5. Declared `network` / `allowedDomains` / `readLibrary` / `writeLibrary` are shown in the
   permission prompt but not enforced anywhere (nothing host-mediated uses them yet).
6. Radio Browser plugin hardcodes the User-Agent `NullWave/0.7.0`.
7. `YtDlpDownloadProvider.DownloadAsync` is fire-and-forget and reports success before the
   download runs; `OllamaAIProvider.RankTracksAsync` returns its input unchanged.
8. Store tab "Install" button has no command.

---

## 2. Feature comparison

### 2.1 Provider kinds

| Nuclear kind | What it does | NullWave | Plan |
|---|---|---|---|
| **metadata** | Search (artists, albums, tracks, playlists, unified) + artist bio/top tracks/albums/related + album details. Methods are optional, declared through *capability flags*; the UI hides sections a provider can't serve | 🟡 internal `IMetadataProvider.FetchMetadataAsync` only (Last.fm) | Public `IMetadataProvider` in Contracts with capability flags; Last.fm and Deezer as built-ins |
| **streaming** | `searchForTrack` → stream candidates, `getStreamUrl(candidate)`; retries with backoff, streams expire | 🟡 yt-dlp downloads (organizer-first: NullWave downloads, it doesn't stream) | Keep download model; add `IStreamResolver` only for "play without downloading" |
| **lyrics** | `getLyrics(track)` → word-synced / line-synced / plain / instrumental; *all* providers queried in parallel, best type wins | ❌ | New `ILyricsProvider`; first plugin: LRCLIB (free, no key). Lyrics panel in the player |
| **dashboard** | Top tracks/artists/albums, editorial playlists, new releases; all providers active, results attributed | ❌ | Later: a "Discover" page fed by Last.fm/Deezer charts |
| **playlists** | `matchesUrl(url)` + `fetchPlaylistByUrl(url)` | 🟡 `ProviderKind.PlaylistImport` exists, no interface; YouTube/SoundCloud import is hard-coded | Public `IPlaylistImportProvider` (`CanImport(url)`, `ImportAsync(url)`); move M3U/YouTube import behind it |
| **discovery** | `getRecommendations(recentTracks, variety)` extends the queue automatically | ❌ (Mood Mix is close) | `IDiscoveryProvider`; Last.fm `track.getSimilar` as first provider; "keep playing similar" toggle |
| scrobbling | Not a kind: plugins listen to `trackStarted/trackFinished` events | 🟡 Last.fm scrobbling built in | Comes free once plugins get events (2.3) |
| custom kinds | `kind: string` so plugins can add kinds | ❌ (`ProviderKind` enum) | Not needed yet; keep the enum, add `Other` |
| **radio** | ❌ none | ➕ `IRadioProvider` + self-healing streams | Keep |
| **weather / mood** | ❌ none | ➕ OpenWeather + Ollama | Make public in Contracts |

### 2.2 Packaging, install, store

| Feature | Nuclear | NullWave | Plan |
|---|---|---|---|
| Manifest | `package.json` + `nuclear` block (displayName, categories, icon, permissions) | ✅ `plugin.json` (id, kinds, entryPoint, capabilities, permissions, minHostVersion, license) | Add `icon`, `homepage`, `apiVersion` (Contracts version the plugin was built against) |
| Host version gate | ❌ none | ➕ `minHostVersion` | Add `apiVersion` check so old plugins fail with a clear message |
| Install from folder | ✅ | ✅ (v0.6.5) | – |
| Install from zip | ✅ `plugin.zip` | ❌ | Accept a `.zip` in the same dialog (extract to temp, same checks) |
| Uninstall | ✅ deletes inside managed dir only | ✅ (v0.6.5, at next start) | – |
| Permission prompt | ❌ "for future use" | ➕ shown before first run, again on change | – |
| Integrity | ✅ SHA-256 of `plugin.zip` checked against the registry | ➕ local SHA-256 fingerprint per approval | Also verify the registry hash on store installs |
| Store | ✅ JSON registry on GitHub served via jsDelivr; search, categories; install by `downloadUrl` + `sha256` | ❌ static preview | `NullWave-plugins` registry repo + `plugins.json`; Store tab reads it (network host listed in PRIVACY.md) |
| Registry review | ✅ CI: schema check, filled-in hashes from releases, rejects binaries, AI code scan | ❌ | .NET plugins are binaries, so: build plugins **from source in the registry's CI**, publish the zip + hash, sign the zip (see 2.5) |
| Auto-update | ✅ on startup for store plugins (setting, on by default) | ❌ | Same, opt-in, store plugins only; a new version needs a new approval if permissions grew |
| Dev mode / hot reload | ✅ reload button re-reads the source folder | ❌ | "Reload" for plugins installed from a folder: unload the collectible context, load again (needs `PluginDiscovery` to load one folder) |
| Load warnings in UI | ✅ shown per plugin | ❌ log only | Discovery-failure rows in Installed tab ("needs NullWave 0.7", "plugin.json invalid", "waiting for approval") |

### 2.3 Host API (what a plugin can call)

| Domain | Nuclear | NullWave | Plan |
|---|---|---|---|
| Settings | ✅ schema (`boolean/number/string/enum/custom`, widgets, categories, `hidden`, token/password format), **settings UI auto-rendered** | ❌ `Get/SetSetting` throw | Implement `Get/SetSetting` (per-plugin bag in prefs) + `RegisterSettings(schema)` rendered in the plugin row (toggle, number, text, password → KeyStore, select) |
| HTTP | ✅ host fetch, auth headers and token params redacted in logs | ❌ plugins `new HttpClient()` themselves | `host.Http` with the manifest's `allowedDomains` **enforced**, shared User-Agent, timeouts, log redaction (v0.6.5 redactor) |
| Secrets | via settings (token format) | ➕ `GetApiKey` gated by manifest + logged | Keep; add per-plugin secret settings stored in KeyStore |
| Events | ✅ trackStarted/Finished, paused/resumed/seeked/stopped/skipped | ❌ | `host.Events` with the same set; scrobblers and stats plugins need only this |
| Queue / playback | ✅ full control | ❌ | Read + add-to-queue first; full control after the sandbox question is settled |
| Library | ✅ favorites, playlists CRUD, history | ❌ `GetLibraryTracks` throws | Read-only snapshot (`TrackSnapshot` exists) behind `readLibrary`; writes behind `writeLibrary` |
| yt-dlp | ✅ search/stream/playlist | 🟡 built-in only | `host.Download(url)` routed through the active download provider |
| Logger | ✅ | ✅ | – |
| Notifications | ❌ | ➕ toast + confirm | – |
| Open link | ✅ `Shell.openExternal` | ❌ | `host.OpenUrl` (http/https only, as `ShellHelper`) |
| Run process | ❌ | 🟡 permission-gated stub | Implement through `ProcessRunner` with argument lists only |
| UI: pages | ✅ `Views.register` adds a sidebar page | ❌ | Later: plugin returns an Avalonia `Control` for a sidebar page (in-process only) |
| UI: windows | ✅ | ❌ | Not planned |
| UI: context menu | ❌ | ❌ | NullWave first: "Send to …" items on track menus |
| i18n | ❌ | ❌ | Plugins ship `strings.en.json` / `strings.ru.json`; host picks by app language |
| Themes | separate theme store (JSON of CSS variables) | ✅ built-in themes/scenes | Later: theme packs as JSON (accent, duotone, wallpaper) in the same store |
| MCP server | ✅ exposes the plugin API to AI agents on localhost | ❌ | Later, opt-in, read-only first |

### 2.4 Provider selection

| Feature | Nuclear | NullWave |
|---|---|---|
| One active provider for single-source kinds, persisted | ✅ | ✅ |
| First registered becomes default; persisted id kept until it registers | ✅ | ✅ |
| Fallback when the active provider goes away | ✅ | ✅ |
| Pairing (metadata ↔ streaming) | ✅ with warning if partner missing | 🟡 pairing exists, no warning in UI |
| Fan-out for multi-source kinds with ranking | ✅ lyrics | 🟡 `GetAllActive` exists; Radio only |
| Error isolation per provider call | 🟡 errors swallowed per lyrics provider | 🟡 `ProviderCaller` exists but unused → **use it for every provider call** |
| Retry/backoff for stream resolution | ✅ setting, default 3 | ❌ (yt-dlp retries itself) |
| User priority order | ❌ | ❌ (`Priority` field unread) → use it for fan-out ordering |

### 2.5 Security

| | Nuclear | NullWave |
|---|---|---|
| Code isolation | ❌ `new Function` in the main webview | ❌ in-process `AssemblyLoadContext` |
| Permissions enforced | ❌ | 🟡 API keys + process only |
| Consent | ❌ | ➕ prompt + fingerprint |
| Store integrity | ✅ SHA-256 from registry | ❌ (no store) |
| Review | ✅ registry CI + AI scan | ❌ |

What NullWave can realistically add, in order:
1. **Enforce what the host mediates**: `allowedDomains` on `host.Http`, `readLibrary`/`writeLibrary`
   on the library API. Cheap and honest: it limits the *API*, not arbitrary code.
2. **Signed store builds**: registry CI builds each plugin from a pinned source commit, publishes
   `plugin.zip` + SHA-256, signs it with a NullWave key (Ed25519, key in CI secrets, public key in
   the app). The app installs only zips whose signature and hash match. Side-loaded folders keep
   the v0.6.5 prompt.
3. **Out-of-process plugins** (real sandbox): a `NullWave.PluginHost` child process per plugin,
   JSON-RPC over stdin/stdout, the host API mirrored as RPC. Crashes and hangs stop being the
   app's problem. Big job; start with Radio providers (small, request/response API).

### 2.6 Developer experience

| | Nuclear | NullWave | Plan |
|---|---|---|---|
| SDK package | npm `@nuclearplayer/plugin-sdk` | project reference only | Publish `NullWave.Plugins.Contracts` to NuGet with semantic versioning |
| Template | ❌ (README quick start) | ❌ | `dotnet new nullwave-plugin` template (csproj, plugin.json, sample provider, test) |
| Docs | one page per API domain | SOURCES.md section | `docs/plugins/` : getting started, manifest, each provider kind, host API, publishing |
| Test helpers | internal only | ❌ | `NullWave.Plugins.Testing`: fake `IPluginHost`, manifest validator |
| Build step | none (in-app esbuild) | `dotnet build` | – (compiled plugins are fine for .NET) |
| Example plugins | ~31 in the org | Radio Browser, OpenWeather | LRCLIB lyrics, Deezer metadata, Last.fm similar-tracks discovery |

---

## 3. What is done (shipped, by version)

| Version | Plugin work |
|---|---|
| v0.6.2–0.6.3 | `IPlugin`/`PluginManager`/`PluginState`; built-ins extracted (yt-dlp, Last.fm, OpenWeather, Ollama); Plugins tab with live toggles and toasts; parallel 8 s init |
| v0.6.5-beta.1 | `ProviderDescriptor`, `ProviderRegistry` (one active per kind, persisted, pairing, fallback), Sources UI preview |
| v0.6.5-beta.2 | `NullWave.Plugins.Contracts` SDK, `PluginDiscovery` (collectible `AssemblyLoadContext`, manifest validation, path guard, `minHostVersion`), `PluginHost` (API keys gated by manifest, log, toast), Radio Browser as the first external plugin, adapter into the registry, dual-root discovery (user before bundled), bundled plugins in release builds, Integrations tab (Plugins + Sources merged) |
| v0.6.5 | Real plugin confirm dialogs; install from folder, uninstall, permission prompt before first run, SHA-256 tamper check; downloads (every path) and metadata enrichment routed through the registry |

Tests covering it today: `PluginDiscoveryTests`, `PluginHostTests`, `PluginManager*Tests`,
`PluginManifestTests`, `PluginEnabledStateTests`, `PluginRootOrderTests`,
`ExternalRadioProviderAdapterTests`, `RadioStreamHealerTests`, `ProviderRegistryTests`,
`PluginTrustTests`.

---

## 4. v0.6.6 plan (plugin focus), step by step

> How each step is built, and the decisions of 2026-12-06 (OpenWeather, Last.fm and Ollama become external
> plugins like Radio Browser; yt-dlp stays built-in; dead manifest members deleted),
> are in [PLUGIN-IMPLEMENTATION-GUIDE.md](PLUGIN-IMPLEMENTATION-GUIDE.md). Status per item:
> [V0.6.6-TRACKER.md](archive/V0.6.6-TRACKER.md).

Each step ships on its own, keeps the app working, and lands with its tests and docs. "Done when"
is the acceptance check. Sizes: S ≈ an evening, M ≈ a weekend, L ≈ a week+.

Status 2026-12-11. Plugin authors: see [PLUGIN-AUTHORING-GUIDE.md](PLUGIN-AUTHORING-GUIDE.md).

| Step | Done | Next |
|---|---|---|
| 1, 3, 3b | All | - |
| 2 | Contracts API 1.2, with a changelog in the Contracts folder | - |
| 4 | Lyrics, "keep playing similar" from the library | Playlist import and discovery: only the `ProviderKind` values exist, no interfaces |
| 5 | Open plugins folder; safe update and uninstall; compatibility check before the prompt; rows for plugins that did not load; zip install | Done (11-Dec) |
| 6 | Package signing and checks, safe unzip, install/uninstall, radio plugins in a child process, `tools/NullWave.StoreSign` | Index address, real key, download, store tab, updates, rollback protection |
| 7 | Authoring guide; testing package `NullWave.Plugins.Testing` (fake host) | NuGet publish (maintainer only); the `dotnet new nullwave-plugin` template is in `templates/nullwave-plugin` |

Open decisions (maintainer):

- Do steps 5-7 still block v0.6.6?
- Decided 11-Dec: a user plugin never replaces a built-in one, gets only its own keys, and its keys are deleted
  on uninstall.
- Should store plugins get the proxy password? They never see it. Since 12-Dec the app makes their requests, so the proxy and its password apply without the plugin holding them.
- Install of unverified plugins (D13), store location, signing key custody, and whether the store stays radio-only
  until there is a sandbox.

### Step 1 — Debt (S)

| Task | Files | Done when |
|---|---|---|
| Make the bundled OpenWeather plugin the real weather provider (implement `IWeatherProvider` once it is public, step 2) or stop shipping it; until then rename it so it no longer collides with the built-in by name | `plugins/NullWave.Plugins.OpenWeather/*`, `PluginManager.Register` | Integrations shows one OpenWeather row with a truthful state |
| Dedupe `PluginManager.Register` by manifest **Id**, not display name | `PluginManager.cs` | Test: two plugins with the same name but different ids both register |
| Route every provider call through `ProviderCaller` (timeout + error isolation) | `MainViewModel.Integration.cs`, `RadioStreamHealer`, radio catalog | Test: a throwing/hanging fake provider returns null within the timeout and is logged once |
| Pass a real `PluginHost` in `InitializeAllAsync` | `PluginManager.cs` | No `null!` host anywhere |
| User-Agent from `AppVersionInfo` for the Radio Browser plugin (via `host.Http`, step 3) | `RadioBrowserPlugin.cs` | No hard-coded version strings (grep test) |
| Delete or use: manifest `capabilities`, `PluginConfig.Priority`, `PluginLoadException` | Contracts, `PluginConfig.cs` | Nothing parsed-but-unread |
| `YtDlpDownloadProvider.DownloadAsync` awaits the download and returns the real result | `YtDlpDownloadProvider.cs`, `DownloadService` | Test with FakeYtDlp: failure is reported as failure |

### Step 2 — Contracts 1.0 (M)

- Move into `NullWave.Plugins.Contracts`: `IProvider`, `ProviderDescriptor`, `IDownloadProvider`,
  `IMetadataProvider`, `IWeatherProvider`, `IAIProvider` → `IMoodProvider`, and DTOs
  (`DownloadOptions/Result`, `TrackMetadata`, `WeatherData`). Replace app types (`Track`,
  `TrackSource`) in signatures with Contracts records (`TrackInfo`).
- `IMetadataProvider` gets capability flags (`Search`, `ArtistInfo`, `AlbumInfo`, `Tags`,
  `Artwork`) and optional methods; callers check flags, the UI hides what nobody provides.
- Manifest: `apiVersion` (Contracts major.minor the plugin was built against), `icon`, `homepage`.
  Discovery refuses a plugin whose major `apiVersion` differs or whose minor is newer than the host, with a clear log line (and a row
  in step 5).
- External adapters like `ExternalRadioProviderAdapter` become unnecessary: discovery registers
  any `IProvider` directly.
- **Done when**: a test plugin assembly implementing `IMetadataProvider` loads from a folder and
  enrichment uses it when chosen in Sources; Contracts has a version and a `CHANGELOG`.

### Step 3 — Host API, part 1 (M)

| API | Behaviour | Permission |
|---|---|---|
| Settings declared in plugin.json; `host.GetSetting<T>`, `SetSetting<T>`, `SettingChanged` (✅ v0.6.6) | Per-plugin bag in prefs (`PluginConfigs[id].Settings`); `secret` fields go to the KeyStore; schema kinds: bool, number (min/max/step), text, url, secret, select | – |
| Auto-rendered settings | An expander under the plugin row renders the schema (ToggleSwitch, NumericUpDown, TextBox, PasswordBox, ComboBox) | – |
| `host.Http.GetAsync/PostAsync` | Shared `HttpClient`, `NullWave/<version>` User-Agent, 15 s timeout, logs through the redactor; **refuses hosts not in `allowedDomains`** | `network` |
| `host.Events` (✅ v0.6.6) | `TrackStarted`, `TrackFinished`, `PlaybackPaused`, `PlaybackResumed` with a `TrackInfo` snapshot; raised off the UI thread, exceptions caught per handler | – |
| `host.OpenUrl(url)` | http/https only (reuse `ShellHelper.OpenUrl`) | – |
| `host.GetLibraryTracks()` (✅ v0.6.6) | Read-only `TrackSnapshot` list | `readLibrary` |

**Done when**: `PluginHostTests` cover each API including the refusals (undeclared domain,
missing permission), and the Radio Browser plugin uses `host.Http`.

### Step 4 — New provider kinds (L)

1. **Lyrics**: `ILyricsProvider.GetLyricsAsync(TrackInfo, ct)` → `Lyrics { Kind: Synced|Plain|Instrumental, Lines[(TimeSpan, string)] }`.
   Multi-source: all enabled providers queried in parallel through `ProviderCaller`, best kind
   wins (synced > plain). First provider: **LRCLIB** (free, no key; add `lrclib.net` to
   `NetworkHosts` + PRIVACY.md). UI: its own lyrics panel (built) with the current line
   highlighted from `PositionChanged`; cache per track in the data dir.
2. **Playlist import**: `IPlaylistImportProvider.CanImport(url)` / `ImportAsync(url, ct)` →
   `PlaylistInfo` + tracks. Playlist import already works today (YouTube, SoundCloud sets via yt-dlp, Bandcamp, M3U); this only
   moves it behind the interface so a plugin can add a new link type. Skipped for now (Spotify needs Premium).
3. **Discovery**: `IDiscoveryProvider.GetRecommendationsAsync(recent, limit, ct)`. First provider:
   Last.fm `track.getSimilar`. UI: "Keep playing similar" toggle in the Queue panel. Built: library only, same
   scoring as Smart Shuffle, no internet. Later, only when the library has too few matches: suggest
   tracks with an Add button (auto-download opt-in).
- **Done when**: each kind has a fake-provider test proving routing, and a working built-in.

### Step 5 — Installed tab completeness (S–M)

- Rows for plugins that did not load: "Waiting for your approval" (button → the v0.6.5 prompt,
  then load without restart), "Needs NullWave x.y", "plugin.json invalid: …", "Failed to start".
  Source: `PluginDiscovery.NeedsApproval` plus a new `Failures` list.
- Install from `.zip` (extract to a temp folder, then the same checks as a folder).
- Load/unload without restart: load one folder (`PluginDiscovery.LoadOneAsync(dir)`), unload by
  disposing its collectible context after `ShutdownAsync` (uninstall and approval stop needing
  a restart).
- "Reload" button for plugins installed from a folder (developer loop).
- "Open plugins folder" button.

### Step 6 — Store, part 1 (L)

- New repo `ZenQuantDev/NullWave-plugins`: `plugins.json` entries `{ id, name, author,
  description, kinds, version, apiVersion, repoUrl, sourceCommit, downloadUrl, sha256,
  signature }`.
- Registry CI builds each plugin **from the pinned source commit**, zips it, computes SHA-256 and
  signs the zip (Ed25519; private key in CI secrets, public key compiled into the app).
- Store tab fetches `plugins.json` (cached, opt-in "check for plugins" on first visit; host added
  to `NetworkHosts` + PRIVACY.md), shows search/categories, installs by download → verify
  signature + hash → the v0.6.5 permission prompt → install → approve.
- Updates: on startup (setting, default on) for store plugins; if the new version declares
  more permissions, ask again before enabling it.
- **Done when**: a signed test entry installs end to end; a tampered zip or signature is refused
  with a clear message (test).

### Step 7 — Developer experience (M)

- Publish `NullWave.Plugins.Contracts` to NuGet (SemVer, same major as `apiVersion`).
- `dotnet new nullwave-plugin` template: csproj with the right `EnableDynamicLoading`,
  `plugin.json`, a sample radio or lyrics provider, an xUnit test using the testing package.
- `NullWave.Plugins.Testing`: fake `IPluginHost` (in-memory settings, recorded toasts/logs,
  scripted HTTP), manifest validator.
- `docs/plugins/`: getting started, manifest reference, permissions and trust, each provider
  kind, host API, testing, publishing to the store.

### Later (v0.7+)

Out-of-process plugin host (real sandbox, JSON-RPC over stdio, start with Radio), plugin sidebar
pages and context-menu items, plugin i18n (`strings.<lang>.json`), theme packs in the store,
dashboard/discover page, opt-in local MCP server.

---

*Sources: Nuclear `master` — `packages/plugin-sdk/src/types/*.ts`, `packages/player/src/services/`
(`providersHost.ts`, `lyricsHost.ts`, `streamingHost.ts`, `httpHost.ts`, `plugins/PluginLoader.ts`,
`plugins/pluginManifest.ts`, `pluginAutoUpdate.ts`, `pluginDownloader.ts`), `packages/docs/plugins/*.md`,
`NuclearPlayer/plugin-registry`; classic: `legacy/electron` `packages/core/src/plugins/`. NullWave:
`Services/Plugins/*`, `plugins/NullWave.Plugins.Contracts/*`, `ViewModels/Settings/Integrations*`,
SECURITY.md, docs/MASTER-GUIDE.md §3.10/§4.*
