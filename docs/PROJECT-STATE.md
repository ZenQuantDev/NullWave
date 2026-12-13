# NullWave Project State

- Updated: 13-Dec-2026 (plugin confinement, keymap editor, per-site download limit; before that: Linux packaging and Fedora follow-up; see [LINUX-HANDOFF.md](LINUX-HANDOFF.md))
- Branch: dev/v0.6.6, Fedora audio work merged in; CI green on both systems at `5587808`
- Local build/test: 1544/1544 green on Fedora; summary of that work: [FEDORA-SUMMARY.md](FEDORA-SUMMARY.md)

## Where v0.6.6 stands

Maintainer, 11-Dec: v0.6.6 builds everything planned in the docs, R3-R14 included. The features listed under
"Held back" are built in v0.6.6 and released in v0.7.0. Where older documents give a feature a v0.7 target, this
replaces it.

| State | Item |
| --- | --- |
| ✅ | Plugin steps 1-5 and 3b (12 bundled providers, host API, lyrics, load and reload without a restart) |
| ✅ | Wallpaper W1-W8 (album art, accent from music, recent images, high contrast, auto, readability, looks) |
| ✅ | Audio: equal-power crossfade, 10-band equalizer, ReplayGain, output device, mono |
| ✅ | Keyboard, gamepad, media keys, proxy, pairing, streaks, queue and details redesign, lyrics panel |
| ✅ | Audit fixes (scrobble backlog, export names, audio file types, audiobook crossfade, finished songs not counted as skips) |
| ✅ | 10-Dec style fixes: Russian headers, queue alignment, wallpaper card, tooltips, missing art, lengths of imported tracks |
| ✅ | 10-Dec review fixes: a locked image no longer breaks look export, look import lists only what it applies, Reset appearance turns off accent-from-music and weather scenes |
| 🟡 | Hand tests: Appearance and audio boxes ticked; the Audit, 10-Dec and 11-Dec lists are still unticked (Fedora passed many, see its table). Open: see below |
| ✅ | Thread error on cover change/reset, title clean-up and file sync; ListenBrainz load failure |
| ✅ | Plugin install, update, uninstall, loading and approval-prompt fixes; [authoring guide](PLUGIN-AUTHORING-GUIDE.md) |
| 📋 | Plugin steps 6, 7, and playlist import and discovery interfaces (table in [PLUGIN-ROADMAP.md](PLUGIN-ROADMAP.md) §4) |
| 🟡 | Loudness scanner built (dev mode only: Settings > Audio > Level loud tracks; ffmpeg ebur128, lowers loud tracks, never raises; gain rides on the equalizer preamp; not yet heard). Near-gapless: not built, no part of it could be checked without listening |

## Hand tests still open (docs/V0.6.6-MANUAL-TESTS.md)

Most of the list was run on Fedora on 12-Dec (results under "Fedora agent run" in that file). Still open:

- Needs hands: queue drag handle, tooltip corners, `.m4b` and other files dropped from a file manager
- Needs Windows: high contrast
- Not run: pairing (three items), offline scrobbling, playlist import with prevent-duplicates off, a slow artist photo source
- To decide: "export to folder" has no menu item; there is no Download button for a track (only the retry on a failed download)

## Held back until v0.7.0

Shown in dev mode only (`DevMode.ShowV07Features`); settings saved by a dev build have no effect otherwise.

- Lyrics: the player button, the panel and the LRCLIB plugin row.
- Audio: equalizer, ReplayGain, output device and mono (Settings → Audio).

The plugin store has no tab yet, so there is nothing to hide for it.

## Next actions

1. Run the open hand tests with a fresh build.
2. Build the rest of the plans, in this order (small and unblocked first):
   - saved smart searches built 12-Dec in the search-box menu (no sidebar change). The M3U substring fallback was already removed on 11-Dec (`186796a`)
   - playlist-import and discovery interfaces, plugin template and testing package
   - per-site download limits (R14) built 13-Dec (Settings > Downloads, default 5 = off; back-off already existed). Built 12-Dec: duplicate review window, streak reminder, pause waiting downloads (Settings > Downloads)
   - notifications: streak reminder built (in-app only, 12-Dec); badge toasts built (12-Dec)
   - Ctrl+K palette built 12-Dec (R6; if keymap.json still gives Ctrl+K to FocusSearch, that wins and the palette uses Ctrl+Shift+P); keymap editor (R5) built 13-Dec as a plain list (no VIA-style keyboard picture; other apps' global hotkeys are not checked)
   - wallpaper W10 (focal point) and W11 (folder slideshow) built 13-Dec; W14 (playlist cover, off by default) built 13-Dec; W9 (scenes as JSON data, docs/SCENES.md), W12 (slow scene motion) and W13 (music-reactive scenes via an ffmpeg loudness envelope) built 13-Dec, both options off by default, not on Minimal effects; live acrylic panels not built; then track editor (R3: cut, split and join built 13-Dec; chapters for mixes, a waveform picker and in-place file organising still to do)
   - playlist share and LAN sync, then phone sync (R8)
   - needs the maintainer first: plugin store (index, key, NuGet), image catalog, internet sync (R7),
     translations (R12), logo (R13), macOS, code signing, website
3. Smaller open points:
   - plugin sandboxing: Windows Job Object, HTTP through the app and AppContainer built 12-Dec; Linux, macOS and the rest planned: [research/13](research/13-plugin-sandbox.md)
   - ideas from other players (crossfeed, cover-flow, Deep Dive, mini-player, local API): [research/12](research/12-reference-players-blueprint.md), not planned for 0.6.6
   - UI stalls, measured 11-Dec on the maintainer's PC (dev builds log every stall over 150 ms): about 0.3-0.5 s at
     first paint and 0.5 s at the first Settings open. None while plugins load; the old 2 s freeze did not reproduce
   - headless UI tests are order-dependent: on Ubuntu CI one failed with a thread-ownership error and passed on rerun
   - decided to leave as is (12-Dec): a written `keymap.json` keeps its own shortcut list (it cannot tell an old default from a key the
     user removed; delete the file to get new defaults such as `Ctrl+K`); plugins are registered when all have started (the slowest,
     about 1 s, delays providers; fixing it needs registering from several threads); track links `nullwave://.../track/...` can be copied
     only with the off-by-default sharing switch, and opening one shows a "not supported" message
   - MusicBrainz: a 503 without `Retry-After` still pauses lookups for 15 minutes (not checked whether it sends one)
   - unverified *store* installs (D13): decide together with the store. Folder and zip installs already leave the
     choice to the user, behind the permission warning
   - the two `Release` runs for the v0.6.5 tag failed on 6-Dec (that tag did not compile); since 12-Dec `release.yml` first runs the tests and checks that the tag matches the project version, but that job has not run on a real tag yet
   - keep the CI smoke step non-blocking until it has passed a few times
4. Release checks: gamepad on a real pad, Fedora run, pairing between two PCs, clean-machine install,
   `release.yml` smoke run, upstream SDL licence texts, release name.

## Known issues

Security, left open on purpose (11-Dec audit):

- An authenticated geo proxy password is on the yt-dlp command line (yt-dlp has no variable for it). Fix when
  needed: pass the options on stdin with `--config-locations -`.
- Plugins that ship with NullWave and ones you install from a folder run inside the app with its rights. Store plugins run in a separate process, confined on Windows (no network of its own, no files outside their folder, no child processes); on Linux and macOS they only have the separate process. See [research/13](research/13-plugin-sandbox.md).

Fixed on 11-Dec (smoke run: 78 steps, 0 failures, no binding warnings):

- Last.fm lookups pause after 5 refusals in a row and log the reason. Scrobbling is left alone.
- A download that succeeds without leaving a file is tried once more. The cause was not found: the same video
  downloaded fine later.
- Trailing emoji are removed from titles.
- "Nothing selected" binding warnings, and the Retry button warning on download rows (the button itself was not
  pressed: no test produces a failed row).

Still open:

- **The Last.fm API key is refused: "Pro Required - the owner of this API key must have an active Pro subscription".**
  Lookups now fall back to the next free source. Still to decide: keep Last.fm as a choice or remove it.
- "Song - Artist (Lyrics)" uploads are unswapped only when the library already has another song by that artist.
  Tracks imported earlier are not rewritten.
- One wallpaper test (`Prune_wallpaper_cache_keeps_only_the_active_wallpaper`) failed once in five runs, then passed 20 in a
  row. Cause unknown; it uses the shared art cache folder.
- MusicBrainz answered 503 on every launch late on 11-Dec, even with a 4-track library; cause not found (perhaps
  this connection was limited after many launches). While paused (15 minutes) its details and covers fail. Try again
  from a cold start. Signing in would not help: MusicBrainz documents no higher limit for signed-in reads.
- `SpaceKeyTests` and `PluginManagerInitializationTests` (a 300 ms limit) each failed once in a few full runs on
  11-Dec and passed on rerun.
- With 10,000 tracks start-up stays at about 2 s and paging under 0.2 s. Scrolling was not measured.

## Known deferred items

- A plugin that blocks inside a search or lookup (not at start) can still hold the window: `ProviderCaller` calls
  it directly. The timeout only works once the plugin's method has returned its task.
- Sidebar section customization
- True two-layer filter crossfade
- MotionScale preference
- Stagger/follow-through/peak-end delight layer
- (Ctrl+K palette and notifications: see "Next actions" 2)

## Ideas for later (written down 2026-12-11, not started)

- **Real app icon in place of the sidebar placeholder**, with variants that follow the look (dark, light, Oxeye Daisy and so on).
  One change to the mark: 5 to 9 translucent wave lines behind it, running from the bottom left corner to the top right.
  The number of lines depends on the look.
- **Artist biography without Last.fm Pro**: a Wikipedia source matched through MusicBrainz, so a namesake is not shown.
- **Pairing without copy and paste on desktops**: find devices on the local network, then compare the 6-digit code.
  Needs a protocol change (the invite's secret token is what protects the code today). The QR code only helps a phone,
  and there is no phone app.

## Done on 11-Dec, evening

- Artist panel: all sources asked at once, filled in as they answer; an incomplete answer (and "no photo") is remembered
  for 10 minutes, a complete one for the session.
- The player's "Downloading" bar and the state behind it (`IsDownloading`, `DownloadProgress`, `StatusText`) are removed,
  with eight unused status texts.
- Pairing over Tailscale and other VPNs (100.64.0.0/10): an invite carries up to four addresses, tried in turn
  (4 s each, the last one 15 s). The code is only sent after the pinned handshake. The host logs why it refused a
  connection when no invite is open.
- Tag backfill: tracks no source knew wait a week (`enrich-tried.json`); a manual run asks again.
- nvidia-smi with several GPUs reads the first line; a failed M3U import or radio lookup shows a message; a second click on
  Download for a running download says so.
- New tests: 30 s floor for a 1 s `Retry-After`, Auto effects tier after a manual choice, artist merge and partial answers,
  nvidia-smi parsing, VPN address range, wrong-key address skipped, caches, backfill pause.
- Reviews (ponytail-review, ponytail-audit): no bug that must be fixed. Not read: the audio engine (the Fedora session
  edits it), the database layer, KeyStore, yt-dlp argument building and most views.
- Linux, debugged on Fedora (merged; details in [FEDORA-DEBUG-LOG.md](FEDORA-DEBUG-LOG.md)): the equalizer level, the equalizer/Mono dropouts, Mono itself, the Secret Service check, the radio "dead on timeout" mix-up, repeated tag reads and the GPU name are fixed and tested.

## Done on 12-Dec

- Fedora work merged (see [FEDORA-SUMMARY.md](FEDORA-SUMMARY.md)); `release.yml` gets a `verify` job (tests, tag = project version) before any build.
- Docs: finished records (overnight log, UI fixes list, 6-Dec tracker, Fedora brief) moved to `docs/archive/`.

## Open after 2026-12-11 evening

> The Linux items below are explained in [LINUX-HANDOFF.md](LINUX-HANDOFF.md) (what changed, what it means for Windows, the checklist). The output-device fix and the shutdown-signal handler are pushed (`41dad9c`) but untried on Windows.

- Still open on Linux: a live Mono switch still cuts about 0.55 s twice. Checked on Fedora since: radio streams (local and KEXP; leaving them takes about 30 ms, so the slow stop was not reproduced), downloads (a YouTube clip downloaded and played), ReplayGain (Track mode plays about 5 dB quieter for a -6 dB tag), output device (a saved device was ignored until the fix above), a pure X11 session (Xvfb in an Ubuntu container, renders correctly). The app used to ignore SIGTERM/SIGHUP/SIGINT (it died at once, unsaved settings lost); that is fixed. This also explains the one vanished instance in the old log. Drag and drop onto the window is unverified: in a pure X11 session (Xvfb + openbox, Ubuntu container) a GTK test target receives a dragged file, but no drag event reaches NullWave's handlers; try it by hand from the file manager. Not tested: the tray icon (the app has none), pairing with the Windows PC, a non-dev build, sound quality by ear.
- Linux packaging (AppImage): `build-release.ps1 -Rid linux-x64` and `-Rid linux-arm64` run end to end on Fedora 45 (PowerShell 7.7 from the tarball, `vpk` 1.2.161); the checksums verify. Fixed: `libvlc.so.5` is found without symlinks (`LinuxLibVlcResolver`), the AppImage has a real icon and menu category (`packaging/linux/`), and the start-up log shows the libvlc version. Checked: the x64 AppImage starts and plays on Fedora with no symlinks and on Ubuntu 24.04 (container, only `libvlc5`); the Velopack self-update (0.6.6 to a scratch 0.6.7, replaced the AppImage and relaunched) works. Not tested: running the arm64 build (no qemu or ARM machine here), the update through the real GitHub feed, and the GitHub workflow itself.
- Opening Profile or Settings the first time takes 0.3 to 0.5 s in a dev build (XAML load and JIT); the second open takes about 0.1 s and Linux release builds are ReadyToRun, so this is not a bug.
- "Roses" stays at 0:00 after an import: not reproduced, no log of it. Needs a fresh log from a failing import.
- Check the album-art background width (it stops short of the right edge); the maintainer has not said if that is intended.
- Pairing is not tested between two real machines yet: LAN first, then Tailscale.
- Artist biography without Last.fm Pro and the app icon: see "Ideas for later". The release gate has not run on a real tag yet.
