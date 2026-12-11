# Troubleshooting

## A file won't play / shows a lock badge

Encrypted (EFS) or locked audio files show a **lock badge with a clear reason**, and playback
**refuses unreadable local files up front** — one toast, no auto-next cascade. Crossfade no longer
consumes a queued track whose file is unreadable. In the logs this surfaces as
`[FileBrowser] Tag read failed for <path>` with `System.UnauthorizedAccessException: Access to the
path '…' is denied` (common on secondary drives, phone-mounts, and network paths with non-ASCII
names). The fix is permissions/decryption on the file itself, not a NullWave setting.

## A radio station went silent

Imported Radio Browser stations self-heal: on failure the current URL is re-resolved from the
station's `radiobrowser:<uuid>` tag and playback retries, click-free. Use **Maintenance → repair
radio streams** to preview and fix all stations in bulk. Stations gone from the directory are tagged
`radio:dead` and never deleted. Auto-repair is a persisted preference.

## Local `.webm` / `.mka` don't play in a release build

Release builds prune bundled LibVLC to an **audio-only plugin set**, so Matroska/WebM containers
aren't demuxed there. The dev build (`dotnet run`) keeps the full plugin set and plays them. This is
a deliberate release trade-off (smaller installer), documented in the README.

## A provider/mood feature is missing

A missing API key marks that provider inactive (see `SOURCES.md`); it does not break the library.
OpenWeather specifically: no key → no weather-based mood hints, everything else unaffected.

## No tags or artist info, log says "Lookups paused"

Last.fm refused the API key 5 times in a row. The log line carries Last.fm's own reason (a wrong or suspended key,
or "Pro Required"). Fix the key in Settings and save it again, or pick another metadata source.

## Getting logs / a support bundle

**Settings → DevTools** exports a support bundle (preferences + recent logs). Run with `--dev` (or
`NULLWAVE_DEV=1`) to enable dev overlays and the full log detail.

### About redaction — read this before trusting "paths are redacted"

Crash reports, copied diagnostics, clipboard diagnostics, and exported support-bundle
`prefs.json` are run through `DiagnosticsRedactor`. Redaction covers Windows absolute paths,
UNC paths, Unix home paths, Windows bare paths, and likely secret/path fields in preferences
JSON.

If preferences JSON redaction fails, the original `prefs.json` is withheld rather than copied
into the support bundle.

On-disk local Serilog logs may still contain raw paths. The redaction guarantee applies to
exported/copied diagnostics, not to every log already stored locally.

Before sharing a bundle, verify it in **Settings → DevTools**:

1. Export a support bundle.
2. Inspect `prefs.json` and the included logs for usernames, absolute paths, UNC paths, and secrets.
3. Withhold the bundle if prefs redaction fails or unexpected sensitive values remain.

```powershell
Select-String -Path Helpers\Diagnostics\DiagnosticsRedactor.cs -Pattern 'Regex|Replace|Users|home|Redact' |
  Select-Object LineNumber, Line
```

Sources: `Helpers/Diagnostics/DiagnosticsRedactor.cs`, Settings → DevTools support-bundle export,
and local Serilog configuration.
