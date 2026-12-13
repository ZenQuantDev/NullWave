# Writing a NullWave plugin

Plugin API **1.1**. This guide describes what the app does today. Design notes and history are in
[PLUGIN-ROADMAP.md](PLUGIN-ROADMAP.md) and [PLUGIN-IMPLEMENTATION-GUIDE.md](PLUGIN-IMPLEMENTATION-GUIDE.md).

> A plugin runs inside NullWave with its full rights. The permissions in `plugin.json` are shown to the user
> and limit the `host` services; they are not a sandbox.

## 1. A working example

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

Then in NullWave: **Settings → Integrations → Install from folder…**, pick `out/`, read the permission
prompt and allow it. The plugin's row appears under Integrations and it runs straight away. After a change,
install it again (or edit the files in the plugins folder and press **Reload** on the row).
Another source of the same kind stays in use until you pick yours under **Settings → General → Provider routing**.

## 2. Where plugins live

**Install from zip…** takes the same files zipped, with or without the folder around them. A plugin that is not
loaded is listed under Integrations with the reason.

User plugins: `<data folder>/plugins/<folder>/plugin.json`. **Open plugins folder** in Settings opens it.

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

## 3. plugin.json

| Field | Required | Meaning |
|---|---|---|
| `id` | yes | Unique, a valid folder name, no `:`, not a built-in plugin's id. Equal to `IPlugin.Id` and `Descriptor.Id`. |
| `name`, `version` | yes | Shown to the user. |
| `author`, `description` | no | Fill them in: shown to the user and searched. |
| `kinds` | yes | At least one of `Download`, `Metadata`, `Search`, `PlaylistImport`, `Radio`, `Mood`, `Weather`, `Scrobble`, `Lyrics`, `Discovery`. |
| `entryPoint` | yes | `Namespace.Type, AssemblyName`; the file must be `AssemblyName.dll` in the plugin folder. |
| `apiVersion` | no | `1.0` or `1.1`; missing means 1.0. Use `1.1` for lyrics. A newer one is refused. |
| `minHostVersion` | no | Oldest NullWave version, as `major.minor.patch`. |
| `enabledByDefault` | no | `false` makes the plugin start switched off. |
| `permissions` | no | See below. |
| `settings` | no | See below. |

`permissions`: `network` with `allowedDomains` (a domain includes its sub-domains), `readLibrary`,
`accessApiKeys` with `apiKeys` (the names you may read and write), `writeLibrary`, `executeProcesses`.
The last two are shown in the prompt, but no `host` call uses them yet.

`settings`: each has `key`, `kind` (`Bool`, `Number`, `Text`, `Url`, `Secret`, `Select`) and `label`;
optionally `description`, `default`, `min`/`max`/`step` (numbers) and `options` (select).
**`default` is always a string**: `"5"`, not `5`. `Secret` values go to the encrypted key store.
Lists must not be `null`.

## 4. What to implement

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
| `IDownloadProvider` | Downloading from an address. |

`PlaylistImport`, `Search` and `Discovery` have no interface yet.

The exact methods are in
[plugins/NullWave.Plugins.Contracts](../plugins/NullWave.Plugins.Contracts).

## 5. The host

`InitializeAsync` receives an `IPluginHost`:

- `Http`: the only network way that follows your `allowedDomains`, redirects included. Times out after 15 s.
- `GetSetting<T>`, `SetSetting<T>`, `SettingChanged`.
- `GetApiKey`, `SetApiKey`: need `accessApiKeys` and the name in `apiKeys`. The keys are your plugin's own: you
  cannot read the user's Last.fm or other keys, or another plugin's, by using their names.
- `GetLibraryTracks()`: a read-only copy; needs `readLibrary`.
- `Events`: `TrackStarted`, `TrackFinished`, `PlaybackPaused`, `PlaybackResumed`. Raised off the UI thread.
- `DownloadToTempAsync` (100 MB limit), `ShowToast`, `ConfirmAsync`, `OpenUrl`, `Log`, `HostVersion`.
- `RunProcessAsync`: always refused.

## 6. Rules for a well-behaved plugin

- Plugins start at the same time: do not rely on another plugin being ready.
- Return from `InitializeAsync` quickly (the app gives up after 8 seconds). Return `false` and set `State`
  to `Unavailable` when a key or service is missing; the row then asks the user to set it up.
- It runs again when the user changes one of your settings or switches you on or off, so do not subscribe to
  events twice.
- Pass the `CancellationToken` on.
- Do not log keys, tokens or addresses that contain them.
- Do not ship `NullWave.Plugins.Contracts.dll`.

## 7. Updating and removing

Installing a newer version starts it at once and marks the old folder; it is deleted at the next start. **Uninstall**
on the row stops the plugin at once, marks its folder the same way and deletes your plugin's stored keys and secret
settings. Updating keeps them. Other settings are kept.

## 8. The plugin store

Not open yet: the app has no store address or signing key. The package format and signing tool are in
[PLUGIN-STORE.md](PLUGIN-STORE.md). Store installs are limited to radio plugins that ask for network access
only, and run in a separate process without events, pop-ups, API keys or secret settings.

## Start from the template

`dotnet new install templates/nullwave-plugin`, then `dotnet new nullwave-plugin -n MyCoolPlugin`. You get a plugin project (manifest, a sample lyrics provider) and a test project that runs against `NullWave.Plugins.Testing` (a fake host with in-memory settings, recorded logs and toasts, scripted HTTP). Change `id` in `plugin.json` to your own before sharing the plugin.
