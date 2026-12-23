# Project state, decisions and open questions

> Merged from separate files on 14-Dec-2026. Contents:

- [NullWave Project State](#nullwave-project-state)
- [Where things stand, 14-Dec-2026 (branch dev/v0.6.6)](#where-things-stand-14-dec-2026-branch-devv066)
- [Maintainer answers (2026-12-07)](#maintainer-answers-2026-12-07)
- [Research decisions and implementation order](#research-decisions-and-implementation-order)
- [NullWave Master Guide (living document)](#nullwave-master-guide-living-document)

---

## NullWave Project State

- Updated: 23-Dec-2026. Branch: `dev/v0.7.0`. Version 0.6.6 is published; 0.7.0 is planned for 2-3 Jan 2027 and is in feature freeze
  (fixes, texts and docs only).
- **Current state and next steps: [HANDOFF.md](HANDOFF.md).** Decisions for 0.7.0: the block "Update, 21-Dec-2026" further down in this file.
- **Everything else in this file is history from 0.6.6 and older.** Do not take tasks from it: "Next actions", "Left to build", "not committed"
  and "Branch: dev/v0.6.6" below describe those days. Open work is only in HANDOFF.md and [ROADMAP](../ROADMAP.md) ("Never started").
- Fedora work (14-Dec): Fedora work: [fedora work the whole picture](LINUX.md#fedora-work-the-whole-picture)

### Where v0.6.6 stood (history)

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
| 🟡 | Hand tests: see [TESTING.md](TESTING.md#v066-manual-tests-still-to-run) |
| ✅ | Thread error on cover change/reset, title clean-up and file sync; ListenBrainz load failure |
| ✅ | Plugin install, update, uninstall, loading and approval-prompt fixes; [authoring guide](PLUGINS.md#writing-a-nullwave-plugin) |
| 📋 | Plugin steps 6, 7, and playlist import and discovery interfaces (table in [plugin system nullwave vs nuclear and the v066 plan](PLUGINS.md#plugin-system-nullwave-vs-nuclear-and-the-v066-plan) §4) |
| 🟡 | Loudness scanner built (dev mode only: Settings > Audio > Level loud tracks; ffmpeg ebur128, lowers loud tracks, never raises; gain rides on the equalizer preamp; listened to by the maintainer 19-Dec: most of it works). Near-gapless: built 14-Dec, hidden, same listening |

### Hand tests still open

The full, cleaned list is in [TESTING.md](TESTING.md#v066-manual-tests-still-to-run) (44 open boxes, grouped: work of 14-Dec first, then Windows-only, then older features, then release gates).

### Held back until v0.7.0

Shown in dev mode only (`DevMode.ShowV07Features`); settings saved by a dev build have no effect otherwise.

- Lyrics: the player button, the panel and the LRCLIB plugin row.
- Audio: equalizer, ReplayGain, output device and mono (Settings → Audio).

The plugin store has no tab yet, so there is nothing to hide for it.

### Next actions (history, 0.6.6)

1. Run the open hand tests with a fresh build (TESTING.md).
2. Build the rest of the plans, in this order (small and unblocked first):
   - saved smart searches built 12-Dec in the search-box menu (no sidebar change). The M3U substring fallback was already removed on 11-Dec (`186796a`)
   - playlist-import and discovery interfaces, plugin template and testing package
   - per-site download limits (R14) built 13-Dec (Settings > Downloads, default 5 = off; back-off already existed). Built 12-Dec: duplicate review window, streak reminder, pause waiting downloads (Settings > Downloads)
   - notifications: streak reminder built (in-app only, 12-Dec); badge toasts built (12-Dec)
   - Ctrl+K palette built 12-Dec (R6; if keymap.json still gives Ctrl+K to FocusSearch, that wins and the palette uses Ctrl+Shift+P); keymap editor (R5) built 13-Dec as a plain list (no VIA-style keyboard picture; other apps' global hotkeys are not checked)
   - wallpaper W10 (focal point) and W11 (folder slideshow) built 13-Dec; W14 (playlist cover, off by default) built 13-Dec; W9 (scenes as JSON data, docs/SCENES.md), W12 (slow scene motion) and W13 (music-reactive scenes via an ffmpeg loudness envelope) built 13-Dec, both options off by default, not on Minimal effects; live acrylic panels not built; then track editor (R3: cut, split and join built 13-Dec; chapters and the waveform picker built 14-Dec; in-place file organising still to do)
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
   - unverified *store* installs (D13): decide together with the store. Folder and zip installs already leave the
     choice to the user, behind the permission warning
   - the two `Release` runs for the v0.6.5 tag failed on 6-Dec (that tag did not compile); since 12-Dec `release.yml` first runs the tests and checks that the tag matches the project version, but that job has not run on a real tag yet
   - keep the CI smoke step non-blocking until it has passed a few times (done: blocking in CI, and since 23-Dec-2026 in `release.yml`)
4. Release checks: gamepad on a real pad, Fedora run, pairing between two PCs, clean-machine install,
   `release.yml` smoke run, release name.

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
- MusicBrainz answered 503 on every launch on 11-Dec and 14-Dec: its search endpoint is shedding load (checked 14-Dec: `503`, `Retry-After: 1`, `X-RateLimit-Who: search-shed`, whatever the client sends). Not a NullWave fault; the 30 s breaker pause is right and lookups fall back to Deezer and Wikipedia.
- `SpaceKeyTests` and `PluginManagerInitializationTests` (a 300 ms limit) each failed once in a few full runs on
  11-Dec and passed on rerun.
- With 10,000 tracks start-up stays at about 2 s and paging under 0.2 s. Scrolling was not measured.

Decided 17-Dec: the wallpaper catalog needs no per-redirect check (https only and a pinned SHA-256; nothing calls it
yet). The database and wipe code keep their similar-looking copy steps: each differs, and this is data-safety code.
Wiping a custom data folder removes NullWave-named folders whole, `downloads` included.

### Known deferred items

- Fixed: a plugin that blocks in a search, lookup or link check no longer holds the window (`ProviderCaller` and the link check run off it).
- Sidebar section customization
- True two-layer filter crossfade
- MotionScale preference
- Stagger/follow-through/peak-end delight layer
- (Ctrl+K palette and notifications: see "Next actions" 2)

### Ideas for later (written down 2026-12-11, not started)

- **One icon style for everything** (maintainer, 19-Dec): an option in Appearance that gives every icon and similar button the same style, accent tile or coloured. Today Favorites (amber star), Recently Added (blue clock) and the sources keep their own colours on purpose; the other sidebar rows use the accent tile. Colours were judged better, so the default stays coloured.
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
- Album-art background width (it seemed to stop short of the right edge): checked 14-Dec on a scratch app with a 6-colour test cover. The picture covers the full width (the last colour band is just very pale in the light theme); the details panel on the right is opaque on purpose. Not reproduced; if it shows again, keep the screenshot and the window size.
- Pairing is not tested between two real machines yet: LAN first, then Tailscale. (Update 23-Dec-2026: LAN works between a PC and Windows Sandbox, and over Wi-Fi between the Fedora laptop and the PC; Tailscale is ticked in TESTING.md.)
- Artist biography without Last.fm Pro and the app icon: see "Ideas for later". The release gate has not run on a real tag yet.

---

## Where things stand, 14-Dec-2026 (branch dev/v0.6.6)

Replaces the earlier status analysis and handoff (their facts were stale after 14-Dec).

### Facts

- `origin/dev/v0.6.6` is at `12257ad` (pushed). 12 commits of 14-Dec are in it: line endings, the docs merge, tag-sync and cleaning, library health,
  taskbar buttons, downloads, metadata and Last.fm, plugins, UI features, wallpaper, audio, shared wiring.
- **Uncommitted** (waiting for the maintainer to say "commit"): the Rebuild id-match fix, the taskbar-theme test, the INBOX FOLDER heading, the track editor
  chapters and waveform picker, the docs notes, the changelog line.
- Build: no warnings. `dotnet test tests/NullWave.Tests -c Release`: 1788 passed. About 1 full run in 10 shows one unidentified red test that passes on rerun
  (see "Known issues": the intermittent tests).
- CI not looked at since 12-Dec. `release.yml` has not run on a real tag.

### Done on 14-Dec

- Cleaning: a guest in the title ("ft. X") becomes a second artist; collabs; native-name aliases; CJK and other-language garbage words; "A - B" with corner
  quotes; cleaning is stable on a second pass. Force Clean shows a preview of every change before it applies.
- Tag sync: the library is the source of truth. A file with title and artist swapped is repaired from the library, never copied into it (this was the
  Minecraft/C418 bug). Tag writes, renames and the passport write are serialised (the passport race).
- Rebuild matches a file to its song by the `[nw-xxxxxxxx]` id in its name before it looks at tags, so a swapped-tag file no longer comes back as a second song.
- Last.fm: stays, off by default, never the default source; all its texts say a Pro key is needed. MusicBrainz is the default metadata source.
- MusicBrainz 503: checked, the server sheds search load (`Retry-After: 1`, `search-shed`); not our fault.
- Taskbar thumbnail buttons: the light-theme registry path was missing its backslashes, fixed, with a test on the key.
- Passport tested in real M4A, Opus and FLAC files (ffmpeg).
- Track editor: waveform picture to click for start, end and cuts; "Use the file's chapters" splits a mix at its chapters and names the parts; both checked live.
- Docs: 51 markdown files became 7 in `docs/` plus the root files; links checked; finished records removed; `.gitattributes` added.
- Live checks on a scratch app: Maintenance buttons, Appearance cards at 800 px, Downloads page maximized, command palette, track editor.

### Not verified (needs hands or a real machine)

- Thumbnail buttons on a light taskbar; cleanup preview dialog on real titles; real chapter split of a downloaded YouTube mix; yt-dlp rollback on the WinGet copy.
- About 80 open items in [TESTING.md](TESTING.md): queue drag handle, `.m4b` drop, high contrast, offline scrobbling, pairing (LAN, Tailscale, refused guest), plugin
  confinement checks, per-site limit, plugin API 1.2 with a test plugin, playlist cover, scenes, share-as-file, palette/shortcut/Integrations/Equalizer visuals.
- Release gates: clean-machine install, `release.yml` dispatch, gamepad on a real pad, Linux tray and drag and drop, arm64.
- Commits other than the last one probably do not build on their own (shared files such as `Locales.cs` are in the final commit); only HEAD is guaranteed.

### Left to build

- Small: live acrylic panels; sidebar section customization; MotionScale polish (localised "- Topic" suffixes built 14-Dec).
- Medium: notifications beyond in-app (Phase 25); tiered factory reset (Phase 26); unverified plugin install with a warning; playlist LAN sync; app icon variants.
- Needs the maintainer first: plugin store (index, key, NuGet), image catalog, internet sync, translations, logo, macOS, code signing, website.
- Later (v0.7.0 ideas): Files Browser v2, Subsonic server, Discord presence, TV mode, portable mode, phone sync.

### Known issues

- Last.fm refuses keys without Pro; lookups pause after 5 refusals. MusicBrainz search is shedding load at times; Deezer and Wikipedia cover it.
- "Roses" at 0:00 after an import: not reproduced, needs a fresh log.
- Intermittent tests (rerun passes): wallpaper cache prune, `SpaceKeyTests`, `PluginManagerInitializationTests`, headless UI order dependence, and one not yet identified.
- Open on purpose: geo-proxy password on the yt-dlp command line; bundled and folder plugins run inside the app.
- `LocalTagCache` may be stale on FAT's 2 s timestamps; `EnsureMono` runs a task per position event.

### Bugs and loose ends found 14-15 Dec (not fixed yet)

1. ~~**ffmpeg tests pass without testing.**~~ Fixed 16-Dec: they use `[FfmpegFact]` and show as Skipped with the reason; CI installs ffmpeg (non-blocking) so they run there. Check the first CI run: if the install fails or a test fails on the runner, that is new information, not a regression. Old text: Tests that need ffmpeg or ffprobe do `if (!Ffmpeg) return;`, so a missing or stale ffmpeg (winget moved its folder on 15-Dec) makes them green and empty. Fix: skip with a visible reason, and have CI install ffmpeg so they run there. Check how many CI runs skip them today.
2. ~~**Tests with Windows paths**~~ Checked 16-Dec: the rest are pure string logic and passed on Ubuntu in CI (run 49622475712). Old text: **Tests with Windows paths** (`@"C:\..."`) pass on Windows and fail on Ubuntu. Three were fixed on 15-Dec; search the rest for drive-letter paths before the next CI run.
3. ~~**Cross-system file names**~~ Fixed 16-Dec: one shared `FileNamer.ReplaceInvalid` now serves the track editor, the artist photo cache, sidebar exports and the plugin id check. Not checked: names that yt-dlp itself generates for downloads (that is yt-dlp's own sanitising).
4. **`LibraryService.Add` drops a track whose file is missing** at that moment (found while writing the Rebuild test). Checked 16-Dec: it returns `false` (callers can tell) and now logs "Not added, the file does not exist" instead of the misleading "traversal" warning. Kept as is: adding a track with no file would make a dead row. Plugin authors should check the return value (worth a line in PLUGINS.md).
5. **Flaky test, identified 16-Dec:** `SpaceKeyTests.Only_menus_and_dropdowns_keep_space` failed once in 8 s of a full run (1 failure in about 27 runs; 12 more runs with a trx log all passed, so the message was not captured). The test only builds controls and calls `MainWindow.ControlOwnsKey`, so the likely cause is the shared headless session (`SettingsViewBindingTests.Session`) being first used early in the run. Next time: run with `--logger trx` and read the message before changing anything. Old text: **Unidentified flaky test:** one full run in about ten showed one red test that passed on rerun (not caught in 14 further runs). Keep the failing name next time.
6. **Wipe everything** (checked 16-Dec: by design, and the toast already says "close and reopen NullWave to finish", in en and ru; nothing to fix) backs up and finishes at the next start, but the running app recreates a fresh `library.db` at once, so the data folder is not empty until the restart.
7. **Dev tooling:** a running Debug `NullWave.exe` blocks any Debug build, including Stryker; use `--configuration Release`. The dev-control `exit` used to fail after a wipe because `dev-control.json` is removed; fixed 16-Dec (the client keeps using a connection to a live app).
8. **Stryker covers one file at a time** (about 4 minutes) and no CI job runs it. 16-Dec: `TrackNormalizer.cs` went from 68% to 77% with `TrackNormalizerRuleTests` (no bug found; some of the rest are equivalent mutants, the others are still untested). A first run looks as if it mutates the whole project: it creates all mutants, then drops those outside `--mutate`. Candidates for the next files: `M3uWriter` and `M3uParser`, `DatabaseService` migrations, the download queue state.
9. **MusicBrainz 503** (server load shedding) and **Last.fm Pro** are outside our control; see Known issues.

### 16-Dec, second round

Fixed (uncommitted): the Cut or split waveform crash; black corners on menus and flyouts (cause: `LowLatencyDxgiSwapChain`
gives popups no real transparency; default is now `winui`, menu, flyout and tooltip checked on screen; idle CPU
no higher than before; scrolling smoothness not yet judged by the maintainer); saved artist bio and photo offline; paused services reset when the network returns (not tried
by pulling the network).

Fixed later the same day (uncommitted): removed tracks stay removed (`removed-files.txt` beside the database); the
inbox waits for files still being copied (Windows through the file lock; Linux, which has no such lock, waits until a file has not changed for 4 s); bulk remove asks first;
swapped-tag local copies show in Find duplicates; taskbar progress (`--print` had silenced yt-dlp's percentages);
the mix split question waits for the video length; one logo in both sidebar states and no clipping in Settings; sidebar
icons use the plain accent again; 29 fixed animation times now follow Animation speed; Start menu shortcut for
non-installed runs; Radio Browser retries after a failed start; offline message in Add Track; no backfill offline;
MPRIS sends `DesktopEntry`.

Open, or not confirmed on screen:

1. **Windows media flyout name**: the shortcut is written, but the flyout itself has not been looked at.
2. **Mix split**: the question now appears, also when Add is pressed at once (without a YouTube key the length was never
   known). The split itself was not seen to finish: YouTube refused the test downloads with its "not a bot" check.
4. **Linux**: `DesktopEntry` points at the AppImage's `nullwave-url.desktop`; since 18-Dec it is visible and has the logo as its icon. Not tried with a real AppImage.
5. **High contrast** only hides the wallpaper; NullWave keeps its own colours. Real support = a palette from the system
   colours.
6. `dotnet run --dev` hang at Restore: not reproduced; `dotnet build-server shutdown` gets past it.

### Reported by the maintainer, 16-Dec (the fixes are listed above)

Screenshots are in `Documents\ShareX\Screenshots\2026-12\`: `NullWave_M6ebqkzbUQ.png` (yellows), `NullWave_nH9ZFG5ymk.png` and `Code_JOaCLSAz6Y.png` (collapsed sidebars). "Likely cause" lines are unverified guesses.

1. **Bulk remove asks for no confirmation.** The log shows `BulkRemove count=2` going straight through.
2. **Two different yellows** with the limited accent (Oxeye Daisy), Light theme: sidebar against the player bar. Likely cause: the darker `AccentText` added for contrast on 15-Dec is used on sidebar icons too; icons only need 3:1.
3. **Local and YouTube copies of the same C418 songs cannot be merged, replaced or removed as duplicates.** The local ones are broken and Force clean cannot fix them; the YouTube ones are fine. Likely cause: the local files are tagged title "Minecraft Volume Alpha", artist = the song name (several in `downloads\_orphans`), so title+artist never matches.
4. **Logo is clipped at the sides** (see the collapsed sidebar screenshots).
5. **The expanded and collapsed sidebars show different logos.** The maintainer asks whether to use the main one for both; two different ones look bad. Likely cause: the small master used under 40 px (15-Dec).
6. **`dotnet run --dev` hung for over a minute at "Restore"**; a new terminal fixed it (boot then normal). Likely cause, unconfirmed: build server processes left by the background test and Stryker runs. If it happens again: `dotnet build-server shutdown`.
7. **No visible difference between animation speed settings.** The new motion is very short (150 ms); check the settings really change something a person can see.

Seen in the same log (noticed by Claude, not reported):
- Rebuild added three personal recordings from `Downloads\06_Documents` ("Comp Basic ...") to the library.
- The redactor turns Deezer image hashes into `[REDACTED_API_KEY]` in the log (harmless false positive). Fixed 17-Dec.
- While MusicBrainz returns 503, a "skipped" line is logged about once a second for minutes. Fixed 17-Dec: once per 30 s.

**Manual testing marks** (`x` works, `x-` works but not perfectly, `-` does not work, `?` unclear what to test): only five `x` boxes in `TESTING.md` section 1b and the queue drag handle were saved; no `x-`, `-` or `?` marks were in the file.

**State:** nothing from 15-16 Dec is committed or pushed except `5b54f4d` and `68399b7`; last full run 1942/1942.

### UI/UX review: decided, partly built (15-Dec)

[docs/UX-REVIEW.md](UX-REVIEW.md): the logo melts into a blob at 24-32 px (needs its own small master), plus a ranked
list of what to add, what not to add, the "looks vibecoded" check, and the security and legal lists mapped to a
desktop app. Section 6 of that file says what is done (small logo, URL guard, contrast, hold-to-confirm, README) and what is next (fonts, skeletons, keyboard pass, motion, screenshots). Also seen on 15-Dec: one full-suite run right after a rebuild failed three times with exactly one failing test each time (its name was not captured, so it may or may not be the same test) and passed on every rerun, including three repeat runs, so it seems to show up on the first run after a build. Also: `P2PTests.Declined_or_unanswered_pairing_stores_nothing_and_uses_up_the_token` timed out once in a full run and passed alone and on rerun; it is probably the unidentified flaky test (open bug 5).

### Decided, do not redo

- In-place file organising (rename or move originals) is not built on purpose: the rule "originals are immutable under export and organize" (see Architecture constants) forbids it until the Files-browser write path ships with consent, a retained backup and a journal. The track editor always writes new files next to the original.
- 14-Dec: native OS toasts (Phase 25) are not built: they need a WinRT/D-Bus layer that cannot be checked without a real desktop session, and in-app toasts plus per-kind switches cover the need for now. Sidebar section reordering (the `TODO(customize-sidebar)`) waits: the XAML is hand-written and the current order is the safe default. Unverified plugin install already works for folder and zip installs behind the permission warning; the store part waits for the store.
- `keymap.json` keeps its own list (delete the file to get new defaults). Plugin registration waits for the slowest plugin (~1 s). Track links
  `nullwave://.../track/...` stay off by default and show "not supported". Last.fm stays optional.
- Palette not opening while Onboarding is open is the modal dialog, not a bug.

### Next, in order

1. Maintainer: say "commit" (split by topic: Rebuild fix, track editor, taskbar test and heading, docs notes) and approve the push.
2. Hand tests on Windows with a fresh build (TESTING.md): first the ones tied to today's work (cleanup preview, light taskbar, chapter split, Rebuild after the fix).
3. Find the unidentified intermittent test (run the suite 10 times, keep the failing name).
4. Pairing on two real machines: LAN, then Tailscale.
5. Build the small items, then notifications, then unverified plugin install.
6. Before a release: manual tests, a `release.yml` dispatch on the branch, then the tag (the gate checks the version).

### Standing rules

- No commit or push until the maintainer says so; one commit per topic; no AI trailer; push through the gh login, never Git Credential Manager.
- Never open `.env` or touch API keys or `~/NullWaveDev` real data. Do not change the look of the main window. Layouts must adapt to the window size.
- After each task: build, then `dotnet test tests/NullWave.Tests`. Do not kill the maintainer's running `NullWave.exe`.

## Handoff (18-Dec-2026): history

**State:** branch `dev/v0.6.6`, committed by topic and pushed on 18-Dec. Release of v0.6.6 is about 20-Dec. Only the
tip of the pushed commits is known to build: shared files (`Locales*.cs`, `MainViewModel*.cs`) were not split.

**Update, 19-Dec-2026 late (since committed):** UI unslop pass on top of `512b025`: rounder track rows, calmer type (sentence case, SemiBold, US spelling), flat playlist header, no watermark icon in Settings, isolation pill only on third-party plugins, "Needs setup" tooltip on the amber dots, plain "Experimental" label, radii from theme tokens (new `RadiusControl` 8 px). README pictures retaken on the dev data (TrueBlack theme restored). CHANGELOG 0.6.6 is dated `20-Dec-2026` (the file uses DD-Mon-YYYY) and the draft note is gone. 2107 tests pass, Debug and Release build clean, dev smoke 77 of 78 (the seeded-track playback step). **Left for the maintainer:** commit by topic, CI, `release.yml` by hand on the branch, update a real 0.6.5 install, merge to `main`, tag `v0.6.6`, check the draft, publish; then set the ROADMAP v0.6.6 row to "Shipped 20-Dec-2026".

**Second discussion, 21-Dec-2026 (full notes in docs/FUTURE-DESIGN.md):** Subsonic server moved to v0.8.0 with no accounts (generated per-device keys, plus OpenSubsonic apiKey auth); portable mode analyzed, not scheduled; sidebar upgrade = dynamic sections, pin limit 6; website on GitHub Pages reading the same signed plugin index as the app (hybrid install link later, about 0.7.2); track fingerprinting and song recognition built together, fingerprint columns first; density modes and Christmas Rose are the two top 0.7.0 priorities; every idea needs a written spec before work starts.

**First store plugin (21-Dec-2026, committed 1fa275d and 8dc091f):** `plugins/store/NullWave.Store.SomaFm` (SomaFM stations from the public channel list, no key, not bundled), `plugins/store/Pack-StorePlugin.ps1` and `plugins/store/README.md` (release steps). `SomaFmStorePluginTests` runs pack, sign (throwaway key), verify-index, ReadIndex and install on every build; a one-off live run out of process returned real SomaFM stations. A second store plugin `NullWave.Store.LautFm` (laut.fm search and top stations, keyless) and `StoreChainTests` (two plugins, update, downgrade, tamper) followed. Owner steps left: sign-package with the real key, upload the zip as a NullWave-plugins release, add the entry, sign-index. Playback of the .pls streams was not tested.

**Install channels and ideas (21-Dec-2026):** docs/FUTURE-DESIGN.md sections 10-16 cover two similar apps (Sonara, Sonora), install source detection, a SignPath pipeline, WinGet, AUR, nightly channel, Flatpak, icon packs, settings export and developed versions of the Sonara ideas. Proposed order is in section 9. Built since: install source detection (12a). WinGet (12c): 0.6.6 submitted as winget-pkgs PR 513610, CLA signed, in review. AUR (12d): draft only. The owner decides the rest. Handoff: docs/HANDOFF.md.

**Install source detection (21-Dec-2026, committed f2a7bda, CI green):** `Helpers/Platform/InstallSource.cs` detects once at start, in this order: Flatpak (`FLATPAK_ID` or `/.flatpak-info`), a package's `install-source` file next to the executable (its first line names the package, e.g. `aur`), AppImage (`APPIMAGE`; before Velopack because a Velopack AppImage also reports itself installed), Velopack (`UpdateManager.IsInstalled`; `IsPortable` gives PortableZip; WinGet counts as Velopack), `Dev` (runs from a `bin` folder next to `NullWave.csproj`), otherwise portable zip (Windows) or tar.gz (Linux). Self-update stays for every Velopack build, including the Windows Portable.zip, which already updated itself (owner decision 21-Dec-2026); Flatpak and packages see "Updates come from Flathub / your package manager" with the version and no download link; the Linux tar.gz keeps the GitHub link. Shown in About ("Installed from") and Copy diagnostics ("Install Source: Aur (aur)"). Tests: `InstallSourceTests`. No new network address.

**Saved language lost on restart (21-Dec-2026, committed b02dde5):** onboarding opens on every start until it is completed, and its constructor set the language from the OS, so a language picked in Settings was replaced at the next start (not the dev launcher, which only passes `--dev --home`). `Preferences.Language` now defaults to "" (empty shows English, as before); `SettingsViewModel.HasChosenLanguage` tells onboarding a choice exists, and only then is the OS language skipped. Test: `SettingsViewBindingTests.Onboarding_keeps_a_language_the_user_already_picked`.

**Russian labels and sidebar width text (21-Dec-2026):** the Settings nav says "Разработчикам" (was cut off); theme-mode card titles and the profile-frame warning now wrap (Grid instead of a horizontal StackPanel, which never wraps); the sidebar-width description matches the code (180 / 240 / 300 px).

**Christmas Rose theme (21-Dec-2026, committed 22-Dec-2026):** docs/FUTURE-DESIGN.md section 18. Owner answers: full palette in Light and Dark; TrueBlack keeps black surfaces and takes only the accent; About keeps the daisy art. `ThemeService.ChristmasRoseDark` / `ChristmasRoseLight` are root overrides chosen by `SurfacePaletteFor` (TrueBlack first), swapped on mode, accent and OS light/dark changes. `AccentPalette.Compute` takes an optional page colour; only the edition passes one (its Hover), so other accents are unchanged (tested). `CodenameAccent` is Christmas Rose (#D4819A / #B5C43F); Oxeye Daisy is the last base colour and the About 14-tap reward still gives it. December logo egg (`ChristmasLogoEgg`, session only). Static Frost scene and Christmas Rose preset. Tests: `ChristmasRoseTests`, `ChristmasRoseApplyTests`.

**Density modes (21-Dec-2026, committed 567f91d, CI green):** spec in docs/FUTURE-DESIGN.md section 17 (17i: every window). `ThemeService.DensityTable` holds 36 keys plus 2 row-font keys for four levels (super-compact switch, Compact, Comfortable, Relaxed); `ApplyDensity` writes them in one batch to the app resources, so every window, dialog and popup changes live. Shared styles in `Themes/ControlStyles.axaml` (buttons, chips, inputs, combo items, menus, tabs, icon and play buttons, banners, separators, panel headers) now read keys; Settings tabs, What's New and 16 dialogs use page and dialog edge keys; album and artist cards and sidebar icons scale. Comfortable keeps today's look except the row margin (8,5 → 8,4) and player bar (90 → 92). Row fonts follow the Font size setting (floor 11 px). Labels: "Cozy" shows as "Relaxed" (stored value unchanged), the section is called "Density". Tests: `DensityTests`. Owner decisions taken as proposed: fonts stay with Font size; super-compact stays a switch.

**Release banners (21-Dec-2026):** owner will make hand-made flower posters in Affinity for release pages, social preview and the website; rules in docs/FUTURE-DESIGN.md section 5b. Fingerprint schema step 13 is built (22-Dec-2026); no more schema changes in 0.7.0. Owner has no opinion yet on SignPath vs Setup.exe being unsigned.

**Third discussion, 21-Dec-2026 (details in docs/FUTURE-DESIGN.md):** AcoustID lookup is opt-in with a plain explanation (what is sent, to whom, when); only file/download recognition is promised, microphone mode is an experiment; free github.io site address, no custom domain; Easter eggs may unlock local-only hidden badges; fingerprint schema in 0.7.0, working feature about 0.7.2. Checked: Velopack has a self-updating portable zip but its in-zip update behavior is untested; Velopack signs during `vpk pack` while SignPath is asynchronous with manual approval, so SignPath needs a prototype before applying; AcoustID's 3 requests per second figure is unconfirmed (throttle to one per 350 ms).

**Decisions from the 21-Dec-2026 discussion:**
- **v0.7.0 drops Discord Rich Presence and portable mode.** Easter eggs stay in 0.7.0. (Portable mode here means a *single-folder* mode where settings, library and keys live next to the exe so a USB stick carries everything; today the Windows portable zip and Linux tar.gz exist as downloads but still store data in the user profile. Not planned now.)
- **Sidebar:** no full redesign. Pinning playlists/saved searches and drag reorder of items already exist (ROADMAP Phase 29 ticks). What is missing is reordering/hiding whole sections (Filters, Sources, Folders, Unpinned are hardcoded, see `TODO(customize-sidebar)` in `Views/Controls/SidebarView.axaml`). Treat "sidebar upgrade" as: section reorder/hide, pin limit and unpin UX, collapse state remembered, keyboard reorder. Replaces the "Full sidebar redesign" row.
- **Website** for v0.7.0 together with the proper plugin system (plugin store page + docs). Needs a decision on hosting (docs/IMPROVEMENT-RESEARCH.md row H) and the store index host.
- **Song recognition:** wanted, prepare for or after v0.7.2 (AcoustID + Chromaprint fingerprint, 1 request/s, free key; MusicBrainz for the result).
- **Subsonic server (explained):** an opt-in, LAN-only server inside NullWave that speaks the Subsonic/OpenSubsonic API (v1.16.1), so existing phone and desktop apps (Feishin, Supersonic, Symfonium style clients) can browse and stream the library from the PC. Needs auth, TLS or LAN-only binding, and string ids. Large work, no 0.7.x slot yet.
- **Badges ideas:** locked badges with progress bars and unlock toasts (planned), badge categories/filters in the profile, rarity or tier levels, a "next badge" hint on Home, share a badge card image. Keep badge pinning (signed) rules intact.

**Feature inventory for discussion, 21-Dec-2026** (from README + ROADMAP "Never started"):
- Already in the app: link/local import, Albums/Artists, search operators, playlists + M3U, multi-select, Files page; LibVLC player, sleep timer, crossfade (experimental), audiobooks, radio, media keys/MPRIS/gamepad; mood playlists with local Ollama; MusicBrainz/Deezer/Wikipedia/Last.fm metadata; themes, accents, wallpapers, densities, EN/RU; backups, maintenance tools, encrypted keys; plugins; pairing; streaks/badges.
- Planned 0.7.0 (UI): density modes, Christmas Rose, full sidebar redesign, onboarding extras, Smart Features tab redesign, empty states, larger text, press feedback/staggered rows.
- Planned 0.7.0 (other): better metadata, update channel, ILibraryStore, unverified plugin install, music-search plugin interface, Discord Rich Presence, portable mode, accessibility pass, security items (connect-time guard, image caps, pairing attempt limit), more Easter eggs, SignPath.
- Later: Subsonic server, track editor/duplicate resolver, library sync, TV mode, locked badges with progress, reorderable sidebar, Files Browser v2, song recognition, game-aware music, multiple outputs, voice search, notification router, reset tiers.
- Hidden until 0.7.0: lyrics, command palette, expanded audio, multi-source search.

**Standing project rules (moved here from assistant memory, 21-Dec-2026):**
- Everything built for a later release stays hidden behind `DevMode.ShowV07Features` until it is tested; the audio system (equalizer, ReplayGain, output device, mono) and lyrics (LRCLIB, off by default) were hidden that way in 0.6.6 and unhide in 0.7.0.
- A user plugin never replaces or changes a built-in plugin and gets no built-in API keys. Store signing, the plugin index repo (`ZenQuantDev/NullWave-plugins`, SHA-256 object format) and publishing are the maintainer's steps; never read or copy the private store key.
- No public betas. NullWave is described openly as AI assisted. Keyless free providers are the default; keyed ones are opt-in (Last.fm lookups need a paid Pro key and stay a user choice).
- Windows and Linux only (no macOS). No paid code signing.
- The maintainer ticks docs/TESTING.md and docs/HOME-TESTS.md; do not tick boxes for them.
- Commits: one per topic, no AI attribution lines, only when asked; push with the GitHub CLI login if the credential manager hangs (`GIT_TERMINAL_PROMPT=0 git -c credential.helper= -c 'credential.helper=!gh auth git-credential' push origin <branch>`).
- Docs dates are DD-Mon-YYYY; time in code is UTC (`DateTime.Now` is banned by analyzer RS0030).

**Update, 21-Dec-2026 (last changed 22-Dec-2026; current next steps are at the top of docs/HANDOFF.md):**

Added 22-Dec-2026 (committed): sidebar upgrade (pin limit 6, section reorder/hide/reset, fold memory for Filters and Sources) and hidden badges with four Easter eggs (Christmas logo, Night Owl, Konami, `Null` playlist cover). Details in ROADMAP.md and FUTURE-DESIGN 6 and 8. Tag coverage count built (FUTURE-DESIGN 19b).

**Built in the night of 22-Dec-2026:** plugin store card, website v1 (preview only), keyboard reorder of sidebar sections, "Run setup again", translation table, two more eggs. What is left is at the top of docs/HANDOFF.md.

Added 22-Dec-2026 (pushed): unfinished downloads continue at the next start, a question before closing while songs download, optional tray icon, failed downloads list, File > Send to phone, Find duplicates by sound. Also a switch for test versions (FUTURE-DESIGN 23). Artist folders for the library's own downloads were built later that day, and after them the cover editor (FUTURE-DESIGN 24, visible with `--dev`) and fixes to cover trimming. Later still: a native Windows tray menu and a city search for the weather. The owner tested all of this by hand the same day (docs/HANDOFF.md, "Already checked").

**Owner answers, 22-Dec-2026 (FUTURE-DESIGN 19g, 20f, 21g, 22g):** metadata: measure first, then decide; better tags for existing features, no new smart playlists yet; genre and year only as tags, no new columns. Store: raw file in the index repo only, no jsDelivr; update checks off by default; radio plugins only in 0.7.0. Website: github.io from `site/` here, no Plugins page until the in-app store is checked, docs reuse `GUIDE.md`. Schema: one step 13 with four columns (changed later on 22-Dec-2026: no `Year`), last in 0.7.0; filling jobs wait for 0.7.2.

Done (committed in 7c55733):
- All dependencies updated in `Directory.Packages.props`: Avalonia family + Headless 12.2.2, ppy.SDL3-CS 2026.1217.0, QRCoder 1.10.0, Serilog 4.4.2, Sinks.Console 6.1.2, Sinks.File 8.0.0 (major), ProtectedData and System.Drawing.Common 10.0.16 (kept on the 10.x line; 11.x is .NET 11), TimeProvider.Testing 10.11.1, Test.Sdk 18.13.0, xunit runner 4.0.2. Notices updated (THIRD-PARTY-NOTICES, LICENSES/README, component license files renamed to the new versions, ROADMAP/GUIDE version mentions). Debug and Release builds 0/0, 2107/2107 tests passed before the cache cleanup. Dependabot PRs #19/#20/#21 must be closed after this is pushed.
- ROADMAP: new 0.7.0 rows for density modes, Christmas Rose theme, better metadata, SignPath.
- NuGet cache on the maintainer PC (`~/.nuget/packages`, was 8.3 GB of old versions, mostly old runtime packs) cleared with `dotnet nuget locals all --clear`; it refills on the next restore (about 1 GB).

Next (in order): (1) re-check the app visually after the Avalonia 12.2.2 bump (dev tool, maximized + normal), compare the component license texts of QRCoder 1.10.0 and SDL3-CS (only versions were renamed, text not re-diffed) and the SDL3 native version; (2) commit by topic when asked, close PRs #19-#21; (3) density modes redesign; (4) Christmas Rose theme: palette from the flower (white petals with pink flush, green-yellow stamens, dark leaves) mixed with winter, but not all white with red, e.g. spruce green + frost grey-blue + candle gold + dusty rose; static visuals only, no snow; (5) metadata research: smart playlists are small because tracks have little tag data. Candidates, all keyless: MusicBrainz tags/genres (1 request/s), ListenBrainz, Deezer public API, iTunes Search API, AcoustID for untagged files; check which plugins already fill genre/year before adding anything; (6) SignPath: apply only after the repo has a release and MFA is on; steps: apply, add the attribution line to README, sign Windows files before Velopack packing (verify `vpk pack --signParams` in the Velopack docs), every request approved by hand; SmartScreen reputation is not guaranteed; (7) unhide lyrics, command palette, audio features, plugin system; pairing in 0.7.1; user runs docs/TESTING.md.

**Update, 20-Dec-2026:** v0.6.6 is **published** (tag `v0.6.6`, release page in the v0.6.5 style but short). `main` has everything; work continues on `dev/v0.7.0`.

- **Release names (decided 20-Dec):** the git tag is plain (`v0.7.0`). The GitHub release title adds a codename: `NullWave v0.7.0 - "Name"`. **Major** releases (0.5.0 Blue Orchid, 0.6.0 Oxeye Daisy, 0.7.0 ...) are named after a **flower**, and the flower also gives the signature edition its colors. **Minor** releases (0.7.1, 0.7.2 ...) are named after a **painting** (the wallpapers already in the app: Starry Night, The Great Wave, Impression Sunrise, Starry Rhone, The Fighting Temeraire, Earthrise). Topic words like "Foundations" or "Launch Readiness" are not names; 0.6.6 and older keep theirs in the history.
- **v0.7.0 plan (maintainer, 20-Dec):** deadline about 2-3 Jan 2027; nothing is unhidden before the maintainer has tested it. In: lyrics, command palette, all audio features, the full plugin system, a new flower codename and a Christmas theme, and every dependency update (Avalonia 12.2.2 first, as one combined bump; the three Avalonia Dependabot PRs get closed after). **0.7.1:** the full pairing system (trusted devices/friends, one-click sharing of track links, more researched later). **0.7.2-0.7.3:** quality-of-life features. No v0.6.7. The old ROADMAP/PLANS task lists need a clean rethink: much of them is already done.
- **Decided:** no macOS release (no hardware, no money; the macOS job is gone from `release.yml`). No paid signing; free Windows signing through the SignPath Foundation is being prepared (see docs/CODE-SIGNING-POLICY.md). The plugin store key is real; the private half is on the maintainer's PC.
- **Contributors:** only the maintainer should author commits. Dependabot PRs are not merged directly (the bot would become the commit author): apply the bump as a normal commit and close the PR. The one early exception (gitleaks-action 3.0.0) stays. A second GitHub account must commit with the same author e-mail (`git config user.email`) so GitHub counts it as the same person; it also needs write access and goes through pull requests like any other change.
- **Known weak spot:** smart playlists are often the same or hold 2-5 tracks, because tracks carry too little metadata (genre, mood, year). Candidate work: MusicBrainz/ListenBrainz enrichment (see docs/IMPROVEMENT-RESEARCH.md B).

**Update, 19-Dec-2026 night:** everything from the evening block below is now **committed and pushed** (7 topic commits plus one test fix, `55b09da`); CI is green on Ubuntu, Windows and the secret scan. The Ubuntu test `Leaving_the_keys_step_saves_the_typed_key` had failed because a machine without a secret service keeps keys for the session only; it now reads the window's own key store. New research on improving existing features and on free hosting (Cloudflare, Vercel, GitHub Pages) is in [IMPROVEMENT-RESEARCH.md](IMPROVEMENT-RESEARCH.md); that file is committed with the docs pass. Still the maintainer's: run TESTING.md, merge to main, set the release date, tag, approve `release.yml`. **Look pass (uncommitted, 19-Dec):** tooltips like menus, sidebar rings, one yellow star, sortable Files columns, row-virtualized Albums/Artists, bright icons in light theme, profile editor as overlay. Build, Release build and 2107 tests pass; README screenshots library-dark, library-light and audio-dark were retaken (now-playing and playlist-dark are from before the look pass).

**Update, 19-Dec-2026 evening:** all of this is local (since committed, see above).
Debug and Release builds have 0 errors and 2102 tests pass.

- **Done today:** six-step onboarding redesign (Appearance like Settings, new dependency detection, Guide link); holiday greeting switch; Last.fm scrobbling off by default;
  file-picker titles; co-artist "loading" fix; sidebar polish and Create-new popup; smart playlists with their own icons, correct page title and a single header icon;
  MusicBrainz retry for short rate-limit answers (`PluginHttpHandler`); audio status lines corrected after the maintainer listened; dev tool screenshot waits for the UI.
- **MusicBrainz, what the log showed:** the 503s come from MusicBrainz's shared limit (`X-RateLimit-Zone: global` or `search-shed`, `Retry-After: 1`), not from NullWave's rate. About half of requests were refused even at 1.2 s spacing.
- **Fixed after that (19-Dec):** `RememberTried` is skipped when any provider call failed during the run (`ProviderCaller.Failures`); sidebar filters (Favorites, Recently Added, sources) open the Library from any page (was blank on Playlists).
- **Tested by the dev channel on a scratch home (60 seeded tracks):** smoke run 77 of 78 steps pass (the one failure is "a library track plays": seeded tracks have no audio file); light and dark sidebar; setup window steps 1 and 3 in light. 2103 unit tests pass, Debug and Release build clean.
- **Still open:** maximized and Russian were not re-checked for the setup window after the last wrap fixes; the new README pictures need the maintainer's look.
- **Maintainer to do:** [TESTING.md](TESTING.md) (section "New on 19-Dec" is the shortest start), then commit, CI, merge to `main` (this also makes the Guide link in setup work), CHANGELOG date, tag.

**Update, 19-Dec-2026 (earlier; it overrides older lines below):**

- **State:** `dev/v0.6.6` is pushed up to `b600496` and CI is green (Ubuntu, Windows, secret scan, Windows smoke test). Local at that time, since committed:
  the folder tidy-up (loose dialogs, windows and services moved into folders, namespaces `NullWave.Views.Dialogs/Windows/Controls`),
  the blocking CI smoke step, a post-build smoke step in `release.yml` (non-blocking, never run), `CommandFeedbackAuditTests`, and two
  new toasts (Delete API keys, Delete logs). 2055 tests pass. Commit them by topic when the maintainer says so.
- **Maintainer to do:** [HOME-TESTS.md](HOME-TESTS.md) on Windows and Fedora (start Claude Code on Fedora from [LINUX.md](LINUX.md)
  sections 4 and 7); send the screenshot changes noticed; answer the open questions at the end of HOME-TESTS.md.
- **Built since 18-Dec:** paired-device access levels (read only, ask, full; host side and tests; picker hidden until v0.7.0),
  README screenshot tool (`--screenshots`), release notes draft ([RELEASE-NOTES-0.6.6.md](RELEASE-NOTES-0.6.6.md)), foundations for v0.7.0
  that nothing uses yet (`NotificationRouter`, `Tailscale`, `RemoteControl`, `StoreSafety`; table in [PLANS.md](PLANS.md#roadmap-leftovers-how-to-build-them-and-how-to-test-them-19-dec-2026)).
- **Checked on 18-Dec:** a library of 5k and 10k tracks (no UI stall); the dev-channel smoke test (77 steps, 0 failures, also on CI).
- **Corrections:** near-gapless and the loudness scanner were built on 14-Dec (hidden; listened to by the maintainer 19-Dec: most of it works) - older lines that say "not built" are wrong.
  Open items 1, 2 and 5 below are fixed. The README still has only the two Appearance pictures: the new ones need the maintainer's own dev data.
- **Still open:** the unverified-plugin install warning, native notifications, signing, macOS `.dmg`, near-gapless and loudness: one close listening test,
  Tailscale pairing between two real machines (TESTING.md and this file disagree), keyring entries and `nullwave://` after a wipe.

**Built** (details in [CHANGELOG.md](../CHANGELOG.md)): Albums and Artists pages with one header for playlist, album
and artist, playback that stays inside the open list, "Review" for files read with title and artist swapped, redesigned
radio catalog, cut or split (with "Listen to"), duplicates and online search dialogs (online search is hidden until
v0.7.0), password-protected backups, accessibility and plugin stability fixes, dead code removed, and the findings of
two code reviews.

**Verified:** 2026 tests pass. By hand on scratch data: the new pages with a wallpaper in dark and light, list playback,
"Review" writing title and artist into files, the details panel closing when its track is removed, YouTube preview,
"Listen to the cut".

**Not verified by hand:** the review fixes (crossfade with a very short next track, removing a queued track from a
playing list, backup file ending, Play button hover), hold-to-confirm buttons, SoundCloud preview from the search
window, "Find albums" online, the open boxes in [TESTING.md](TESTING.md). Check the CI run of the push.

**Open:**

1. Folder import and the watched folder do not split "Song - Album" endings; adding files through the Add box does.
2. A preview that ends by itself leaves the stop icon or "Stop listening" showing until the next click.
3. Albums page takes about 200 ms to open; not measured properly.
4. Waiting on the maintainer: the GitHub website link, the song recognition route, whether "Wipe everything" keeps
   `downloads` in a custom data folder, marking [RELEASE-FEATURES.md](RELEASE-FEATURES.md).
5. Flaky on CI: `PluginFixTests.A_blocking_initialize_does_not_hold_the_window` failed once on Ubuntu (1918 ms, limit 1000) and
   passed on rerun. Its limit is tight for a loaded runner.

**Maintainer decisions, 18-Dec (after the handoff above):**

- v0.6.6 also ships the keymap editor, gamepad support, the wallpaper features (slideshow, focal point, scenes, playlist
  cover), a partial device pairing, and all bug fixes. Not yet answered: track editor, mix splitting, command palette
  (see [RELEASE-FEATURES.md](RELEASE-FEATURES.md)).
- Wipe everything wipes everything, without exceptions (the safety copy in Documents is still being discussed).
- Plugin store index: GitHub Pages and the repo, both (not built; v0.7.0).
- Streak: the "no freeze in the last 7 days" rule is dropped (it already is in code); one freeze if a day was missed.
  The rest of the freeze logic is being discussed.
- Built 18-Dec (uncommitted, 2034 tests pass): Wipe everything now sends songs to the Recycle Bin (never a hard delete; a
  song that cannot be moved stays), includes songs in a download folder outside the data folder, and has three choices
  next to the button (save a copy first, keep my songs, keep my settings and profile). The pending-wipe marker carries
  what to spare. Not checked: keyring entries and the `nullwave://` registration after a wipe.
- Streak rework (built 18-Dec): one automatic freeze per ISO week, plus one shield banked at every 30 days in a row
  (held: 1 at most). The 14-day shield and the repair window are gone.
- Plugin store hosting (for v0.7.0, nothing in the app yet): the signed `plugins.json` + `.sig` is published in the repo
  `ZenQuantDev/NullWave-plugins` and mirrored on GitHub Pages; the app reads Pages first, the repo second. Needs both
  hosts in `NetworkHosts.cs` and `PRIVACY.md`, and an index version that only goes up. Pages address: a project site
  `zenquantdev.github.io/NullWave/` needs no new repo; `zenquantdev.github.io` alone needs a repo of exactly that name.
- Fedora: the maintainer will run Claude Code on the Fedora side; start from [LINUX.md](LINUX.md) section 4 and 7.
- T3 Code: unknown to this session; what it is and what "fully working with NullWave" means is still to be said.
- Maintainer tests on Linux too.
- Fixed 18-Dec (uncommitted): a wipe of a custom data folder left `removed-files.txt` behind; the inbox now splits
  "Song - Album" endings; a preview that ends by itself resets its stop button; the plugin timing test has a wider margin.

**Behaviour to know:** "Review" changes title and artist in files (only if the tag-writing setting allows); the album is
kept in the library only. A preview shows "LIVE STREAM" in the player bar because it plays like radio. YouTube
previews ask for m4a first: the webm address answers 403 to the player.

## Release plan and next work (17-Dec-2026)

**Done:** everything up to `07ffa6c` is pushed to `dev/v0.6.6` and passed CI on Windows and Ubuntu: new logo,
contrast and motion work, library fixes (removed tracks stay removed, half-copied files, bulk-remove question,
swapped-tag duplicates), offline fixes, taskbar progress, mix split without a YouTube key. The "built with AI assistance" note is in README, About and the changelog.

**Releases (maintainer, 16-Dec):** v0.6.6 about 20-Dec: bug fixes, some audio improvements and a list still to come.
v0.7.0 about 2-3 Jan 2027, the bigger one. No public betas. The older "everything ships as v0.6.6" line is left as is
for now; keep building and fixing.

**Suggested path to 20-Dec:** list of 0.6.6 features (17th), no new features after the 18th, run `release.yml` by
hand (it publishes nothing; 18-19th), update a real 0.6.5 install to that build and check the library survives (19th),
merge to `main`, tag, check the draft, publish (20th). One code base; give each held-back feature a target version
beside `DevMode.ShowV07Features`.

**To decide:** which audio features ship; the rest of the 0.6.6 list; who tests on Linux.

**GitHub page (checked 17-Dec):** the DeepWiki badge is on `main` and the About text is set. The README on this
branch reaches GitHub with the merge to `main`.

**Database safety (17-Dec):** built: a `before-<version>` backup when the app version changes; no cover cleanup
when the library cannot be read; a damaged library (unreadable file or pages) is set aside and the newest good backup
restored; damaged copies no longer count as backups; `profile.json` is written atomically; schema 12 tokenizes the paths
0.6.4 libraries skipped (their `LastPlayed` stays local time on purpose: converting twice would shift correct values).
Every backup has a `.settings.zip` beside it (settings, profile, badges, shortcuts, profile pictures, chosen covers;
never keys); restore validates first, refuses newer databases, and keeps what it replaced as `before-restore-*`.
Not tried on a real 0.6.4 library. These are for v0.6.6 (maintainer, 17-Dec).

**Plugin system plan (17-Dec, from a code read):**

1. Stability, for v0.6.6 (built 17-Dec): a plugin that blocks can freeze the window (`ProviderCaller`, `CanImport`), hang exit
   (`ShutdownCoreAsync`) or stop all plugins registering (constructor without a time limit); a non-radio store plugin
   is dropped without a problem row; an unknown kind would fail the whole store index. Then fix the stale docs.
2. Store, for v0.7.0 (key made and public half in the app; index repo `ZenQuantDev/NullWave-plugins` started, SHA-256
   object format): URL, download, browse/install/update UI, rollback
   protection, yank. NuGet publish of Contracts and Testing (maintainer) so the template builds outside the repo.
3. Later: discovery providers wired to the player, child RPC for non-radio kinds, Linux confinement, unverified
   installs (needs legal text).

**New ideas (maintainer, 17-Dec), after v0.6.6:** song recognition, music for the running game (maybe an overlay),
voice search, accessibility (first fixes built 17-Dec). Scoped in [ROADMAP.md](../ROADMAP.md) Phase 34 with research 15-17. Also built 17-Dec: password-protected backups (visible) and online search (hidden).

**Look at later (noted 17-Dec):**

- Avalonia 12.2 (we are on 12.1.4, 12.2.2 is current per `dotnet list package --outdated`): upgrade after 0.6.6.
  [Release post](https://avaloniaui.net/blog/release-12-2); check the GitHub release notes for breaking changes.
- YouTube "Sign in to confirm you're not a bot" (seen 16-Dec on test downloads): options are a PO Token provider plugin
  for yt-dlp ([guide](https://github.com/yt-dlp/yt-dlp/wiki/PO-Token-Guide), e.g. bgutil-ytdlp-pot-provider, third-party
  code, not guaranteed) or browser cookies (NullWave already has the setting).
- `release.yml` rehearsal by hand, a little later.

**Next, in order:**

1. Gate everything not in 0.6.6.
2. Done 17-Dec: the library is backed up before a new version first opens it.
3. Release workflow rehearsal and upgrade test; the open boxes in TESTING.md.
4. Offline pass with the network off.
5. Polish from UX-REVIEW.md: loading placeholders, keyboard pass, fonts, README screenshots.
6. v0.7.0: plugin store download and tab, unverified-plugin install, notifications, factory reset, library
   reorganise with undo, Files browser v2.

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
| D3 | Wallpapers | Bundle one default scene: the 6 paintings already shipped (about 2.4 MiB; cap: 6 images, 5 MB; since 23-Dec-2026 10 images with the winter set, still 5 MB), with licence and attribution metadata tracked per image, so first run works offline. Serve the full 48-image catalog by runtime download, cached on disk, with attribution metadata. | [05](RESEARCH.md#research-05-multi-image-wallpaper-scenes-3-to-10-photos-per-scene) |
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
| D15 | P2P order | First: library sync between two NullWave apps, across the internet (not only LAN). Phone library sync later, without a NullWave phone app. **Changed 23-Dec-2026:** reconnect, remote and sending first, sync later ([PAIRING.md](PAIRING.md)). | F26-27 |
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
> [PROJECT-STATE.md](#nullwave-project-state) and the Handoff at the top of this file.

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
  `build-release.ps1 -Rid linux-x64` in the release workflow. Flatpak planned later (docs/FUTURE-DESIGN.md 12f, 21-Dec-2026).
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
| Clipboard "Add this link?" toast | Owner question 22-Dec-2026, see HANDOFF.md. Resurface deferred clipboard pre-fill as a toast                                                                                                   | High      |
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

