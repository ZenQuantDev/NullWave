# Research 06: plugin isolation, permissions and a NullWave plugin store

Scope: read-only research. No application source, build file or git state was changed. Code paths are relative to the repo root. Web sources are listed at the end. Items not verified are marked **Gap**.

## Decision

Approved in [DECISIONS.md](DECISIONS.md), item D2 (Phase 6):

- Host the store index on GitHub (section 6).
- Run store plugins in an isolated child process that talks over stdin/stdout (section 4 and open question 1), starting with Radio.
- Sign plugins with **Ed25519**, replacing the ECDSA P-256 proposal in `docs/PLUGIN-IMPLEMENTATION-GUIDE.md` (section 7). The implementation guide and roadmap are updated to match.
- Library decided: `BouncyCastle.Cryptography` (MIT) for Ed25519 verification (DECISIONS.md open question 1). Confirm at the start of Phase 6 that .NET 10 has no built-in Ed25519.

## 1. What "NuClear" means in this repo

The term appears as "Nuclear" (the user wrote "NuClear"). The repo settles it: it names the external open-source music player, not anything inside NullWave.

- `docs/PLUGIN-ROADMAP.md:3-4`: "NullWave's provider registry is modelled on [Nuclear](https://github.com/nukeop/nuclear) (`ProviderRegistry.cs`: "Nuclear-style provider registry")."
- `docs/PLUGIN-ROADMAP.md:8-9`: "**Which Nuclear?** The current app is the Tauri + React rewrite on `master` (`player@1.58.0`, SDK `@nuclearplayer/plugin-sdk` 2.12.0, store at `NuclearPlayer/plugin-registry`, 31 plugins)."
- `Services/Plugins/ProviderRegistry.cs:11`: "Nuclear-style provider registry. Tracks which providers are registered..."
- `docs/P2P-RESEARCH.md:100`: "Nuclear (AGPL) ... Do not copy its code (AGPL). https://github.com/nukeop/nuclear"
- `ROADMAP.md:537`, `docs/MASTER-GUIDE.md:249`: "Nuclear comparison and the ordered plan" points to `docs/PLUGIN-ROADMAP.md`.

**Conclusion:** Nuclear = the AGPL open-source music player at github.com/nukeop/nuclear, with its npm plugin SDK and plugin registry. It is a comparison target and an inspiration for the provider registry shape. Nothing in the repo uses "NuClear" for a NullWave component.

**Assumption (low risk):** the user's "NuClear" is a typo for "Nuclear". The repo also does not say whether any Nuclear code was reused. Its licence (AGPL) makes that a compliance question. The repo's own note says not to copy its code.

## 2. Current plugin architecture (file paths)

| Area | Path | Notes |
|---|---|---|
| Bundled plugins (source) | `plugins/NullWave.Plugins.*/` | 20+ folders (AccuWeather, Deezer, Jan, KoboldCpp, LastFm, LibreFm, ListenBrainz, LlamaCpp, LmStudio, MetNorway, MusicBrainz, Ollama, OpenMeteo, OpenWeather, RadioBrowser, WeatherApi, ...). Each has `plugin.json` and a `.csproj`. |
| Shared base | `plugins/Shared/OpenAICompatPlugin.cs` | Shared code for the OpenAI-compatible AI plugins. |
| SDK (Contracts) | `plugins/NullWave.Plugins.Contracts/` | `IPlugin.cs`, `IPluginHost.cs`, `IProvider.cs`, `ProviderInterfaces.cs`, `IRadioProvider.cs`, `IPlaybackEvents.cs`, `PluginManifest.cs`, `PluginSettings.cs`, `ProviderKind.cs`, `ProviderDescriptor.cs`, `ContractsInfo.cs`, `TrackModels.cs`, `LogLevel.cs`, `PluginState.cs`. |
| Host | `Services/Plugins/PluginHost.cs` | `IPluginHost` implementation (one per plugin). |
| Loading | `Services/Plugins/PluginDiscovery.cs` (447 lines) | Manifest parse and validation, version checks, trust check, DLL load, `PluginLoadContext`. |
| Lifecycle | `Services/Plugins/PluginManager.cs` | `DefaultInitTimeout` = 8 s; `InitializeAllAsync`, `ShutdownAllAsync`. |
| Trust | `Services/Plugins/PluginTrust.cs` | SHA-256 fingerprint approval for user plugins. |
| HTTP | `Services/Plugins/PluginHttpHandler.cs` | Domain allowlist, User-Agent, circuit breaker. |
| Settings rules | `Services/Plugins/PluginSettingRules.cs` | Validates values against the field declaration. |
| Providers | `Services/Plugins/ProviderRegistry.cs`, `Services/Plugins/ProviderCaller.cs` | One active provider per kind, persisted. `ProviderCaller` = timeout and try/catch boundary (8 s). |
| Paths | `Helpers/Paths/NullWavePaths.cs:106-110` | `PluginsDir` = `DataDir/plugins` (user); `BundledPluginsDir` = `AppContext.BaseDirectory/plugins`; `PluginRoots` = user first, then bundled. |
| Key store | `Services/Security/KeyStoreService.cs:501-508` | Windows DPAPI, `DataProtectionScope.CurrentUser`. |
| Store (planned) | `docs/PLUGIN-IMPLEMENTATION-GUIDE.md` section 6, `docs/PLUGIN-ROADMAP.md` step 6 | Not built. `Services/Plugins/` has no store service yet. The Store tab is a static preview (`docs/PLUGIN-ROADMAP.md:27`). |
| Docs | `docs/PLUGIN-IMPLEMENTATION-GUIDE.md`, `docs/PLUGIN-PROVIDERS-GUIDE.md`, `docs/PLUGIN-ROADMAP.md`, `SECURITY.md` | `PLUGIN-ROADMAP.md:28` says isolation is "documented in SECURITY.md". **Gap:** `SECURITY.md` was not read for this note. |

**Loading model: in-process.** `PluginDiscovery` loads each DLL into a collectible `AssemblyLoadContext` (`PluginLoadContext : AssemblyLoadContext`, `base(isCollectible: true)`, `PluginDiscovery.cs:427`). The context refuses to load `NullWave.Plugins.Contracts` from the plugin folder, so the host's copy is used. Plugin code runs in the app's process with the app's rights. The context can be unloaded, but that is not isolation. `PluginTrust.cs:12-14` states it plainly: "This is consent and tamper detection, not a sandbox: an approved plugin runs in-process."

**Isolation that exists today:**

| Control | Status |
|---|---|
| Process isolation | None. In-process. |
| Assembly isolation | Collectible ALC plus Contracts forced to host. Not a security boundary. |
| Network | Enforced by the host's HTTP handler only, for `host.Http` and `DownloadToTempAsync`. Plugin code can still open its own sockets (`System.Net`) directly. **Gap:** not tested. Treat as not enforced. |
| Files | None. `readLibrary` and `writeLibrary` are declared; `GetLibraryTracks` returns empty without `readLibrary` (`IPluginHost.cs`). **Gap:** `writeLibrary` enforcement not checked. |
| Processes | `RunProcessAsync` is always refused (`PluginHost.cs:241-245`), even with `executeProcesses`. |
| Secrets | Secret settings go to the DPAPI key store as `Plugin:<id>:<key>`. `GetApiKey`/`SetApiKey` need `accessApiKeys` and a listed name (`PluginHost.cs:113-114`). A plugin can still read the DPAPI store by other means in-process. Note `PluginHost.cs:135` reads `NULLWAVE_LASTFM_SECRET` from the environment for a built-in key name. |
| Fault isolation | `ProviderCaller` (8 s timeout, catch, log) is the intended boundary. Per `docs/PLUGIN-ROADMAP.md:35`, it was not used by callers at v0.6.5; step 1 of v0.6.6 routes calls through it. |
| Trust | User plugins need approval of the declared permissions, bound to a SHA-256 over all files (`PluginTrust.Fingerprint`). Changed files need re-approval. Bundled plugins are trusted by location. |
| Crash/hang | An init timeout (8 s) unloads the plugin. A throwing or hanging provider call is caught only through `ProviderCaller`. A process crash or infinite CPU loop in plugin code takes the app down. |

## 3. Manifest and API (as implemented)

### 3.1 `plugin.json` (`PluginManifest.cs`, `PluginDiscovery.cs`)

The manifest is a C# record, `PluginManifest(Id, Name, Author, Version, Description, Kinds, BuiltIn, Availability)`, deserialized with `PluginDiscovery.ManifestJsonOptions` (case-insensitive names, `JsonStringEnumConverter`, comments skipped). Record constructor parameters bind to JSON keys by name. Other keys are init properties.

```jsonc
{
  "id": "accuweather",                 // required
  "name": "AccuWeather",               // required
  "version": "1.0.0",                  // required
  "author": "NullWave Team",
  "description": "...",
  "kinds": ["Weather"],                // required, at least one; ProviderKind enum names
  "entryPoint": "Ns.Type, AssemblyName", // required, exactly "Type, Assembly"
  "apiVersion": "1.0",                 // optional; missing = 1.0
  "minHostVersion": "0.6.5",           // optional; major.minor.patch[-prerelease]
  "homepage": "https://...",
  "icon": "...",                       // declared, not validated
  "license": "MIT",                    // declared, not checked
  "enabledByDefault": false,           // default true
  "permissions": {
    "network": true,
    "allowedDomains": ["dataservice.accuweather.com"],
    "readLibrary": false,
    "writeLibrary": false,
    "executeProcesses": false,         // declared; RunProcessAsync always refused
    "accessApiKeys": false,
    "apiKeys": []                      // must not be null
  },
  "settings": [
    { "key": "apiKey", "kind": "Secret", "label": "API key",
      "description": "...", "default": null,
      "min": null, "max": null, "step": null, "options": [] }
  ]
}
```

Settings kinds: `PluginSettingKind { Bool, Number, Text, Url, Secret, Select }`. `Secret` values go to the key store (`PluginSettings.cs`).

Validation (`PluginDiscovery.ValidateManifest`):
- `Id`, `Name`, `Version`, `EntryPoint` required.
- `EntryPoint` must split on `,` into exactly two non-empty parts.
- At least one `Kind`.
- `Permissions` and `Permissions.ApiKeys` not null.
- `MinHostVersion`, if set, must be `int.int.int` with an optional `-prerelease` suffix.

Discovery checks, in order, per directory (`PluginDiscovery.cs`):
1. `plugin.json` exists and parses. Otherwise skipped with a log line.
2. Validation as above.
3. First root that declares an `Id` owns it (`seenIds`). User root is probed before bundled.
4. `AppVersionInfo.Satisfies(AppVersionInfo.Current, MinHostVersion)`, else skipped.
5. `ContractsInfo.IsCompatible(ApiVersion)`, else skipped.
6. Trust: `isTrusted(manifest, dir)`. Untrusted user plugins go to `NeedsApproval` and no code runs.
7. DLL `<dllName>.dll` exists and its full path stays under the plugin folder (boundary-aware prefix check).
8. Load in `PluginLoadContext`, find type, check `IPlugin`, `Activator.CreateInstance`.
9. If disabled, return with `PluginState.Disabled` and no init. Else `InitializeAsync` under the 8 s timeout.

### 3.2 Versioning

- `ContractsInfo.ApiVersion = "1.0"` (`ContractsInfo.cs`).
- `ContractsInfo.IsCompatible(apiVersion)`: missing or blank = compatible. Otherwise the major must equal the host's and the minor must be less than or equal to the host's. A plugin built for a newer minor is refused.
- `minHostVersion` is checked against `AppVersionInfo.Current` (the app version, not the contracts version).
- The roadmap plans to make `apiVersion` the Contracts version the plugin was built against and to add `icon` and `homepage` (`docs/PLUGIN-ROADMAP.md` section 2.1 table).
- **Gap:** no published compatibility matrix exists. The Contracts package is not on NuGet yet (`docs/PLUGIN-ROADMAP.md:142`).

### 3.3 `IPlugin` lifecycle (`IPlugin.cs`)

`string Id`, `Name`, `Description`, `PluginState State {get;set;}`, `bool IsEnabled {get;set;}`, `Task<bool> InitializeAsync(IPluginHost host, CancellationToken ct)`, `Task ShutdownAsync(CancellationToken ct)`. `false` from init keeps the plugin loaded in an inactive state (for example, no key yet).

### 3.4 `IPluginHost` surface (`IPluginHost.cs`, implemented in `PluginHost.cs`)

| Member | Behaviour as documented in code |
|---|---|
| `string HostVersion` | `AppVersionInfo.Current` |
| `PluginManifest Manifest` | the plugin's own manifest |
| `HttpClient Http` | requires `network`; only `allowedDomains` and their subdomains; http/https only; NullWave User-Agent; 15 s timeout; per-host circuit breaker; refusal throws `HttpRequestException` |
| `IPlaybackEvents Events` | `TrackStarted`, `TrackFinished`, `PlaybackPaused`, `PlaybackResumed` (`TrackInfo`) |
| `T? GetSetting<T>(string key)` | stored value, else manifest `default`, else `default(T)`; Secret read from key store |
| `bool SetSetting<T>(string key, T value)` | checked against declaration (range, options, URL scheme); refused returns `false` |
| `event Action<string>? SettingChanged` | raised after any change, including user edits |
| `string? GetApiKey(string keyName)` | needs `accessApiKeys` and the name in `apiKeys` (case-insensitive) |
| `void SetApiKey(string keyName, string? value)` | same rule; `null` deletes |
| `void Log(LogLevel level, string message, Exception? exception = null)` | `Debug`, `Info`, `Warning`, `Error` |
| `void ShowToast(string message, string type = "Info", int durationMs = 3000)` | toast |
| `Task<bool> ConfirmAsync(string title, string message)` | confirmation dialog |
| `void OpenUrl(string url)` | http/https only; others ignored |
| `IReadOnlyList<TrackSnapshot> GetLibraryTracks()` | needs `readLibrary`; empty without |
| `Task<string> DownloadToTempAsync(string url, CancellationToken ct)` | through `Http`; 100 MB cap; plugin deletes the file |
| `Task<ProcessResult> RunProcessAsync(string executable, string[] args, TimeSpan timeout, CancellationToken ct)` | always refused ("Permission denied") |

`Http` also has a handler-level check in `PluginHttpHandler.IsAllowed`: `Network` true, scheme http/https, and `host == domain` or `host.EndsWith("." + domain)`.

### 3.5 Provider kinds (`ProviderKind.cs`)

`Download, Metadata, Search, PlaylistImport, Radio, Mood, Weather, Scrobble, Lyrics, Discovery`. The enum is persisted by name: append, never rename (file comment). Provider interfaces in `ProviderInterfaces.cs` and `IRadioProvider.cs` include `IDownloadProvider`, `IMetadataProvider`, `IWeatherProvider`, `IScrobbleProvider`, `IMoodProvider`, all inheriting `IProvider` (`Descriptor`). Step 2 of the roadmap moves them to Contracts 1.0 with capability flags.

## 4. Isolation options (.NET)

| Option | What it can enforce | What it cannot enforce | Windows | Linux | Effort |
|---|---|---|---|---|---|
| A. In-process, trust-based (today) | Consent prompt, tamper hash, manifest rules, API-level gates (`GetApiKey`, `OpenUrl`, `Http` domains if the plugin uses `host.Http`) | Any arbitrary code: raw sockets, file reads, reflection into app internals, DPAPI, crashes | Works | Works (ALC is cross-platform) | Done |
| B. `AssemblyLoadContext` with restricted APIs | Assembly isolation, unload, version isolation | Nothing security-relevant. ALC is not a sandbox; the code runs with full trust and can reflect | Same as A | Same as A | Small |
| C. Roslyn analyzer (block forbidden APIs at build time) | Catches obvious misuse in the plugin's source during build (`System.Net.Sockets`, `System.IO` outside allowed paths, `Process`) | Compiled binaries from another source, reflection, P/Invoke, unsafe code. Only useful as a review and CI gate, not as the boundary | Same | Same | Medium |
| D. Separate process, JSON-RPC over stdio or named pipe (`NullWave.PluginHost` child per plugin) | Crash and hang isolation, memory isolation, the host API is the only channel, can be started with a restricted token or job object (Windows) or a seccomp/namespace (Linux) if added later | Process-level permissions are not a full sandbox by default. Child can still do anything the user can do unless OS controls are added | Works. Job objects limit memory and kill on exit; restricted token needs work | Works. cgroups/seccomp/namespaces need work | Large (roadmap says "big job; start with Radio") |
| E. WebAssembly host (Extism.Sdk or Wasmtime .NET) | Strong default isolation: no syscalls, no ambient network or FS unless the host grants imports (WASI or host functions). Memory-safe. Crash-safe | Plugins must compile to WASM. Host functions must be written by NullWave. Language support depends on PDK. Performance overhead | Works | Works | Large. Extism .NET PDK is marked experimental (see Sources) |

**Recommendation.** Keep option A for bundled plugins and for approved local plugins, with the consent prompt. Add D for third-party store plugins, starting with Radio as the roadmap says. It gives real crash isolation, and the host API becomes the only channel. Evaluate E later for pure data plugins (metadata, weather, lyrics), where the host grants only HTTP through host functions. Use C in the store CI as a review aid, not as a security control.

**Gap:** Wasmtime .NET was not researched, so no size or speed numbers are given here. Benchmarks are needed before choosing E.

## 5. Permissions model

The manifest already declares most of the permissions. Proposed list, mapped to what exists:

| Permission | Exists now | Enforced now | Proposed consent text |
|---|---|---|---|
| `network` + `allowedDomains` | yes | `host.Http` and downloads only | "Contacts: <domains>" |
| `readLibrary` | yes | `GetLibraryTracks` | "Reads your library (titles, artists, file paths)" |
| `writeLibrary` | yes | **Gap**: not verified | "Changes your library" |
| `accessApiKeys` + `apiKeys` | yes | `GetApiKey`/`SetApiKey` | "Uses your API key(s): <names>" |
| `executeProcesses` | yes | refused everywhere | "Runs programs on your computer" (out of scope until D) |
| `ui` (toast, confirm) | implicit | not gated | propose gating `ConfirmAsync`/`ShowToast` with a permission flag so store plugins cannot spam |
| `files` (read a chosen folder) | no | no | proposed; needs a file picker that returns a granted path only |
| `events` (playback) | implicit | not gated | propose a flag, shown as "Sees what you play" |

Consent prompt (already exists for user plugins, `PluginTrust.DescribePermissions`): show the publisher, version, the source repo and commit, the list above in plain words, and "Allow" / "Cancel". Store installs show a second prompt when a new version requests a permission that the approved version did not have. The approval is stored with the SHA-256 fingerprint, as today.

## 6. Store design (GitHub-based)

Modelled on the roadmap's step 6 (`docs/PLUGIN-ROADMAP.md:247-259`) and the implementation guide's section 6, with the signing decision set to Ed25519 (D2; see the Decision section above).

**Repo layout: `ZenQuantDev/NullWave-plugins`** (the roadmap's name, to be confirmed):

```
plugins/<id>.json          one manifest entry per plugin (PR-reviewed)
plugins.json               generated index the app fetches (CI output, signed)
plugins.json.sig           Ed25519 signature over plugins.json
schemas/entry.schema.json  JSON Schema for entries
.github/workflows/         validate.yml (PR checks), publish.yml (index + signing)
REVIEW.md                  review checklist (section 8)
```

**Entry fields** (one JSON per plugin):

```json
{
  "id": "lrclib-lyrics",
  "name": "LRCLIB Lyrics",
  "author": "example-author",
  "description": "Synced lyrics from LRCLIB",
  "kinds": ["Lyrics"],
  "version": "1.2.0",
  "apiVersion": "1.0",
  "minHostVersion": "0.6.6",
  "license": "MIT",
  "homepage": "https://...",
  "repoUrl": "https://github.com/author/nullwave-lrclib",
  "sourceCommit": "<40-char sha, pinned>",
  "downloadUrl": "https://github.com/.../releases/download/v1.2.0/plugin.zip",
  "sha256": "<hex of plugin.zip>",
  "signature": "<base64 Ed25519 over the zip SHA-256, from the store key>",
  "permissions": { "network": true, "allowedDomains": ["lrclib.net"], "readLibrary": false },
  "screenshots": ["https://raw.githubusercontent.com/..."],
  "icon": "https://..."
}
```

**Flow:**
1. Author opens a PR adding `plugins/<id>.json` with a pinned `sourceCommit`.
2. `validate.yml` runs the checks in section 8 on the PR.
3. A maintainer reviews the checklist and merges.
4. `publish.yml` checks out `sourceCommit` from the author's repo, builds, runs tests, zips the output (`plugin.zip` with `plugin.json` at the root), computes SHA-256, signs it with the store key from CI secrets, and writes `plugins.json` and the signature. The author does not upload binaries; the store builds them. This is the roadmap's "built from a pinned source commit" rule. Trade-off: the store must support every plugin's build, so keep the template simple.
5. The app fetches `plugins.json` (opt-in "check for plugins" on first visit, host added to `Helpers/NetworkHosts.cs` and `PRIVACY.md`), verifies the signature with the public key compiled into the app, shows the list, and installs by: download, SHA-256 match, signature verify, permission prompt, install, approve.
6. Updates: on startup, store plugins only, opt-in by default in the roadmap. A version that grows permissions needs a new approval.
7. Yank: maintainers remove or mark a version in `plugins.json` (signed). The app disables, not deletes, yanked installs and shows the reason.

**Comparison with other stores** (see Sources):

| Ecosystem | How it publishes | How it verifies | How it updates | Lesson for NullWave |
|---|---|---|---|---|
| VS Code Marketplace | Publisher account, `vsce` publish (PAT or, newer, Trusted Publishing from GitHub Actions) | Marketplace signs each VSIX at publish; VS Code checks at install by default. Verified-publisher badge has a higher bar | Publisher uploads new versions | Sign at publish, check at install. Use GitHub OIDC for CI publishing, not a long-lived token |
| Obsidian community plugins | Developer dashboard that connects GitHub and submits a repo (the older PR-against-JSON list is described as outdated) | Automated review of every version; failing version removed from search within 24 h; manual review aimed at popular and flagged plugins | Each release is re-scanned | Automated review on every version, not just the first |
| Jellyfin plugin repos | A JSON manifest at any URL that lists versions with `sourceUrl`, `checksum`, `targetAbi`; users add the manifest URL | Checksum field; the algorithm and install-time check are not confirmed in the sources | Server polls manifests | Same shape as our `plugins.json`. Repos can be self-hosted, which makes review optional for users |
| HACS (Home Assistant) | PR into the `hacs/default` repo lists the repo; only owner or major contributor may submit; custom repositories also allowed | Automated checks: manifest name, active repo, at least one release, README images, description, topics; GitHub Actions must pass | Releases from GitHub | The "custom repository" escape hatch is useful. Use the same automated checks |
| foobar2000 components | Author distributes components on the foobar2000 site/forum; no central review that the sources found | **Gap**: not researched | Manual | Not researched; do not cite |

## 7. Signing and integrity

- **SHA-256 pinning (must have).** The app already fingerprints user plugins (`PluginTrust.Fingerprint`, SHA-256 over relative path and bytes). For store installs, pin the zip SHA-256 from the signed index. The roadmap says the app refuses a tampered zip or signature (`docs/PLUGIN-ROADMAP.md:259`).
- **Store signature: Ed25519** (decision D2, [DECISIONS.md](DECISIONS.md)). Recorded in `docs/PLUGIN-IMPLEMENTATION-GUIDE.md:15`. The roadmap (`docs/PLUGIN-ROADMAP.md:131, 253`) also says Ed25519. The .NET library is not chosen yet. If .NET 10's built-in cryptography lacks Ed25519, use NSec or BouncyCastle (both MIT). See DECISIONS.md open question 1.
- **Authenticode (Windows).** Signing a VSIX for VS Code or Visual Studio uses a public-CA code-signing certificate (Microsoft Sign CLI, Azure Key Vault or local). Authenticode on DLLs is the Windows norm for executables, but it needs a certificate and an annual cost, and it does not help on Linux. Use it later for the NullWave app itself; for store plugins, the store's own Ed25519 signature is simpler.
- **Sigstore / cosign (keyless).** Documented path: `cosign sign-blob --bundle` in GitHub Actions with the GitHub OIDC identity, verified with `cosign verify-blob` against the certificate identity and issuer (Sigstore CI quickstart). Keyless signing is the recommended mode in the Sigstore docs. This gives a public transparency log and no key to rotate. Cost: the verifier needs the Sigstore trust root and a cosign-compatible verifier in the app. **Gap:** current cosign release and the .NET verification story were not confirmed. Sigstore fits the signed-release use case, not the app's own offline check.
- **Minisign.** **Gap:** not researched. Ed25519 is now the chosen scheme (D2), so minisign would be only a format choice. The open item is the .NET library (NSec or BouncyCastle, or the built-in API if it supports Ed25519). See DECISIONS.md open question 1. Minisign would add a dependency, so it is not the default.
- **Key rotation (proposed).** Store public keys as a list in the app, each with a `keyId` and a validity date. `plugins.json` names the `keyId`. Rotation: publish the new key in a release of the app first, then sign with it, then retire the old key after the last app version that trusts it has aged out. Keep the signing key in an offline or HSM-backed place if possible; CI holds only a signing-only key in a protected environment with required reviewers. Revocation: a signed "revoked keyIds" list in the index, checked on each fetch.
- **Threat notes.** A signed index does not make a plugin safe: the signature proves that the store built it, not that the code is benign. The review and CI checks (section 8) and the permission prompt do that job. A compromised author repo changes the build only through a new PR to `plugins/<id>.json`, which is reviewed.

## 8. Review and CI checks

**Automated (GitHub Actions, `validate.yml` on PR):**
1. JSON Schema validation of the entry; `id` unique; `minHostVersion` and `apiVersion` in range.
2. Clone `repoUrl` at `sourceCommit`; the commit must be reachable from the default branch or a tag (pinning check).
3. Build with `dotnet build -c Release` on the pinned commit; run `dotnet test` if a test project exists.
4. Run `PluginDiscovery` validation on the built `plugin.json` (use the existing `PluginManifestTests` logic as a library call, not a copy).
5. Permission diff: compare the built manifest's `permissions` and `settings` with the previous released version. Any added permission marks the PR "needs human review".
6. Licence scan: check the plugin's `LICENSE` and every NuGet package's licence (for example `dotnet list package --include-transitive` plus a licence list). Reject unknown or copyleft-incompatible licences as a policy choice. The repo's own AGPL concern (`docs/P2P-RESEARCH.md:100`) is an example.
7. Static analysis: Roslyn analyzers for forbidden APIs (raw `System.Net.Sockets`, `Process.Start`, `System.Reflection` into `NullWave.*`, `DllImport`). A hit does not block by itself; it requires a justification in the PR.
8. Malware scan options: VirusTotal API on the zip (needs a key; keep out of the repo), or Microsoft Defender scan on the runner (`MpCmdRun`), recorded as a status. Both are optional; neither proves safety.
9. Size and time limits: zip under a fixed cap (for example 20 MB); build under a time limit.
10. Hash and signature: `sha256` of the produced zip is written by CI only; the index is signed only in `publish.yml` after merge.

**Human checklist (`REVIEW.md`):**
- Plugin does what its description says; no hidden network calls outside `allowedDomains`.
- Permissions match what the code uses; nothing declared that is unused, nothing used that is undeclared.
- No obfuscated code, no minified-only sources, no binaries committed in the source repo.
- Secrets handled through `Secret` settings, not hard-coded.
- Licence compatible; attribution present.
- Author identity: a real repo with history, a contact.
- Updates: changelog present; permission growth explained.

## 9. Contributor docs to write

1. `docs/plugins/quick-start.md`: build a plugin from the template in 15 minutes (csproj, `plugin.json`, one provider, one test).
2. `docs/plugins/manifest.md`: every `plugin.json` field from section 3.1, with validation rules and examples.
3. `docs/plugins/permissions.md`: the table in section 5, the consent text, and what is and is not enforced today (write the honest "not enforced" list).
4. `docs/plugins/host-api.md`: every `IPluginHost` member from section 3.4, with the exact limits (15 s, 100 MB, 8 s init).
5. `docs/plugins/providers.md`: each `ProviderKind` with its interface and a sample.
6. `docs/plugins/versioning.md`: `apiVersion` rules (same major, minor not newer), `minHostVersion`, how to bump.
7. `docs/plugins/store-submission.md`: PR steps, pinned commit rule, what CI checks, expected review time (no SLA; say so).
8. `docs/plugins/review-rules.md`: the human checklist in section 8, public so authors can pass it first time.
9. `docs/plugins/security.md`: the trust model (section 2), how to report a vulnerable plugin, and the yank policy.
10. Template repo `ZenQuantDev/nullwave-plugin-template` (or `dotnet new nullwave-plugin`, per the roadmap): csproj referencing `NullWave.Plugins.Contracts`, `plugin.json`, a sample provider, a test using a fake `IPluginHost`. The roadmap also proposes `NullWave.Plugins.Testing` (fake host, manifest validator); that is not built yet.

## 10. Open questions

1. Is an in-process store for v0.6.6 acceptable, given that store plugins would run with full trust? Or should store plugins be limited to Radio providers in D (child process) first?
2. Does `writeLibrary` get enforced anywhere? Not verified.
3. Are direct socket and file calls from plugin code blocked by anything? Not verified; assumed not.
4. Which repo name is final: `ZenQuantDev/NullWave-plugins` (roadmap) or another?
5. Ed25519 or ECDSA P-256? Decided: Ed25519 (D2). Library: BouncyCastle.Cryptography (DECISIONS.md open question 1).
6. Does the Linux build have a key store? DPAPI is Windows-only (`KeyStoreService.cs:501`). The Linux path was not checked.
7. Who holds the store signing key, and how is rotation run? Needs a decision and an owner.
8. Obsidian-style automated review on every version: is there budget for a malware scanner API?
9. Jellyfin checksum algorithm: not confirmed by sources (see section 6).
10. Wasmtime .NET and Extism performance and size: not measured.
11. foobar2000 component distribution: not researched.
12. Should `SECURITY.md` (referenced by the roadmap) be updated with the trust model in section 2? Not read for this note.

## 11. Sources

Repo files (read):
- `plugins/NullWave.Plugins.Contracts/PluginManifest.cs`, `IPluginHost.cs`, `IPlugin.cs`, `ContractsInfo.cs`, `PluginSettings.cs`, `ProviderKind.cs`, `IProvider.cs`, `ProviderInterfaces.cs`, `IPlaybackEvents.cs`, `LogLevel.cs`
- `plugins/NullWave.Plugins.AccuWeather/plugin.json`
- `Services/Plugins/PluginDiscovery.cs`, `PluginTrust.cs`, `PluginHost.cs`, `PluginHttpHandler.cs`, `PluginManager.cs`, `ProviderRegistry.cs`, `ProviderCaller.cs`
- `Helpers/Paths/NullWavePaths.cs`, `Services/Security/KeyStoreService.cs`
- `docs/PLUGIN-ROADMAP.md`, `docs/PLUGIN-IMPLEMENTATION-GUIDE.md`, `docs/MASTER-GUIDE.md`, `docs/P2P-RESEARCH.md`, `ROADMAP.md`

External (search results; pages were not all opened, so treat details as indicative):
- Obsidian, submission and review: https://docs.obsidian.md/Plugins/Releasing/Submit+your+plugin ; https://docs.obsidian.md/community-directory/faq
- Jellyfin plugin manifests: https://jellyfin.org/docs/general/server/plugins/index.html ; https://jellyfin.org/posts/plugin-updates
- HACS default repositories: https://hacs.xyz/docs/publish/start ; https://hacs.xyz/docs/publish/include ; https://experimental.hacs.xyz/docs/publish/include
- VS Code Marketplace signing and publishing: https://code.visualstudio.com/docs/configure/extensions/extension-runtime-security ; https://developer.microsoft.com/blog/security-and-trust-in-visual-studio-marketplace/ ; https://developer.microsoft.com/blog/trusted-publishing-visual-studio-marketplace/ ; https://learn.microsoft.com/visualstudio/extensibility/signing-vsix-packages
- Extism .NET SDK: https://github.com/extism/dotnet-sdk ; https://extism.github.io/dotnet-sdk/index.html
- Sigstore keyless CI signing: https://docs.sigstore.dev/quickstart/quickstart-ci/ ; https://github.blog/security/supply-chain-security/why-were-excited-about-the-sigstore-general-availability/
- Nuclear (comparison target): https://github.com/nukeop/nuclear (linked from `docs/PLUGIN-ROADMAP.md`)

Not researched (gaps): foobar2000 components, Wasmtime .NET, minisign, Roslyn analyzer guidance, VirusTotal and Defender scan terms, current cosign release, Jellyfin checksum algorithm.
