# BadgeIssuer

Offline tool that signs a NullWave badge for one install.

```
# key from a file (base64 PKCS#8 or PEM)
dotnet run --project tools/BadgeIssuer -- --key-file /secure/badge-key.pem \
  --keyid zenquant-2026-10 --badge founder \
  --key-hash <64 hex> --fingerprint NW-XXXX-XXXX-XXXX --issuer ZenQuant [--days 365]

# or from the environment
NULLWAVE_BADGE_KEY=<base64 PKCS#8> dotnet run --project tools/BadgeIssuer -- --keyid ... --key-hash ... --issuer ...
```

- `--key <value>` is refused: a key on the command line is visible to other users in the process list
  and stays in shell history.
- `--key-hash` is the recipient's full SHA-256 public key hash. The recipient gets it from
  Profile > Account > copy Install ID (the copied text has the Install ID and the key hash).
- New badges are bound to the key hash (canonical form `v3|...`). Badges issued before this change are
  bound to the 48-bit `NW-` fingerprint (`v2|...`); the app still accepts them so nobody loses a badge,
  but that binding is legacy and is no longer issued.
