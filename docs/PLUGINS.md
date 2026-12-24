# Plugins

> Merged from separate files on 14-Dec-2026. Contents:

- [Writing a NullWave plugin](#writing-a-nullwave-plugin)
- [More providers: research and implementation guide (v0.6.6, step 3b)](#more-providers-research-and-implementation-guide-v066-step-3b)
- [Plugin system: implementation guide (v0.6.6)](#plugin-system-implementation-guide-v066)
- [Plugin store (Phase 6, decision D2)](#plugin-store-phase-6-decision-d2)
- [Plugin system: NullWave vs Nuclear, and the v0.6.6 plan](#plugin-system-nullwave-vs-nuclear-and-the-v066-plan)

---

## Writing a NullWave plugin

Plugin API **1.3** (what each version added: [CHANGELOG](../plugins/NullWave.Plugins.Contracts/CHANGELOG.md)). This guide describes what the app does today. Design notes and history are in
[PLUGIN-ROADMAP.md](#plugin-system-nullwave-vs-nuclear-and-the-v066-plan) and [PLUGIN-IMPLEMENTATION-GUIDE.md](#plugin-system-implementation-guide-v066).

> A plugin installed from a folder or zip runs inside NullWave with its full rights. The permissions in `plugin.json` are shown to the user
> and limit the `host` services; they are not a sandbox. Plugins from the store run in their own process (section 8).

### 1. A working example

A radio source with one station. You need the .NET 10 SDK and a clone of this repository (there is no NuGet
package yet). Put these three files in a new folder next to the clone, here `MyRadio/` beside `NullWave/`.

`MyRadio.csproj`:

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <EnableDynamicLoading>true</EnableDynamicLoading>
  </PropertyGroup>

  <ItemGroup>
    <!-- Not copied to the output: the app supplies its own copy. -->
    <ProjectReference Include="../NullWave/plugins/NullWave.Plugins.Contracts/NullWave.Plugins.Contracts.csproj">
      <Private>false</Private>
      <ExcludeAssets>runtime</ExcludeAssets>
    </ProjectReference>
  </ItemGroup>

  <ItemGroup>
    <None Update="plugin.json">
      <CopyToOutputDirectory>PreserveNewest</CopyToOutputDirectory>
    </None>
  </ItemGroup>
</Project>
```

`plugin.json`:

```json
{
  "id": "example.myradio",
  "name": "My Radio",
  "version": "1.0.0",
  "apiVersion": "1.0",
  "author": "You",
  "description": "One station, as an example",
  "kinds": ["Radio"],
  "entryPoint": "MyRadio.MyRadioPlugin, MyRadio",
  "permissions": { "network": false },
  "settings": [
    { "key": "stationName", "kind": "Text", "label": "Station name", "default": "Example FM" }
  ]
}
```

`MyRadioPlugin.cs`:

```csharp
using NullWave.Plugins.Contracts;

namespace MyRadio;

public sealed class MyRadioPlugin : IRadioProvider
{
    private IPluginHost? _host;

    public string Id => "example.myradio";
    public string Name => "My Radio";
    public string Description => "One station, as an example";
    public ProviderDescriptor Descriptor { get; } = new("example.myradio", ProviderKind.Radio, "My Radio");
    public PluginState State { get; set; } = PluginState.Loading;
    public bool IsEnabled { get; set; } = true;

    public Task<bool> InitializeAsync(IPluginHost host, CancellationToken ct = default)
    {
        _host = host;
        State = PluginState.Available;
        host.Log(LogLevel.Info, "My Radio is ready");
        return Task.FromResult(true);
    }

    public Task ShutdownAsync(CancellationToken ct = default) => Task.CompletedTask;

    private RadioStationInfo Station() => new(
        "one", _host?.GetSetting<string>("stationName") ?? "Example FM",
        "Example", null, null, "https://example.com/stream", null);

    public Task<List<RadioStationInfo>> SearchStationsAsync(string query, int limit = 50, CancellationToken ct = default) =>
        Task.FromResult(new List<RadioStationInfo> { Station() });

    public Task<List<RadioStationInfo>> GetTopStationsAsync(int limit = 50, CancellationToken ct = default) =>
        Task.FromResult(new List<RadioStationInfo> { Station() });

    public Task<RadioStationInfo?> GetStationAsync(string stationId, CancellationToken ct = default) =>
        Task.FromResult<RadioStationInfo?>(stationId == "one" ? Station() : null);

    public Task<string?> ResolveStreamUrlAsync(string stationId, CancellationToken ct = default) =>
        Task.FromResult(stationId == "one" ? Station().StreamUrl : null);
}
```

Build it:

```
dotnet publish -c Release -o out
```

Then in NullWave: **Settings → Integrations → More → Install from folder…**, pick `out/`, read the permission
prompt and allow it. The plugin's row appears under Integrations and it runs straight away. After a change,
install it again (or edit the files in the plugins folder and press **Reload** on the row).
Another source of the same kind stays in use until you pick yours under **Settings → General → Provider routing**.

### 2. Where plugins live

**Install from zip…** (same menu) takes the same files zipped, with or without the folder around them. A plugin that is not
loaded is listed under Integrations with the reason.

User plugins: `<data folder>/plugins/<folder>/plugin.json`. **Open plugins folder** in the same menu opens it.

| Build | Data folder |
|---|---|
| Release, Windows | `%APPDATA%\NullWave` |
| Release, Linux | `~/.nullwave` |
| Debug | `~/NullWaveDev` |
| any | `NULLWAVE_HOME`, when set |

You can also copy the build output there by hand: NullWave asks for approval at the next start. It asks
again whenever any file in the folder changes.

Your `id` must not be one a built-in plugin uses (`lastfm`, `openweather`, `ollama`, `radiobrowser` and so on):
such a plugin is not loaded. To use yours instead of a built-in one, switch the built-in one off. Keep `id`,
`IPlugin.Id` and `Descriptor.Id` equal, or a user plugin is refused.

### 3. plugin.json

| Field | Required | Meaning |
|---|---|---|
| `id` | yes | Unique, a valid folder name, no `:`, not a built-in plugin's id. Equal to `IPlugin.Id` and `Descriptor.Id`. |
| `name`, `version` | yes | Shown to the user. |
| `author`, `description` | no | Fill them in: shown to the user and searched. |
| `kinds` | yes | At least one of `Download`, `Metadata`, `Search`, `PlaylistImport`, `Radio`, `Mood`, `Weather`, `Scrobble`, `Lyrics`, `Discovery`. |
| `entryPoint` | yes | `Namespace.Type, AssemblyName`; the file must be `AssemblyName.dll` in the plugin folder. |
| `apiVersion` | no | `1.0` to `1.3`; missing means 1.0. Use `1.1` for lyrics, `1.2` for playlist import and discovery, `1.3` for `allowsHost`. A newer one is refused. |
| `minHostVersion` | no | Oldest NullWave version, as `major.minor.patch`. |
| `enabledByDefault` | no | `false` makes the plugin start switched off. |
| `permissions` | no | See below. |
| `settings` | no | See below. |

`permissions`: `network` with `allowedDomains` (a domain includes its sub-domains), `readLibrary`,
`accessApiKeys` with `apiKeys` (the names you may read and write), `writeLibrary`, `executeProcesses`.
The last two are shown in the prompt, but no `host` call uses them yet.

`settings`: each has `key`, `kind` (`Bool`, `Number`, `Text`, `Url`, `Secret`, `Select`) and `label`;
optionally `description`, `default`, `min`/`max`/`step` (numbers), `options` (select) and `allowsHost` (API 1.3: the user types the
address of their own server here, and `host.Http` may contact it besides `allowedDomains`; the question before installing says so).
**`default` is always a string**: `"5"`, not `5`. `Secret` values go to the encrypted key store.
Lists must not be `null`.

### 4. What to implement

What your class implements decides what it is used for, not `kinds`.

| Interface | You provide |
|---|---|
| `IPlugin` | Life cycle only (every plugin). |
| `IRadioProvider` | Station search, top stations, one station, stream address. |
| `IMetadataProvider` | Track search, track and artist details; say what you can do in `Capabilities`. |
| `ILyricsProvider` | Lyrics for a track (API 1.1). |
| `IWeatherProvider` | Current weather for a place. |
| `IScrobbleProvider` | Account connection and sending listens. |
| `IMoodProvider` | A local AI model backend. |
| `IPlaylistImportProvider` | Reading a playlist from a link (API 1.2). |
| `IDiscoveryProvider` | Song suggestions (API 1.2). |
| `IDownloadProvider` | Downloading from an address. |

`Search` has no interface yet.

The exact methods are in
[plugins/NullWave.Plugins.Contracts](../plugins/NullWave.Plugins.Contracts).

### 5. The host

`InitializeAsync` receives an `IPluginHost`:

- `Http`: the only network way that follows your `allowedDomains`, redirects included. Times out after 15 s; for plugins of the
  kind `Mood` there is no limit, because a local model can take minutes: set your own limits and use the `CancellationToken`.
- `GetSetting<T>`, `SetSetting<T>`, `SettingChanged`.
- `GetApiKey`, `SetApiKey`: need `accessApiKeys` and the name in `apiKeys`. The keys are your plugin's own: you
  cannot read the user's Last.fm or other keys, or another plugin's, by using their names.
- `GetLibraryTracks()`: a read-only copy; needs `readLibrary`.
- `Events`: `TrackStarted`, `TrackFinished`, `PlaybackPaused`, `PlaybackResumed`. Raised off the UI thread.
- `DownloadToTempAsync` (100 MB limit), `ShowToast`, `ConfirmAsync`, `OpenUrl`, `Log`, `HostVersion`.
- `RunProcessAsync`: always refused.

### 6. Rules for a well-behaved plugin

- Plugins start at the same time: do not rely on another plugin being ready.
- Return from `InitializeAsync` quickly (the app gives up after 8 seconds). Return `false` and set `State`
  to `Unavailable` when a key or service is missing; the row then asks the user to set it up.
- It runs again when the user changes one of your settings or switches you on or off, so do not subscribe to
  events twice.
- Pass the `CancellationToken` on.
- Do not log keys, tokens or addresses that contain them.
- Do not ship `NullWave.Plugins.Contracts.dll`.

### 7. Updating and removing

Installing a newer version starts it at once and marks the old folder; it is deleted at the next start. **Uninstall**
on the row stops the plugin at once, marks its folder the same way and deletes your plugin's stored keys and secret
settings. Updating keeps them. Other settings are kept.

### 8. The plugin store

The app side is built (Settings > Integrations: Refresh, Install, Update; `nullwave://plugin/install?id=<id>` links from the website do the same as Install). The signing key is real (the private half is kept by the maintainer, off the repo). The package format and signing tool are in
[PLUGIN-STORE.md](#plugin-store-phase-6-decision-d2). Store plugins may be of every kind except `Download` and `Search`, may ask for network
access only, and run in a separate process without events or pop-ups. Only NullWave's own plugins (Last.fm, OpenWeather and so on) may also use keys, and only the ones named in their `plugin.json`.

### Start from the template

`dotnet new install templates/nullwave-plugin`, then `dotnet new nullwave-plugin -n MyCoolPlugin`. You get a plugin project (manifest, a sample lyrics provider) and a test project that runs against `NullWave.Plugins.Testing` (a fake host with in-memory settings, recorded logs and toasts, scripted HTTP). Change `id` in `plugin.json` to your own before sharing the plugin.

---

## More providers: research and implementation guide (v0.6.6, step 3b)

Adds alternatives next to Last.fm, OpenWeather and Ollama, all as bundled plugins built like Radio Browser
(own project under `plugins/`, `plugin.json`, loaded by `PluginDiscovery`). Owner decisions of 2026-12-06:
AI backends LM Studio, llama.cpp, Jan, KoboldCpp; weather AccuWeather, WeatherAPI.com, Open-Meteo, MET Norway;
music data ListenBrainz, Libre.fm, MusicBrainz, Deezer. Build all of them in this pass.

Status: ✅ built, see §5 for what was checked.

### 1. Research (checked 2026-12-06)

#### 1.1 Local AI backends (kind Mood)

All four speak the OpenAI chat API, so one shared base class does the work and each plugin is a few lines.

| App | Default address | Key | Models list | JSON mode | Notes |
|---|---|---|---|---|---|
| LM Studio | `127.0.0.1:1234` | optional (token if the user turned auth on) | `GET /v1/models` | `response_format: {type: json_schema}` only | Native `/api/v1/models/download\|load\|unload` exist (0.4.0+); not used yet |
| llama.cpp (`llama-server`) | `127.0.0.1:8080` | optional (`--api-key`) | `GET /v1/models` (the loaded model) | `response_format: {type: json_object}` | `GET /health` also exists; one model per server |
| Jan | `127.0.0.1:1337` | **required**: the key set in Jan → Settings → Local API Server | `GET /v1/models` | `json_object` | Server must be started in Jan; it rejects foreign Host headers |
| KoboldCpp | `127.0.0.1:5001` | optional (`--password`) | `GET /v1/models` | not relied on | Single exe; one model per server |

Common call: `POST /v1/chat/completions` with `{model, messages:[{role:"user", content}], temperature, top_p,
max_tokens, stream:false}`; answer text in `choices[0].message.content`. Auth: `Authorization: Bearer <key>`.

Sources: [LM Studio OpenAI compat](https://lmstudio.ai/docs/developer/openai-compat),
[LM Studio structured output](https://lmstudio.ai/docs/developer/openai-compat/structured-output),
[LM Studio REST](https://lmstudio.ai/docs/developer/rest),
[llama-server endpoints](https://mvysny.github.io/llama-server-endpoints/),
[llama.cpp #11847 (response_format bug)](https://github.com/ggml-org/llama.cpp/issues/11847),
[Jan API server](https://jan.ai/docs/desktop/api-server),
[KoboldCpp runtime notes](https://www.developersdigest.tech/local-models/runtimes/koboldcpp).

#### 1.2 Weather (kind Weather)

The app's mood map (`WeatherMoodMap`) understands OpenWeather's words: Clear, Clouds, Rain, Drizzle,
Thunderstorm, Snow, Mist, Fog, Haze. Every provider maps its own codes to those words.

| Provider | Key | Call | Limits | Condition source |
|---|---|---|---|---|
| AccuWeather | yes | `GET dataservice.accuweather.com/locations/v1/cities/geoposition/search?q=lat,lon` → `Key`; then `/currentconditions/v1/{Key}` | Free tier is a 14-day trial, 500 calls/day (one report says it was removed in 2026) | `WeatherIcon` 1–44, `Temperature.Metric.Value`, `WeatherText` |
| WeatherAPI.com | yes | `GET api.weatherapi.com/v1/current.json?key=K&q=lat,lon` | Free plan ~100k calls/month (sources differ) | `current.condition.code` 1000–1282, `current.temp_c` |
| Open-Meteo | **no** | `GET api.open-meteo.com/v1/forecast?latitude=&longitude=&current=temperature_2m,weather_code` | Non-commercial only, < 10k/day, 600/min | WMO `weather_code` |
| MET Norway (Yr) | **no** | `GET api.met.no/weatherapi/locationforecast/2.0/compact?lat=&lon=` | Must send an identifying User-Agent with contact; coordinates ≤ 4 decimals | `timeseries[0].data.next_1_hours.summary.symbol_code`, `instant.details.air_temperature` |

AccuWeather auth: the developer portal documents `Authorization: Bearer <key>`, older keys use `?apikey=`.
The plugin sends both (unverified which one a given key needs; no key was available to test).
The location key is cached per rounded coordinate, so a refresh is one call, not two.
Because its free access is in doubt, AccuWeather stays opt-in and nothing depends on it: Open-Meteo is the default.

Sources: [AccuWeather auth](https://developer.accuweather.com/documentation/authentication),
[AccuWeather FAQ](https://developer.accuweather.com/faq),
[WeatherAPI docs](https://www.weatherapi.com/docs/),
[Open-Meteo terms](https://open-meteo.com/en/terms),
[MET terms](https://docs.api.met.no/doc/TermsOfService), [MET FAQ](https://docs.api.met.no/doc/FAQ).
Open-Meteo and MET responses were checked live on 2026-12-06.

#### 1.3 Music data (kinds Metadata and Scrobble)

| Provider | Kind | Key | Calls | Notes |
|---|---|---|---|---|
| ListenBrainz | Scrobble | user token (listenbrainz.org → Settings) | `GET api.listenbrainz.org/1/validate-token` (`valid`, `user_name`); `POST /1/submit-listens` `{listen_type:"single", payload:[{listened_at, track_metadata:{artist_name, track_name, release_name?, additional_info}}]}` with `Authorization: Token <t>` | No browser sign-in; the token is the account |
| Libre.fm | Scrobble | none from the user | Last.fm 2.0 API at `libre.fm/2.0/`, browser approval at `libre.fm/api/auth/` | Live check: `auth.getToken` works with any made-up key; `track.getInfo` returned an error page, so scrobble only |
| MusicBrainz | Metadata | no | `GET musicbrainz.org/ws/2/recording?query=…&fmt=json&inc=tags`, `/ws/2/artist?query=…&fmt=json` | 1 request/s per IP and an identifying User-Agent, or 503. Cover art: `coverartarchive.org/release/{mbid}/front-500` |
| Deezer | Metadata | no | `GET api.deezer.com/search?q=artist title&limit=1`, `/search/artist?q=` | ~50 requests / 5 s. The `artist:"…" track:"…"` filter returned nothing in a live check; plain `q` works. No per-track genre tags, so no Tags capability |

Sources: [ListenBrainz JSON](https://listenbrainz.readthedocs.io/en/latest/users/json.html),
[ListenBrainz core API](https://listenbrainz.readthedocs.io/en/latest/users/api/core.html),
[MusicBrainz API](https://musicbrainz.org/doc/MusicBrainz_API),
[MusicBrainz rate limiting](https://musicbrainz.org/doc/MusicBrainz_API/Rate_Limiting),
[Last.fm scrobbling 2.0](https://www.last.fm/api/scrobbling) (Libre.fm copies it).

### 2. Design

- **Free by default, keyed opt-in.** New manifest field `enabledByDefault` (default `true`, so user-installed plugins
  keep working). Rule (owner, 2026-12-06): when a key or free tier is unsure, rely on the 100% free, keyless ones.
  So **Open-Meteo** and **MusicBrainz** ship on: with no OpenWeather or Last.fm key, weather and tags still work
  (through the fallback below). The other ten ship off. `PluginEnabledState.Resolve/ConfigFor` take the default.
- **Active provider falls back.** `ProviderRegistry.GetActive<T>` returns the chosen provider when it is on and
  available, otherwise the first one of that kind that is. Before, the "active" one was whichever registered first
  (folder order, so AccuWeather would have won over OpenWeather), and a switched-off choice turned the feature off
  even with another provider ready.
- **Keys are plugin settings.** New keyed plugins declare a `Secret` setting (stored in the key store as
  `Plugin:<id>:<key>`), not a new field on the API Keys page.
- **Settings re-initialize.** A plugin row re-runs `InitializeAsync` when one of its settings changes, so a new
  key or address takes effect at once with the usual "connected / needs setup" toast. The AI plugins (Ollama and the
  four OpenAI-style ones) read their address and key on every call instead of caching them: the AI re-probe runs
  the moment a setting changes, before the re-initialization, and must already reach the new address.
- **Connect on the row.** Scrobble plugins get "Connect" / "Finish connecting" / "Disconnect" on their plugin row,
  driving the existing `IScrobbleProvider.Begin/Complete/DisconnectAsync`. The Last.fm block on the API Keys page
  stays as it is. ListenBrainz has no browser sign-in: pasting a valid token is the connection.
- **Where it shows.** Provider Routing (which service serves each feature, and which ones receive scrobbles) sits in
  Settings → General under the scrobbling switch, not in Integrations. That switch ("Scrobbling") covers every
  connected scrobbler, not only Last.fm. Integrations keeps the plugin list, with settings and Connect per row.
- **User-Agent.** The host's plugin User-Agent becomes `NullWave/<ver> (<id>; +https://github.com/ZenQuantDev/NullWave)`
  so MET Norway and MusicBrainz get the contact they require.
- **Shared code is linked source, not a shared DLL.** `plugins/Shared/OpenAICompatPlugin.cs` is compiled into the
  four AI plugins; `LastFmPlugin.cs` is compiled into Libre.fm. Each plugin folder stays self-contained.
  Tests reference only one project per linked file (two would define the same type twice).
- **Local AI servers keep their own HttpClient** (like Ollama): the address is the user's, possibly a LAN IP that
  no `allowedDomains` list can know.

### 3. Files

| Area | Change |
|---|---|
| Contracts | `PluginManifest.EnabledByDefault` |
| Host | `PluginEnabledState` default parameter; `MainViewModel` passes `manifest.EnabledByDefault`; `PluginHost.ConfigFor` call passes it; `PluginHttpHandler` User-Agent; `ProviderRegistry.GetActive<T>` fallback |
| UI | `PluginRowViewModel`: re-init on setting change, Connect/Finish/Disconnect for scrobblers; `IntegrationsTab.axaml` buttons; EN/RU strings |
| Shared | `plugins/Shared/OpenAICompatPlugin.cs` |
| AI plugins | `NullWave.Plugins.{LmStudio,LlamaCpp,Jan,KoboldCpp}` |
| Weather plugins | `NullWave.Plugins.{AccuWeather,WeatherApi,OpenMeteo,MetNorway}` |
| Music plugins | `NullWave.Plugins.{ListenBrainz,LibreFm,MusicBrainz,Deezer}`; `LastFmPlugin` takes a site config |
| Build | `NullWave.csproj` `BundledPlugin` list, `NullWave.slnx`, test project references |
| Privacy | `NetworkHosts` + `PRIVACY.md` list the new hosts (the docs-truth test enforces it) |

### 4. Mapping tables (as built)

- **AccuWeather `WeatherIcon`**: 1, 2, 30, 31, 33, 34 Clear · 3, 4, 6, 7, 8, 32, 35, 36, 38 Clouds · 5, 37 Haze ·
  11 Fog · 12, 13, 14, 18, 26, 39, 40 Rain · 15, 16, 17, 41, 42 Thunderstorm · 19–25, 29, 43, 44 Snow.
- **WeatherAPI `code`**: 1000 Clear · 1003–1009 Clouds · 1030 Mist · 1135, 1147 Fog · 1087, 1273–1282
  Thunderstorm · 1072, 1150–1171 Drizzle · 1063, 1180–1201, 1240–1246 Rain · everything else (snow, sleet, ice) Snow.
- **Open-Meteo WMO**: 0, 1 Clear · 2, 3 Clouds · 45, 48 Fog · 51–57 Drizzle · 61–67, 80–82 Rain ·
  71–77, 85, 86 Snow · 95–99 Thunderstorm.
- **MET symbol** (suffix `_day/_night/_polartwilight` dropped): contains `thunder` Thunderstorm · `snow`/`sleet`
  Snow · `lightrain` Drizzle · `rain` Rain · `fog` Fog · `clearsky`/`fair` Clear · `cloudy`/`partlycloudy` Clouds.

### 5. Checked

- `dotnet test tests/NullWave.Tests`: parsers, condition maps, address normalization, JSON-mode bodies, ListenBrainz
  payload, Libre.fm site config end to end against a fake server, all twelve manifests (load on this host; only Open-Meteo and MusicBrainz ship on),
  `GetActive<T>` fallback, `enabledByDefault` with the legacy flags; the AI plugin over real HTTP against a local test server (a changed
  address is used at once; a server that rejects `response_format` gets the request again without it).
- Live, through the plugin code and `host.Http` (2026-12-06): Open-Meteo and MET Norway return weather for Oslo;
  Deezer returns Creep / Radiohead with cover and similar artists; MusicBrainz returns tags and a Cover Art Archive URL.
- Running app: all 16 bundled plugins load, the new keyed and AI ones switched off, no errors or warnings in the log.

### 6. Not done in this pass

- Model download through LM Studio's `/api/v1/models/download`: `PullModelAsync` returns false for all four
  OpenAI-style backends ("download" in Smart Features reports it did not finish). Users load models in the app.
- `UnloadModelAsync` does nothing for them; `ContextSize` and `KeepAlive` are Ollama-only.
- ListenBrainz "playing now" and Libre.fm "now playing": `IScrobbleProvider` has no now-playing call yet.
- Live calls with real keys (AccuWeather, WeatherAPI, Jan, ListenBrainz) and against running AI apps were not
  made; parsers are tested against documented response shapes.

---

## Plugin system: implementation guide (v0.6.6)

> **Writing a plugin?** Use [PLUGIN-AUTHORING-GUIDE.md](#writing-a-nullwave-plugin). This file is the original build
> plan: where its API tables differ from the code, the code and the authoring guide are right.

The working guide for the plugin plan in [PLUGIN-ROADMAP.md](#plugin-system-nullwave-vs-nuclear-and-the-v066-plan) §4. The roadmap says
*what* and *why*; this file says *how*, in the order it is built, with the decisions taken on
2026-12-06. Progress per step is in the Phase 28 notes of ROADMAP.md.

### 0. Decisions

| Decision | Choice | Why |
|---|---|---|
| Which integrations are plugins | **OpenWeather, Last.fm, Ollama** become external plugins built like Radio Browser (own project under `plugins/`, `plugin.json`, loaded by `PluginDiscovery`, bundled next to the exe). **yt-dlp stays built-in.** | Owner decision. yt-dlp is the core download path and must always be there. |
| What moves into a plugin | The code that talks to the remote service (HTTP, auth, response parsing). | The feature logic (mood mix, enrichment rules, tag denylist, prompts, power-based model choice, caches) is NullWave's and stays in the app. A different plugin can then replace the service without re-implementing the feature. |
| Plugin ids | `openweather`, `lastfm`, `ollama` (unchanged from the built-in descriptor ids). The bundled OpenWeather sample's `com.nullwave.openweather` id is retired. | Persisted active-provider choices, `NetworkHosts.PluginId` and the Integrations setup links keep working. |
| Dead members | Delete `PluginManifest.Capabilities` / `PluginCapabilities`, `PluginConfig.Priority`, `PluginLoadException`. | Nothing reads them. Unknown JSON (`"capabilities"`, `"Priority"` in old prefs) is ignored by System.Text.Json. |
| Store signature | Ed25519 (DECISIONS.md D2, replaces the ECDSA P-256 proposal). The .NET library is open (DECISIONS.md open question 1). | Resolves the earlier conflict with PLUGIN-ROADMAP.md, which already said Ed25519. |
| Out-of-repo work | Creating `ZenQuantDev/NullWave-plugins`, the signing key in CI secrets, and publishing to NuGet are owner actions. This repo gets the code, scripts and docs to do them. | Outward-facing; needs the owner's accounts. |

### 1. Step 1 — Debt (✅ done)

| Task | How | Test |
|---|---|---|
| Dedupe by Id | `PluginManager.Register` compares `plugin.Id` (OrdinalIgnoreCase); `_manifests` keyed by Id; `GetManifest` looks up by Id; add `GetById`. Settings dedupes rows by `Manifest.Id`, not by display name. | Two plugins, same name, different ids → both registered. Same id twice → one, event fires once. |
| Real host | `InitializeAllAsync(Func<IPlugin, IPluginHost>? hostFactory, …)`. `MainViewModel` passes `p => new PluginHost(prefs, keyStore, manifest ?? BuiltInPluginManifest.FromBuiltIn(p))`. No `null!` in production code. | A fake plugin records the host it got: not null, manifest id matches. |
| `ProviderCaller` everywhere | Every call from app code into provider code goes through `ProviderCaller.CallAsync` (timeout + catch + one log line). Today that is the radio paths: `RadioStreamHealer`, the radio catalog dialog search/top/resolve. After step 2 also weather, metadata, scrobble, mood. Add a `CallAsync` overload for value results (`bool`). | Throwing provider → `null`, logged once. Hanging provider → returns within the timeout. |
| Keep "not ready" plugins | Discovery no longer unloads a plugin whose `InitializeAsync` returns `false`: it stays registered with its own state (`Unavailable`/`Disabled`) so the row shows "Needs setup" and re-initializes after the key is added. Only exceptions/timeouts unload. | Plugin returning false → loaded, state Unavailable. |
| Radio Browser User-Agent | Uses `host.HostVersion` (later `host.Http`, step 3), no hard-coded `0.7.0`. | Grep test: no `NullWave/0.` literal under `plugins/`. |
| Dead members | Delete as in §0; drop the `capabilities` blocks from bundled `plugin.json`; update `PluginManifestTests`. | Build + tests. |
| yt-dlp result | `YtDlpDownloadProvider.DownloadAsync` awaits `DownloadService.DownloadAsync` and reports success/failure. `DownloadService` reports the outcome through `DownloadCompleted`/`DownloadFailed` events for that track id; the provider awaits the first matching event (or exception/cancel). | Fake inner download that fails → `Success == false` with the message. |

### 2. Step 2 — Contracts 1.0 and the three plugins (✅ done)

#### 2.1 Contracts (`plugins/NullWave.Plugins.Contracts`)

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

#### 2.2 Host additions needed by the plugins

- `IPluginHost.SetApiKey(name, value?)`: same rule as `GetApiKey` (permission + name declared); `null` deletes.
  Last.fm stores its session key and user name through it.

#### 2.3 The plugins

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

### 3. Step 3 — Host API, part 1 (✅ done)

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

### 3b. Step 3b — More providers (✅ done)

LM Studio, llama.cpp, Jan, KoboldCpp, AccuWeather, WeatherAPI.com, Open-Meteo, MET Norway, ListenBrainz, Libre.fm,
MusicBrainz and Deezer as bundled plugins. Research, design and mapping tables: [PLUGIN-PROVIDERS-GUIDE.md](#more-providers-research-and-implementation-guide-v066-step-3b).

### 4. Step 4 — New provider kinds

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

### 5. Step 5 — Installed tab completeness

- `PluginDiscovery.Failures` (`PluginLoadFailure(Id?, Name, Dir, Reason, Detail)`): invalid json, needs host
  x.y, apiVersion mismatch, failed to start, DLL missing. Rows for failures and for `NeedsApproval`
  ("Approve" → existing review prompt, then load without restart).
- `LoadOneAsync(dir)` loads one plugin folder after approval/install; `UnloadAsync(id)` = shutdown, unregister
  from manager + registry, unload its collectible context. Uninstall and approval stop needing a restart.
- Install from `.zip`: extract to a temp folder (zip-slip guarded, size cap), then the folder flow.
- "Reload" for user plugins (unload + load), "Open plugins folder" button.

### 6. Step 6 — Store, part 1 (client side in this repo)

- `PluginStoreService`: fetches `plugins.json` from the registry URL (opt-in on first visit; host added to
  `NetworkHosts` + PRIVACY.md), caches it, exposes entries (`id, name, author, description, kinds, version,
  apiVersion, repoUrl, sourceCommit, downloadUrl, sha256, signature`).
- Install: download → SHA-256 must match → Ed25519 signature over the SHA-256 must verify against the public key
  compiled into the app → permission prompt → install → approve. Any mismatch is refused with a clear message.
- Updates: on startup (setting, default on) for store-installed plugins; more permissions → ask again.
- As built: `tools/NullWave.StoreSign` signs packages (see [PLUGIN-STORE.md](#plugin-store-phase-6-decision-d2)). Not written yet:
  a sample GitHub Actions workflow for the registry repo that builds each entry from its pinned commit.

### 7. Step 7 — Developer experience

- `NullWave.Plugins.Contracts` package metadata (version = `ApiVersion` major.minor.0, license, repo url);
  `dotnet pack` works. Publishing is an owner action.
- `templates/nullwave-plugin/` (`dotnet new nullwave-plugin`): csproj with `EnableDynamicLoading`, Contracts
  reference with `ExcludeAssets=runtime`, `plugin.json`, sample lyrics provider, xUnit test.
- `plugins/NullWave.Plugins.Testing`: `FakePluginHost` (in-memory settings/keys, recorded toasts/logs,
  scripted HTTP), `ManifestValidator`.
- `docs/plugins/`: getting started, manifest reference, permissions and trust, provider kinds, host API,
  testing, publishing.

---

## Plugin store (Phase 6, decision D2)

**State (24-Dec-2026): in use.** The first signed list has SomaFM and laut.fm. From 0.7.1 the store takes the other kinds too, and NullWave's own 17 plugins move there. The build property `BundlePlugins` (`NullWave.csproj`) says whether the app still comes with them: `true` until the signed list with all of them is published, then `false`. Without them NullWave asks once, in the window "Choose your plugins" (`StarterPlugins.cs`): after the setup it offers a first set, and after an update only the plugins the user had switched on. Nothing is downloaded before the user presses Install. Settings > Integrations > Store fetches the list from the index repository
`ZenQuantDev/NullWave-plugins`, checks it, and installs and updates plugins (owner steps: `plugins/store/README.md`). The store key pair is real: the public key is in `Services/Plugins/Store/StoreSignature.cs`; the maintainer keeps the private key on their own PC (never in the repo, a log or a chat). The app makes no request for the store until the user opens the Store tab, presses Install in the first-plugins window or opens an install link. (Looking for plugin updates once a day is off until switched on.)

### Index format

`plugins.json` (at most 1 MB) with `plugins.json.sig` next to it. The `.sig` file is the base64 Ed25519 signature
over the exact bytes of `plugins.json`.

```json
{
  "formatVersion": 1,
  "serial": 1,
  "plugins": [
    {
      "id": "example-radio",
      "name": "Example Radio",
      "author": "someone",
      "version": "1.0.0",
      "description": "One line",
      "kinds": ["Radio"],
      "downloadUrl": "https://github.com/ZenQuantDev/NullWave-plugins/releases/download/example-radio-1.0.0/example-radio-1.0.0.zip",
      "allowedDomains": ["api.example.com"],
      "sha256": "<hex SHA-256 of the zip>",
      "signature": "<base64 Ed25519 over the 32 SHA-256 bytes>",
      "apiVersion": "1.0",
      "minHostVersion": "0.6.6",
      "license": "MIT",
      "repoUrl": "https://github.com/owner/repo",
      "sourceCommit": "<40-character commit>"
    }
  ]
}
```

The first ten fields of an entry are required; the rest are optional. `downloadUrl` must be a release file of the index repository. `allowedDomains` is the same list as in the package's `plugin.json`: the store shows it before Install, and a package that lists other websites is refused. `serial` goes up by one with every signed list: once the app has seen
one, it refuses a list with a lower number or none (an old copy played back).

### Package rules

A zip with `plugin.json` at its root, the entry-point DLL and its dependencies (not
`NullWave.Plugins.Contracts.dll`).

- At most 20 MB zipped, 50 MB unpacked, 500 entries.
- No absolute paths, `..`, `:`, names ending in a dot or space, or files starting with `.nullwave`.
- `id`: `a-z 0-9 . _ -`, at most 64 characters. `id` and `version` equal in `plugin.json` and the index.
- Kinds: one kind per plugin (or `Metadata` and `Scrobble` together), every kind except `Download` and `Search` (NullWave 0.7.0: `Radio` only), and equal in `plugin.json` and the index. Permissions: `network` and `allowedDomains` only; `accessApiKeys` only for NullWave's own plugins.
- `apiVersion` and `minHostVersion` must fit the running app.
- An id used by a hand-installed plugin is refused. An older version than the installed one is refused.
- As long as NullWave comes with its own plugins (`BundlePlugins`), they keep that copy. A signed store version is used instead of it only when it is newer; it starts at the next start of NullWave.
  If its files were changed or it does not start, NullWave uses the bundled copy. Uninstalling it goes back to the bundled copy and keeps the keys. Without a bundled copy, uninstalling removes the plugin with its settings and keys.

### How an installed store plugin runs

The installer writes a `.nullwave-store` file into `<data>/plugins/<id>`. Discovery then starts
`NullWave --plugin-host <folder>` (a hidden mode of the app, so there is no second executable to publish) and talks
to it with one JSON object per line over stdin/stdout, at most 1 MB per message. A call that gets no answer in 8 s
(a local AI model may take as long as it needs), a bad or over-long message, or a crash ends the child; the next call starts a new one.
A cancelled call is stopped in the child too. A child that nobody used for 3 minutes is closed. Removing the marker changes
the folder's fingerprint, so the plugin needs approval again.

**Confinement depends on the system.** On Windows 10 and 11 the child runs in an AppContainer inside a Job Object: no network (NullWave makes its web requests for it), no files except the app folder and the plugin's own folder (so no key store, library or other plugins), no other processes, 1 GiB memory cap, and it ends with NullWave. NullWave checks once per run that this works; if it cannot (for example the .NET install is not readable to an AppContainer), plugins run in the Job Object only and the log says so. On Linux and macOS the child is an ordinary process with the user's rights: it can read files and open sockets; this is not a sandbox there yet. Plan and measurements: [research/13](RESEARCH.md#13-plugin-sandboxing-analysis-and-plan-12-dec-2026). To let the child read, NullWave adds read rights for "ALL APPLICATION PACKAGES" to its own folder (where Windows has not already) and for the plugin's AppContainer to the plugin's folder.
`host.Http` in the child is made by NullWave itself: the child sends the request over the pipe, and the app applies `allowedDomains` (every redirect step), the circuit breaker and the user's proxy setting, password included, which the plugin never sees. A request may be 512 KB and an answer 32 MB. Without the AppContainer `allowedDomains` limits only `host.Http`: the child can still open its own sockets. What the child gets: crash, hang and memory isolation, a short list of
harmless environment variables (`ChildProcess.ChildEnvironment`), its own settings and declared keys, no library, toasts or dialogs. Only `http`/`https` addresses are
accepted from it. It can change only its own settings and keys, through the app.

### What the maintainer must do before the store works

1. Create the key, outside any git repository, and back it up offline:
   `dotnet run --project tools/NullWave.StoreSign -- keygen --out <path>\nullwave-store.key`
2. Put the printed **public** key in `StoreSignature.PublicKey`. Never commit the private key.
3. Create the index repository (proposed: `ZenQuantDev/NullWave-plugins`) with `plugins.json`, `plugins.json.sig`
   and `.gitattributes` containing `plugins.json -text`.
4. For each plugin version, build from the pinned commit, zip it, then
   `... -- sign-package plugin.zip --key-file <key>` and copy the two printed lines into its entry.
5. After every index edit, raise `serial`, then: `... -- sign-index plugins.json --key-file <key>`.
   `plugins/store/Sign-StoreList.ps1` does steps 4 and 5 in one go (all steps: `plugins/store/README.md`).
6. The app side (fetch, install, update, uninstall) is built. Run the Website workflow again after a new list: the Plugins page is only as new as the last build.

### Not covered

Key rotation or revocation, switching off an installed plugin that was withdrawn, and plugins of the kinds `Download` and `Search`.

---

## Plugin system: NullWave vs Nuclear, and the v0.6.6 plan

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

### 1. Where NullWave stands (v0.6.5)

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

#### Debt found while comparing (fix first, all small)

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

### 2. Feature comparison

#### 2.1 Provider kinds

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

#### 2.2 Packaging, install, store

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

#### 2.3 Host API (what a plugin can call)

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

#### 2.4 Provider selection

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

#### 2.5 Security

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

#### 2.6 Developer experience

| | Nuclear | NullWave | Plan |
|---|---|---|---|
| SDK package | npm `@nuclearplayer/plugin-sdk` | project reference only | Publish `NullWave.Plugins.Contracts` to NuGet with semantic versioning |
| Template | ❌ (README quick start) | ❌ | `dotnet new nullwave-plugin` template (csproj, plugin.json, sample provider, test) |
| Docs | one page per API domain | SOURCES.md section | `docs/plugins/` : getting started, manifest, each provider kind, host API, publishing |
| Test helpers | internal only | ❌ | `NullWave.Plugins.Testing`: fake `IPluginHost`, manifest validator |
| Build step | none (in-app esbuild) | `dotnet build` | – (compiled plugins are fine for .NET) |
| Example plugins | ~31 in the org | Radio Browser, OpenWeather | LRCLIB lyrics, Deezer metadata, Last.fm similar-tracks discovery |

---

### 3. What is done (shipped, by version)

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

### 4. v0.6.6 plan (plugin focus), step by step

> How each step is built, and the decisions of 2026-12-06 (OpenWeather, Last.fm and Ollama become external
> plugins like Radio Browser; yt-dlp stays built-in; dead manifest members deleted),
> are in [PLUGIN-IMPLEMENTATION-GUIDE.md](#plugin-system-implementation-guide-v066). Status per item:
> ROADMAP.md (Phase 28).

Each step ships on its own, keeps the app working, and lands with its tests and docs. "Done when"
is the acceptance check. Sizes: S ≈ an evening, M ≈ a weekend, L ≈ a week+.

Status 2026-12-11. Plugin authors: see [PLUGIN-AUTHORING-GUIDE.md](#writing-a-nullwave-plugin).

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

#### Step 1 — Debt (S)

| Task | Files | Done when |
|---|---|---|
| Make the bundled OpenWeather plugin the real weather provider (implement `IWeatherProvider` once it is public, step 2) or stop shipping it; until then rename it so it no longer collides with the built-in by name | `plugins/NullWave.Plugins.OpenWeather/*`, `PluginManager.Register` | Integrations shows one OpenWeather row with a truthful state |
| Dedupe `PluginManager.Register` by manifest **Id**, not display name | `PluginManager.cs` | Test: two plugins with the same name but different ids both register |
| Route every provider call through `ProviderCaller` (timeout + error isolation) | `MainViewModel.Integration.cs`, `RadioStreamHealer`, radio catalog | Test: a throwing/hanging fake provider returns null within the timeout and is logged once |
| Pass a real `PluginHost` in `InitializeAllAsync` | `PluginManager.cs` | No `null!` host anywhere |
| User-Agent from `AppVersionInfo` for the Radio Browser plugin (via `host.Http`, step 3) | `RadioBrowserPlugin.cs` | No hard-coded version strings (grep test) |
| Delete or use: manifest `capabilities`, `PluginConfig.Priority`, `PluginLoadException` | Contracts, `PluginConfig.cs` | Nothing parsed-but-unread |
| `YtDlpDownloadProvider.DownloadAsync` awaits the download and returns the real result | `YtDlpDownloadProvider.cs`, `DownloadService` | Test with FakeYtDlp: failure is reported as failure |

#### Step 2 — Contracts 1.0 (M)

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

#### Step 3 — Host API, part 1 (M)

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

#### Step 4 — New provider kinds (L)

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

#### Step 5 — Installed tab completeness (S–M)

- Rows for plugins that did not load: "Waiting for your approval" (button → the v0.6.5 prompt,
  then load without restart), "Needs NullWave x.y", "plugin.json invalid: …", "Failed to start".
  Source: `PluginDiscovery.NeedsApproval` plus a new `Failures` list.
- Install from `.zip` (extract to a temp folder, then the same checks as a folder).
- Load/unload without restart: load one folder (`PluginDiscovery.LoadOneAsync(dir)`), unload by
  disposing its collectible context after `ShutdownAsync` (uninstall and approval stop needing
  a restart).
- "Reload" button for plugins installed from a folder (developer loop).
- "Open plugins folder" button.

#### Step 6 — Store, part 1 (L)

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

#### Step 7 — Developer experience (M)

- Publish `NullWave.Plugins.Contracts` to NuGet (SemVer, same major as `apiVersion`).
- `dotnet new nullwave-plugin` template: csproj with the right `EnableDynamicLoading`,
  `plugin.json`, a sample radio or lyrics provider, an xUnit test using the testing package.
- `NullWave.Plugins.Testing`: fake `IPluginHost` (in-memory settings, recorded toasts/logs,
  scripted HTTP), manifest validator.
- `docs/plugins/`: getting started, manifest reference, permissions and trust, each provider
  kind, host API, testing, publishing to the store.

#### Later (v0.7+)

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
