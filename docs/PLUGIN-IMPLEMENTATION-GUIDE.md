# Plugin system: implementation guide (v0.6.6)

> **Writing a plugin?** Use [PLUGIN-AUTHORING-GUIDE.md](PLUGIN-AUTHORING-GUIDE.md). This file is the original build
> plan: where its API tables differ from the code, the code and the authoring guide are right.

The working guide for the plugin plan in [PLUGIN-ROADMAP.md](PLUGIN-ROADMAP.md) §4. The roadmap says
*what* and *why*; this file says *how*, in the order it is built, with the decisions taken on
2026-12-06. Progress per step is tracked in [V0.6.6-TRACKER.md](archive/V0.6.6-TRACKER.md).

## 0. Decisions

| Decision | Choice | Why |
|---|---|---|
| Which integrations are plugins | **OpenWeather, Last.fm, Ollama** become external plugins built like Radio Browser (own project under `plugins/`, `plugin.json`, loaded by `PluginDiscovery`, bundled next to the exe). **yt-dlp stays built-in.** | Owner decision. yt-dlp is the core download path and must always be there. |
| What moves into a plugin | The code that talks to the remote service (HTTP, auth, response parsing). | The feature logic (mood mix, enrichment rules, tag denylist, prompts, power-based model choice, caches) is NullWave's and stays in the app. A different plugin can then replace the service without re-implementing the feature. |
| Plugin ids | `openweather`, `lastfm`, `ollama` (unchanged from the built-in descriptor ids). The bundled OpenWeather sample's `com.nullwave.openweather` id is retired. | Persisted active-provider choices, `NetworkHosts.PluginId` and the Integrations setup links keep working. |
| Dead members | Delete `PluginManifest.Capabilities` / `PluginCapabilities`, `PluginConfig.Priority`, `PluginLoadException`. | Nothing reads them. Unknown JSON (`"capabilities"`, `"Priority"` in old prefs) is ignored by System.Text.Json. |
| Store signature | Ed25519 (DECISIONS.md D2, replaces the ECDSA P-256 proposal). The .NET library is open (DECISIONS.md open question 1). | Resolves the earlier conflict with PLUGIN-ROADMAP.md, which already said Ed25519. |
| Out-of-repo work | Creating `ZenQuantDev/NullWave-plugins`, the signing key in CI secrets, and publishing to NuGet are owner actions. This repo gets the code, scripts and docs to do them. | Outward-facing; needs the owner's accounts. |

## 1. Step 1 — Debt (✅ done)

| Task | How | Test |
|---|---|---|
| Dedupe by Id | `PluginManager.Register` compares `plugin.Id` (OrdinalIgnoreCase); `_manifests` keyed by Id; `GetManifest` looks up by Id; add `GetById`. Settings dedupes rows by `Manifest.Id`, not by display name. | Two plugins, same name, different ids → both registered. Same id twice → one, event fires once. |
| Real host | `InitializeAllAsync(Func<IPlugin, IPluginHost>? hostFactory, …)`. `MainViewModel` passes `p => new PluginHost(prefs, keyStore, manifest ?? BuiltInPluginManifest.FromBuiltIn(p))`. No `null!` in production code. | A fake plugin records the host it got: not null, manifest id matches. |
| `ProviderCaller` everywhere | Every call from app code into provider code goes through `ProviderCaller.CallAsync` (timeout + catch + one log line). Today that is the radio paths: `RadioStreamHealer`, the radio catalog dialog search/top/resolve. After step 2 also weather, metadata, scrobble, mood. Add a `CallAsync` overload for value results (`bool`). | Throwing provider → `null`, logged once. Hanging provider → returns within the timeout. |
| Keep "not ready" plugins | Discovery no longer unloads a plugin whose `InitializeAsync` returns `false`: it stays registered with its own state (`Unavailable`/`Disabled`) so the row shows "Needs setup" and re-initializes after the key is added. Only exceptions/timeouts unload. | Plugin returning false → loaded, state Unavailable. |
| Radio Browser User-Agent | Uses `host.HostVersion` (later `host.Http`, step 3), no hard-coded `0.7.0`. | Grep test: no `NullWave/0.` literal under `plugins/`. |
| Dead members | Delete as in §0; drop the `capabilities` blocks from bundled `plugin.json`; update `PluginManifestTests`. | Build + tests. |
| yt-dlp result | `YtDlpDownloadProvider.DownloadAsync` awaits `DownloadService.DownloadAsync` and reports success/failure. `DownloadService` reports the outcome through `DownloadCompleted`/`DownloadFailed` events for that track id; the provider awaits the first matching event (or exception/cancel). | Fake inner download that fails → `Success == false` with the message. |

## 2. Step 2 — Contracts 1.0 and the three plugins (✅ done)

### 2.1 Contracts (`plugins/NullWave.Plugins.Contracts`)

- Move in: `IProvider`, `ProviderDescriptor`, `IDownloadProvider`, `DownloadOptions`, `DownloadResult`.
- `IRadioProvider : IProvider` (radio plugins expose a `Descriptor`); `ExternalRadioProviderAdapter` is deleted;
  discovery output that `is IProvider` is registered in `ProviderRegistry` directly.
- New `ProviderKind` values: `Scrobble`, `Lyrics`, `Discovery` (append only; persisted as names).
- `ContractsInfo.ApiVersion = "1.0"`. Manifest gets `apiVersion`, `icon`, `homepage`. Discovery refuses a
  different **major**, or a **newer minor** than the host (it may use members this host lacks), with a log line
  and a failure row (step 5). Missing `apiVersion` = `1.0` for now.
- Shared records: `TrackInfo(Title, Artist, Album?, Duration?)`.
- Kind interfaces (all `: IProvider`, all results nullable = "no answer"):

| Interface | Members |
|---|---|
| `IWeatherProvider` | `GetCurrentWeatherAsync(lat, lon, ct) → WeatherReport?` (`Condition`, `TemperatureC`, `Description`) |
| `IMetadataProvider` | `MetadataCapabilities Capabilities` (flags `Search`, `TrackInfo`, `ArtistInfo`, `Tags`, `Artwork`); `SearchTrackAsync(title, artist, ct) → TrackMatch?`; `GetTrackInfoAsync(title, artist, ct) → TrackDetails?`; `GetArtistInfoAsync(artist, ct) → ArtistDetails?` |
| `IScrobbleProvider` | `IsConnected`, `AccountName`; `BeginConnectAsync(ct) → ScrobbleConnectStart?` (url to open + opaque state); `CompleteConnectAsync(state, ct) → ScrobbleConnectResult`; `DisconnectAsync()`; `ScrobbleAsync(TrackInfo, playedAtUtc, ct) → bool` |
| `IMoodProvider` (local model backend) | `PingAsync`; `ListModelsAsync`; `PullModelAsync(model, IProgress<double>?, ct)`; `UnloadModelAsync(model)`; `GenerateAsync(ModelRequest, ct) → string?` (`ModelRequest`: model, prompt, json, temperature, topP, maxTokens, contextSize, keepAlive) |

### 2.2 Host additions needed by the plugins

- `IPluginHost.SetApiKey(name, value?)`: same rule as `GetApiKey` (permission + name declared); `null` deletes.
  Last.fm stores its session key and user name through it.

### 2.3 The plugins

| Plugin | Project | Moves out of the app | Stays in the app |
|---|---|---|---|
| OpenWeather | `NullWave.Plugins.OpenWeather` (id `openweather`) | The HTTP call and JSON parsing from `WeatherService` | `WeatherService`: 1 h cache, disk cache, stale-on-failure; `WeatherMoodMap` |
| Last.fm | `NullWave.Plugins.LastFm` (id `lastfm`, kinds Metadata + Scrobble) | All of `LastFmService` and `LastFmAuthService` (search, track/artist info, signing, auth token/session, scrobble) | `MetadataLookup` (new, small): active metadata provider via registry + `ProviderCaller`, `TagDenylist` filter. Callers (`AlbumArtService`, `LastFmEnrichmentService`, `MetadataService`, track detail, scrobble rule, Settings connect flow) use it or the scrobble provider |
| Ollama | `NullWave.Plugins.Ollama` (id `ollama`, kind Mood) | HTTP to the Ollama daemon: ping + install probe, tags, pull, unload, generate | `LocalAIService`: prompts, parsing, fallback ranking, model resolution, power-based model switch, engine lock, healing ping, all its public API |

Rules for these plugins: no reference to the app assembly; all network through `host.Http` once step 3 lands
(Ollama keeps its own `HttpClient` for the user-chosen local daemon address from `OLLAMA_HOST`);
`InitializeAsync` returns `false` + `State = Unavailable` when not configured (no key / daemon not running),
never throws.

- The `Enable*` preference flags for the three are migrated once to `PluginEnabledState` (keyed by id) and
  removed from the toggle switch in `SettingsViewModel.PersistPluginEnabled`.
- Saving an API key in Settings re-initializes the rows of plugins whose manifest declares that key.
- `NullWave.csproj` bundles all four external plugins through one item list instead of one block per plugin.
- `ExternalRadioProviderAdapterTests` become registry tests on a radio provider directly.

**Done when**: build + all tests pass, the three plugins load from `bin/…/plugins/`, Integrations shows one row
each with a truthful state, mood mix / enrichment / scrobbling / AI tagging behave as before.

As built: the `NULLWAVE_LASTFM_KEY`, `NULLWAVE_LASTFM_SECRET` and `NULLWAVE_OPENWEATHER_KEY` environment variables
from README.md still work: `PluginHost.GetApiKey` falls back to them. The old `Enable{LastFm,OpenWeather,Ollama}`
flags are read as the default on/off state until the user toggles the plugin (`PluginEnabledState`).

## 3. Step 3 — Host API, part 1 (✅ done)

| API | Implementation | Permission |
|---|---|---|
| `host.Settings` | `Register(PluginSettingsSchema)`, `Get<T>`, `Set<T>`, `Changed` event. Bag = `Preferences.PluginConfigs[id].Settings` (strings, invariant culture). `Secret` fields → KeyStore `Plugin:<id>:<key>`. Kinds: Bool, Number(min,max,step), Text, Url, Secret, Select(options). Existing `GetSetting/SetSetting` delegate to it. | – |
| Auto-rendered settings | Expander under the plugin row; one control per field kind; writes through `host.Settings`. | – |
| `host.Http` | `GetAsync/PostAsync/SendAsync`; one shared `HttpClient`; UA `NullWave/<version> (<plugin id>)`; 15 s default timeout; circuit breaker per plugin id; refuses hosts not in `allowedDomains` (exact or sub-domain) and plugins without `network`. Logs go through the redactor. | `network` |
| `host.Events` | `TrackStarted`, `TrackFinished`, `PlaybackPaused`, `PlaybackResumed`, `TrackSkipped` with `TrackInfo`; raised off the UI thread; each handler in its own try/catch. `PlaybackEventHub` in the app is fed by `PlayerViewModel`. | – |
| `host.OpenUrl` | http/https only via `ShellHelper.OpenUrl`. | – |
| `host.Library.GetTracks()` | `TrackSnapshot` list from `LibraryService`; replaces the throwing `GetLibraryTracks`. | `readLibrary` |

`DownloadToTempAsync` uses `host.Http` (same domain rule); `RunProcessAsync` stays refused (sandbox is v0.7+).

**As built** (simpler than the table above where it says so):

- **Settings are declared in plugin.json** (`"settings": [{ key, kind, label, description, default, min, max, step, options }]`),
  not registered from code: the UI can show them without running plugin code, and there is no `Register` call or
  schema type to keep in sync. `host.GetSetting<T>` / `host.SetSetting<T>` (returns false when the value does not fit
  its declaration) / `host.SettingChanged`. Checks live in `PluginSettingRules` (Number clamps to min/max, Select must
  be an option, Url must be http/https, Bool parses). Secret → KeyStore `Plugin:<id>:<key>`. A new
  `PluginConfigs` entry starts from the plugin's current on/off state, so storing a setting never switches a plugin on.
- **Auto-rendered settings**: a "Settings" button on the plugin row opens one control per field
  (`PluginSettingViewModel`; text commits on lost focus; a refused value snaps back).
- **`host.Http` is an `HttpClient`** whose `PluginHttpHandler` does the checks (network permission, allowedDomains
  exact or sub-domain, http/https), sets the User-Agent and uses a circuit breaker per plugin **and host**. Plugins
  use the normal HttpClient API; no wrapper interface.
- **One host per plugin** (`PluginHostFactory`): discovery, the plugin manager and the Settings row share it. Before,
  the row built a second host and passed it to the plugin on re-initialization.
- **`host.Events`**: `TrackStarted`, `TrackFinished` (track replaced, skipped or ended), `PlaybackPaused`,
  `PlaybackResumed`, fed from the player's `CurrentTrack`/`State` changes. `TrackSkipped` was left out: nothing
  needs it, and "finished" already covers it.
- **Library**: the existing `GetLibraryTracks()` is implemented (readLibrary; empty without it) instead of a new
  `host.Library` object.
- **Plugins**: Last.fm, OpenWeather and Radio Browser use `host.Http`. Ollama keeps its own client (the address is the
  user's) and gained the first real setting: "Ollama address" (wins over OLLAMA_HOST).
- `DownloadToTempAsync` caps files at 100 MB (counted while reading, not trusted from the header).

## 3b. Step 3b — More providers (✅ done)

LM Studio, llama.cpp, Jan, KoboldCpp, AccuWeather, WeatherAPI.com, Open-Meteo, MET Norway, ListenBrainz, Libre.fm,
MusicBrainz and Deezer as bundled plugins. Research, design and mapping tables: [PLUGIN-PROVIDERS-GUIDE.md](PLUGIN-PROVIDERS-GUIDE.md).

## 4. Step 4 — New provider kinds

1. **Lyrics** — `ILyricsProvider.GetLyricsAsync(TrackInfo, ct) → Lyrics?` (`Kind` Synced/Plain/Instrumental,
   `Lines[(TimeSpan?, string)]`). All enabled providers in parallel through `ProviderCaller`, best kind wins.
   First provider: bundled plugin `NullWave.Plugins.Lrclib` (`lrclib.net`, no key; add to `NetworkHosts` +
   PRIVACY.md). App: `LyricsService` (cache per track in `DataDir/lyrics`), LRC parser (pure, tested),
   lyrics panel in Now Playing with the current line from `PositionChanged`.
2. **Playlist import** — `IPlaylistImportProvider.CanImport(url)`, `ImportAsync(url, ct) → ImportedPlaylist?`
   (name + `TrackInfo`/url list). Registry asks every enabled provider; first `CanImport` wins. Existing
   yt-dlp/SoundCloud/M3U import is wrapped as the built-in provider so the paste box routes through the registry.
3. **Discovery** — `IDiscoveryProvider.GetRecommendationsAsync(recent, limit, ct)`. Last.fm plugin adds it
   (`track.getSimilar`). Queue toggle "Keep playing similar": when the queue runs out, recommendations are
   resolved through the active download/search path and appended.

## 5. Step 5 — Installed tab completeness

- `PluginDiscovery.Failures` (`PluginLoadFailure(Id?, Name, Dir, Reason, Detail)`): invalid json, needs host
  x.y, apiVersion mismatch, failed to start, DLL missing. Rows for failures and for `NeedsApproval`
  ("Approve" → existing review prompt, then load without restart).
- `LoadOneAsync(dir)` loads one plugin folder after approval/install; `UnloadAsync(id)` = shutdown, unregister
  from manager + registry, unload its collectible context. Uninstall and approval stop needing a restart.
- Install from `.zip`: extract to a temp folder (zip-slip guarded, size cap), then the folder flow.
- "Reload" for user plugins (unload + load), "Open plugins folder" button.

## 6. Step 6 — Store, part 1 (client side in this repo)

- `PluginStoreService`: fetches `plugins.json` from the registry URL (opt-in on first visit; host added to
  `NetworkHosts` + PRIVACY.md), caches it, exposes entries (`id, name, author, description, kinds, version,
  apiVersion, repoUrl, sourceCommit, downloadUrl, sha256, signature`).
- Install: download → SHA-256 must match → Ed25519 signature over the SHA-256 must verify against the public key
  compiled into the app → permission prompt → install → approve. Any mismatch is refused with a clear message.
- Updates: on startup (setting, default on) for store-installed plugins; more permissions → ask again.
- As built: `tools/NullWave.StoreSign` signs packages (see [PLUGIN-STORE.md](PLUGIN-STORE.md)). Not written yet:
  a sample GitHub Actions workflow for the registry repo that builds each entry from its pinned commit.

## 7. Step 7 — Developer experience

- `NullWave.Plugins.Contracts` package metadata (version = `ApiVersion` major.minor.0, license, repo url);
  `dotnet pack` works. Publishing is an owner action.
- `templates/nullwave-plugin/` (`dotnet new nullwave-plugin`): csproj with `EnableDynamicLoading`, Contracts
  reference with `ExcludeAssets=runtime`, `plugin.json`, sample lyrics provider, xUnit test.
- `plugins/NullWave.Plugins.Testing`: `FakePluginHost` (in-memory settings/keys, recorded toasts/logs,
  scripted HTTP), `ManifestValidator`.
- `docs/plugins/`: getting started, manifest reference, permissions and trust, provider kinds, host API,
  testing, publishing.
