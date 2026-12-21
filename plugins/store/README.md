# Store plugins

Plugins here are **not** bundled with NullWave. They are packed, signed by the maintainer and listed in
[NullWave-plugins](https://github.com/ZenQuantDev/NullWave-plugins). The app installs them from that signed list
(only `Radio` plugins with network access, for now; see `PluginStore`).

| Plugin | What it does | Network |
|---|---|---|
| `NullWave.Store.SomaFm` | SomaFM stations from the public channel list, no key | `api.somafm.com` (channel list), stream hosts played by the app |
| `NullWave.Store.LautFm` | laut.fm user stations (mostly German): search, top by listeners (at most 20 detail requests, 10-minute cache), no key | `api.laut.fm`, stream hosts played by the app |

## Release steps (maintainer)

1. `pwsh plugins/store/Pack-StorePlugin.ps1 -Project plugins/store/NullWave.Store.SomaFm` builds and writes
   `artifacts/store/somafm-1.0.0.zip` and prints its SHA-256.
2. On the maintainer PC: `dotnet run --project tools/NullWave.StoreSign -- sign-package artifacts/store/somafm-1.0.0.zip --key-file "$HOME\nullwave-store.key"`
   prints the `sha256` and `signature` lines.
3. In NullWave-plugins: create a release `somafm-1.0.0` and upload the zip.
4. Open a pull request there adding the entry (fields in `docs/INDEX-FORMAT.md`; `sourceCommit` = the NullWave commit
   you packed from), then run `sign-index plugins.json --key-file ...` and commit `plugins.json.sig` in the same pull request.
5. The `verify` job then runs strict on `main` (index signature, entry signature, downloads the zip and compares the hash).

`StoreChainTests` also runs two plugins in one signed list, an update (1.0.0 to 1.0.1, no downgrade, no package swapping) and packages the app must refuse (API keys, running programs, non-radio kind, id mismatch).

The test `SomaFmStorePluginTests.Package_signs_verifies_and_installs_through_the_store` runs this whole chain with a
throwaway key on every build.
