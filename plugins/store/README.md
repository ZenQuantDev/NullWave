# Store plugins

Plugins here are **not** bundled with NullWave. They are packed, signed by the maintainer and listed in
[NullWave-plugins](https://github.com/ZenQuantDev/NullWave-plugins). The app installs them from that signed list
(every kind except `Download` and `Search`, with network access only; see `PluginStore`).

The plugins in `plugins/NullWave.Plugins.*` ship with NullWave up to 0.7.2; in 0.7.3 they leave it and come from the store. From 0.7.1 they can also be in the store: a newer signed version there replaces the bundled copy. Pack them with the same script.

| Plugin | What it does | Network |
|---|---|---|
| `NullWave.Store.SomaFm` | SomaFM stations from the public channel list, no key | `api.somafm.com` (channel list), stream hosts played by the app |
| `NullWave.Store.LautFm` | laut.fm user stations (mostly German): search, top by listeners (at most 20 detail requests, 10-minute cache), no key | `api.laut.fm`, stream hosts played by the app |

## Release steps (maintainer)

Run in the NullWave folder. `<list>` is `plugins.json` in a clone of NullWave-plugins.
**State (01-Jan-2027):** steps 1 to 3 are done for 17 packages. Steps 4 to 6 wait until 0.7.1 is public. Do not repeat step 1.

1. `pwsh plugins/store/Pack-StorePlugin.ps1 -Project plugins/store/NullWave.Store.SomaFm` writes
   `artifacts/store/somafm-1.0.0.zip` and prints its SHA-256. Pack once: packing again changes the hash.
2. In `<list>`: add the entry (fields in `docs/INDEX-FORMAT.md` there) with that `sha256`, `"signature": "TBD"` right after it, the `allowedDomains` from its `plugin.json`, and
   `sourceCommit` = the pushed NullWave commit you packed from. Raise the top-level `serial` by one (the first list has 1).
3. On the maintainer PC: `pwsh plugins/store/Sign-StoreList.ps1 -List <list> -KeyFile <path of your key>`.
   It signs every `TBD` entry and the list, then checks the result. If anything is wrong it stops and leaves the list as it was.
4. In NullWave-plugins: create a release `somafm-1.0.0` and upload the zip that was signed. Do this before step 5, or the app offers a download that does not exist.
   Many at once: `Get-ChildItem artifacts/store/*.zip | ForEach-Object { gh release create $_.BaseName $_.FullName --repo ZenQuantDev/NullWave-plugins --title $_.BaseName --notes "Plugin for NullWave" }`.
5. Open a pull request there with `plugins.json` and `plugins.json.sig`, and merge it. The `verify` job then runs strict on
   `main` (list signature, entry signatures, downloads the zips and compares the hashes).
6. Run the Website workflow with "publish": the Plugins page reads the list only when the site is built.

`StoreChainTests` also runs two plugins in one signed list, an update (1.0.0 to 1.0.1, no downgrade, no package swapping) and packages the app must refuse (API keys, running programs, a kind that is not supported, id mismatch).

The test `SomaFmStorePluginTests.Package_signs_verifies_and_installs_through_the_store` runs this whole chain with a
throwaway key on every build.
