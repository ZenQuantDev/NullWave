# Project state, decisions and open questions

> Merged from separate files on 14-Dec-2026. Contents:

- [NullWave Project State](#nullwave-project-state)
- [Status analysis, 14-Dec-2026 (branch dev/v0.6.6)](#status-analysis-14-dec-2026-branch-devv066)
- [Handoff: NullWave v0.6.6 (branch dev/v0.6.6)](#handoff-nullwave-v066-branch-devv066)
- [Maintainer answers (2026-12-07)](#maintainer-answers-2026-12-07)
- [Research decisions and implementation order](#research-decisions-and-implementation-order)
- [NullWave Master Guide (living document)](#nullwave-master-guide-living-document)

---

## NullWave Project State

- Updated: 13-Dec-2026 (plugin confinement, keymap editor, per-site download limit; before that: Linux packaging and Fedora follow-up; see [linux  fedora handoff for the windows session](LINUX.md#linux--fedora-handoff-for-the-windows-session))
- Branch: dev/v0.6.6, Fedora audio work merged in; CI green on both systems at `5587808`
- Local build/test: 1544/1544 green on Fedora; summary of that work: [fedora work the whole picture](LINUX.md#fedora-work-the-whole-picture)

### Where v0.6.6 stands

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
| ✅ | Plugin install, update, uninstall, loading and approval-prompt fixes; [authoring guide](PLUGINS.md#writing-a-nullwave-plugin) |
| 📋 | Plugin steps 6, 7, and playlist import and discovery interfaces (table in [plugin system nullwave vs nuclear and the v066 plan](PLUGINS.md#plugin-system-nullwave-vs-nuclear-and-the-v066-plan) §4) |
| 🟡 | Loudness scanner built (dev mode only: Settings > Audio > Level loud tracks; ffmpeg ebur128, lowers loud tracks, never raises; gain rides on the equalizer preamp; not yet heard). Near-gapless: not built, no part of it could be checked without listening |

### Hand tests still open (docs/V0.6.6-MANUAL-TESTS.md)

Most of the list was run on Fedora on 12-Dec (results under "Fedora agent run" in that file). Still open:

- Needs hands: queue drag handle, tooltip corners, `.m4b` and other files dropped from a file manager
- Needs Windows: high contrast
- Not run: pairing (three items), offline scrobbling, playlist import with prevent-duplicates off, a slow artist photo source
- To decide: "export to folder" has no menu item; there is no Download button for a track (only the retry on a failed download)

### Held back until v0.7.0

Shown in dev mode only (`DevMode.ShowV07Features`); settings saved by a dev build have no effect otherwise.

- Lyrics: the player button, the panel and the LRCLIB plugin row.
- Audio: equalizer, ReplayGain, output device and mono (Settings → Audio).

The plugin store has no tab yet, so there is nothing to hide for it.

### Next actions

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
   - plugin sandboxing: Windows Job Object, HTTP through the app and AppContainer built 12-Dec; Linux, macOS and the rest planned: [research/13](RESEARCH.md#13-plugin-sandboxing-analysis-and-plan-12-dec-2026)
   - ideas from other players (crossfeed, cover-flow, Deep Dive, mini-player, local API): [research/12](RESEARCH.md#12-ideas-from-other-open-source-players-12-dec-2026), not planned for 0.6.6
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

### Known issues

Security, left open on purpose (11-Dec audit):

- An authenticated geo proxy password is on the yt-dlp command line (yt-dlp has no variable for it). Fix when
  needed: pass the options on stdin with `--config-locations -`.
- Plugins that ship with NullWave and ones you install from a folder run inside the app with its rights. Store plugins run in a separate process, confined on Windows (no network of its own, no files outside their folder, no child processes); on Linux and macOS they only have the separate process. See [research/13](RESEARCH.md#13-plugin-sandboxing-analysis-and-plan-12-dec-2026).

Fixed on 11-Dec (smoke run: 78 steps, 0 failures, no binding warnings):

- Last.fm lookups pause after 5 refusals in a row and log the reason. Scrobbling is left alone.
- A download that succeeds without leaving a file is tried once more. The cause was not found: the same video
  downloaded fine later.
- Trailing emoji are removed from titles.
- "Nothing selected" binding warnings, and the Retry button warning on download rows (the button itself was not
  pressed: no test produces a failed row).

Still open:

- **Last.fm needs a Pro key.** Since 1 Dec 2026 Last.fm refuses an API key from an account without Last.fm Pro ("Pro Required"). Decision (14-Dec): Last.fm stays as an optional plugin, off by default, and is never the default source. MusicBrainz is the default metadata source, with Deezer and Wikipedia as free fallbacks. The Last.fm texts say a Pro key is needed.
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

### Known deferred items

- A plugin that blocks inside a search or lookup (not at start) can still hold the window: `ProviderCaller` calls
  it directly. The timeout only works once the plugin's method has returned its task.
- Sidebar section customization
- True two-layer filter crossfade
- MotionScale preference
- Stagger/follow-through/peak-end delight layer
- (Ctrl+K palette and notifications: see "Next actions" 2)

### Ideas for later (written down 2026-12-11, not started)

- **Real app icon in place of the sidebar placeholder**, with variants that follow the look (dark, light, Oxeye Daisy and so on).
  One change to the mark: 5 to 9 translucent wave lines behind it, running from the bottom left corner to the top right.
  The number of lines depends on the look.
- **Artist biography without Last.fm Pro**: a Wikipedia source matched through MusicBrainz, so a namesake is not shown.
- **Pairing without copy and paste on desktops**: find devices on the local network, then compare the 6-digit code.
  Needs a protocol change (the invite's secret token is what protects the code today). The QR code only helps a phone,
  and there is no phone app.

### Open after 2026-12-11 evening

> The Linux items below are explained in [linux  fedora handoff for the windows session](LINUX.md#linux--fedora-handoff-for-the-windows-session) (what changed, what it means for Windows, the checklist). The output-device fix and the shutdown-signal handler are pushed (`41dad9c`) but untried on Windows.

- Still open on Linux: a live Mono switch still cuts about 0.55 s twice. Checked on Fedora since: radio streams (local and KEXP; leaving them takes about 30 ms, so the slow stop was not reproduced), downloads (a YouTube clip downloaded and played), ReplayGain (Track mode plays about 5 dB quieter for a -6 dB tag), output device (a saved device was ignored until the fix above), a pure X11 session (Xvfb in an Ubuntu container, renders correctly). The app used to ignore SIGTERM/SIGHUP/SIGINT (it died at once, unsaved settings lost); that is fixed. This also explains the one vanished instance in the old log. Drag and drop onto the window is unverified: in a pure X11 session (Xvfb + openbox, Ubuntu container) a GTK test target receives a dragged file, but no drag event reaches NullWave's handlers; try it by hand from the file manager. Not tested: the tray icon (the app has none), pairing with the Windows PC, a non-dev build, sound quality by ear.
- Linux packaging (AppImage): `build-release.ps1 -Rid linux-x64` and `-Rid linux-arm64` run end to end on Fedora 45 (PowerShell 7.7 from the tarball, `vpk` 1.2.161); the checksums verify. Fixed: `libvlc.so.5` is found without symlinks (`LinuxLibVlcResolver`), the AppImage has a real icon and menu category (`packaging/linux/`), and the start-up log shows the libvlc version. Checked: the x64 AppImage starts and plays on Fedora with no symlinks and on Ubuntu 24.04 (container, only `libvlc5`); the Velopack self-update (0.6.6 to a scratch 0.6.7, replaced the AppImage and relaunched) works. Not tested: running the arm64 build (no qemu or ARM machine here), the update through the real GitHub feed, and the GitHub workflow itself.
- Opening Profile or Settings the first time takes 0.3 to 0.5 s in a dev build (XAML load and JIT); the second open takes about 0.1 s and Linux release builds are ReadyToRun, so this is not a bug.
- "Roses" stays at 0:00 after an import: not reproduced, no log of it. Needs a fresh log from a failing import.
- Check the album-art background width (it stops short of the right edge); the maintainer has not said if that is intended.
- Pairing is not tested between two real machines yet: LAN first, then Tailscale.
- Artist biography without Last.fm Pro and the app icon: see "Ideas for later". The release gate has not run on a real tag yet.

---

## Status analysis, 14-Dec-2026 (branch dev/v0.6.6)

Read from: PROJECT-STATE, OPEN-QUESTIONS, ROADMAP, PLUGIN-ROADMAP, V0.6.6-MANUAL-TESTS, CHANGELOG, HANDOFF, git status, builds and tests.
Nothing here is committed. Untracked on purpose, like HANDOFF.md.

### 1. Facts

- Branch is level with origin (0 commits ahead). Everything since `6c4ef52` is **uncommitted: 169 paths** (101 modified, 68 new), ~2900 lines added, 700 removed.
- Release build and test build: no warnings. 1780 tests pass.
- Manual tests file: 239 lines, 32 ticked, about 45 open items (grouped in section 3).
- CHANGELOG 0.6.6 draft is current for the built features.

### 2. What is done (built, tested by unit tests)

| Area | Items |
| --- | --- |
| Library safety | Source passport (MP3 checked live; M4A/Opus/FLAC tested with ffmpeg files), file check, rebuild from files, health score, inbox folder, yt-dlp rollback |
| Cleaning | Guest artist kept as second artist, collabs, native-name aliases, CJK/other-language garbage words, preview-before-apply for Force Clean; library is the source of truth for file tags (swap bug fixed), passport/rename race fixed |
| Downloads | SponsorBlock, thumbnail format/size, per-site limit, pause queue, chapter split question, taskbar progress, thumbnail buttons |
| Plugins | API 1.2 (playlist import, discovery), Job Object + AppContainer confinement, zip/folder install, testing package, template |
| UI | Command palette, keymap editor, saved searches, duplicate review window, track editor (cut/split/join), Appearance and Downloads split into cards |
| Wallpaper | W1-W14 except live acrylic |
| Audio | Crossfade, EQ, ReplayGain, device, mono, near-gapless, loudness scanner (dev only) |

### 3. What is not verified (needs hands, a real machine or a real tag)

- Thumbnail buttons on a light taskbar: **found a bug today** (see 5).
- Cleanup preview dialog with real titles (layout, scrolling); new cleaning on the real library.
- Chapter split on a real mix; yt-dlp rollback on the WinGet copy.
- Open manual tests: queue drag handle, tooltip corners, `.m4b` drop, high contrast, offline scrobbling, playlist import with prevent-duplicates off, pairing (LAN, Tailscale, refused guest), slow artist photo source, plugin confinement checks (Task Manager, proxy, AppContainer log line), per-site limit, plugin API 1.2 with a test plugin, playlist cover wallpaper, scenes, share-as-file, new card layouts, palette/shortcut/Integrations/Equalizer/Add Track/sidebar/track details visuals.
- Release gates: clean-machine install, `release.yml` dispatch (never run on a real tag), SDL licence text comparison, gamepad on a real pad.
- Linux: tray, drag and drop from a file manager, arm64 run, update through the real feed.

### 4. What is left to build (from PROJECT-STATE, ROADMAP, PLUGIN-ROADMAP)

Small, unblocked:
- Wallpaper: live acrylic panels.
- Track editor leftovers: chapters for mixes, waveform picker, in-place organising.
- Playlist share and LAN sync, then phone sync (R8).
- Notifications beyond in-app (ROADMAP Phase 25), tiered factory reset (Phase 26).
- Sidebar section customization (the one `TODO(customize-sidebar)` in the code), MotionScale polish, stagger/peak-end delight.
- Unverified plugin install for all users with warning (D13/38).
- Localised "- Topic" suffixes (I left them out: could not confirm the strings).
- Artist biography without Last.fm Pro is done (Wikipedia); app icon variants not started.
- Files Browser v2 (Phase 32), Subsonic server, Discord presence, TV mode, portable mode: v0.7.0 ideas.

Needs the maintainer first: plugin store (index, signing key, NuGet), image catalog, internet sync, translations (Weblate/Crowdin), logo, macOS, code signing, website.

### 5. Leftovers and problems found today

1. **Bug, fixed:** `ThumbnailButtons.cs:127` read the registry path without backslashes, so the light-theme check always failed and icons stayed the dark-taskbar version. Fixed; no test covers it (registry read).
2. Handoff listed two test warnings (`ArtistInfoMergeTests.cs:67`, `PluginFixTests.cs:195`): builds show none now, so they are gone or already fixed.
3. 4. Known flaky tests (rerun passes): wallpaper cache prune, `SpaceKeyTests`, `PluginManagerInitializationTests`, headless UI order dependence.
5. Security notes left open: geo-proxy password on the yt-dlp command line; bundled and folder plugins run inside the app.
6. Process risk: 169 uncommitted paths in one tree. A bad checkout or disk problem loses a week of work.
7. Line endings: working copy CRLF, repo LF; git warns on ~60 files. Harmless but noisy (a `.gitattributes` would silence it).

### 6. Recommendation

1. Commit first, by topic (rules: one commit per topic, no AI trailer). Suggested order: cleaning/multilingual + preview, tag-sync fixes, library health/passport/inbox, thumbnail buttons + SponsorBlock, downloads (site limit, pause), plugins (API 1.2, confinement), UI (palette, keymap, duplicates, track editor, cards), wallpaper, audio, docs.
2. Then finish leftovers: item 5.1 test-by-hand, open decisions in 5.3, `.gitattributes`, the open manual tests you can do in one sitting.
3. Then features, in this order: track editor chapters/waveform, notifications, unverified plugin install, sidebar customization. Hold store, translations, logo, signing for when you decide them.
4. Before any release: manual tests, `release.yml` dispatch on the branch, then the tag.

---

## Handoff: NullWave v0.6.6 (branch dev/v0.6.6)

Notes for the next session.
Written 2026-12-12 after `efc63d1`.

### Start here

- Branch `dev/v0.6.6`, HEAD `efc63d1`, **everything is committed and pushed**. Working tree clean except this file.
- CI was green on Windows and Ubuntu at `5587808`; `efc63d1` only changes docs (not checked).
- `dotnet test tests/NullWave.Tests`: 1544 passed (12-Dec, after merging Fedora's work).
- Fedora session: **finished**. Its work is merged. Before starting, run `git fetch` and `git status -sb`; if it pushed
  again, merge `origin/dev/v0.6.6` first (plain `git merge`, then build and test).
- Read, in this order: [PROJECT-STATE.md](#nullwave-project-state) (status, open items), [linux  fedora handoff for the windows session](LINUX.md#linux--fedora-handoff-for-the-windows-session)
  (what Fedora changed and what to check on Windows), [v066 manual tests still to run](TESTING.md#v066-manual-tests-still-to-run) (hand tests).
  The doc index is [README.md](README.md). Finished records are in `docs/archive/`.

### What was done in the last sessions (details in PROJECT-STATE.md and CHANGELOG.md)

- Artist panel: all sources asked at once, filled in as they answer; expiring caches.
- Pairing over Tailscale / VPN (100.64.0.0/10), invites with up to 4 addresses.
- Tag backfill remembers tracks no source knew for a week; Downloading bar removed; error toasts for M3U import,
  radio lookup, repeated Download click; nvidia-smi parser.
- Equalizer preamp slider stops at +8 dB (it was dead above that); Mono works together with the equalizer.
- Fedora: libvlc finder, output device kept, clean shutdown on SIGTERM, Mono start cuts, crossfade freeze, queue replay,
  AppImage packaging (merged).
- `release.yml`: new `verify` job (tests + tag must equal `<Version>` in `NullWave.csproj`) before any build. **Not yet run on a real tag.**
- Docs cleaned: finished records moved to `docs/archive/`.

### Decided, do not redo

- `keymap.json` keeps its own list (cannot tell an old default from a removed key); delete the file to get new defaults.
- Plugin registration waits for the slowest plugin (~1 s); left as is.
- Track links `nullwave://.../track/...`: sharing is off by default and opening a link shows "not supported"; left as is.
- Last.fm key needs Pro: decided 14-Dec, it stays optional and off by default; MusicBrainz is the default.

### Next, in order

1. Hand tests on Windows with a fresh build: [v066 manual tests still to run](TESTING.md#v066-manual-tests-still-to-run) (open: queue drag handle, tooltip
   corners, `.m4b` drop, high contrast; add: pairing LAN then Tailscale, artist panel with one slow source).
2. Check Fedora's shared changes on Windows (LINUX-HANDOFF.md sections 0 and 4): Mono two tracks in a row, crossfade then Next,
   queue double-click, output device, Appearance at the smallest width.
3. Pairing on two real machines: LAN first, then Tailscale.
4. Ask the user: album-art background stops short of the right edge (screenshot NullWave_Ehjgi4AnYj), intended?
5. "Roses" at 0:00 after import: needs a fresh log from a failing import.
6. Small leftovers: xUnit1031 warning in `ArtistInfoMergeTests.cs:67` (blocking `.Result`), unassigned field warning in
   `PluginFixTests.cs:195`; `EnsureMono` runs a task per position event; `LocalTagCache` may be stale on FAT's 2 s timestamps.
7. Plans (PROJECT-STATE "Next actions" 2): M3U fallback, discovery interfaces, duplicate resolver, notifications, Ctrl+K palette,
   keymap editor, wallpaper W9-W14, track editor... Items needing the user first: plugin store, translations, logo, macOS, signing.
8. Before a release: run the manual tests, a `release.yml` dispatch on the branch, then the tag (the gate checks the version).

### Standing rules from the user

- Do not commit or push until the user says so. Push through the gh login, never Git Credential Manager (it hangs):
  `git -c credential.helper= -c "credential.helper=!gh auth git-credential" push origin dev/v0.6.6`.
- Commit messages: **no Co-Authored-By or other AI lines**. Recently the user asked for "one commit" each time; otherwise one commit per topic.
- Never open `.env` or touch API keys. Never touch `~/NullWaveDev` or real data.
- Do not change the look of the main window. Only Profile, Settings and Help get redesigned.
- Every layout must adapt to the window size: columns when wide, one column when narrow (`AutoFitPanel`).
- After each task: build, then `dotnet test tests/NullWave.Tests`.
- Before building, make sure no `NullWave.exe` of the user's is running, and never kill it. If it is running, build with
  `-p:OutDir=<repo>\tests\NullWave.Tests\bin\Alt\net10.0\` and delete that folder afterwards.
- Keep changes minimal, reuse existing helpers, prefer free providers that need no key. Say plainly what was not checked.
- Many repo files use CRLF line endings: keep them when editing from scripts.

### Handy facts

- Headless UI tests have no UI loop: `Dispatcher.UIThread.InvokeAsync` never completes in a plain test; call the logic directly.
- Tests are serial (`[Collection("Database")]`).
- Screenshots: run the app with `--dev --home <scratch folder>` and drive it through the dev pipe (`docs/DEV-CONTROL.md`):
  `navigate` with `settingsTab` (General, Appearance, Audio, Downloads, Integrations, ApiKeys, SmartFeatures, Maintenance,
  Updates, About, Help, DevTools); wait about 0.5 s after switching tabs; check maximized and normal size.
- Responsive layout piece: `Views/Controls/AutoFitPanel.cs` (masonry columns, `MinColumnWidth`, `GroupSections`; tests in `AutoFitPanelTests.cs`).
- Design canvases (claude.ai): Pass 1 https://claude.ai/artifact/2y9qmUjpcZLr6NidcJMDWC, Pass 2 https://claude.ai/artifact/Dyf4W967mJXAM1zoaFHa8N,
  Pass 3 https://claude.ai/artifact/FaXrNmm4GsjRxRMEqT62Sz, About https://claude.ai/artifact/FjoipgMs1KSYDWtVEfeuxr.

---

## Maintainer answers (2026-12-07)

The 52 questions from 2026-12-07 with the maintainer's answers, condensed, plus what follows from each.
**Status:** ✅ settled, nothing to do · 🔧 small task · 🔬 needs research before work · ❓ still open.
New decisions are also in [research/DECISIONS.md](#research-decisions-and-implementation-order) (D9 onward); new work is in [../ROADMAP.md](../ROADMAP.md).

### A. Release and process
| # | Question | Answer | Status / follow-up |
|---|----------|--------|--------------------|
| 1 | One commit or split | Always split by topic, so it is clear what changed where. | ✅ Rule for all future commits. Done for the v0.6.6 work (10 commits, local). |
| 2 | Release split | Everything is v0.6.6. There will be no v0.6.7; the next release is v0.7.0. | ✅ Version is 0.6.6. |
| 3 | PR or direct merge | PR probably better; does not matter much. | ✅ PR. |
| 4 | Licence | Started as MIT without much thought; later edits do not fit MIT. Research and fix. | 🔬 Done: [nullwave licence review 2026 12 07](RESEARCH.md#nullwave-licence-review-2026-12-07). ✅ Plain MIT, name and use notes in DISCLAIMER.md. |

### B. Sources and library
| # | Question | Answer | Status / follow-up |
|---|----------|--------|--------------------|
| 5 | Source ranking | 1 YouTube. 2 SoundCloud (good, but some artists, e.g. Kanye, are region-blocked). Archive.org for audiobooks and songs not found elsewhere. Local files are core: NullWave turns online songs into local files and sorts them every way possible, "a local Spotify with more functions". Others exist so users have the choice. | ✅ Priority order for testing and fixes: YouTube > local files > SoundCloud > Archive.org > rest. |
| 6 | YouTube mix (`list=RD…`) | Today imports the first 50 (code: `DownloadService.cs:828-847`, `--playlist-end 50`). Wants it expanded: ask the user how many. | 🔬 How many entries yt-dlp can actually return for a mix (it may be finite per request), then a count picker in the existing mix dialog (default 50). ✅ Built. |
| 7 | Long mixes (Mixcloud) | Splitting long tracks into parts is a wanted feature; also a **track editor** (crop, merge, more). | 🔬 Discuss later; v0.7.0 candidate. |
| 8 | Audiobooks | Resume position and speed already work. Wants the same split-by-chapter feature. | 🔬 Same feature as 7. |
| 9 | Download vs stream | Pasting any YouTube link (single, playlist, mix) auto-detects and auto-downloads. | ✅ No change. |
| 10 | Audio format/quality | Format and bitrate options already exist. Missing: **thumbnail options**: format (today always WebP) and resolution; default = current behaviour. | 🔧 Thumbnail format + resolution settings. |
| 11 | Duplicates from two sources | Both are kept today and marked with their sources. Wants an interactive window to choose which stays; keeping both only makes sense if they differ. | 🔬 Duplicate resolver: how to detect, what to compare (duration, bitrate, source, tags). |
| 12 | Library size | About 5k tracks seems fine; not confirmed. | ✅ Measured 11-Dec: start about 2 s, pages under 0.2 s at 10k; scrolling not measured. |
| 13 | Files view Enter | Files view does only "half" of what it should; there is a listen-without-import mode. Maintainer will test. | ❓ Waiting for the maintainer's test. Files v2 needs a plan (ROADMAP Phase 32). |

### C. Settings UI
| # | Question | Answer | Status / follow-up |
|---|----------|--------|--------------------|
| 14 | General tab / Keyboard | General tab is fine. Keyboard: a visual keyboard like the VIA configurator, showing what each key does, in its **own window**, plus a **conflict checker** against NullWave's own shortcuts *and* other apps' shortcuts (like PowerToys). | 🔬 Visual keymap editor + conflict checker. Note: Windows only reveals other apps' *global* hotkeys (by failing to register them); in-app shortcuts of other apps cannot be read. |
| 15 | Settings search | Not a settings-only box. Planned: one **unified search** for everything: library tracks, settings (with inline toggles/options), online search with quick import. | 🔬 Same feature as 20; v0.7.0. Reference: PowerToys Run / Command Palette (screenshot provided). |
| 16 | Reset per tab | No. One master reset is better. | ✅ Exists: "Reset preferences" (`SettingsViewModel.ApiKeys.cs:157`). Full tiered reset is ROADMAP Phase 26. |

### D. Keyboard
| # | Question | Answer | Status / follow-up |
|---|----------|--------|--------------------|
| 17 | Space on a list item | Space must **always** play/pause. | ✅ Done. |
| 18 | Media keys | Did not understand. Explained: the play/pause/next keys on keyboards and headsets, and the Windows media flyout (song, cover, buttons) / Linux MPRIS. | ✅ Decided v0.6.6 (DECISIONS D16): OS media controls on by default, SMTC on Windows, MPRIS on Linux (`Services/System/MediaControlsService.cs`). Linux not run yet. |
| 19 | Global hotkeys | No. | ✅ |
| 20 | Command palette (Ctrl+K) | Yes, needs research; an important v0.7.0 feature. | 🔬 Merged with 15. |
| 21 | Key labels | Text with an arrow, e.g. "← Left". | ✅ Done |

### E. Network
| # | Question | Answer | Status / follow-up |
|---|----------|--------|--------------------|
| 22 | Own proxy/VPN | None, no experience. Asks for a recommendation. | ✅ Recommendation: keep the built Phase 2 setting (default "System" = old behaviour); no further proxy work unless users ask. |
| 23 | Download speed | Not a problem. The slowdown is the anti-bot waiting time sites require; pasting several playlists already queues everything. | ✅ |
| 24 | aria2c | Already optional and unnoticed. Make it easier to set up and toggle; do not bundle. | ✅ Done 11-Dec: status line with install command. |
| 25 | Concurrent downloads | 1-5, 5 is best. Anything else to improve? | 🔬 Ideas: pause/resume the whole queue, per-site limits, retry with back-off, visible "waiting for site" state. Note: higher concurrency raises YouTube bot-check risk. |

### F. P2P
| # | Question | Answer | Status / follow-up |
|---|----------|--------|--------------------|
| 26 | First P2P feature | **Syncing tracks between two NullWave apps first**, and it must work across the internet, not only on the same network. Phone sync wanted too, later. | 🔬 Internet sync needs NAT traversal or a relay (research options: relay server, hole punching, existing open relays like Syncthing's; cost and privacy). Pairing from Phase 3 is the base. |
| 27 | Phone | Was cut off in the question ("phone remote"). No NullWave phone app; a smart way to sync the PC library to the phone is wanted. | 🔬 Idea: serve the library through the Subsonic/OpenSubsonic API (ROADMAP Phase 30) so existing phone players can stream or download from it. |
| 28 | Send audio files between peers? | Not answered (lost from the paste). | ❓ Own devices: fine. To other people: copyright risk. |
| 29 | Firewall prompt | Both permanent and one-time are fine. | ✅ Windows' own prompt already offers that. |

### G. Streaks
| # | Question | Answer | Status / follow-up |
|---|----------|--------|--------------------|
| 30 | Where to show | Profile only. On the home page a small fire icon next to the avatar, hidden until the mouse hovers there. | ✅ Done. |
| 31 | Notification | Off by default, option to turn on. | 🔧 Opt-in switch (needs the notifications work, ROADMAP Phase 25). |
| 32 | Radio/audiobooks count | Yes. | ✅ Already so. |

### H. Wallpapers
| # | Question | Answer | Status / follow-up |
|---|----------|--------|--------------------|
| 33 | Catalog themes | Did not understand. Meant: which picture categories the downloadable wallpaper packs should have (nature, space, art...). | ❓ |
| 34 | Who picks images | I search the internet for images legally fine to bundle; maintainer approves. | 🔬 Collect public-domain / CC0 candidates with sources for approval. |
| 35 | Hosting | On the future NullWave website (GitHub Pages, free domain). Wallpapers need a closer look and more ideas. | 🔬 GitHub Pages limits to check (site size ~1 GB, 100 MB per file, bandwidth). |
| 36 | Rotation | YES. | ✅ Built (1/5/15/60 min, on track change, crossfade). |

### I. Plugin store
| # | Question | Answer | Status / follow-up |
|---|----------|--------|--------------------|
| 37 | Reviews | Hosted on the website too. Reviewed by the maintainer or approved moderators, marked **verified**. Unverified plugins installable with a warning and an agreement that the developer is not liable. Verification up to 1 week. | 🔬 Store design: verified vs community listings, moderator signing keys, liability notice. |
| 38 | Unsigned local plugins | Allowed for **all users**, not only dev mode, at their own risk. | 🔧 Today: local plugins need a one-time approval (`PluginTrust`), store refuses unsigned. Add an "unverified" install path with the warning. |
| 39 | Store location | `ZenQuantDev/nullwave-plugins` or the website; needs decision. | ❓ |
| 40 | Radio Browser out of process | Asked what Radio Browser is. It is a bundled plugin (`plugins/NullWave.Plugins.RadioBrowser`) that reads the public radio-browser.info directory. | ✅ No change: bundled plugins stay in process; only store plugins run in a child process. |

### J. Gamepad
| # | Question | Answer | Status / follow-up |
|---|----------|--------|--------------------|
| 41 | Controllers | GameSir Tegenaria Lite (wired; Switch/PC/Android/iOS). Gamepad should be a small extra. | 🔧 Test with it on PC (XInput mode). |
| 42 | TV mode | YES, later; similar to Spotify's fullscreen mode. | 🔬 v0.7.0 or later. |

### K. AI
| # | Question | Answer | Status / follow-up |
|---|----------|--------|--------------------|
| 43 | Local AI | Ollama with qwen3:8b and gemma3:4b; used rarely. | ✅ Test target for AI features. |
| 44 | Experimental | Yes, until properly developed and tested. | ✅ |

### L. Dev tooling
| # | Question | Answer | Status / follow-up |
|---|----------|--------|--------------------|
| 45 | `.mcp.json` | Yes. | ✅ Added `.mcp.json` (2026-12-07). |
| 46 | CI smoke test | Yes. | ✅ Added 11-Dec, non-blocking until seen to pass. |
| 47 | Real downloads in tests | Yes. | 🔧 Read as permission to accept the Downloader Terms in throwaway test folders. Run locally/on request; GitHub runners are often bot-blocked by YouTube. |
| 48 | Linux | Laptop dual-boots Windows 11 and Fedora; tools installed later. Daily work on the PC. | ✅ Fedora is the Linux test target. |

### M. Quality
| # | Question | Answer | Status / follow-up |
|---|----------|--------|--------------------|
| 49 | Screen readers | Not considered; "we can add it". | ✅ Done 11-Dec for icon-only buttons. |
| 50 | Languages | Later: Georgian, German, Italian, French, Chinese (Simplified and Traditional), Korean, Japanese, Spanish. Maintainer can verify Georgian. Community translation. | 🔬 Community tools (Weblate, Crowdin) need a file format translators can use; today strings are C# dictionaries (`Locales.cs`). Free plans usually need an open-source licence (see 4). |
| 51 | Crash reports / usage stats | Crash reports always on, cannot be turned off. Usage always on, saved with the logs. Review what exists. | ✅ Today both are **local only**: crash report written to the Desktop and opened (`CrashHandler.cs`), actions logged (`NullActionLogger`). Local always-on is fine. Sending anything to the developer must stay opt-in (privacy policy, EU GDPR). Idea: "Report" button that opens a pre-filled GitHub issue with the redacted log. |
| 52 | Logo | Likes the placeholder; wants more detail, e.g. waves in the background. Wants research and help. | 🔬 Logo concepts as SVG for the maintainer to pick from; the final file stays the maintainer's task. |

### Still open from the morning report
1. ✅ Done: pairing asks "wants to pair" on the host with a 6-digit code shown on both screens; Allow within 60 s or nothing is saved (protocol v2).
2. Streaks start at 0 (no usable history). OK?
3. Dropped streak repair rule ("no freeze in last 7 days"). OK?

---

## Research decisions and implementation order

Status: approved by the maintainer. Phases 0 to 4 and the local part of Phase 7 are implemented (see Implementation order); the other items are docs only.
Source studies: [01](RESEARCH.md#keyboard-only-navigation-and-shortcuts-research) to [08](RESEARCH.md#08---networking-proxy-and-download-speed-research).

### Approved decisions

| # | Area | Decision | Source study |
|---|------|----------|--------------|
| D1 | Keyboard | Single-letter shortcuts (N, P, M) stay on by default. Add a global switch that turns single-letter shortcuts off (meets WCAG 2.1.4). Add a user-editable `keymap.json`. | [01](RESEARCH.md#keyboard-only-navigation-and-shortcuts-research) |
| D2 | Plugin store | Host the store index on GitHub. Run store plugins in an isolated child process that talks over stdin/stdout. Sign plugins with **Ed25519**. This replaces the ECDSA P-256 proposal in the implementation guide. | [06](RESEARCH.md#research-06-plugin-isolation-permissions-and-a-nullwave-plugin-store) |
| D3 | Wallpapers | Bundle one default scene: the 6 paintings already shipped (about 2.4 MiB; cap: 6 images, 5 MB), with licence and attribution metadata tracked per image, so first run works offline. Serve the full 48-image catalog by runtime download, cached on disk, with attribution metadata. | [05](RESEARCH.md#research-05-multi-image-wallpaper-scenes-3-to-10-photos-per-scene) |
| D4 | Streaks | Ship the proposed rules now: 04:00 local day boundary, 10 minutes of real active playback, streak shields, 24-hour repair window. Add local stats hooks so real listening times can tune the thresholds later. | [04](RESEARCH.md#listening-streaks-design-research) |
| D5 | P2P | TLS 1.3 with full certificate hash pinning, QR code pairing, signed profile payloads, and no share links in logs. Use `SslStream` or QUIC, or an MIT/Apache-2.0 library. **SIPSorcery is excluded** because of its BDS/geographic licence rider. | [03](RESEARCH.md#p2p-sharing-research-v066) |
| D6 | Website (future idea, not scheduled) | Research kept as material for later. If built: Astro Starlight on GitHub Pages, English and Russian locales, built-in search. `release-drafter` for release notes. CI generates a static `updates.json` and plugin catalog JSON, so the app avoids the GitHub API rate limit. | [07](RESEARCH.md#07---nullwave-github-hosted-website-research-and-plan) |
| D7 | Proxy | Store proxy credentials in the OS keystore, never in preferences. Harden diagnostics redaction. One proxy configuration for all app HTTP, playlist enumeration and yt-dlp. | [08](RESEARCH.md#08---networking-proxy-and-download-speed-research) |
| D8 | Gamepad | Use `ppy.SDL3-CS` (MIT) with neutral button prompts. Scheduled after Phase 7. Status: implemented (2026-12-07), off by default, Windows and Linux (not macOS). Not tested with a physical controller; Linux not run. | [02](RESEARCH.md#gamepad-and-controller-support-v066) |
| D9 | Releases and commits (2026-12-07) | All current work ships as v0.6.6; there is no v0.6.7, the next release is v0.7.0. Commits are always split by topic. Merge to `main` by PR. | [OPEN-QUESTIONS](#maintainer-answers-2026-12-07) A |
| D10 | Source priority | YouTube first, local files core (online to local, sorted every way), then SoundCloud and Archive.org (audiobooks, rare songs); other sources stay for user choice. | B5 |
| D11 | Streak display | Streak shown in the Profile only; on the home page a fire icon by the avatar, hidden until hovered. "Streak at risk" notice opt-in, off by default. | G30-31 |
| D12 | Space key | Space always plays/pauses, except while typing in a text box. | D17 |
| D13 | Plugins for everyone | Any user may install unverified plugins after a warning and a no-liability agreement; verified plugins are reviewed (up to 1 week) by the maintainer or approved moderators. Bundled plugins stay in process. | I37-40 |
| D14 | Diagnostics | Crash reports and usage logs are always on and **local**. Anything sent to the developer stays opt-in. | M51 |
| D15 | P2P order | First: library sync between two NullWave apps, across the internet (not only LAN). Phone library sync later, without a NullWave phone app. | F26-27 |
| D16 | Media keys | OS media controls on by default, no setting: Windows SMTC over raw COM (`RoGetActivationFactory` + `ISystemMediaTransportControlsInterop.GetForWindow`, no package, TFM stays `net10.0`), Linux MPRIS2 via `Tmds.DBus.Protocol` (already shipped by Avalonia.FreeDesktop), no-op elsewhere. Any failure logs one warning. Status: implemented v0.6.6 (`Services/System/MediaControlsService.cs`); Windows verified live (flyout session, title, cover, play/pause, seek); Linux: a non-dev build on Fedora reported MPRIS fine (12-Dec, LINUX-HANDOFF §6), buttons not driven. | [10](RESEARCH.md#media-keys-youtube-mixes-sdl-licence-texts-wallpaper-sources-2026-12-07) §1, D18 |

### Priority fixes (before any feature work)

| # | Issue | Where | Fix |
|---|-------|-------|-----|
| P1 | Proxy URL with password saved as plain text in preferences JSON | `08` finding 3 | Move the password to the keystore. Add a redaction test. |
| P2 | Playlist enumeration never applies the proxy | `DownloadService.cs` (about line 842), `08` finding 2 | Route through the same network args as other yt-dlp calls. |
| P3 | Full share link written to the log | `TrackDetailViewModel.cs:331`, `03` finding 5 | Remove the link from the log message. |
| P4 | Share Link button ignores the track-sharing setting | `03` | Enforce `EnableTrackSharing` in the command. |
| P5 | Badge issuer takes its private key as a command-line argument | `03` | Read the key from a file or the keystore. |
| P6 | Keystore fallback key derived from machine ID and user name | `KeyStoreService.cs:102-108`, `03` | Review; fail closed where no OS secret store exists. |
| P7 | Trust rests on a 48-bit fingerprint | `IdentityService.cs:60-65`, `03` | Pin the full SHA-256 of the public key (D5). |

#### Phase 0 status (2026-12-06): P1 to P7 done

Tests are in `tests/NullWave.Tests/Phase0SecurityTests.cs` unless named otherwise.

- **P1 done.** Proxy passwords move from `prefs.json` to the keystore (`Proxy:YtDlpProxy`, `Proxy:YtDlpGeoProxy`) on start-up (`Helpers/ProxyCredentials.cs`); Settings shows them masked; the full URL is rebuilt only in `YtDlpArgs.AppendNetworkArgs`, which passes an authenticated proxy to yt-dlp as `HTTP(S)_PROXY` env vars, not argv (yt-dlp reads `urllib.request.getproxies()` when `--proxy` is absent). Redactor: names containing `proxy` are secret, and `scheme://user:pass@` is masked in any text. Tests: `Redactor_masks_userinfo_in_urls_and_log_text`, `Redactor_treats_proxy_settings_as_secret`, `Migration_moves_the_proxy_password_into_the_keystore`, `Migration_leaves_the_password_in_prefs_when_no_os_store_can_keep_it`, `Ytdlp_gets_the_password_only_at_use_time_and_never_on_the_command_line`, `Settings_show_the_password_masked_and_keep_it_when_the_mask_is_left`. Left: the geo-verification proxy has no env equivalent, so its password still goes on the command line.
- **P2 done.** Playlist enumeration and the Spotify-bridge `ytsearch` call now use `YtDlpArgs.AppendNetworkArgs`. Test: `DownloadServiceTests.Playlist_enumeration_uses_the_proxy`.
- **P3 done.** The share link is no longer logged (`TrackDetailViewModel`), and `ClipboardHelper.SetTextAsync` logs only the length of copied text.
- **P4 done.** Share Link command has `CanExecute = EnableTrackSharing`, the button is hidden when off, and the handler checks again. Test: `Share_link_command_follows_the_track_sharing_setting`.
- **P5 done.** `tools/BadgeIssuer` reads the key from `--key-file` or `NULLWAVE_BADGE_KEY` and refuses `--key` (`tools/BadgeIssuer/README.md`). Tests: `Badge_issuer_refuses_a_raw_key_argument`, `Issued_v3_badge_verifies_and_binds_to_the_full_key_hash` (throwaway in-memory key).
- **P6 done.** Without an OS secret store (or when it fails), new secrets stay in memory for the session and are not written with the machine-derived key; legacy fallback data stays readable, deletes still reach disk, and it is re-encrypted into the OS store when one is available. Tests: `Without_an_os_store_new_keys_stay_in_memory_only`, `Legacy_fallback_keys_stay_readable_and_deletes_still_reach_disk`, `Legacy_fallback_keys_move_into_the_os_store_when_one_is_available`, `Existing_identity_still_loads_from_a_legacy_store_without_an_os_store`, `KeyStoreMigrationTests.Throwing_protector_fails_closed_and_keeps_the_key_in_memory`.
- **P7 done.** `IdentityService.PublicKeyHash` (full SHA-256 of the SPKI, hex) is the trust value; `NW-XXXX-XXXX-XXXX` is display only. New badges carry `RecipientKeyHash` (canonical `v3|...`); old `v2` badges bound to the short fingerprint stay valid (legacy binding, marked in code). The Install ID copy button now also copies the key hash for badge requests. Tests: `Issued_v3_badge_verifies_and_binds_to_the_full_key_hash`, `Legacy_v2_badge_bound_to_the_short_fingerprint_still_verifies`, `Public_key_hash_is_the_full_sha256_of_the_spki`.

### Implementation order

Each phase ends with build, `dotnet test tests/NullWave.Tests` and an app run with a log check.

1. **Phase 0: priority fixes.** P1 to P7. Security and bugs first.
2. **Phase 1: keyboard.** D1: the single-letter switch, `keymap.json`, and the Help tab listing all shortcuts.
   **Done (2026-12-07):** `Helpers/UI/Keymap.cs` (29 actions, defaults in code, `keymap.json` overrides read at start-up), Settings > General > Keyboard switch and "Open keymap file", Help tab generated from the keymap, new volume / queue reorder / settings-tab / F1 keys; tests in `KeymapTests.cs`.
3. **Phase 2: unified proxy.** D7: one proxy setting, keystore credentials, a Test button, and yt-dlp args applied everywhere.
   **Done (2026-12-07):** `Services/Network/AppProxy.cs` (Off/System/Custom, installed as `HttpClient.DefaultProxy`, read per request; loopback never proxied), yt-dlp `--proxy`/env per mode incl. `-U`, `YtDlpProxy` migrated to `ProxyUrl` (Custom) with its keystore password, Settings > Downloads > Network & Proxy with Test connection; tests in `ProxyTests.cs` (`Off_is_direct_even_when_the_system_has_a_proxy`, `System_follows_the_os_proxy_and_its_bypass`, `Custom_applies_address_credentials_and_bypass_and_never_proxies_loopback`, `Validate_accepts_only_schemes_dotnet_and_ytdlp_both_support`, `Legacy_ytdlp_proxy_becomes_the_custom_proxy_with_its_keystore_password`, `Ytdlp_gets_an_empty_proxy_when_off_so_env_proxies_are_ignored_too`, `Ytdlp_self_update_uses_the_proxy`, `An_existing_handler_follows_a_settings_change`). Gaps: LibVLC playback, yt-dlp bypass list, PAC fail-over, SOCKS DNS test (see `08`).
4. **Phase 3: P2P foundation.** D5: pinned TLS, QR pairing, signed profile payloads, and the `nullwave://` scheme registered with the OS.
   **Done (2026-12-07):** signed `NW2.` profile strings (`NW1.` shows as unverified, its badges dropped), `Services/P2P/` (TLS 1.3, mutual auth, full key-hash pinning, one-time invite/QR, the host user allows each pairing after comparing a 6-digit code shown on both screens (protocol v2, 60 s timeout = deny; v1 peers refused), `hello` and `get_profile` only), Settings > General > Devices (off at every start), `nullwave://` registration for installed builds; tests in `P2PTests.cs` (`Pairing_over_a_pinned_handshake_stores_both_sides_and_serves_hello_and_profile`, `Pairing_code_changes_with_either_key_or_the_token`, `Declined_or_unanswered_pairing_stores_nothing_and_uses_up_the_token`, `Host_without_a_confirmation_handler_declines`, `Other_protocol_version_is_refused_with_a_clear_message`, `Wrong_pin_is_rejected`, `Client_without_a_certificate_is_rejected`, `Invite_token_works_once_and_a_wrong_token_pairs_nobody`, `Invite_expires_on_the_host_even_if_the_guest_edits_the_expiry`, `Repeated_failures_throttle_the_address`, `Oversized_or_impossible_length_is_rejected`, `Malformed_message_is_rejected`, `Signed_profile_verifies_and_keeps_badges`, `Tampered_signed_profile_fails`, `Legacy_NW1_decodes_as_unverified_without_badges`, `Listener_is_off_by_default`, `Invite_round_trips_and_rejects_bad_input`). Gaps: no discovery, no file transfer or sync, no single-instance link forwarding, scheme registration never executed, not tested between two real machines or on Linux.
5. **Phase 4: streaks.** D4: a play-event table in wall-clock time (seeking excluded), the 04:00 rule, shields, repair window, and local stats hooks.
   **Done (2026-12-07):** `ListeningSegments` table (new, no backfill: old data has one date per track), `Services/Audio/ListeningRecorder.cs`, rules in `Helpers/Time/ListeningStreaks.cs`, Settings > General > Listening switch, Profile card, fire icon by the sidebar avatar, shown on hover (D11), `listening_stats`; tests in `ListeningStreakTests.cs` (`Day_starts_at_four_local`, `Dst_changes_do_not_lose_or_double_a_day`, `Ten_minutes_make_a_valid_day`, `Streak_stays_alive_until_the_day_after_is_over`, `Weekly_freeze_covers_one_miss_per_iso_week`, `Shield_is_earned_at_fourteen_days_used_first_and_the_pool_stops_at_two`, `Repair_window_lasts_one_day_and_works_once_per_streak`, `Travel_does_not_rewrite_stored_days`, `Days_after_today_are_ignored`, `Only_audible_time_counts_so_seeking_pausing_and_gaps_add_nothing`, `Heartbeat_saves_every_minute_so_a_crash_loses_little`, `Segment_splits_at_rollover_and_keeps_its_day_key`, `Dev_stats_report_the_daily_distribution`, `Existing_database_keeps_its_data_and_old_plays_are_not_backfilled`, `Stored_days_sum_segments_and_hold_back_future_ones`). Changed from `04`: the "no freeze in the last 7 days" repair condition is dropped (a day only goes uncovered after this week's freeze was used, so repair could never apply); segments split at 04:00; future-dated segments are held back, never deleted; the switch also stops measuring. Gaps: OS-level mute and silent output are not detected, a time-zone change is seen after restart, milestones are a text line (not badges), streak is not in profile sharing, real audible playback not tested.
6. **Phase 5: removed.** The website (D6) is a future idea only; its research in `07` stays as material for later.
7. **Phase 6: plugin store.** D2: GitHub index, Ed25519 signing, and child-process isolation, starting with Radio.
   **Partly done (2026-12-07), the store does not work yet** (see [plugin store phase 6 decision d2](PLUGINS.md#plugin-store-phase-6-decision-d2)). Done: index model, Ed25519 verification of the index and each package SHA-256 (placeholder key refuses everything), safe unzip, version/kind/permission checks, install/update/uninstall that leaves bundled and hand-installed plugins alone (`Services/Plugins/Store/`), `tools/NullWave.StoreSign`, radio plugins out of process through the hidden `--plugin-host` mode (no new executable, release scripts unchanged), "not configured yet" text on the Store tab; tests in `PluginStoreTests.cs`. Not done: index URL, download code, browse/install/update/uninstall UI, update checks, yank, key rotation, index rollback protection, non-radio kinds, OS sandbox (the child has the user's rights; redirects from allowed domains are not re-checked), end-to-end install from a real index.
8. **Phase 7: wallpapers.** D3: default scene bundled, catalog downloaded at runtime.
   - Done: attribution manifest for the 6 paintings (`Assets/Wallpapers/manifest.json`, shown in Appearance), rotation (off by default; 1/5/15/60 min or on track change; crossfade except at the Minimal tier), catalog download core (https, SHA-256, size and file-name checks).
   - Waits for a catalog repository: the real URL (now a `.invalid` placeholder), catalog fetch and browsing UI, cache cap with LRU pruning, licence allow-list, index signing.

Gamepad support (`02`) is decided (D8) but scheduled after Phase 7. The developer control channel, start-up flags and MCP server are built first, before Phase 0 (maintainer request, 2026-12-06).

### Open questions

1. **Ed25519 in .NET.** Decided: `BouncyCastle.Cryptography` (MIT) for store signature verification; app identity and profile signing stay ECDSA P-256. Confirmed (2026-12-07): the .NET 10 reference assemblies have no standalone Ed25519 type; the name appears only inside `CompositeMLDsa` algorithm ids (`MLDsa44WithEd25519`, `MLDsa65WithEd25519`).
2. **Existing bundled paintings.** Decided: keep all 6 as the default offline scene (D3 updated).
3. **Streak thresholds.** The 10-minute threshold and shield rule are guesses until the stats hooks show real listening times.
4. **Proxy speed.** Whether aria2c beats yt-dlp's own downloader is untested. Benchmark before changing defaults.
5. **Gamepad.** Decided (D8): `ppy.SDL3-CS` (MIT) with neutral prompts, after Phase 7.
6. **Website hosting.** Future idea only. When it is picked up: custom domain and HTTPS steps are unverified (`07`).
7. **Key-to-code mapping.** Answered in Phase 1: a focused list item took Space (selection) and arrow-key focus navigation took Ctrl+Up/Down before the bubbling window handler. Space and arrow shortcuts now match on the tunnel route, except inside an open combo box dropdown or menu (Space; v0.6.6 D12 dropped the focused-button exception, text inputs never get it) or when a slider, scroll bar, combo box or menu has focus (arrows). Other keys stay bubbling, so page handlers (Files Ctrl+L) still win.

### Research queue (from maintainer answers, 2026-12-07)

Each needs research and a plan before code. Details per item in [../OPEN-QUESTIONS.md](#maintainer-answers-2026-12-07).

| # | Topic | Target |
|---|-------|--------|
| R1 | Licence: plain MIT vs keep restrictions vs copyleft ([09](RESEARCH.md#nullwave-licence-review-2026-12-07)) | **done 2026-12-07: plain MIT, name/logo note in DISCLAIMER.md** |
| R2 | YouTube mix import: how many entries yt-dlp can return; count picker | v0.6.6 if small |
| R3 | Track editor: split long tracks/audiobooks into parts or chapters, crop, merge | v0.7.0 |
| R4 | Duplicate resolver window (same song from two sources) | v0.7.0 |
| R5 | Visual keymap editor (VIA-style keyboard) in its own window, conflict checker incl. other apps' global hotkeys | v0.7.0 |
| R6 | Unified search / command palette (Ctrl+K): library, settings with inline options, online search and import | v0.7.0 |
| R7 | Internet library sync between two NullWave apps: relay vs hole punching, cost, privacy | v0.7.0 |
| R8 | Phone library sync without a NullWave phone app (e.g. Subsonic/OpenSubsonic API) | v0.7.0 |
| R9 | Plugin store: verified vs unverified listings, moderators, liability text, website hosting | v0.7.0 |
| R10 | Wallpaper catalog: legally bundleable images, themes, GitHub Pages hosting limits | v0.7.0 |
| R11 | TV mode (Spotify-fullscreen-like) | later |
| R12 | Community translations: file format and platform for the planned languages | later |
| R13 | Logo: SVG concepts (placeholder plus wave background) for the maintainer to choose | anytime |
| R14 | Download queue improvements (pause/resume all, per-site limits, back-off) | v0.7.0 |
| R15 | Ideas from other open-source players: crossfeed and DSP, cover-flow, Deep Dive, mini-player, `nullwave://` playback commands, local control API ([12](RESEARCH.md#12-ideas-from-other-open-source-players-12-dec-2026)) | ideas only, pick later |
| R16 | Plugin sandboxing: analysis and staged plan ([13](RESEARCH.md#13-plugin-sandboxing-analysis-and-plan-12-dec-2026)) | stage 1 built, rest v0.7.0 |

---

## NullWave Master Guide (living document)

> Plan for v0.6.6 and later, with legend and rules. The shipped history is in CHANGELOG.md; the phase overview is in ROADMAP.md.

---

### 0. Legend, rules, and definitions

#### 0.1 Legend

| Mark | Meaning                                                           |
| ---- | ----------------------------------------------------------------- |
| ✅   | Shipped: code + tests + evidence recorded                         |
| 🟡   | Implemented, awaiting verification (manual check or missing test) |
| 📋   | Scoped, not started                                               |
| 💡   | Parked idea; not scoped                                           |
| [?]  | Claim not yet verified in running code; treat as unproven         |

#### 0.2 Working rules

1. One change at a time: failing test → fix → full test run → commit.
2. No `FIX:`/`SAFETY:` comment without a test that fails without it.
3. Explain-back: every changed line can be explained with its failure mode and its thread.
4. No destructive test unless the data folder is provably temporary (sandbox-home guard).
5. Database tests share one collection so they never run in parallel against one file.
6. Comments and docs never claim behaviour the code lacks.
7. Branches: `fix/*`, `feature/*`, `refactor/*`; merge at checkpoints, never half-done work.
8. Main stays green: merge only when CI is green on both OSes; the merge gate is enforced by
   branch protection, not by discipline.
9. Docs are code: the docs-truth tests check version agreement and the network-host list.
10. Verify, then claim: anything not run and observed is marked `[?]` here until it is.
11. This guide is part of the repo. Closing an item without updating this guide is an
    incomplete commit.

#### 0.3 Definition of done (per checkpoint)

- CI green on Windows and Ubuntu; zero unexplained skipped tests.
- Every item contributed at least one test or an explicit reason it cannot have one.
- Manual checks listed for the item were run and their result recorded here.
- CHANGELOG, README, ROADMAP and this guide agree with the code.
- Version bumps happen only in release commits. Published tags are never moved.

---

### 4. Next: v0.6.6 "Launch Readiness"

> Status 2026-12-10: the sections below predate the v0.6.6 work. Current status and next steps are in
> [PROJECT-STATE.md](#nullwave-project-state) and V0.6.6-TRACKER.md.

Main focus: the plugin system. Comparison with Nuclear and the ordered plan live in
[plugin system nullwave vs nuclear and the v066 plan](PLUGINS.md#plugin-system-nullwave-vs-nuclear-and-the-v066-plan) §4.
Also planned: wallpaper work in [wallpaper system what exists and the v066 plan](PLANS.md#wallpaper-system-what-exists-and-the-v066-plan) §3 and expanded
audio in [audio system what exists and the v066 plan](PLANS.md#audio-system-what-exists-and-the-v066-plan) §3. Each doc lists what is done, the full idea list and
the ordered steps.

#### 4.1 Provider registry routing ✅ (pulled into v0.6.5)

- Downloads (every path) and metadata enrichment follow the active provider of their kind;
  turning the active download provider off stops all downloads, not only playlist imports.
- Proved by `ProviderRegistryTests`: switching the active provider changes which fake provider
  receives the call, and the choice persists.

#### 4.2 M3U importer hardening 📋

- Replace quadratic path normalization with an indexed lookup; strict matching (identity key
  plus path equality) instead of substring matching; guard path APIs against foreign or
  invalid paths so a hostile playlist cannot kill the preview.
- Manual: export → import round-trip preserves the playlist; a foreign playlist with missing
  files previews honestly with per-row status.

#### 4.3 Docs wiki 📋

- Pages: install per OS, first run, sources and their limits, Mood Mix and local AI,
  troubleshooting, architecture (with diagram), testing, privacy.

#### 4.4 Repo hygiene 📋

- Ignore build output and sync-conflict files; issue templates that ask for diagnostics;
  third-party notices file.

#### 4.5 Docs-truth tests ✅ (`DocsTruthTests.cs`)

- No test counts are published in docs. Docs-truth tests cover only version agreement
  (csproj = CHANGELOG top = README) and the network-host list.

#### 4.6 Packaging and platform decisions 📋

- ✅ Linux package format: AppImage (Velopack `linux` channel) + portable tar.gz, built by
  `build-release.ps1 -Rid linux-x64` in the release workflow. Flatpak not planned.
- Portable build audio verification: local formats, https radio, first-try import on a clean
  data directory.
- Decide and document the container/demuxer whitelist for the pruned playback engine
  (support local webm/matroska or state the refusal in install docs).

#### 4.7 Performance budgets and visual audit remainder 📋

- Record Release-build baselines on the floor machine (old low-end laptop): cold start, idle
  memory, 5k-track scroll, stall histogram. Set targets; a checkpoint fails on >10%
  regression.
- Audit image prewarm and synchronous decode paths for UI-thread work; chunk or move
  off-thread.
- Cost audit: blur, per-row shadows, virtualization, HiDPI async decode.
- Window resizing: write a repro or close the item forever.
- Playlist URL processed twice at startup: verify whether still present [?]; dedupe or close.

#### 4.8 UI and settings polish 📋

- Reusable settings row control; data-driven settings nav.
- Saved smart-search queries: model exists, wire the UI.
- Fix clipped detail-panel buttons; add the playing-row marker in filtered views.
- Menu bar show/hide fade; real SVG logo.
- Audit that every menu item and button has a live command.
- Updates tab: app-update flow, dependency rows, localization implemented (unreleased);
  staged detection on a real install unverified; Source column and plugin compatibility
  rows deferred. Update Plan (dry-run, consent-first, provenance-aware) and update journal
  deferred to v3. No plugin auto-update toggle until a store exists.

#### 4.9 Freeze and clean-machine protocol 📋

- Feature freeze 1–2 weeks before launch; bug fixes only.
- Clean-machine pass on a VM, the old laptop, and Fedora: onboarding, first import, first
  consented download, first export, radio, audiobook resume, update check.
- Diagnostics copy includes schema version, SQLite version, notification and audio engine
  info.

---

### 5. Later: slipped items and v0.7

#### 5.1 Notifications (slipped from 0.6.4) 📋

- Categories with global and per-category preferences; router in front of the toast service;
- native sink per OS with focus rule (errors always visible); settings page with a test
  button; audit of remaining user actions that deserve feedback.

#### 5.2 Factory reset (slipped from 0.6.4) 📋

- Three tiers (settings, library, factory); reset-on-next-start marker file processed before
  anything else; always take a backup unless the user opts out.

#### 5.3 Library reorganization and undo (v0.7) 📋

- Dry-run preview with template paths; the audit journal gains its first consumer: undo last
  import/organize.
- Move-import mode ships only after undo exists; until then it stays unimplemented by
  decision, not by accident.

#### 5.4 Ecosystem (v0.7) 📋

- Media keys (Linux MPRIS, Windows SMTC); portable mode; macOS test-only build; opt-in
  LAN-only Subsonic server with a written threat model; multi-source search provider
  interface.

#### 5.5 Files browser (external folders and removable media) 📋

v1 (read-only, no invariant change): browse drives / Music / pinned folders, play, queue,
add-to-library as reference. Reuses TrackListView over a filesystem source.
v2 (in-place editing, requires the §7.1 precondition): write-ahead backup retained until
confirmed, atomic replace with FAT/exFAT fallback and free-space check, volume-serial +
relative-path identity so a re-lettered stick is recognised and a different stick at the
same letter is never written to, read-only media detection, OneDrive placeholder warning,
`TagWrite` journal entries and "revert last tag edit".
Gate: `TagWritePolicy` is the shared decision point for both versions.

---

### 6. Parking lot (💡)

> Entry rule: nothing here enters a drop before 0.6.6 is done. Every idea keeps its smallest
> first version so it can be picked up without re-scoping.

| Idea                             | Smallest first version                                                                                                                             | Fit       |
| -------------------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------- | --------- |
| Library Doctor                   | One screen listing dead paths, duplicates, zero durations, inconsistent names, garbled tags; dry-run, fix, undo; reuses existing maintenance tools | Very high |
| Tag mojibake rescue              | Detect mis-decoded ID3 text and offer a re-decode preview                                                                                          | High      |
| Phone sync profile               | Saved export target with rules; copies only the difference                                                                                         | High      |
| Clipboard "Add this link?" toast | Resurface deferred clipboard pre-fill as a toast                                                                                                   | High      |
| Local yearly recap               | Generated from play history; shareable image; no telemetry                                                                                         | High      |
| Album-art accent extraction      | Sample dominant color of playing track; temporary UI tint                                                                                          | Med-High  |
| Waveform seek bar                | Precompute peaks offline; render inside the seek bar                                                                                               | Med-High  |
| Harmonic queue from tags         | Read existing key/BPM tags and queue compatible tracks; no analysis engine; avoid AGPL libraries                                                   | Med       |
| Audio fingerprint duplicates     | External fingerprint tool plus opt-in lookup                                                                                                       | Med       |
| Campfire (LAN shared queue)      | Needs pairing code and threat model first                                                                                                          | Med       |
| Stem separation                  | Offline, batch, experimental, off by default; not real-time                                                                                        | Low       |
| Now-playing facts card           | Text-only year/origin from public metadata                                                                                                         | Low-Med   |
| Synced lyrics                    | Line-highlight from a public lyrics source                                                                                                         | Med       |
| Equalizer and normalization      | Moved to AUDIO-ROADMAP.md (v0.6.6)                                                                                                                 | Med       |
| Locked badges with progress      | Persisted seen-set, unlock toasts                                                                                                                  | Low       |
| Download process kill watchdog   | Kill child processes on cancel; no leaks                                                                                                           | Med       |
| Badge issuer key from env/file   | Stop passing secrets via CLI arguments                                                                                                             | Med       |
| Wallpaper parked items           | Moved to WALLPAPER-ROADMAP.md (v0.6.6)                                                                                                          | Med       |

---

### 7. Architecture constants (change only by explicit decision)

#### 7.1 Invariants

- UTC everywhere in code; local-time APIs are banned at compile time.
- User-owned files are never hard-deleted: recycle/trash for explicit removal, orphans folder
  for sweeps.
- **Originals are immutable under export and organize**: those operations work on copies
  only. Tag writes are governed separately by `TagWriteMode`; `Always` is an explicit
  opt-in permitting tag writes to any existing file, including files outside the managed
  library. In-place _structural_ changes to external originals (rename, move, overwrite)
  remain forbidden until the Files-browser write path ships with consent, a retained
  backup, and a journal entry.
- Consent gates every download and every package install; consent is single-flight and
  checked before any database insert.
- Keys never live in the repo or git history; OS-protected store with a disclosed weaker
  fallback; unknown or newer key formats open read-only and are never quarantined.
- Tests run only against sandbox data folders.
- Imports default to Keep in place; Copy is opt-in; Move is unimplemented.
- Mix/list links are decided by the user once, with an option to remember the choice; they
  are never guessed.
- Tag-write default is Downloads only.
- The file-operation journal is an audit log until undo ships; no comment may claim undo.

#### 7.2 Size limits

| File type   | Soft      | Hard |
| ----------- | --------- | ---- |
| ViewModel   | 300 lines | 400  |
| Service     | 300 lines | 500  |
| View        | 200 lines | 300  |
| Code-behind | 50 lines  | 100  |

#### 7.3 Branches

- main always stable; `fix/*`, `feature/*`, `refactor/*`; merges only at green checkpoints.

#### 7.4 Dependencies and platform notes

- .NET LTS (supported to Nov 2028); Avalonia 12.x; LibVLCSharp with system libVLC (Fedora may
  need library symlinks); TagLib for tags; Serilog three-sink logging; SQLite ORM in active
  use for all persistence; MVVM toolkit for commands and properties.
- Optional tooling per platform: JS runtime for signature challenges, FFmpeg, secret-store
  tooling for secure keys; the app degrades with honest notices when optional tooling is
  missing.

#### 7.5 Data layout

- Everything under the user data dir: encrypted keys plus one-time migration backup, audit
  journal, library database, managed downloads (with orphans subfolder), art cache, three
  log channels. A sandbox env var relocates the whole dir for dev runs and tests.

---

### 8. Release and verification protocol

1. Checkpoints over monoliths: publish to yourself/friends early (beta.1, beta.2, …).
2. Every checkpoint meets §0.3 before tagging.
3. Clean-machine pass on at least one machine without your data.
4. Release notes describe only what shipped; unverified claims are cut, not softened into
   silence-breaking promises.
5. Published tags and artifacts are immutable; fixes ship as the next beta or patch.
6. After merge to main: re-run the manual matrix rows that the merge touched.

