# NullWave.StoreSign

Maintainer tool for the plugin store. Not shipped with the app. The private key is read from `--key-file` or the
`NULLWAVE_STORE_KEY` environment variable, never from the command line.

```powershell
# once: create the key outside any git repository; the command prints the public key
dotnet run --project tools/NullWave.StoreSign -- keygen --out "$HOME\nullwave-store.key"

# per plugin version: prints the "sha256" and "signature" lines for its entry in plugins.json
dotnet run --project tools/NullWave.StoreSign -- sign-package plugin.zip --key-file "$HOME\nullwave-store.key"

# after every edit of plugins.json: writes plugins.json.sig
dotnet run --project tools/NullWave.StoreSign -- sign-index plugins.json --key-file "$HOME\nullwave-store.key"
```

The signature covers the exact bytes of `plugins.json`: do not reformat it or change its line endings afterwards
(add `plugins.json -text` to the index repository's `.gitattributes`). See `docs/PLUGINS.md`.

## verify-index (no private key needed)

```powershell
# structure, index signature, entry signatures; add --download to fetch every package and compare its sha256
dotnet run --project tools/NullWave.StoreSign -- verify-index plugins.json --download
# pull requests carry unsigned entries: allow them (and a missing plugins.json.sig)
dotnet run --project tools/NullWave.StoreSign -- verify-index plugins.json --allow-pending
```

It uses the public key compiled into the app (`--public-key` overrides it, for tests). The rules mirror `PluginStore`;
`StoreVerifyTests` fails if the id pattern or size limits drift apart. The plugin index repository runs it in CI
(the JavaScript `scripts/validate.mjs` there is only a fast first gate).
