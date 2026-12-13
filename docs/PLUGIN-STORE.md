# Plugin store (Phase 6, decision D2)

**State: the store does not work yet.** The app has the verification, installation and isolation code, but no store
key, no index repository, no download code and no browse/install UI. The public key in
`Services/Plugins/Store/StoreSignature.cs` is a placeholder, so every index and package is refused with
"The plugin store is not configured yet." The app makes no network request for the store.

## Index format

`plugins.json` (at most 1 MB) with `plugins.json.sig` next to it. The `.sig` file is the base64 Ed25519 signature
over the exact bytes of `plugins.json`.

```json
{
  "formatVersion": 1,
  "plugins": [
    {
      "id": "example-radio",
      "name": "Example Radio",
      "author": "someone",
      "version": "1.0.0",
      "description": "One line",
      "kinds": ["Radio"],
      "downloadUrl": "https://github.com/owner/repo/releases/download/v1.0.0/plugin.zip",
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

The first nine fields are required; the rest are optional.

## Package rules

A zip with `plugin.json` at its root, the entry-point DLL and its dependencies (not
`NullWave.Plugins.Contracts.dll`).

- At most 20 MB zipped, 50 MB unpacked, 500 entries.
- No absolute paths, `..`, `:`, names ending in a dot or space, or files starting with `.nullwave`.
- `id`: `a-z 0-9 . _ -`, at most 64 characters. `id` and `version` equal in `plugin.json` and the index.
- Kind: Radio only. Permissions: `network` and `allowedDomains` only.
- `apiVersion` and `minHostVersion` must fit the running app.
- An id used by a bundled or hand-installed plugin is refused. An older version than the installed one is refused.

## How an installed store plugin runs

The installer writes a `.nullwave-store` file into `<data>/plugins/<id>`. Discovery then starts
`NullWave --plugin-host <folder>` (a hidden mode of the app, so there is no second executable to publish) and talks
to it with one JSON object per line over stdin/stdout, at most 1 MB per message. A call that gets no answer in 8 s,
a bad or over-long message, or a crash ends the child; the next call starts a new one. Removing the marker changes
the folder's fingerprint, so the plugin needs approval again.

**Confinement depends on the system.** On Windows 10 and 11 the child runs in an AppContainer inside a Job Object: no network (NullWave makes its web requests for it), no files except the app folder and the plugin's own folder (so no key store, library or other plugins), no other processes, 1 GiB memory cap, and it ends with NullWave. NullWave checks once per run that this works; if it cannot (for example the .NET install is not readable to an AppContainer), plugins run in the Job Object only and the log says so. On Linux and macOS the child is an ordinary process with the user's rights: it can read files and open sockets; this is not a sandbox there yet. Plan and measurements: [research/13](research/13-plugin-sandbox.md). To let the child read, NullWave adds read rights for "ALL APPLICATION PACKAGES" to its own folder (where Windows has not already) and for the plugin's AppContainer to the plugin's folder.
`host.Http` in the child is made by NullWave itself: the child sends the request over the pipe, and the app applies `allowedDomains` (every redirect step), the circuit breaker and the user's proxy setting, password included, which the plugin never sees. Bodies are limited to 512 KB each way. `allowedDomains` limits only `host.Http`: the child can still open its own sockets until the AppContainer stage. What the child gets: crash, hang and memory isolation, no `NULLWAVE_*`
environment variables, no library, keys, toasts or dialogs, and only `http`/`https` stream and logo URLs are
accepted from it.

## What the maintainer must do before the store works

1. Create the key, outside any git repository, and back it up offline:
   `dotnet run --project tools/NullWave.StoreSign -- keygen --out <path>\nullwave-store.key`
2. Put the printed **public** key in `StoreSignature.PublicKey`. Never commit the private key.
3. Create the index repository (proposed: `ZenQuantDev/NullWave-plugins`) with `plugins.json`, `plugins.json.sig`
   and `.gitattributes` containing `plugins.json -text`.
4. For each plugin version, build from the pinned commit, zip it, then
   `... -- sign-package plugin.zip --key-file <key>` and copy the two printed lines into its entry.
5. After every index edit: `... -- sign-index plugins.json --key-file <key>`.
6. Still to be written in the app: fetching the index and packages (opt-in; add the hosts to
   `Helpers/NetworkHosts.cs` and `PRIVACY.md`), the browse/install/update/uninstall UI that calls
   `PluginStore.ReadIndex`, `InstallAsync` (consent via `PluginInstallFlow.AskAsync`, then `PluginTrust.Approve`)
   and `Uninstall`.

## Not covered

Index rollback or replay protection, key rotation or revocation, yanking, update checks, and non-radio kinds.
