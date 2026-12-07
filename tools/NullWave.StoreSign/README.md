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
(add `plugins.json -text` to the index repository's `.gitattributes`). See `docs/PLUGIN-STORE.md`.
