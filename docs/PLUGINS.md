# Plugins

Contents:

- [Writing a NullWave plugin](#writing-a-nullwave-plugin)
- [Bundled providers](#bundled-providers): services, limits, mapping tables
- [How the plugin system is built](#how-the-plugin-system-is-built)
- [Plugin store](#plugin-store)
- [Not built yet](#not-built-yet)

---

## Writing a NullWave plugin

Plugin API **1.4** (what each version added: [CHANGELOG](../plugins/NullWave.Plugins.Contracts/CHANGELOG.md)). This guide describes what the app does today.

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
| `apiVersion` | no | `1.0` to `1.4`; missing means 1.0. Use `1.1` for lyrics, `1.2` for playlist import and discovery, `1.3` for `allowsHost`, `1.4` for a song's length and new releases. A newer one is refused. |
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
| `IMetadataProvider` | Track search, track and artist details; say what you can do in `Capabilities`. API 1.4: `TrackDetails.Duration`, and with the flag `Releases` also `FindArtistsAsync` and `GetReleasesAsync` (null means "no answer", an empty list "nothing new"). |
| `ILyricsProvider` | Lyrics for a track (API 1.1). |
| `IWeatherProvider` | Current weather for a place. |
| `IScrobbleProvider` | Account connection and sending listens. |
| `IMoodProvider` | A local AI model backend. |
| `IPlaylistImportProvider` | Reading a playlist from a link (API 1.2). |
| `IDiscoveryProvider` | Song suggestions (API 1.2). |
| `IDownloadProvider` | Downloading from an address. |
| `IPlaylistImportProvider` | Reading a playlist from a link you recognise (API 1.2). |
| `IDiscoveryProvider` | Recommendations from recent tracks (API 1.2). |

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

Settings > Integrations: Refresh, Install, Update; `nullwave://plugin/install?id=<id>` links from the website do the same as Install. The package format and signing tool are in
[Plugin store](#plugin-store). Store plugins may be of every kind except `Download` and `Search`, may ask for network
access only, and run in a separate process without events or pop-ups. Only NullWave's own plugins (Last.fm, OpenWeather and so on) may also use keys, and only the ones named in their `plugin.json`.

### Start from the template

`dotnet new install templates/nullwave-plugin`, then `dotnet new nullwave-plugin -n MyCoolPlugin`. You get a plugin project (manifest, a sample lyrics provider) and a test project that runs against `NullWave.Plugins.Testing` (a fake host with in-memory settings, recorded logs and toasts, scripted HTTP). Change `id` in `plugin.json` to your own before sharing the plugin.

---

## Bundled providers

Each one is its own project under `plugins/`, loaded by `PluginDiscovery` like any plugin: Last.fm, OpenWeather, Ollama, Radio Browser, LRCLIB (lyrics) and
the twelve below (owner's choice, 06-Dec-2026).

### 1. Services (checked 06-Dec-2026)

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
| MusicBrainz | Metadata | no | `GET musicbrainz.org/ws/2/recording?query=…&fmt=json&inc=tags`, `/ws/2/artist?query=…&fmt=json`; new releases of an artist: `/ws/2/release-group?query=arid:…` | 1 request/s per IP and an identifying User-Agent, or 503. Cover art: `coverartarchive.org/release/{mbid}/front-500` |
| Deezer | Metadata | no | `GET api.deezer.com/search?q=artist title&limit=1`, `/search/artist?q=` | ~50 requests / 5 s. The `artist:"…" track:"…"` filter returned nothing in a live check; plain `q` works. No per-track genre tags, so no Tags capability. Its [terms](https://developers.deezer.com/termsofuse) allow only approved developers and no own database of its content (read 26-Dec-2026) |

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

### 3. Mapping tables

- **AccuWeather `WeatherIcon`**: 1, 2, 30, 31, 33, 34 Clear · 3, 4, 6, 7, 8, 32, 35, 36, 38 Clouds · 5, 37 Haze ·
  11 Fog · 12, 13, 14, 18, 26, 39, 40 Rain · 15, 16, 17, 41, 42 Thunderstorm · 19–25, 29, 43, 44 Snow.
- **WeatherAPI `code`**: 1000 Clear · 1003–1009 Clouds · 1030 Mist · 1135, 1147 Fog · 1087, 1273–1282
  Thunderstorm · 1072, 1150–1171 Drizzle · 1063, 1180–1201, 1240–1246 Rain · everything else (snow, sleet, ice) Snow.
- **Open-Meteo WMO**: 0, 1 Clear · 2, 3 Clouds · 45, 48 Fog · 51–57 Drizzle · 61–67, 80–82 Rain ·
  71–77, 85, 86 Snow · 95–99 Thunderstorm.
- **MET symbol** (suffix `_day/_night/_polartwilight` dropped): contains `thunder` Thunderstorm · `snow`/`sleet`
  Snow · `lightrain` Drizzle · `rain` Rain · `fog` Fog · `clearsky`/`fair` Clear · `cloudy`/`partlycloudy` Clouds.

### 4. Limits

- Model download through LM Studio's `/api/v1/models/download`: `PullModelAsync` returns false for all four
  OpenAI-style backends ("download" in Smart Features reports it did not finish). Users load models in the app.
- `UnloadModelAsync` does nothing for them; `ContextSize` and `KeepAlive` are Ollama-only.
- ListenBrainz "playing now" and Libre.fm "now playing": `IScrobbleProvider` has no now-playing call yet.
- Live calls with real keys (AccuWeather, WeatherAPI, Jan, ListenBrainz) and against running AI apps were not
  made; parsers are tested against documented response shapes.

---

## How the plugin system is built

The registry is modelled on [Nuclear](https://github.com/nukeop/nuclear). Where this list and the code differ, the code is right.

- **What is a plugin:** the code that talks to a remote service (HTTP, sign-in, parsing). The feature logic (mood mix, tag rules, prompts, model choice,
  caches) stays in the app, so another plugin can replace the service. **yt-dlp stays built in** (owner decision): it is the core download path.
- **Ids are stable** (`openweather`, `lastfm`, `ollama`): saved provider choices, `NetworkHosts.PluginId` and setup links use them.
- **A user plugin never replaces a built-in one**, gets only its own keys, and its keys are deleted on uninstall (decided 11-Dec-2026).
- **API version:** a different major, or a newer minor than the host, is refused. `ContractsInfo.ApiVersion` is the number, the changelog is in the Contracts folder.
- **Provider calls** go through `ProviderCaller` (time limit, one log line, no exception reaches the app).
- **Plugins that are not ready** stay registered as "Needs setup" and start again when a key is added. Only exceptions and timeouts unload one.
- **Settings are declared in `plugin.json`**, so the page can show them without running plugin code. Checks are in `PluginSettingRules`. Storing a setting never switches a plugin on.
- **`host.Http` is an `HttpClient`** whose `PluginHttpHandler` checks permission and `allowedDomains`, sets the User-Agent and has a circuit breaker per plugin and host.
- **One host per plugin** (`PluginHostFactory`), shared by discovery, the plugin manager and the Settings row.
- **`host.Events`** has no "skipped" event: "finished" covers it.
- The environment variables `NULLWAVE_LASTFM_KEY`, `NULLWAVE_LASTFM_SECRET` and `NULLWAVE_OPENWEATHER_KEY` still work (`PluginHost.GetApiKey`).
- `RunProcessAsync` is always refused.
- `LibraryService.Add` returns `false` when the file does not exist at that moment: check the return value.

---

## Plugin store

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

### Publishing a plugin or a new version (maintainer)

Steps: [plugins/store/README.md](../plugins/store/README.md). After every change of the list raise `serial` and sign again. Run the Website workflow after a new
list: the Plugins page is only as new as the last build.

### Not covered

Key rotation or revocation, switching off an installed plugin that was withdrawn, and plugins of the kinds `Download` and `Search`.

---

## Not built yet

| What | State |
|---|---|
| NuGet packages of `NullWave.Plugins.Contracts` and `NullWave.Plugins.Testing` | `dotnet pack` works; publishing is a maintainer step. Until then the template builds only next to a clone |
| Unverified plugins from outside the store list (D13) | needs the warning, the agreement text and `StoreSafety.ConsentKey` wired in; folder and zip installs already work behind the permission prompt |
| Store kinds other than radio | the child process speaks radio only; wait for real confinement on Linux ([research 13](RESEARCH.md#13-plugin-sandboxing-analysis-and-plan-12-dec-2026)) |
| Registry build from source | a workflow in the index repository that builds each entry from its pinned commit |
| Music search as a plugin kind | no interface yet (`Search`) |

Ideas, not planned: plugin pages in the sidebar and items in the track menu, plugin texts per language (`strings.<lang>.json`), theme packs in the store,
a Discover page with charts, `host` access to the queue and library writes, a local read-only MCP server (opt-in).
