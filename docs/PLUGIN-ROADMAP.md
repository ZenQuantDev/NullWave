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

## 3. v0.6.6 plan (plugin focus)

Ordered so each step ships on its own and is tested before the next.

1. **Debt** (section 1 list): fix OpenWeather plugin, use `ProviderCaller` everywhere, real host in
   `InitializeAllAsync`, remove or use dead manifest fields, version-based User-Agent.
2. **Contracts 1.0**: move `IMetadataProvider`, `IDownloadProvider`, `IWeatherProvider`,
   `IAIProvider` (renamed `IMoodProvider`) and their DTOs into Contracts; add `apiVersion` to the
   manifest; add capability flags for metadata. External plugins can then provide any kind.
3. **Host API, part 1**: settings (+ auto-rendered UI in the plugin row), `Http` with enforced
   `allowedDomains`, `Events` (track started/finished/paused/resumed/skipped), `OpenUrl`,
   read-only library snapshot.
4. **New kinds**: `ILyricsProvider` + LRCLIB plugin + lyrics panel; `IPlaylistImportProvider`
   (move YouTube/SoundCloud/M3U import behind it); `IDiscoveryProvider` + Last.fm similar tracks.
5. **Installed tab**: discovery-failure and "waiting for approval" rows, zip install, Reload for
   folder-installed plugins.
6. **Store, part 1**: `NullWave-plugins` registry repo, `plugins.json`, Store tab reads it,
   SHA-256 + signature check, install and update. (Network host and privacy text updated.)
7. **DX**: NuGet Contracts package, `dotnet new` template, `docs/plugins/`, testing package.

Later (v0.7+): out-of-process plugin host, plugin sidebar pages and context-menu items, plugin
i18n, theme packs, dashboard/discover page, MCP server.

---

*Sources: Nuclear `master` — `packages/plugin-sdk/src/types/*.ts`, `packages/player/src/services/`
(`providersHost.ts`, `lyricsHost.ts`, `streamingHost.ts`, `httpHost.ts`, `plugins/PluginLoader.ts`,
`plugins/pluginManifest.ts`, `pluginAutoUpdate.ts`, `pluginDownloader.ts`), `packages/docs/plugins/*.md`,
`NuclearPlayer/plugin-registry`; classic: `legacy/electron` `packages/core/src/plugins/`. NullWave:
`Services/Plugins/*`, `plugins/NullWave.Plugins.Contracts/*`, `ViewModels/Settings/Integrations*`,
SECURITY.md, docs/MASTER-GUIDE.md §3.10/§4.*
