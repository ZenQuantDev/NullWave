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
`radio:dead` and never deleted; a directory that times out or errors is skipped, not counted as dead. Auto-repair is a persisted preference.

## Linux: keys or the pairing identity are not kept between runs

NullWave stores its master key in the desktop keyring through `secret-tool` (package `libsecret-tools` or `libsecret`).
Check it with `secret-tool lookup application dev.nullwave.keystore purpose availability-probe`: it must print nothing and
exit 1 (not found); an error text means no keyring is running. Without one, keys stay in memory for the session and the
log says "No OS secret store". Since 2026-12-11 the check no longer uses `--version` (which `secret-tool` does not have).

## "Saved keys can't be read"

The keys were saved through the system key store (Linux: GNOME Keyring or KWallet) and it is not reachable now. The
file `keys.enc` is left as it is. Unlock or start the keyring and restart NullWave.

## A short cut when Mono is switched during a track

VLC restarts its audio output to change the mode (about half a second, twice). Tracks that start with Mono already on
have no cut.

## Linux: the AppImage does not start, or "audio engine unavailable"

- `dlopen(): error loading libfuse.so.2`: AppImages need FUSE 2. Fedora: `sudo dnf install fuse-libs`; Ubuntu 22.04+:
  `sudo apt install libfuse2`. Without it, run `./NullWave-*.AppImage --appimage-extract-and-run`.
- "Audio engine unavailable ... Install VLC": install the ordinary VLC library (`sudo dnf install vlc-libs`,
  `sudo apt install libvlc5 vlc-plugin-base`). No symlinks are needed since v0.6.6; NullWave looks for `libvlc.so.5` in
  `/usr/lib64`, `/usr/lib/x86_64-linux-gnu` and similar folders. The start-up log line `[STARTUP] VLC` shows the version found.

## Linux: sound plays on the wrong output device

Choose the device in Settings, Audio, Output. Before v0.6.6 a saved device was forgotten after a restart (VLC drops a
device set before the first track); that is fixed. If PipeWire still sends VLC streams to a device you removed or
renamed, play something once on the output you want; the system remembers the last target per application.

## Linux: yt-dlp is "not found" although the command exists

Run `yt-dlp --version` in a terminal. A leftover launcher in `~/.local/bin` whose Python module was removed fails with
`ModuleNotFoundError`, and NullWave then reports it as missing. `python3 -m pip install --user yt-dlp` repairs it.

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
