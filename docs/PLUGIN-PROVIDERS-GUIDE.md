# More providers: research and implementation guide (v0.6.6, step 3b)

Adds alternatives next to Last.fm, OpenWeather and Ollama, all as bundled plugins built like Radio Browser
(own project under `plugins/`, `plugin.json`, loaded by `PluginDiscovery`). Owner decisions of 2026-12-06:
AI backends LM Studio, llama.cpp, Jan, KoboldCpp; weather AccuWeather, WeatherAPI.com, Open-Meteo, MET Norway;
music data ListenBrainz, Libre.fm, MusicBrainz, Deezer. Build all of them in this pass.

Status: ✅ built, see §5 for what was checked.

## 1. Research (checked 2026-12-06)

### 1.1 Local AI backends (kind Mood)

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

### 1.2 Weather (kind Weather)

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

### 1.3 Music data (kinds Metadata and Scrobble)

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

## 2. Design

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

## 3. Files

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

## 4. Mapping tables (as built)

- **AccuWeather `WeatherIcon`**: 1, 2, 30, 31, 33, 34 Clear · 3, 4, 6, 7, 8, 32, 35, 36, 38 Clouds · 5, 37 Haze ·
  11 Fog · 12, 13, 14, 18, 26, 39, 40 Rain · 15, 16, 17, 41, 42 Thunderstorm · 19–25, 29, 43, 44 Snow.
- **WeatherAPI `code`**: 1000 Clear · 1003–1009 Clouds · 1030 Mist · 1135, 1147 Fog · 1087, 1273–1282
  Thunderstorm · 1072, 1150–1171 Drizzle · 1063, 1180–1201, 1240–1246 Rain · everything else (snow, sleet, ice) Snow.
- **Open-Meteo WMO**: 0, 1 Clear · 2, 3 Clouds · 45, 48 Fog · 51–57 Drizzle · 61–67, 80–82 Rain ·
  71–77, 85, 86 Snow · 95–99 Thunderstorm.
- **MET symbol** (suffix `_day/_night/_polartwilight` dropped): contains `thunder` Thunderstorm · `snow`/`sleet`
  Snow · `lightrain` Drizzle · `rain` Rain · `fog` Fog · `clearsky`/`fair` Clear · `cloudy`/`partlycloudy` Clouds.

## 5. Checked

- `dotnet test tests/NullWave.Tests`: parsers, condition maps, address normalization, JSON-mode bodies, ListenBrainz
  payload, Libre.fm site config end to end against a fake server, all twelve manifests (load on this host; only Open-Meteo and MusicBrainz ship on),
  `GetActive<T>` fallback, `enabledByDefault` with the legacy flags; the AI plugin over real HTTP against a local test server (a changed
  address is used at once; a server that rejects `response_format` gets the request again without it).
- Live, through the plugin code and `host.Http` (2026-12-06): Open-Meteo and MET Norway return weather for Oslo;
  Deezer returns Creep / Radiohead with cover and similar artists; MusicBrainz returns tags and a Cover Art Archive URL.
- Running app: all 16 bundled plugins load, the new keyed and AI ones switched off, no errors or warnings in the log.

## 6. Not done in this pass

- Model download through LM Studio's `/api/v1/models/download`: `PullModelAsync` returns false for all four
  OpenAI-style backends ("download" in Smart Features reports it did not finish). Users load models in the app.
- `UnloadModelAsync` does nothing for them; `ContextSize` and `KeepAlive` are Ollama-only.
- ListenBrainz "playing now" and Libre.fm "now playing": `IScrobbleProvider` has no now-playing call yet.
- Live calls with real keys (AccuWeather, WeatherAPI, Jan, ListenBrainz) and against running AI apps were not
  made; parsers are tested against documented response shapes.
