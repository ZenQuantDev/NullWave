# Design notes for 0.7.0 and later (started 21-Dec-2026)

> Purpose: keep the 21-Dec-2026 discussion so the work is easy to start later. Every item has a goal, a design, risks and open questions. Items marked **UNVERIFIED** were not tested. Parts are built since then; the section headings and `ROADMAP.md` say which. Owner decisions are in docs/PROJECT.md.

Contents: 1 Track identity and fingerprinting - 2 Song recognition - 3 Subsonic server (v0.8.0) - 4 Portable mode - 5 Website and plugin hosting - 6 Sidebar upgrade - 7 Badges - 8 Easter eggs - 8b Languages and tools - 9 Order of work - 10 Sonara ideas - 11 Sonora ideas - 12 Install channels and signing (SignPath, WinGet, AUR, nightly, Flatpak) - 13 Icon packs - 14 Settings file - 15 Sonara ideas developed - 16 Other recommendations - 17 Density modes - 18 Christmas Rose - 19 Better metadata - 20 Plugin store and index - 21 Website v1 - 22 Fingerprint schema

## 1. Track identity and fingerprinting (foundation, build before song recognition and Subsonic)

**State, 24-Dec-2026 (0.7.1): built.** "Find duplicates by sound" keeps the fingerprint of each song (`SoundMatcher.SavedPrintAsync`, folder `sound` in the data folder, about 8 KB for a song of 4 minutes), so a second check reads only new or changed files. "Identify by sound" in the song menu (`SongIdentifier`) asks AcoustID, shows the names, and saves only what stays ticked, together with `AcoustId` and `MbRecordingId`.
- FFmpeg makes the fingerprints, so neither `fpcalc` nor AcoustID.NET is needed.
- The `Fingerprint` column stays empty: it would put every fingerprint into memory with the library. The MusicBrainz id is the better key anyway, because two encodings of a song have different fingerprints.
- **Hidden until the maintainer registers NullWave** (free, acoustid.org/new-application) and puts the key into `SongIdentifier.AppKey`. AcoustID says to ship this key with the app, so it is not a secret.
- **From 1 Jan 2027 AcoustID also wants a key of each user** (free, acoustid.org/api-key). It goes into Settings > API keys. AcoustID is free for non-commercial use and for open-source apps.
- Not built: identifying new imports by itself, a list of all songs without tags in Maintenance, covers from the Cover Art Archive, the "possible mismatch" warning.
- Checked with made-up answers and a real fingerprint from FFmpeg. **Not checked with the real service: that needs the key.**

**Today:** `Track.Id` is a random `Guid` made on this install (`Models/Library/Track.cs`). The same song on two PCs has two ids, and the same song in two formats is two tracks. That blocks sharing links, sync, Subsonic ids and good duplicate detection.

**Plan:** add stable, optional keys on each track and never replace `Id`:
| Field | What | Cost |
|---|---|---|
| `ContentHash` | SHA-256 of the file bytes (exact duplicates, integrity) | cheap, read the file once |
| `Fingerprint` | Chromaprint string (same song in any format/bitrate) | needs `fpcalc` or a managed port, a few seconds per file, background job |
| `AcoustId` / `MbRecordingId` | ids from AcoustID and MusicBrainz | one lookup per track, 1 request/s politeness |
| `TrackKey` (computed) | best available: MB recording id, else fingerprint hash, else content hash | none |

- Run as a low-priority background job with a progress row in Maintenance, resumable, skipped on battery saver. Store in new columns (migration with backup, like earlier schema changes).
- Uses: dedupe across formats, share links that find the song on another PC, sync matching, stable Subsonic string ids, scrobble matching, and **metadata enrichment** (AcoustID -> MusicBrainz recording -> genres/tags/year) which is the planned fix for the small, identical smart playlists.
- Chromaprint is LGPL 2.1: ship `fpcalc` as a separate executable with its license text in LICENSES/ and THIRD-PARTY-NOTICES, do not link statically. A managed port (AcoustID.NET on NuGet) exists; its license was not found, check before use. **UNVERIFIED.**
- AcoustID needs an application API key registered by the maintainer (free for non-commercial use per a secondary source; confirm on acoustid.org). The key is the app's, not the user's, but treat it like other keys: not in the repo, see PRIVACY.md for the new network address.
- Privacy: fingerprints are sent to acoustid.org; make it opt-in with a clear line in PRIVACY.md and the first-run lookup dialog.

**Code check (21-Dec-2026):** the database migrates by numbered steps in `Services/Database/DatabaseService.Migrations.cs` (`CurrentSchemaVersion` is 12; each step is one `ALTER TABLE`, repeat-safe, written with a backup first). The fingerprint work is one new step (13): four nullable text columns on `Tracks` (`ContentHash`, `Fingerprint`, `AcoustId`, `MbRecordingId`) plus matching `Track` properties and an index on `ContentHash`. **Not implemented yet on purpose:** raising the schema version makes older builds refuse the database (`FromNewerVersion`), so bump it once, at the end of 0.7.0, together with any other schema change (badge, sidebar section or pin data live in preferences, not the database). Work list: model properties, migration step, `TrackKey` helper with tests (MB id > fingerprint hash > content hash), repository read/write, a test that opens a v12 database and upgrades it, backup restore of a v13 file in an older build gives the existing "newer version" message.

**Opt-in (owner decision 21-Dec-2026):** AcoustID lookups are off until the user turns them on, with an explanation first. Draft of the dialog and PRIVACY.md text:
- **What is sent:** a compact fingerprint of the audio (a numeric summary, not the song, it cannot be played back) and the track length. No file name, no path, no account, no device id.
- **Who gets it:** acoustid.org, then musicbrainz.org for the matching song details (name, artist, album, year, genres).
- **When:** only when you press "Identify" or turn on "Identify new imports"; never in the background without that switch.
- **What you get:** suggested tags that are shown to you and saved only after you accept.
- **How to stop:** one switch in Settings; already stored fingerprints stay on this PC and can be cleared in Maintenance.
- Fingerprints are computed on this PC (local, offline); only the lookup uses the network. The offline parts (content hash, duplicate detection by fingerprint) work without opting in.
- **Schema first (0.7.0), working feature about 0.7.2 (owner decision):** 0.7.0 adds the columns and the `TrackKey` rule; the job, lookup UI and PRIVACY.md text ship in 0.7.2.
- **Limits checked 21-Dec-2026:** the AcoustID FAQ says an application must register for its own client key; free for non-commercial use (secondary source: Wikipedia). The **3 requests per second** figure is only in the pyacoustid library code, not on an official page: throttle to 1 request per 350 ms and confirm on acoustid.org before release. AcoustID.NET (wo80) is a C# reimplementation of Chromaprint (netstandard2.0, newest NuGet version 2.5.0), its own license file was not found by search; the Chromaprint code is MIT except an FFmpeg-derived resampler (LGPL 2.1), so the whole is treated as LGPL 2.1. Read the LICENSE file in the repository before choosing it over the separate `fpcalc` program.

## 2. Song recognition (with fingerprinting; prepare for or after 0.7.2)

- **Files and downloads without good tags:** strong fit. Fingerprint -> AcoustID -> MusicBrainz, show the result for the user to accept (same "shown before saved" rule as other metadata).
- **"What is playing around me" (microphone or system loopback):** AcoustID is built to match whole tracks or long clips from the start, not a few seconds of noisy room audio like Shazam. Expect poor results. **UNVERIFIED, test with a prototype before promising it.** Free keyless alternatives for this do not exist; AudD and ACRCloud have limited free tiers with keys.
- Recommendation (owner agreed 21-Dec-2026): promise only "identify files and downloads" first; microphone mode is a later experiment.
- **Other uses of the same fingerprint work, cheaper than microphone listening:**
  1. "Identify" in Maintenance for every untagged file, shown as a list of suggestions with before/after tags.
  2. Identify on import for downloads with junk titles (opt-in switch).
  3. Duplicate finder across formats and bitrates ("same song as ... 320 kbps"). Built 22-Dec-2026 without stored fingerprints (`SoundMatcher`, compares on request); reuse the stored column once schema step 13 exists.
  4. Cover art fill from the MusicBrainz Cover Art Archive (free, no key) once the recording is known.
  5. Fill genre, year and tags to feed smart playlists, the original reason for the work.
  6. A "possible mismatch" warning when the tags say one song and the fingerprint says another.

## 3. Subsonic server (target v0.8.0)

**What:** an opt-in server inside NullWave that speaks the Subsonic API 1.16.1 plus OpenSubsonic extensions, so existing apps (Feishin, Supersonic, Symfonium-style clients) can browse and stream the library.

**Accounts: not required.** Subsonic clients ask for a username, but the server decides what it accepts:
- Legacy auth sends `u`, `t` (= md5(secret + salt)) and `s`. The server must know the secret to recompute the token, so store it encrypted (DPAPI / Secret Service like other keys). The "password" is a **generated device key** shown once (QR code or copy), the username can be anything.
- OpenSubsonic `apiKeyAuthentication` sends only an `apiKey` query parameter (spec says no username is needed; errors 42, 43, 44). Newer clients use it. **Support both.**
- So: no accounts, no cloud, one key per paired device, listed in Settings with last-used time and a Revoke button. Ties into the 0.7.1 pairing system (a paired device can be offered a key with one click).

**Safety defaults:** off by default; bind to private-range interfaces only; port chosen by the user; rate limit and lockout after bad keys; read-only by default (no deleting, no writing tags), optional "allow play counts and favorites back"; never serve files outside the library roots (path jail); TLS optional (self-signed with pinned certificate shown as a fingerprint, plain HTTP on the LAN by default, warn clearly); stops when the app closes or sleeps; Windows Firewall prompt explained before the first start.

**Effort (estimate, not measured):** about 15 endpoints cover most clients: ping, getLicense, getOpenSubsonicExtensions, getMusicFolders, getArtists, getArtist, getAlbum, getSong, getAlbumList2, search3, stream, download, getCoverArt, getPlaylists, getPlaylist, star/unstar, scrobble, getRandomSongs. Embedded HTTP: Kestrel (adds the ASP.NET shared framework, bigger install) or a small `HttpListener`/`TcpListener` handler (already planned for the LAN remote in PLANS.md). Read-only MVP about 2-3 weeks including tests with 2-3 real clients; full set with playlists, ratings, lyrics, cover scaling and transcoding about 5-6 weeks. Risk: every client has quirks, plan a test matrix.

**Ids:** clients want stable string ids; use `TrackKey` from section 1, so build fingerprinting first.

**Ideas to make it unique (not just another Navidrome):**
1. **Smart playlists as Subsonic playlists:** NullWave's mood, weather and time-of-day playlists show up in any client. Navidrome has no such thing.
2. **Keys per device with scopes and expiry** (e.g. "guest key for 2 hours, read only") instead of accounts.
3. **Pair by QR from the app** (no typing URL, key and username into the phone).
4. **Honest offline story:** the server shows which tracks are only links (not files) and skips them.
5. **Listening data stays with the owner:** client plays count into NullWave streaks and badges (opt-in), without sending anything elsewhere.
6. **Lyrics from the app's LRCLIB cache** via the `songLyrics` extension.
7. Later: Tailscale/WireGuard hint page for use outside the home, no port forwarding advice.

**Open questions:** Kestrel vs a small handler; transcoding (needs ffmpeg or VLC, maybe skip in v1); should clients write (favorites, play counts) by default; does it run only while the window is open or also from the tray.

## 4. Portable mode (not for 0.7.0; analysis only)

**Meaning:** one folder holds the app and all its data (settings, library database, covers, keys, logs), so a USB stick or a synced folder carries everything, and nothing is written to AppData or the registry. Today the Windows portable zip and Linux tar.gz exist as downloads, but data still goes to the user profile.

**Already helps:** `NULLWAVE_HOME` overrides the data folder (`Helpers/Paths/NullWavePaths.cs`), `Program.cs` already skips registry work on a portable run, `WindowsAppName` makes a "NullWave (portable)" shortcut, `PathHelper` stores paths as `token/relative` so a moved library survives.

**Design:**
- Detect portable mode when a file `portable.flag` (or a folder `data/`) sits next to the executable; then `DataDir` = `<exe folder>/data`. Same for AppImage (`<name>.AppImage.home` convention). A `--data-dir` argument and the existing env var stay for dev and tests.
- Never write: registry (`nullwave://` scheme, uninstall entries), Start Menu, autostart. Show "Portable" in About.
- **Keys:** DPAPI is bound to the Windows user and PC, so stored keys do not work on another PC. Portable mode needs a different store: a password-protected key file (the app already has password-protected backups) or "ask on every start".
- **Identity:** the signing key for profile cards is per machine (risk #3 in PLANS.md); a portable identity would travel with the stick. Decide if that is wanted.
- **Library paths:** music outside the stick breaks when the drive letter changes; offer "relative to the portable folder" and repair via the existing link and path repair tool.
- **Updates:** Velopack documents a self-updating portable zip (`MyAppId-Portable.zip`, generated by `vpk pack`) and its locator knows whether the app is portable. How `Update.exe` behaves inside an unpacked zip is not documented in what was found (21-Dec-2026): test with the real zip before relying on it. Fallback: "check for update" shows a link to download the new zip.
- Test list: copy folder to a second PC, change drive letter, read-only stick, folder with spaces and non-ASCII names, two copies running at once (single-instance lock must be per data folder).
- **Other recommendations:** an "Export my data" folder copy (already close to backups), and a "Move data folder" setting (useful for people with small system drives, easier than full portable mode).

### 4b. Code signing with SignPath and Velopack (checked 21-Dec-2026)

- Velopack signs files itself during `vpk pack` (`--signParams` for signtool switches, `--signTemplate` with a `{{file}}` placeholder; 10 files per call by default), because the Setup and Update programs are signed at different points of the build. Its docs say to get signing working on one binary first and to use absolute paths ([docs.velopack.io/packaging/signing](https://docs.velopack.io/packaging/signing)).
- SignPath works the other way: the build uploads an artifact, SignPath signs it and, for the free open-source tier, a maintainer approves each request by hand (see docs/CODE-SIGNING-POLICY.md). A synchronous `vpk` call that waits for a human is awkward, and vpk would call it several times per build. **Not tested.**
- Options to prototype before applying: (a) sign only our own binaries (NullWave.exe, DLLs) in the published folder through the SignPath GitHub action *before* `vpk pack`, accept that Setup.exe/Update.exe stay unsigned; (b) a `--signTemplate` script that submits to SignPath and waits; (c) sign the finished Setup.exe afterward and rebuild the update feed hashes. **Chosen after a trial on 23-Dec-2026: (a) plus Setup.exe signed after packing, see 12b.**
- SmartScreen: signing does not guarantee instant trust; reputation builds over time even for signed files (sources disagree, plan for warnings to stay at first). The certificate is issued to the SignPath Foundation, which then appears as publisher.
- Requirements and attribution line: unchanged, see docs/CODE-SIGNING-POLICY.md.

## 5. Website and plugin hosting

**Decisions:** website on GitHub (GitHub Pages), plugins mostly downloaded from the website, a hybrid with the in-app store is allowed but can wait until about 0.7.2.

**Recommended layout (one source of truth):**
- Repo `ZenQuantDev/NullWave-plugins` (already the planned name) holds `plugins.json` + `plugins.json.sig` (Ed25519, private key stays on the maintainer PC, public key already in the app) and plugin zips as **GitHub Release assets** with `sha256` in the index. The app can read the index from there (jsDelivr/raw) with no website needed.
- The website (Pages from the main repo `/site` folder or a separate `ZenQuantDev.github.io`) **reads the same `plugins.json`** at build time (GitHub Action regenerates pages when the index changes). No duplicate data.
- **Hybrid:** the website's "Install in NullWave" button opens `nullwave://plugin/install?id=...`; the app (scheme registration is planned, `UriSchemeRegistrar` exists) fetches the entry, verifies signature and sha256, and always asks for confirmation. If the app is not installed the button falls back to a plain zip download with the checksum shown. Browsing in-app store tab is the same index, so build one index reader.
- Unverified (third-party) plugins keep the warning flow already planned.

**What else the website can hold:** product overview with screenshots (README screenshots reused); download page that picks the OS and shows file names and SHA-256; documentation (user guide, keyboard shortcuts, FAQ, troubleshooting, Linux notes); changelog and release notes feed; **privacy page and code signing policy page** (SignPath requires a published policy, `docs/CODE-SIGNING-POLICY.md` is the draft); plugin directory and plugin developer docs (from `docs/PLUGINS.md`); wallpaper and translation catalog (both planned); a "verify a shared profile card/badge" page (offline check in the browser); roadmap and known issues page; security contact (SECURITY.md). Keep it static: no accounts, no cookies, no analytics (matches the app's privacy stance).
**Risks:** GitHub Pages limits (about 1 GB site, 100 GB/month soft); do not host plugin binaries on Pages, use Release assets; keep the signing key out of CI unless the secret is scoped to the index repo.
**Hybrid checker (built 21-Dec-2026, not yet in CI):** `tools/NullWave.StoreSign verify-index` (C#, shares `StoreSignature` with the app, tested by `StoreVerifyTests`) checks the index signature, each entry signature and, with `--download`, each package hash. The plugin index repo should run it in CI next to the small JavaScript structure gate once this is on `main`. The store tab rules live in `PluginStore`; the tool must follow them.

**Open questions:** custom domain (costs money) or the free `github.io` address; site languages (English first, Russian later); who writes the content.

## 5b. Release banners and key art (owner idea, 21-Dec-2026)

A poster series, one per major flower codename (Blue Orchid, Oxeye Daisy, Christmas Rose, then the next flowers), made by hand in Affinity (no generated images). Uses: GitHub release page header, repository social preview image (1280x640), website hero and release archive, wallpapers (later), About page. Not for inside the app (size).
- **Rules:** use only your own artwork, photos you took, or public-domain / CC0 botanical images (Wikimedia Commons, museum open-access collections); never reuse another designer's poster layout or flower cutouts, and keep a credits file listing each image source and license. Fonts must be free for commercial use (SIL OFL, for example Anton or Bebas Neue); add them to THIRD-PARTY-NOTICES if shipped.
- **Style:** same grid for every release (flower cutout, one tall condensed word, a small details row such as version and date), the release's accent colors from the theme, so posters and the signature edition match. Christmas Rose: the flower in its own tones with spruce, frost and candle gold, not white with red.
- **Files:** 2x PNG/WebP under about 400 KB each in `site/img/` (website) and the original Affinity file kept outside the repo; add the social preview through GitHub Settings (a manual owner step).
- **Open:** how to credit the maker in the repository (the maintainer), and whether the same art becomes an in-app wallpaper (separate licensing check per image).

## 6. Sidebar upgrade (0.7.0)

Pinning and item reorder already exist. Missing: the sections Filters, Sources, Folders and Unpinned are hardcoded (`TODO(customize-sidebar)` in `Views/Controls/SidebarView.axaml`).
- Model: `SidebarSection { Id, Order, Visible, Collapsed }` stored in preferences next to `NavItem`; defaults reproduce today's layout so nobody sees a change after updating.
- Reorder by drag (reuse the item drag code) and by keyboard (Alt+Up/Down); hide via a context menu or a small "Customize sidebar" panel; a "Reset sidebar" action.
- **Pin limit: 6** (owner range was 5-7), a constant. At the limit, pinning shows a message naming which one to unpin; existing users with more pins keep them but cannot add.
- Remember collapsed state per section. Tests: migration from old preferences, order persistence, limit, hidden sections never lose their data.

## 7. Badges (ideas, 0.7.0 or later)

Keep signed badge rules (pinned issuer, full-hash binding) unchanged. Candidates: locked badges with progress bars and an unlock toast (already planned); category filter in the profile; tiers (bronze/silver/gold) for counters like listening hours; a "next badge" hint on Home; a shareable badge card image (reuses signed profile cards). Each needs a one-paragraph spec before building (what counts, when it resets, what is shown if the app was offline).

## 8. Easter eggs (0.7.0; drafts, each still needs approval)

Rules: no data changes, no network, off the main path, respect reduced motion, translated, nothing that hurts performance, each documented here and in the tests (so they do not break silently). Existing: tap the version in About 7 / 14 / 21 times.
| Draft | Trigger | Effect | Notes |
|---|---|---|---|
| Konami on Now Playing | up up down down left right left right B A | the seek wave spells NULL once, then returns | one animation, reduced motion = a toast instead |
| Flower card | typing `rose` in the command palette (palette unhides in 0.7.0) | shows the codename card for this release | depends on the palette |
| Midnight | playing a track at 00:00 local time | a tiny moon icon on the logo until next launch | local clock, no storage |
| Christmas logo | clicking the logo 5 times in December | logo wears the Christmas Rose colors for the session | no particles, no snow |
| Hidden playlist cover | a playlist named exactly `Null` | uses a special cover | cosmetic only |
Decision (21-Dec-2026): eggs may unlock **hidden badges**. They are local-only and unsigned (they cannot be shared as verified), listed in the profile only after unlocking, never as locked entries with hints. Each needs an id, a trigger, a one-line description and a test.

**Built and committed 22-Dec-2026:** `BadgeKind.Hidden` in `badges.catalog.json` (no rule), `Preferences.HiddenBadges` (ids), `Helpers/Badges/HiddenBadges.cs` (`Unlock` records the id and shows one "Badge earned" toast; unknown ids and repeats do nothing). Profile `RefreshBadges` lists only unlocked hidden badges and never adds them to the "next badges" hints. Eggs wired: Christmas logo (`christmasrose`, from `SidebarView.OnLogoTapped`) and Midnight (`nightowl`, from the track-started hook in `MainViewModel`, local hour 0). **Differences from the draft:** Midnight covers the whole 00:00-00:59 hour (a single minute would be missed by most plays) and shows no moon on the logo yet. Tests: `HiddenBadgeTests` (kinds, hour rule, both languages). **Also built 22-Dec-2026:** Konami (`Helpers/Theming/KonamiCode.cs`, fed from `MainWindow.OnAnyKeyDown`; works on any page when no text box has focus, because the seek bar sits in the player bar on every page, not only on Now Playing; `WaveSeekBar.SpellNull()` draws NULL in 5x7 dots for 3 s; with reduced motion the toast `Toast_Konami` is shown instead; an extra wrong key restarts the code) and the `Null` cover (`Playlist.IsNullCover`, name exactly `Null`, case-sensitive: the sidebar tile, playlist list and page header show a circle-off glyph instead of a track cover; a cover the user picked still wins). Tests `EasterEggTests`. Checked on screen: Konami in the dev app (letters pale because the bar is idle). Not checked on screen: the `Null` cover, reduced-motion toast. Flower card and moon built 22-Dec-2026: typing `rose` in the command palette shows "NullWave 0.7 Christmas Rose" and opens About; the Midnight egg puts a small moon on the sidebar logo until NullWave closes (`ThemeService.ShowMoon`). Neither was looked at on screen.

## 8b. Languages and tools evaluated (21-Dec-2026)

- **Rattle** (Anthropic research preview, Rust-like, proofs down to machine code): rejected for now. Unmaintained, not production-ready, no .NET interop, and NullWave has no need for machine-code proofs. Revisit only for a tiny security-critical piece, never for the app or plugins.
- **Plugin index checks:** small JavaScript gate (fast, no setup) plus the C# `verify-index` tool that shares code with the app. TypeScript, Python, Go: no benefit here.
- **Scripting inside the app** (user scripts): not planned; if ever wanted, evaluate an embeddable .NET engine such as Mond or WattleScript (not tested).

## 9. Order of work (proposal)

0.7.0: dependency update (done), density modes, Christmas Rose theme, sidebar sections, easter eggs, metadata research -> first enrichment, website v1 + plugin index/store, SignPath application, fingerprint column foundation (schema only, job later if time allows). 0.7.1: pairing, track-link sharing. 0.7.2: fingerprint job + file recognition (opt-in, with the explanation dialog), hybrid install links. 0.8.0: Subsonic server, then portable mode and microphone recognition if still wanted.

Added 21-Dec-2026 (sections 12-16, proposals until the owner decides): 0.7.0: install source detection (12a), SignPath prototype with the test policy (12b), translation coverage test (16); embedded lyrics and save queue as playlist only if the owner says yes (15). 0.7.1: WinGet (12c), AUR (12d), nightly channel (12e), keep-awake and import tally (15). 0.7.2: silence trimming (15), settings export/import (14). 0.8.0 and later: Flatpak (12f), looks and player styles, icon packs (13), Listen Together and collaborative playlists (15).

## 10. Ideas from other apps: Sonara (read 21-Dec-2026)

Source: the README of github.com/Inventor365/Sonara (pasted by the owner; the code was not read). **Sonara is GPL-3.0 and NullWave is MIT: take ideas only, never code or assets.**

**How it differs from NullWave**
| | Sonara | NullWave |
|---|---|---|
| Platforms | Android, Android TV, Wear OS, Android Auto, macOS, Windows, Linux, web + browser extension | Windows and Linux desktop only |
| Stack | Kotlin Multiplatform, Compose, C++/ONNX DSP, React, Go backend | C#/.NET 10, Avalonia, LibVLC, SQLite |
| Music source | Streams YouTube Music (optional Google sign-in for Premium quality), local and lossless files | Local library first; links downloaded with yt-dlp; no streaming account |
| Accounts and servers | Guest mode works, but collaborative playlists need a Google login (OIDC) and a self-hosted Go server | No accounts, no NullWave server; plugins and pairing are local |
| Social | Listen Together rooms, collaborative playlists with roles and contributor attribution | Profile cards, badges, pairing (0.7.1 plan) |
| Packaging | APK, dmg/pkg, exe/msi/portable, AppImage/deb/rpm | Setup.exe, Portable.zip, AppImage, tar.gz (Velopack) |
| Extras | Beat-matched automix (ONNX), word-synced lyrics from 12 providers, motion artwork, 6 themes with own icons, 8 player styles | Mood/weather AI playlists, plugins with a signed store, wallpapers, gamepad, streaks |

**Ideas worth taking (fit NullWave's rules: local-first, no accounts, free keyless)**
1. **Embedded lyrics first** (USLT/SYLT in MP3, LYRICS in FLAC/M4A): offline, private, no request to LRCLIB. Today `LyricsService` only asks providers. Small; fits the 0.7.0 lyrics unhide.
2. **Save queue as playlist** (queue removal already has Undo). Small, 0.7.x.
3. **Themes as complete looks:** each look brings its colors, type and optionally an icon, and **every effect has its own switch, heavy ones off by default**. Matches the Christmas Rose plan (no snow) and the density work.
4. **Player styles** (alternative Now Playing layouts such as a lyrics stage or a big clock): later, after the density modes.
5. **Small personal switches:** total duration instead of time left; keep the PC awake while playing (Windows `SetThreadExecutionState`, Linux idle inhibit); plain pages instead of artwork-tinted ones.
6. **Import tally:** after a playlist import show matched / missing / downloaded per source. NullWave already has playlist import providers.
7. **Listen Together without a server:** room code or QR on the LAN, host-locked or open queue, clock sync. This is the "Campfire" row in docs/PLANS.md; build it on the 0.7.1 pairing, not on accounts.
8. **Collaborative playlists without accounts:** roles (editor/viewer), expiring and revocable invites, "added by" attribution signed by the device key instead of a Google profile, a short activity list. After pairing and sync exist (0.8.0+).
9. **Smarter transitions:** start with cheap ones (skip leading/trailing silence, match loudness) before any beat matching; ONNX beat tracking is heavy for older PCs.
10. **Release and docs habits:** a README troubleshooting section (for example, the AppImage needs FUSE2 on Ubuntu 24.04+: `libfuse2t64` or `--appimage-extract-and-run`); a "Copy log" next to the player for bug reports (NullWave has "Copy diagnostics" only in Settings > Help); later an `.rpm` for Fedora.
11. **Website:** a "looks" preview by link (`?look=winter`), a tour and an install guide page; fits section 5.

**Not for NullWave:** Google sign-in or any account, a hosted backend, YouTube Music Premium cookie sign-in and stream extraction inside the app (terms risk), Spotify Canvas / Apple motion artwork (third-party assets), macOS builds, Android apps.

Developed into designs in section 15.

## 11. Ideas from other apps: Sonora by sonorahq (read 21-Dec-2026)

Source: the README of github.com/sonorahq/sonora (pasted by the owner; code not read). GPL-3.0 or later: ideas only.

**What it is:** a native streaming client (Rust, Zed's `gpui` renderer) for macOS, Linux and Windows that plays YouTube Music (its own `ytmusic-rs` client) and local files. 21 languages with a coverage table, adaptive themes, romanized lyrics, four interchangeable icon sets.

**Differences from NullWave**
- It streams and **refuses downloading** ("not a piracy tool": no decrypted streams, no ripping, subscriptions respected). NullWave downloads links with yt-dlp and keeps a local library. Our stance lives in DISCLAIMER.md; a short, plain statement like theirs at the top of the README would help.
- Native Rust UI vs our Avalonia/.NET; they ship macOS too (with a paid Apple Developer ID), we do not.
- They have a Discord + Matrix community, nightly builds and an install counter; we have GitHub only.

**Ideas worth taking**
1. **SignPath in practice:** a comparable open-source music player already ships Windows builds signed through the SignPath Foundation from GitHub Actions, and its README carries the code-signing section (attribution line, reviewers, approver, link to the privacy policy). That is the exact shape of our `docs/CODE-SIGNING-POLICY.md`; it makes the SignPath application more realistic. The Velopack packing question (section 4b) still needs our own prototype.
2. **More install channels, cheapest first:** WinGet manifest (free, fits Windows; needs a stable download URL and SHA-256 per release), Flatpak (best for Fedora and other distros; sandbox permissions for music folders need care), an AUR `-bin` package. Repology then lists them. Snap and Nix are lower priority.
3. **Nightly / pre-release channel:** matches the existing "stable / pre-release update channel" row; a `nightly` tag rebuilt from `dev/*` with its own Velopack feed.
4. **Translation coverage table** generated into the README between markers (`<!-- i18n:start -->`), counted from `Locales.cs` vs `Locales.ru.cs`; a test can keep it true like DocsTruthTests. Good groundwork for community translations.
5. **Icon packs:** interchangeable icon sets, each with its license next to it. Low priority; NullWave uses Material Icons.
6. **Declarative settings:** a documented settings file that can be pre-filled (their Nix module). For us: a documented `settings.json` import/export for power users and the portable mode.
7. **Community:** GitHub Discussions first (already on); Matrix or Discord only if people ask.

**Not for NullWave:** a YouTube Music streaming client inside the app, macOS builds, install counters that phone home (would conflict with PRIVACY.md unless opt-in).

Developed: items 1-3 in section 12, item 4 in section 16, item 5 in section 13, item 6 in section 14.

## 12. Install channels and signing (designed 21-Dec-2026; 12a built, 12c submitted, 12d drafted, the rest not built)

Rules, state and steps per store: [PUBLISHING.md](PUBLISHING.md).

One shared piece first, then each channel. Order by cost: install source (small) → SignPath prototype → WinGet → AUR → nightly → Flatpak (largest).

### 12a. Install source: the app knows how it was installed (build first)

Every channel below needs this. Today `UpdateService` only knows Velopack `IsInstalled` true/false (false = "check without updater" and show a link).
- `enum InstallSource { Velopack, PortableZip, AppImage, TarGz, Flatpak, Winget, Aur, Dev }` in `Helpers/Platform`, detected once at start:
  - Flatpak: env `FLATPAK_ID` is set or `/.flatpak-info` exists.
  - AUR or another package: a file `install-source` next to the executable, written by the package (`aur`, `deb`...). Any distro package uses the same file, so no per-distro code.
  - Velopack installed → `Velopack` (WinGet installs the same Setup.exe, so it is Velopack too; see 12c).
  - Otherwise the existing portable checks (zip, tar.gz, AppImage), `Dev` for `dotnet run`.
- Rules from it: self-update only for `Velopack` and `AppImage`. For `Flatpak` and `Aur` the update card says "Updates come from Flathub / your package manager" and only shows the new version number. Portable keeps today's link. The yt-dlp updater keeps working everywhere because it writes into the data folder.
- Shown in About and in "Copy diagnostics". Unit test: detection order with fake env and files.
- No network address changes; PRIVACY.md stays as is.

### 12b. SignPath signing pipeline (prototype; apply only after the owner decides)

What the owner must do once: apply at signpath.org (OSI license MIT is fine), turn on MFA for GitHub and SignPath, publish docs/CODE-SIGNING-POLICY.md on the website, add the attribution line to the README. A comparable player (Sonora, section 11) ships this way.
SignPath works only from a trusted build: the GitHub Action uploads an artifact, SignPath checks it came from our workflow, a person approves, the action downloads the signed files ([docs.signpath.io/trusted-build-systems/github](https://docs.signpath.io/trusted-build-systems/github)).
Planned workflow for `release.yml`, Windows jobs only:
1. `dotnet publish` (as today in `build-release.ps1`), then `actions/upload-artifact` of the publish folder.
2. `signpath/github-action-submit-signing-request` (pin the commit, as other actions are pinned) with `wait-for-completion: true`, a long `wait-for-completion-timeout-in-seconds` (manual approval; the old default 600 s is too short) and `output-artifact-directory: signed`. The SignPath artifact configuration signs only our own files: `NullWave.exe`, `NullWave*.dll`, plugin DLLs. Third-party DLLs are not signed by us (Foundation rule: sign only what the project builds).
3. `build-release.ps1` gets a `-PublishDir signed` switch so `vpk pack` packs the signed folder instead of publishing again.
4. Setup.exe and Update.exe come from Velopack. First prototype leaves them unsigned (option a in 4b). Then a second signing request for `Setup.exe` after `vpk pack`. **Tried 23-Dec-2026** with a throwaway certificate in Windows Sandbox (x64, self-contained): our 20 files signed before packing, `Setup.exe` after it; it installed, started and updated from 0.7.0 to 0.7.1 (`Update.exe apply` with a local package), and our files were still signed afterwards. `Update.exe` inside the package stays unsigned. SHA256SUMS must be written after the second signing. Not tried: SignPath itself, ARM64, the framework-dependent installer, SmartScreen.
5. Test policy first: SignPath offers a test-signing policy with a test certificate; prototype on `dev/*` with it, so no approvals and no real certificate are used.
- Linux files are not signed (SignPath Foundation is for Windows Authenticode here); SHA256SUMS stays.
- Conditions read again on signpath.org/terms, 23-Dec-2026: every signed file needs the same product name and product version (done for the plugins in `plugins/Directory.Build.props`; checked: 20 files, all "NullWave" with the app's version);
  the words "Code signing policy" on the home page and on the download/release pages, with the attribution line, the roles and the privacy policy; the project must already be released in the form that is signed; MFA for GitHub and SignPath; every release approved by hand.
  The publisher shown by Windows is SignPath Foundation, not ZenQuant. The application form could not be read without a browser.
- **Put off by the owner, 23-Dec-2026.** It is free, but SignPath also judges the project's reputation and may refuse anyone. HardwareVisualizer (190 stars) was refused after about six weeks because it had no
  independent reviews, articles or community discussions ([report](https://zenn.dev/shm_7ec/articles/signpath-oss-code-signing?locale=en)). Apply when the website is online and NullWave has a few of those. Until then releases stay unsigned, with SHA256SUMS.
- Done when: a test-signed Setup.exe installs, updates from the previous version, and `Get-AuthenticodeSignature` shows our exe signed.

### 12c. WinGet (smallest public channel)

- Package id `ZenQuantDev.NullWave`, manifests in microsoft/winget-pkgs, added by a pull request there (the first one by hand, review takes days).
- Installer: the **self-contained** Setup.exe (x64 and arm64), `InstallerType: exe`, `Scope: user`, silent switch `--silent` (Velopack documents `-s/--silent`; it also stops the app from starting after install). `UpgradeBehavior: install`. The framework-dependent channel is left out because the WinGet test machine has no .NET runtime.
- Updates: Velopack keeps self-updating as today; `winget upgrade` simply runs the newer Setup.exe. **Check:** that Velopack updates the version in the Windows "Apps" entry after a self-update, or `winget list` will show the old version (not tested).
- Automation after the first approval: `.github/workflows/winget.yml` runs on "release published", skips drafts, pre-releases and a missing `WINGET_TOKEN` secret, and calls `wingetcreate update ... --submit`. The secret is a **classic** token with `public_repo` (steps in `packaging/winget/README.md`). Has not run yet.
- **Started 21-Dec-2026:** manifests for 0.6.6 in `packaging/winget/manifests/z/ZenQuantDev/NullWave/0.6.6/` (same layout as winget-pkgs), `winget validate` passes. Windows "Apps" entry of a Velopack install: key `NullWave`, publisher `NullWave` (read from the owner's PC). **Tested 21-Dec-2026 in Windows Sandbox** (winget-pkgs `SandboxTest.ps1 -Unattended`, x64): `winget install --manifest` exit 0, the Apps entry reads NullWave 0.6.6 / publisher NullWave, `winget list --name NullWave` shows `ARP\User\X64\NullWave 0.6.6` (it appears under its Apps id until the package is accepted into winget-pkgs; `list --id ZenQuantDev.NullWave` finds nothing before that, which is expected), NullWave.exe from `%LocalAppData%\NullWave\current` started and was still running after 20 s with its window titled NullWave. Microsoft's own ARP-compare step errors in a fresh Sandbox (their script, `$originalARP` is null) and ends the script before a `-Script` block runs, so run checks with `-MapFolder <manifest folder> -Script` and no `-Manifest` (the script installs itself). Not tested: arm64, an update from an older version. **Submitted 21-Dec-2026:** [microsoft/winget-pkgs pull request 513610](https://github.com/microsoft/winget-pkgs/pull/513610); contributor agreement (CLA) signed and passed; waiting for the validation pipeline and a reviewer (22-Dec-2026).
- Unsigned installers are accepted but Microsoft's virus scan may flag one; SignPath (12b) lowers that risk. README gets `winget install ZenQuantDev.NullWave`.

### 12d. AUR `nullwave-bin` (Arch and Manjaro)

- A PKGBUILD in its own AUR git repo: downloads `NullWave-<v>-Portable.tar.gz` from the GitHub release, checks its SHA-256 from SHA256SUMS, installs to `/opt/nullwave`, a `/usr/bin/nullwave` link, the `.desktop` file and icons, and writes `install-source` = `aur` (12a).
- `depends=(vlc ffmpeg)`, `optdepends=(yt-dlp)`; matches the Linux build, which plays through system VLC.
- **Draft written 21-Dec-2026:** `packaging/aur/` (PKGBUILD for 0.6.6 with the release hashes, `nullwave-url.desktop` named like the file the app writes so the menu shows one entry, README with the push steps). Not built with makepkg (no Arch machine here).
- Update by a small script after each release (version and hash). Needs an AUR account; **owner decision**. Fedora users stay on the AppImage; an `.rpm` stays an idea (section 10, item 10).

### 12e. Nightly / pre-release channel

- Velopack channels already exist (`--channel`). Add a scheduled workflow (once a day, only if `dev/*` changed) that builds with version `0.7.0-nightly.<yyyyMMdd>` and channel `nightly`, and publishes a GitHub **pre-release** tagged `nightly` (replaced each time; old nightly assets deleted so the repo does not grow).
- The app's "Update channel: Stable / Pre-release" setting (planned 0.7.0 row) maps Pre-release to the `nightly` Velopack channel. Switching back to Stable waits for the next stable version (no downgrade).
- Never pushed to WinGet, AUR or Flathub.

### 12f. Flatpak / Flathub (most work; after the others)

- Runtime `org.freedesktop.Platform` 24.08, SDK extension `org.freedesktop.Sdk.Extension.dotnet10` (on Flathub, community built). Flathub builds from source offline, so `flatpak-dotnet-generator.py` writes the NuGet source list (docs show .NET 8; adjust for 10, **not tested**).
- **LibVLC is the hard part:** the sandbox has no system VLC. Options: build libvlc as a module in the manifest (long build, but other Flathub apps do it), or the VLC Flatpak's libraries (not a shared runtime, so no). Plan for building it.
- **ffmpeg:** the `ffmpeg-full` extension gives libraries, not the `ffmpeg`/`ffprobe` programs NullWave calls; bundle a small ffmpeg build in the manifest. **yt-dlp:** bundle the zipapp (python3 is in the runtime) or let the existing updater download it into the data folder.
- Permissions: `--share=network`, `--socket=wayland`, `--socket=fallback-x11`, `--socket=pulseaudio`, `--filesystem=xdg-music` (other folders through the file portal), `--own-name=org.mpris.MediaPlayer2.NullWave` (media keys), `--talk-name=org.freedesktop.secrets` (API keys), `--device=all` only if gamepads need it (SDL; check `--device=input` on newer Flatpak).
- Data lives in `~/.var/app/<id>/`; first run offers to import from the old `~/.local/share` data folder (one copy, never move).
- App id needs a domain we control: `io.github.zenquantdev.NullWave` fits the free github.io site. Flathub also needs AppStream metadata with screenshots and release notes (reuse README screenshots and RELEASE-NOTES).
- **Flathub and AI (read 23-Dec-2026, https://docs.flathub.org/docs/for-app-authors/requirements):** the manifest must not contain AI-generated or AI-assisted content, and AI must not open the pull request or write its text or replies.
  AI-written code in the app must be disclosed (which parts, roughly how much); reviewers may refuse. So the owner writes the manifest and the pull request; a session may explain and research, but must not draft them.
- **Other channels** (Scoop, Copr, Chocolatey): [PUBLISHING.md](PUBLISHING.md).
- Self-update off (12a). Update PROJECT.md 4.6 "Flatpak not planned" when this starts.

## 13. Icon packs (designed, low priority: 0.8.x or later)

Today icons are `Material.Icons.Avalonia` kinds used directly: about 115 different kinds in AXAML and 95 in code. A pack system needs one indirection first; that is the real cost.
1. **Semantic names:** a static `AppIcon` list (`Play`, `Pause`, `Library`, `Radio`...) mapping to geometry. Today's Material kind stays the default for each name. A markup extension `{icon:Icon Play}` and a code helper replace `MaterialIconKind.X` gradually; a test fails if any AXAML still uses a raw kind once migration ends.
2. **Packs:** each pack is a folder `icons/<pack>/` with one SVG path per semantic name plus `LICENSE`. Candidates with MIT-compatible licenses: Lucide (ISC), Phosphor (MIT), Tabler (MIT). A missing icon falls back to Material, so a pack can be partial.
3. **Setting:** Appearance > Icons, live switch (icons re-resolve on change like the theme does). Stroke packs need one stroke width per density mode.
4. Plugins may ship packs later (same folder format, no code).
- Not before: density modes and the "looks" work (section 10 item 3), so icons are changed once.

## 14. Settings file (verdict: mostly already there)

- Settings live in `prefs.json` (about 140 values) plus `keymap.json`, `profile.json`, `badges.json`; `SettingsSnapshot` already zips them into every backup and `EncryptedBackup` protects them with a password. A Nix-style declarative file does not fit a desktop app with one user.
- What is still worth adding (small): **Export settings / Import settings** in Settings > Advanced, reusing `SettingsSnapshot` without the library database. Import rules: never import API keys or the profile signing key, skip folder paths that do not exist on this PC, ignore unknown names, clamp numbers to valid ranges, keep a copy of the current settings first (Undo). Use: moving to a new PC, sharing a setup, portable mode later.
- Optional for power users: a `defaults.json` next to the executable (or in a portable folder) applied only on first start. Only if someone asks.

## 15. Sonara ideas developed (from section 10)

Each has goal, logic and where it hooks in. Sizes: S = a day, M = a few days.
1. **Embedded lyrics first (S). Built 22-Dec-2026** (`FileLyrics`; "Save lyrics into file" not built). Turned off, the file is still used when no online source has lyrics. Plan was: `LyricsService` asks providers only. Add a first step: read the file's own lyrics (TagLib: MP3 USLT, FLAC/OGG `LYRICS`, M4A `©lyr`; synced SYLT or LRC text with timestamps is parsed by the existing LRC parser). Found → use it, no network. Setting "Prefer lyrics in the file" (on). Optional "Save lyrics into file" writes provider lyrics into the tag after a backup of the file, off by default. Tests: each format, synced vs plain.
2. **Save queue as playlist (S). Built 22-Dec-2026**, also as a button in the queue header; the song playing now is not part of it. Plan was: Queue context menu and Ctrl+S on the queue: name dialog (default "Queue <date>"), creates a normal playlist with the current order, skips radio items, toast with "Open". Reuses playlist creation code.
3. **Looks with per-effect switches (M, with density and Christmas Rose).** A "look" = palette + optional font + optional icon pack (13) + effects. Each effect (blur, glow, animated wallpaper, cover tint) has its own switch; heavy ones default off on weak hardware (the hardware detector already exists). Christmas Rose becomes the first look.
4. **Player styles (M, later).** Now Playing layouts as separate views over the same view model: Default, Lyrics stage (big synced lyrics), Clock (time + small cover), Minimal. A setting picks one; the keyboard cycles.
5. **Small switches (S each):** "Show total length instead of time left" (one formatter); **Keep PC awake while playing: built 22-Dec-2026** (`KeepAwake`, Settings > Audio, off by default; Linux uses only the ScreenSaver call, no logind) (Windows `SetThreadExecutionState(ES_SYSTEM_REQUIRED)` while playing, Linux `org.freedesktop.ScreenSaver.Inhibit` / logind inhibit over D-Bus, released on pause and exit); "Plain pages" (no artwork tint).
6. **Import tally (S). Built 22-Dec-2026** (`ImportTally`: a message with a "Copy missing list" button, no dialog; plugin links, M3U and YouTube lists). Plan was: After a playlist import: matched in library / downloaded / missing, per source, with "Copy missing list". `PluginImportService` already knows each result; this is a summary dialog.
7. **Listen Together on the LAN (L, after 0.7.1 pairing).** Host makes a room (code + QR), only paired devices join; queue host-locked or open; sync by host clock offset (ping 5 times, take the median), clients seek when drift > 300 ms. Plays only files every device has (matched by the fingerprint key, section 1), otherwise the host streams over the existing Subsonic-style server (0.8.0). No internet server.
8. **Collaborative playlists without accounts (L, 0.8.0+).** Playlist changes as signed entries (device key, as profile cards), merged by time; roles editor/viewer; invites expire and can be revoked. Needs pairing and sync first.
9. **Smarter transitions (M). Skipping silence built 22-Dec-2026** (`EdgeSilence`, behind `ShowV07Features`; decodes only the first and last 10 s; not between songs of one album; silence at the start is skipped only when the next song is known: always, except with shuffle). Plan was: `LoudnessScanner` already lowers loud tracks and `LevelEnvelope` reads levels over time with ffmpeg. Add: skip leading and trailing silence (from the envelope: first and last point above a threshold, max 10 s each) when crossfade or gapless is on. No beat matching (ONNX too heavy).
10. **Troubleshooting and "Copy log" (S).** README section (AppImage FUSE2 on Ubuntu 24.04+, VLC missing on Linux, SmartScreen warning) and a "Copy log" item in the player's error toast reusing "Copy diagnostics".
11. **Website looks preview:** later, with section 5.

## 16. Other recommendations (from both apps and this review)

- **Translation coverage table (S):** a test counts keys in `Locales.cs` vs `Locales.ru.cs` and fails if the README table between `<!-- i18n:start -->` and `<!-- i18n:end -->` is wrong; the table shows percent per language. Groundwork for community translations.
- **"What NullWave is not" (S):** two lines at the top of the README and DISCLAIMER.md: local-first, no accounts, downloads only what the user may download. Sonora's plain statement works well.
- **Repology:** once WinGet and AUR exist, a Repology badge in the README shows every package for free.
- **No install counters:** GitHub release download counts are enough; nothing in the app reports installs.

## 17. Density modes (0.7.0) (spec 21-Dec-2026, waiting for the owner)

**Goal.** Comfortable, Compact, Cozy and the super-compact switch should look clearly different on every main page, not only in the track list. Nothing new to pick: the same three cards and the same switch in Settings > Appearance.

### 17a. What exists today (checked 21-Dec-2026)
- Settings: `Preferences.TrackRowStyle` ("Comfortable" default, "Compact", "Cozy"; the cards say "44px - relaxed", "32px - dense", "56px - spacious") and `Preferences.CompactMode` (the super-compact switch, overrides the row style). Both are also set by looks (`LookFile`), appearance presets (MidnightOled and FocusMinimal use "Compact") and Reset appearance.
- `ThemeService.ApplyDensity` writes 17 keys. Defaults sit in `Themes/Shapes.axaml` and equal Comfortable. Values today:

| Key (used in) | Super-compact | Compact | Comfortable | Cozy |
| --- | --- | --- | --- | --- |
| `TrackRowHeight` (row MinHeight: TrackListView, PlaylistsView) | 30 | 32 | 44 | 56 |
| `RowMargin` (same rows) | 8,1 | 8,2 | 8,5 | 8,8 |
| `RowArtSize` (rows, FileBrowserView) | 22 | 24 | 40 | 48 |
| `RowTitleSize` / `RowSubSize` | 12 / 11 | 13 / 11 | 15 / 12 | 16 / 12 |
| `MiniPlayerHeight` / `MiniArtSize` (player bar) | 78 / 44 | 90 / 52 | 90 / 52 | 96 / 52 |
| `NavTileSize` / `SidebarNavPadding` (sidebar) | 28 / 10,3 | 32 / 12,4 | 36 / 12,4 | 40 / 12,6 |
| `NavPadding` (Settings nav buttons) | 10,3 | 12,8 | 12,8 | 12,10 |
| `QueueRowHeight` / `QueueArtSize` | 36 / 28 | 48 / 40 | 48 / 40 | 48 / 40 |
| `DetailArtHeight` (track details) | 140 | 220 | 220 | 220 |
| `CardPadding` / `CardMargin` (settings cards) | 16,14 / 0,0,0,10 | 20 / 0,0,0,16 | same | same |
| `SectionLabelMargin` | 0,16,0,8 | 0,24,0,12 | same | same |
| `SettingsHeaderHeight` | 64 | 84 | 84 | 84 |

- Measured in the dev app (40 seeded tracks, 1280x780): track-row pitch 35 / 39 / 54 / 72 px; sidebar row pitch 42 (super-compact) and 48 (others). So the track list already changes; everything else hardly does.
- Why the rest looks the same: Compact and Cozy only touch the track rows, the sidebar tile and the player bar; queue, details, cards, section labels and the Settings header change only with super-compact. Albums and Artists cards (`CollectionsView`, fixed 156 px), the page header and toolbar, sidebar icons (fixed 20 px) and every font outside the rows use fixed values. `RowTitleSize`/`RowSubSize` do not follow the Font size setting.
- Live switching already works for all keys except `SettingsHeaderHeight` (2 `StaticResource` uses in `SettingsWindow.axaml`). No test covers `ApplyDensity`.

### 17b. Proposed values
One level from the two settings: super-compact switch on = SuperCompact, else the row style (Cozy is shown as "Relaxed" if the owner agrees, the stored value stays `Cozy`). Sizes (heights, widths, art) are multiples of 4; paddings and margins are multiples of 2 (except the 1 px super-compact row margin); font sizes are whole pixels.

| What (key) | Super-compact | Compact | Comfortable | Relaxed |
| --- | --- | --- | --- | --- |
| Track row min height (`TrackRowHeight`) | 28 | 32 | 44 | 56 |
| Row spacing (`RowMargin`, vertical) | 8,1 | 8,2 | 8,4 | 8,8 |
| Gap between title and artist (new `RowTextSpacing`, now 2 fixed) | 0 | 2 | 2 | 2 |
| Target row pitch (measured, ±2) | 32 | 40 | 52 | 72 |
| Row art (`RowArtSize`) | 24 | 28 | 40 | 48 |
| Row title / secondary (`RowTitleSize` / `RowSubSize`) | 12 / 11 | 13 / 11 | 15 / 12 | 16 / 13 |
| Album and artist card (new `CollectionCardSize`, now 156 fixed) | 120 | 136 | 156 | 184 |
| Queue row / art (`QueueRowHeight` / `QueueArtSize`) | 32 / 24 | 40 / 32 | 48 / 40 | 56 / 48 |
| Track details art (`DetailArtHeight`) | 140 | 180 | 220 | 260 |
| Player bar / art (`MiniPlayerHeight` / `MiniArtSize`) | 76 / 44 | 84 / 48 | 92 / 52 | 100 / 60 |
| Sidebar tile (`NavTileSize`) | 28 | 32 | 36 | 40 |
| Sidebar icon (new `NavIconSize`, now 20 fixed) | 16 | 16 | 20 | 24 |
| Sidebar row padding (`SidebarNavPadding`) → row pitch | 8,0 → 36 | 12,0 → 40 | 12,4 → 52 | 12,8 → 64 |
| Settings nav padding (`NavPadding`) | 8,4 | 12,4 | 12,8 | 12,12 |
| Card padding (`CardPadding`) | 12 | 16 | 20 | 24 |
| Card gap (`CardMargin`, bottom) | 8 | 12 | 16 | 20 |
| Section label (`SectionLabelMargin`) | 0,16,0,8 | 0,20,0,8 | 0,24,0,12 | 0,28,0,16 |
| Settings header (`SettingsHeaderHeight`) | 64 | 72 | 84 | 96 |
| Body / secondary / headers (`FontSizeBody` 14, `FontSizeSm` 12, `FontSizeHeading` 24 at Medium) | unchanged: the Font size setting owns them (question 1) | | | |

Comfortable keeps today's look except the row spacing (8,5 → 8,4), the player bar (90 → 92) and What's New (24 all round → 24,20). The row pitch is set by the two text lines, not by the minimum height: that is why super-compact needs no gap between title and artist and a 1 px row margin. `Shapes.axaml` defaults stay equal to Comfortable so the first frame matches.

### 17c. How it applies
- One table in `ThemeService` (same pattern as `FontScaleTable`): level → every key. `ApplyDensity` builds a dictionary and writes it with one `SetItems` call, as `ApplyAccentCore` does, so the window lays out once.
- Every use is `DynamicResource`: change the two `SettingsHeaderHeight` uses; the two new keys replace the fixed 156 in `CollectionsView` and the fixed 20 in `SidebarView`. Nothing restarts; virtualized lists re-measure on their own.
- Callers stay as they are: the two setters in `SettingsViewModel.Preferences.cs`, `ApplyAll`, looks, presets and Reset appearance.

### 17d. Must stay readable
- No text below 11 px at Medium font size; row fonts follow the Font size multiplier too (today they do not), with 11 px as the floor.
- Click targets at least 24x24 px (WCAG 2.2 target size): row star and menu buttons, sidebar rows, player buttons. Player bar at 76 px must still fit the 40 px play button, the seek bar and the times.
- Russian labels are longer: no fixed text widths; sidebar labels trim with a tooltip; check the narrow sidebar (180 px) with Relaxed.

### 17e. Checks (owner, by hand)
Each level x light and dark theme x English and Russian: maximized, normal (1280x780) and small (the minimum window size). Pages: Library, Albums, Artists, Playlists, Files, Radio, Now Playing (track details and queue), Profile, Settings. Also: a switch while music plays and while a long list is scrolled; a look file and a preset that set Compact.

### 17f. Tests to add
- Every level sets every density key (no key forgotten, no extra key).
- Every key is ordered SuperCompact ≤ Compact ≤ Comfortable ≤ Relaxed.
- Sizes are multiples of 4, paddings multiples of 2 (Comfortable may keep today's 7 and 9 px); row fonts ≥ 11 at every Font size.
- `Shapes.axaml` defaults equal the Comfortable row.
- Every density key in `.axaml` is used as `DynamicResource` (a text scan like the existing architecture tests).
- Headless row-pitch test: not built (headless UI tests are order-dependent on Linux CI); measured by hand in the dev app instead.

### 17g. Risks
- Fixed sizes outside the keys (the 40/128/176/312 px values in `CollectionsView`, page header, toolbar) keep pages partly the same; this spec does not touch them unless the owner asks.
- Bigger album cards change how many fit in a row; the wrap panel must stay adaptive.
- Headless UI tests are order-dependent on Linux CI (known); the new headless test must not share state.
- Presets and saved looks keep their stored values (`Compact`, `Cozy`); only labels change.

### 17h. Questions for the owner
1. Should density also change the global fonts (body, secondary, headers), or leave that to the Font size setting? Proposal: leave it.
2. Show "Cozy" as "Relaxed" (stored value unchanged)?
3. Keep super-compact as a switch, or make it a fourth card? Proposal: keep the switch.

### 17i. Every window, not only the main one (owner, 21-Dec-2026)
The owner asked that density reach the whole app: Settings, Profile, onboarding, What's New, the keymap editor, every dialog, menus and popups. The keys are already app-wide (`ThemeService` writes `Application.Current.Resources`, which every window and popup reads). What blocks it is fixed values, so the shared styles in `Themes/ControlStyles.axaml` move to keys; that one file reaches every window. One key per role, not per style. Comfortable keeps today's exact values (the 7 and 9 px paddings are the only odd ones; the test allows them).

| Role (key) | Used by | Super-compact | Compact | Comfortable | Relaxed |
| --- | --- | --- | --- | --- | --- |
| Button padding (`ButtonPadding`) | primary, secondary | 10,4 | 12,6 | 16,8 | 20,12 |
| Ghost button padding (`GhostButtonPadding`) | ghost (also the album and artist cards) | 8,4 | 10,6 | 14,7 | 18,10 |
| Danger button padding (`DangerButtonPadding`) | danger | 12,4 | 14,6 | 18,9 | 22,12 |
| Chip padding (`ChipPadding`) | chip, tech-chip | 8,2 | 10,4 | 12,6 | 16,8 |
| Input padding (`InputPadding`) | TextBox, ComboBox | 8,2 | 8,4 | 10,7 | 12,10 |
| List item padding (`ListItemPadding`) | ComboBoxItem | 8,4 | 8,6 | 10,8 | 12,12 |
| Menu item (`MenuItemPadding` / `MenuItemMinHeight`) | context menus, flyouts, app menu | 6,2 / 24 | 8,4 / 28 | 8,6 / 32 | 12,8 / 40 |
| Tab padding (`TabItemPadding`) | TabItem | 12,6 | 12,8 | 16,10 | 20,12 |
| Icon button (`IconButtonSize`) | icon-btn, player-btn | 28 | 28 | 32 | 36 |
| Play button (`PlayButtonSize`) | player-btn.play | 36 | 40 | 40 | 48 |
| Banner padding (`BannerPadding`) | settings-banner | 8,6 | 12,8 | 14,12 | 16,16 |
| Separator gap (`SeparatorMargin`) | Border.separator | 0,8 | 0,10 | 0,14 | 0,18 |
| Panel header (`PanelHeaderMargin`) | panel-header (queue, lyrics, details) | 12,12,12,0 | 12,12,12,0 | 16,16,16,0 | 20,20,20,0 |
| Dialog edge (`DialogPadding`) | dialogs with a 20 px edge | 12 | 16 | 20 | 24 |
| Small dialog edge (`DialogPaddingTight`) | dialogs and the keymap editor with a 16 px edge | 8 | 12 | 16 | 20 |
| Page edge (`PagePadding`) | What's New, every Settings tab | 12,8 | 16,12 | 24,20 | 32,28 |
| Collection card (`CollectionCardWidth`) | album and artist card button (art + 20) | 140 | 156 | 176 | 204 |

- `settings-card-danger` reuses `CardPadding` / `CardMargin` (same values today).
- Dialog buttons that repeat `Padding="16,8"` inline lose it, so the style key applies.
- Floors: `icon-btn.sm` and `help-btn` stay 24; menu items never below 24.
- Left fixed on purpose: inner spacing of single pages (onboarding steps and frame, the left Profile panel, charts), the command palette search row and the downloader consent page (their edges match no key without changing Comfortable), `card-select` and `duo-chip` (Settings pickers whose text must fit), tooltips, scroll bars, window chrome. They still change through the shared styles they use (buttons, inputs, menus, cards).
- Row fonts follow the Font size setting: a Font size change re-applies the density row fonts too.

## 18. Christmas Rose theme (0.7.0) (spec 21-Dec-2026; owner answers 21-Dec-2026: full palette, TrueBlack keeps black, daisy art stays; built 21-Dec-2026, committed 22-Dec-2026)

The 0.7.0 signature edition. Palette from the flower (white petals with a pink flush, green-yellow stamens, dark leaves) mixed with winter (spruce green, frost grey-blue, candle gold, dusty rose). Not all white with red. Static only: no snow, particles, timers or extra animation, so nothing costs old PCs anything.

### 18a. What exists today (checked 21-Dec-2026)
- `Themes/Colors.axaml`: about 34 keys per mode live in `ThemeDictionaries` "Dark" and "Light"; about 24 keys are shared (accent, status, source brands, moods). Every `Color*` key has a `Brush*` read through `DynamicResource`.
- Theme modes: Dark, Light, System, TrueBlack. TrueBlack is the Dark variant plus root-level overrides from `ThemeService.TrueBlackPalette`, set with `SetColor` and cleared with `RemoveColor` in `ApplyThemeMode`. A custom `ThemeVariant` silently falls back to Dark, so it is not an option.
- Accents: `AccentDef(Name, Primary, Secondary)`. `CodenameAccent` is "Oxeye Daisy" (#EAB308 / #65A30D). `AccentPalette.Compute` derives ColorAccent, AccentHover, AccentDim, AccentGlow, Accent2 (+Dim, Glow), TextOnAccent, AccentText and the SystemAccent and slider keys. It measures contrast against fixed pages (Dark #1C2333, Light white, TrueBlack black) and mixes Dim and Glow toward fixed targets (#111827, white, black). `ColorRowHover` is not written by the accent code: it stays a blue tint (#144E9BFF) in both modes.
- In System mode the `ActualThemeVariantChanged` handler re-runs only the hero art and the accent.
- The signature card in `AppearanceTab.axaml` has "Oxeye Daisy" hard-coded 3 times. Other places tied to the codename: `ThemeService.Lookup` (unknown names fall back to `CodenameAccent`), the accent list in `LookFile.cs:86` (look-file import), `AccentPaletteTests` lines 13 and 88 (accents under test), the About 14-tap reward (`SettingsViewModel.Updates.cs`, sets `CodenameAccent`), `AppearancePresets` (OxeyeClassic), and the hero art (`oxeye_daisy_dark.png` / `_light.png`, About tab).
- Wallpaper scenes (`WallpaperScenes.All`, drawn in `Views/Controls/SceneView.axaml`) are static gradient panels, so a winter scene costs no more than the current ones.
- `LogoPalette.Resolve(look, accent)`: a duotone accent's pair, else graphite or white; ink by `InkFor` (mean luma above 0.55 gives dark ink #1A1D22). No session-only override exists.

### 18b. Proposal
- **A full palette, not only an accent.** Picking the signature card selects the accent "Christmas Rose" (#D4819A dusty rose / #B5C43F stamen) **and** the edition surfaces below, on top of Light or Dark. Other accents keep the normal surfaces.
- **How it applies (built):** root-level overrides, the same proven way as TrueBlack (`ThemeService.ApplySurfacePalette`). `SurfacePaletteFor(mode, accent, light)` picks TrueBlack, then the edition for Light or Dark, else nothing; the old overrides are removed first, so leaving the edition restores the XAML theme exactly. Re-applied on theme-mode changes, accent changes and OS light/dark flips in System mode. Writing into `ThemeDictionaries` was not tried.
- **Stored as** the accent name only (`AccentColor = "Christmas Rose"`); no new setting. Look files carry it because the name joins the `LookFile` accent list.
- **TrueBlack + Christmas Rose:** TrueBlack wins for surfaces (pure black stays pure black for OLED); only the accent applies. See question 2.
- **`AccentPalette.Compute` gets an optional page colour** (and Dim/Glow mix target). Today's accents pass nothing and do not change. Christmas Rose passes its Hover colour, the lightest dark background and the darkest light one, so accent text keeps 4.5:1 on every surface, hover included.
- **Oxeye Daisy** moves from the signature card to the end of `BaseAccents`, so people who use it keep it (duplicate-name check in tests). `CodenameAccent` becomes Christmas Rose, so `Lookup`'s fallback for an unknown name is Christmas Rose. Built differently: the About 14-tap reward still gives Oxeye Daisy (`OxeyeDaisyAccent`), because its toast says "Oxeye Daisy, forever" and About keeps the daisy art. The default accent for new installs stays Oxeye Daisy.
- **Preset:** `ChristmasRose` replaces nothing; added next to OxeyeClassic: Dark, "Christmas Rose", Comfortable, Medium, scene `frost`, wallpaper 35.
- **Scene `frost`** (built; static, OLED-safe = false, lite = yes): a green wash from the bottom, a frost glow top left and one small candle glow. Scenes may only use theme resources (`SceneDefinitionTests`), so it uses `ColorGreen`, `ColorBlue` and `ColorAmber`: with the edition these are the spec's green, frost blue and candle gold; with other themes it follows their colours.
- **Hero art:** the About tab shows the Oxeye Daisy PNGs. New art is an asset question (question 3); until then About keeps the daisy art.

### 18c. Palette: theme keys
Translucent keys reuse today's alpha bytes (8C, 73, CC, E6, BF, E6) on the new Surface and Base.

| Key | Dark | Light |
|---|---|---|
| ColorBase | #0F1A1C (night spruce) | #FCF9F9 (petal white) |
| ColorSurface | #16252A | #F4F6F7 (frost) |
| ColorSurfaceTranslucent | #8C16252A | #B3F4F6F7 |
| ColorSurfaceHeavyTranslucent | #7316252A | #99F4F6F7 |
| ColorRowBackdrop | #CC16252A | #E6F4F6F7 |
| ColorBaseTranslucent | #E60F1A1C | #E6FCF9F9 |
| ColorWindowScrim | #BF0F1A1C | #E6FCF9F9 |
| ColorSurface2 | #1D3036 | #ECF1F3 |
| ColorElevated | #243A41 | #FFFFFF |
| ColorHover | #2C4750 | #E3EAED |
| ColorBorder | #2A4248 | #DCE3E6 |
| ColorBorderSub | #34515A | #C5D0D5 |
| ColorSliderGroove | #2A4248 | #C5D0D5 |
| ColorPlayerIcon | #B7C8D0 | #3C525C |
| ColorTextPrimary | #F3EEF0 (petal) | #14261F (dark leaf) |
| ColorTextSecondary | #B7C8D0 (frost) | #3C525C |
| ColorTextMuted | #A3B6C0 | #4F626B |
| ColorStarOn | #F2C46D (candle gold) | #B7791F |
| ColorStarOff | #6E838C | #7D8E95 |
| ColorAmberDark | #F2C46D | #B7791F |
| ColorInlineCode | #F2C46D | #7E5200 |
| ColorRed | #FF9580 (coral, not rose) | #A8322C |
| ColorBlue | #94BEDD (frost) | #285A80 |
| ColorAmber | #F2C46D | #7E5200 |
| ColorGreen | #9BD48F | #2D622D |
| ColorShuffle | #C8A7E6 | #653C98 |
| ColorShuffleSmart | #F2C46D | #7E5200 |
| ColorBlueDim | #1A3346 | #DDEAF3 |
| ColorAmberDim | #3D2C0C | #F8EDD3 |
| ColorGreenDim | #173A26 | #E0EFDC |
| ColorRedDim | #43201C | #F8E1DE |
| ColorRowHover | #14D4819A | #14D4819A |
| ColorAccentDim, ColorAccentGlow | from the accent (below) | from the accent |

Red is coral, not pink, so errors do not look like the rose accent.

### 18d. Palette: accent and shared keys
- Accent pair "Christmas Rose": primary #D4819A, secondary #B5C43F. With the page change in 18b (5.0:1 against the edition's Hover, the same 5.0 target as today), `Compute` gives:
  - Dark: AccentText #E3ADBD, TextOnAccent black (7.41:1 on #D4819A; white would be 2.84), Hover #DD9DB0, Dim #483547, Glow #69475B, Accent2 #B5C43F, Accent2Dim #3F482E.
  - Light: AccentText #7F4D5C, Accent2 #767F29, Hover #B46E83, Dim #F9ECF0, Glow #F0D3DC.
- Unchanged on purpose: the Source* brand colours, the Mood colours, the Status colours (shared), ColorBlueDark.

### 18e. Measured contrast (WCAG, measured 21-Dec-2026)
Every text colour against every background of its mode.

| Text | Dark (Base / Surface / Surface2 / Elevated / Hover) | Light (Base / Surface / Surface2 / Elevated / Hover) |
|---|---|---|
| TextPrimary | 15.44 / 13.74 / 11.97 / 10.42 / 8.61 | 15.12 / 14.60 / 13.90 / 15.83 / 13.01 |
| TextSecondary | 10.28 / 9.15 / 7.97 / 6.94 / 5.74 | 7.85 / 7.59 / 7.22 / 8.22 / 6.76 |
| TextMuted | 8.45 / 7.51 / 6.55 / 5.70 / 4.71 | 6.09 / 5.88 / 5.60 / 6.38 / 5.24 |
| AccentText | 9.27 / 8.24 / 7.18 / 6.25 / 5.17 | 6.43 / 6.21 / 5.91 / 6.73 / 5.53 |
| Red | 8.32 / 7.40 / 6.45 / 5.61 / 4.64 | 6.35 / 6.14 / 5.84 / 6.65 / 5.47 |
| Blue | 9.00 / 8.01 / 6.98 / 6.07 / 5.02 | 7.00 / 6.76 / 6.44 / 7.33 / 6.03 |
| Amber, InlineCode | 10.88 / 9.68 / 8.44 / 7.34 / 6.07 | 6.48 / 6.26 / 5.96 / 6.79 / 5.58 |
| Green | 10.30 / 9.16 / 7.99 / 6.95 / 5.75 | 6.92 / 6.69 / 6.37 / 7.25 / 5.96 |
| Shuffle | 8.55 / 7.60 / 6.63 / 5.76 / 4.77 | 7.56 / 7.30 / 6.95 / 7.92 / 6.50 |
| TextOnAccent | black on #D4819A: 7.41 | Light uses the same rule on the same primary: black, 7.41 |

- Status text on its own Dim (badges), dark / light: Red 6.75 / 5.33, Blue 6.64 / 5.98, Amber 8.24 / 5.83, Green 7.31 / 6.06.
- Stars and stamen Accent2 are icons and fills, not text: they need 3:1 (StarOn light 3.48, StarOff dark 3.97, light 3.25; Accent2 light on white 4.34).
- Today's default theme is lower: muted text on Hover 3.69, Sky accent text on Hover 3.62. Christmas Rose is the first palette that keeps 4.5:1 on Hover.
- Logo for the egg (18f): top #F6E4EA (petal), bottom #C96F8A (rose). Mean luma 0.714, so `InkFor` picks dark ink #1A1D22: 13.84 on the petal, 4.93 on the rose.

### 18f. Christmas logo Easter egg (section 8 draft)
- Trigger: 5 clicks on the sidebar logo within 3 s, in December (local date from `DateTime.UtcNow.ToLocalTime()`, never `DateTime.Now`; the date is passed in so tests control it).
- Effect: the logo uses the petal/rose pair above for the session. Not saved. Implement as a session-only override in `ThemeService` that `LogoColors` checks first, then `LogoVersion++`. Works with any accent and theme.
- One toast, translated. With reduced motion, the same (there is no animation). Unlocks a hidden badge only if the badge work lands (section 8 rule: local, unsigned, shown only after unlocking); not built.
- Built: `Helpers/Theming/ChristmasLogoEgg.cs` (counts clicks; the month is passed in), `ThemeService.OnLogoClicked` and `ChristmasLogo` (session only), `LogoPalette.ChristmasRose`; the expanded sidebar logo handles `Tapped`. The collapsed rail logo is a button that expands the sidebar, so it does not count.

### 18g. Tests to add
Built 21-Dec-2026 in `ChristmasRoseTests` (palette contrast, accent maths with and without a page, surface choice, key restore, accent names, look file, scene and preset, logo egg) and `ChristmasRoseApplyTests` (headless: apply, leave, TrueBlack).
- Every Christmas Rose text key reaches 4.5:1 on Base, Surface, Surface2, Elevated and Hover in both modes (table-driven, reads the palette from code).
- `AccentPalette.Compute` with a page colour: AccentText 4.5:1 on that page; without one, today's results are unchanged (existing tests stay).
- Accent lists: add Christmas Rose to `AccentPaletteTests` (lines 13, 88); no duplicate names across codename, base and duotone; Oxeye Daisy still resolves.
- `LookFile`: a look file with "Christmas Rose" imports without a diagnostic.
- Switching away from Christmas Rose restores every original theme key (no leftover spruce on the default theme), in Dark, Light and TrueBlack.
- Scene `frost` is found by `WallpaperScenes.Find`; localization coverage for its name, the toast and the new card texts.
- Logo egg: 5 clicks in December gives the rose pair; in November or with 4 clicks, nothing; the pair is not saved to prefs.

### 18h. Checks (owner, by hand)
Every main tab (Library, Playlists, Collections, Now Playing, Search, Profile, Settings pages, the player bar, queue and lyrics panels), plus a dialog and a context menu:
- Dark and Light, with Christmas Rose, then switched back to another accent;
- System mode with an OS light/dark flip while the app runs;
- TrueBlack with Christmas Rose;
- maximized and normal window size;
- English and Russian (long labels on the signature card);
- the `frost` scene at the preset's opacity; the logo egg in December (or with the date faked in a test build).

### 18i. Risks
- Writing into `ThemeDictionaries` at run time is untested in this app; the fallback (root overrides plus a re-apply on variant flips) is known to work for TrueBlack.
- Restoring originals: a key missed on the way back leaves spruce on the default theme. The restore test in 18g covers it.
- Rose accent next to coral error red is still a warm pair; check the error toast and destructive buttons by eye.
- Light AccentDim #F9ECF0 is a faint pink on a frost surface: selected rows may look weak; may need a stronger mix for this edition only.
- Moving `CodenameAccent` changes the fallback for unknown saved names and the 14-tap reward.
- No new art yet: About shows the daisy while the app says Christmas Rose.

### 18j. Questions for the owner
1. Full palette (accent + spruce/frost surfaces, recommended) or only the accent plus the `frost` scene?
2. TrueBlack with Christmas Rose: keep pure black surfaces (recommended), or let the edition's dark surfaces win?
3. Hero art for About: make new Christmas Rose art (needs an asset), or keep the daisy art for 0.7.0?

## 19. Better metadata (0.7.0) (spec 22-Dec-2026; owner answers 22-Dec-2026 in 19g; step 0 built)

**State, 24-Dec-2026 (0.7.1):** steps 1 and 2 are built (`TagNames`, `LibraryService.SetMissingTags`). The year is a tag, kept only together with a genre: a song with nothing but a year
would count as tagged, and in a YouTube download it is the day of the upload. Years do not count as "similar" and are left out of the top tags. Steps 3 and 4 wait for the numbers from the owner's library.

**Goal:** tracks carry enough genre, year and tags that mood playlists, "similar track" picks and search have something to work with. Nothing is written to a file or saved without the user seeing it first (the existing rule).

### 19a. What exists today (checked 22-Dec-2026)
- `Track` has `Title`, `Artist`, `Album`, `TrackNumber` and `Tags` (a list of strings). **No genre field, no year field.**
- Local files: `LocalMetadataFetcher.DetectMediaType` reads `file.Tag.Genres` only to tell music from audiobooks and podcasts, then drops them. Embedded genre and year are never kept. `FetchAlbumAndTrackNumber` keeps album and track number only. This is the cheapest missing data: free, offline, no network address.
- Online: `MetadataLookup.GetTrackInfoAsync` asks the active provider (MusicBrainz is the default) and returns a `TrackDetails` (`Tags`, `Album`, art URL, summary). Tags are filtered by `TagDenylist` and capped at `MaxTags = 5`. `FindAlbumAsync` checks the other providers and keeps a hit only when artist and title match.
- `LastFmEnrichmentService` is a backfill for tracks with no tags (optional plugin, needs a Pro key, off by default). It has a retry-after list and staged tags.
- `TagsRaw` is in the full-text index, so tags already help search. `PlaybackNavigator` picks the next similar track by shared tags.
- The three built-in smart playlists (Recently Added, Most Played, Forgotten Favorites) use dates and play counts only, never tags. So the "identical or 2-5 tracks" complaint in `docs/PROJECT.md` most likely comes from mood playlists and similar-track picks. **This is not measured yet** (step 0 below).

### 19b. Step 0: measure before building
A read-only "Tag coverage" line in Settings > Maintenance: tracks with at least one tag, average tags per track, the 20 most common tags, tracks with no album. A pure function over `LibraryService.GetAll()`, with a test. Its numbers decide whether the work below is needed as written.

### 19c. Proposal (in this order, each step shippable alone)
1. **Keep embedded genre and year when a local file is imported or rescanned.** Genres go into `Tags` (normalised, de-duplicated, same cap and denylist). Year needs a place to live: a nullable `Year` column on `Tracks` (schema step 13, see 22; until then not stored).
2. **Tag clean-up map:** one small table that folds spellings together ("hip hop", "hip-hop", "Hip-Hop" to one form; "r&b" and "rnb"), applied to every source. Unit tests.
3. **MusicBrainz genres and year:** add optional `Year` and `Genres` to `TrackDetails` (new init properties with defaults; plugins built for the old contract keep working, see the plugin API version rule in `docs/PLUGINS.md`). The MusicBrainz plugin fills them from the recording's genres and first release date.
4. **Suggest, then save:** results from steps 1 to 3 are staged and shown as "Suggested tags" with the track list before and after; the user accepts all or picks. Reuses the Last.fm backfill's staging and retry-after code; do not build a second one.
5. **Smart playlists that use it:** only after the numbers from 19b: "Genre mixes" (one playlist per genre with at least 10 tracks) and "Decades". Behind `DevMode.ShowV07Features` until checked by hand.
6. **AcoustID (0.7.2)** feeds the same staging list; nothing in this spec waits for it.

### 19d. Rules
- Network: MusicBrainz only (already listed in `PRIVACY.md`); 1 request per second, descriptive User-Agent (already done). No new address in 0.7.0.
- Never overwrite tags the user typed. Staged values only fill empty fields unless the user chooses "replace".
- A wrong match is worse than none: keep the existing "same artist and similar title" check; show the matched title and artist in the suggestion.
- Radio, audiobooks and podcasts are skipped.

### 19e. Tests to add
Coverage function; tag clean-up map (spellings, denylist, cap); import keeps embedded genres and year from a small test file made in the test (TagLib can write one); staged suggestion is not applied until accepted; user-typed tags survive; a provider that returns no year or genres leaves the track unchanged; old-contract plugin still loads.

### 19f. Risks
MusicBrainz genres are sparse for new or obscure music (expect gaps); crowd tags can be noisy (denylist plus cap); rate limit makes a big library slow (background, resumable, shows progress, pauses on battery saver); the `Year` column needs the schema bump (22).

### 19g. Owner answers (22-Dec-2026)
1. Measure first (step 0), then decide the rest from the numbers.
2. Better tags for the existing features first. No new smart playlists yet (19c step 5 waits).
3. Genre and year are kept as tags only. No new columns and no new list columns.

## 20. Plugin store and index (0.7.0) (spec 22-Dec-2026; owner answers 22-Dec-2026 in 20f)

**Goal:** a user can browse, install and update signed plugins inside the app, and the website lists the same plugins. Security first: nothing installs without a valid signature, the right hash and the user's confirmation.

### 20a. What exists today (checked 22-Dec-2026)
- `Services/Plugins/Store/PluginStore.cs`: index and entry records, signature and SHA-256 checks, install and update rules (no downgrade, no package swap, refuses API keys, running programs and non-radio kinds for store installs), store installs run out of process (`Marker`). Nothing in it touches the network: the caller supplies the bytes.
- Two store plugins (SomaFM, laut.fm) with `Pack-StorePlugin.ps1`, the signing and checking tool `tools/NullWave.StoreSign` (`sign-package`, `sign-index`, `verify-index`), the plugin index repo `ZenQuantDev/NullWave-plugins` with a verify job, `docs/INDEX-FORMAT.md` (in the index repo).
- Tests: `PluginStoreTests`, `StoreChainTests` (whole chain with a throwaway key), `StoreVerifyTests`, one test per store plugin.
- `ViewModels/Settings/PluginInstallFlow.cs` handles installing from a file.
- **Not found in the app code:** any fetch of `plugins.json` (the file name appears only in comments), so there is no browse list, no update check, and **no index address in `PRIVACY.md`**. Both must be added together.

### 20b. Proposal
1. **Index reader** (`PluginStoreClient`): fetch `plugins.json` and `plugins.json.sig` from one fixed HTTPS address, verify the index signature before parsing, cache the last good copy on disk, refuse a copy that is older (a `generated` or serial number in the index; see 20e), timeouts and size cap (1 MB). Only on the user's action (open the Store tab, press Refresh) and, if the user turns it on, once a day for update hints. Never in the background by default.
2. **Store tab** in Settings > Plugins, behind `DevMode.ShowV07Features` until checked by hand: list (name, author, kinds, version, description, permissions in plain words: "uses the network: somafm.com"), Install, Update, Remove. A confirmation dialog shows the permissions and the SHA-256 first 12 characters. Reuses `PluginInstallFlow` for the install itself.
3. **Update check:** compare installed store plugins with the index; show "Update available" on the card; one click, same confirmation. No silent updates.
4. **Unverified plugins** (not in the index): keep the warning flow already planned (agreement text, no-liability line), clearly separate from the store list.
5. **`nullwave://plugin/install?id=...`:** the website button. The app fetches the entry, verifies, and always asks. Register the scheme only if the user agrees (it is already optional in `UriSchemeRegistrar`).
6. **CI:** the index repo runs `verify-index` (needs the tool on `main`; see 5) next to the small JavaScript structure check.

### 20c. Rules
- One address, listed in `PRIVACY.md` with what is sent (a plain GET: IP address and the app's User-Agent, no id, no list of installed plugins). Prefer the raw file of the index repo; a second address (a CDN) only if the first is blocked, and then listed too.
- Public key is in the app; private key stays on the maintainer PC (`nullwave-store.key`, never opened by any tool in this repo's sessions).
- Download addresses must be GitHub release assets of the index repo's owner; the app checks the host against a short allowlist before downloading.

### 20d. Tests to add
Client against a local fake server: good index, bad index signature, truncated body, oversize body, older serial, timeout, offline (uses the cache); allowlist refusal; update detection (equal, newer, older); Store tab view model (list, install, update, remove, errors shown as toasts); `PRIVACY.md` contains the index host (`DocsTruthTests` reads `PRIVACY.md`: extend it so the index host must appear there).

### 20e. Risks and open points
Rollback attack (an old signed index served again): needs a serial or date inside the signed bytes; `docs/INDEX-FORMAT.md` in the index repo was read on 22-Dec-2026 and has neither. Built in the app (20g): an optional top-level `serial` number that rises with every signed list; the app refuses a lower one than it has seen. The app and `validate.mjs` ignore unknown fields, and the list is still empty and unsigned, so it breaks nothing now. Store plugins are limited to radio with network access today; opening other kinds is a separate decision. Out-of-process hosting is already the default for store installs; keep it.

### 20g. Built 22-Dec-2026 (shown to everyone since 23-Dec-2026)
- `PluginStoreClient`: fetches `plugins.json` and `.sig` from raw.githubusercontent.com on Refresh only, checks the signature first, keeps the last good copy, 1 MB and 30 s limits, packages only from this index repository's releases. `StoreListException` tells apart: unreachable, not signed, bad signature, older list; each has its own text.
- **`serial`:** the app reads an optional top-level number and refuses a lower one (or none after one). Owner, 23-Dec-2026: use it, starting at 1. `verify-index` asks for it on a signed list, and it is described in `INDEX-FORMAT.md` (local copy of the index repository, not pushed yet).
- **Radio directory:** asks every radio plugin that is on, not only the active one; the user's plugins come before Radio Browser. Stations are tagged `<plugin id>:<station id>`; only Radio Browser stations are repaired.
- `PluginStoreViewModel`: one row per plugin with its newest version that this NullWave can run, Install / Update, installed state. Removing stays in the installed list. Update hints once a day are off by default and run at start.
- Checked: against the real list (says "not signed yet"); the whole path in a scratch build with a throwaway key and a local server (23-Dec-2026). Not checked: a real install from GitHub (no signed list exists), Linux.
- **Website button (built 23-Dec-2026):** `nullwave://plugin/install?id=<id>` opens Settings > Integrations, loads the signed list and does what the row's Install button does, so it always asks.
  The link carries only an id (`ShareLink.TryParsePluginInstall`); any page can open one, but it can only name a plugin from the signed list. `site/build.ps1` runs `verify-index --download` before it writes buttons.
  No zip download as a fallback (section 5 planned one): a zip installed by hand runs inside NullWave with full rights, a store install does not. The page shows the steps in the app instead.
- **Websites before Install (23-Dec-2026):** every entry has `allowedDomains`; the row and the website show it, and the app refuses a package whose `plugin.json` lists others. `verify-index` checks it too.
- Not built: the agreement text for unverified plugins, the package hash in the confirmation dialog.

### 20f. Owner answers (22-Dec-2026)
1. The index is the raw file in the index repository only. No jsDelivr copy.
2. Update checks are off by default.
3. Store plugins stay radio only in 0.7.0.

## 21. Website v1 (0.7.0) (spec 22-Dec-2026; owner answers 22-Dec-2026 in 21g)

Builds on section 5 (layout, hybrid install, what else it can hold) and 5b (banners). This section fixes the first release only.

### 21a. Decisions needed first
Address and source folder (open questions in section 5): the free `zenquantdev.github.io/NullWave` project page served from a `site/` folder of this repo by one GitHub Actions workflow (recommended: no second repo, docs and site change in one pull request); a custom domain can be added later without moving files.

### 21b. Pages in v1 (English only; Russian after)
| Page | Content | Source of truth |
|---|---|---|
| Home | what NullWave is, 4 screenshots, download button | README text and `docs/screenshots` |
| Download | latest release per OS with file names and SHA-256; install notes (Windows installer, Portable.zip, AppImage, Flatpak and AUR when they exist) | the GitHub release, read when the site is built |
| Docs | user guide, shortcuts, FAQ, Linux notes | `docs/GUIDE.md`, `docs/LINUX.md` rendered |
| Privacy | the full `PRIVACY.md` | `PRIVACY.md` (never copied by hand) |
| Code signing policy | required before applying to SignPath | `docs/CODE-SIGNING-POLICY.md` |
| Plugins | the signed index as cards; developer docs | `plugins.json`, `docs/PLUGINS.md` |
| Changelog | release notes | `CHANGELOG.md` and `docs/RELEASE-NOTES-*.md` |

### 21c. How it is built
- Plain HTML and CSS, no framework, no tracking, no cookies, no third-party fonts or scripts (fonts self-hosted, OFL, listed in `THIRD-PARTY-NOTICES.md`). A small build step (PowerShell in the workflow, the repo already uses it) renders the Markdown pages and fills the download table from the release; **no Node toolchain**. A Markdown renderer is needed: check that `Markdig` (MIT, a .NET library already used? not checked) or `pandoc` on the runner is acceptable; pick one and list it.
- Looks like the app: Christmas Rose palette for 0.7.0 (light and dark by `prefers-color-scheme`), contrast checked with the same measuring script as 18e, visible focus, keyboard navigable, `lang` set, images with alt text, no motion.
- `site/` holds templates and images only; the workflow output is never committed.
- The release banner (5b) is the hero image; until it exists the home page uses the logo.

### 21d. Rules
Privacy page and the app's `PRIVACY.md` are one file; every network address on the site is fetched at build time, never by the visitor's browser from a third party; the download page links only to this repository's releases.

### 21e. Tests and checks
A workflow check that every internal link resolves and every image has alt text (a small PowerShell script run in the workflow); a test in the main test project that `PRIVACY.md` is the file the site includes; owner checks by hand: phone width, dark mode, keyboard only, a screen reader on the Download page.

### 21f. Risks
Release names and file names change each release (the build reads them, nothing is typed by hand); Pages is public the moment it is enabled (keep the workflow disabled until the owner reviews the preview artifact); content writing is the real cost.

### 21h. Built 22-Dec-2026
- `site/`: `build.ps1`, `template.html`, `index.body.html`, `style.css`. Try it: `pwsh site/build.ps1 -Out site-out`, then open `site-out/index.html`.
- Pages: Home, Download (names, sizes and SHA-256 from the latest release), Guide, Changelog, Privacy, Code signing policy. Markdown is rendered by PowerShell's own `ConvertFrom-Markdown`, so there is no new dependency. System fonts, so no font files.
- `docs/LINUX.md` is not on the site: it is a working log, not a guide.
- The script stops on broken links or sections, missing images or alt text, scripts, and anything loaded from another site.
- `.github/workflows/site.yml` builds a preview on every change. **To publish (owner):** merge to `main`, Settings > Pages > Source: GitHub Actions, then run the Website workflow on `main` with "publish" ticked.
- **Redesigned 23-Dec-2026:** new front page (Anton headlines, self-hosted in `site/fonts`; a waveform that fills while the page scrolls, CSS only; download buttons that point to
  the newest files), "On this page" list on the text pages, a page for missing addresses, link previews. Pictures are WebP in `site/img`, taken from the app in the Christmas Rose look;
  the site went from 5.8 MB to 0.4 MB. To renew one, for each look: `ffmpeg -i shot.png -quality 90 site/img/library-dark.webp`.
- The front page describes 0.7.0, so a publish run stops while the newest GitHub release is not the version in `NullWave.csproj`.
- **Second pass 23-Dec-2026** (`docs/DESIGN-SYSTEM.md`): looks Auto, Light, Dark and True black (`theme.js`, the only script; the build refuses any other), page and band colours, layout from 320 to
  5120 px, pages Plugins (replaces answer 21g 2; reads the signed list when the site is built), Legal, Disclaimer, Security and Third-party notices, content security policy, CC0 pictures.
- **Third pass 23-Dec-2026:** search engine data, sitemap, link preview, questions, palette demo, lyrics, download help (`docs/DESIGN-SYSTEM.md` 6c).
- Not checked: screen reader, a real phone, Safari and Chrome.

### 21g. Owner answers (22-Dec-2026)
1. `github.io` project page, built from `site/` in this repository.
2. No Plugins page until the in-app store is checked.
3. The docs pages reuse `GUIDE.md`.

## 22. Fingerprint schema (0.7.0) (built 22-Dec-2026; spec 22-Dec-2026; builds on section 1; owner answers 22-Dec-2026 in 22g)

**Goal for 0.7.0: schema and rules only.** The fingerprint job, the lookup and the dialog ship in 0.7.2 (owner decision, section 1). This section turns the "Code check" in section 1 into a work list and adds the other schema change from section 19.

### 22a. Schema step 13 (one step for everything, done last in 0.7.0)
- `CurrentSchemaVersion` goes 12 to 13 once (older builds then show the "newer version" warning and refuse to restore a backup of it, so bump only once, near the end).
- Columns on `Tracks`, all nullable text unless noted: `ContentHash`, `Fingerprint`, and `AcoustId`, `MbRecordingId` (four; no `Year`, see 22g). As built: no `ALTER TABLE`, because `CreateTable` adds the columns and the index before the steps run; step 13 only raises the version, after the backup. Index on `ContentHash` (non-unique: copies exist).
- `Track` gets matching properties (not raising change notifications; they are not shown in lists). `Track.Id` is never replaced.

### 22b. `TrackKey` rule
A pure function `TrackKey.For(Track)`: `mb:<MbRecordingId>` if set, else `fp:<first 32 hex of SHA-256 of Fingerprint>`, else `sha:<ContentHash>`, else null. Lower-case, stable, never changes for the same inputs. Used later by sharing, sync, Subsonic ids and scrobble matching; nothing in 0.7.0 reads it.

### 22c. Repository work
Read and write the four columns in the track mapper; backup and restore carry them; export to CSV and M3U ignore them; "Copy diagnostics" does not include them (they identify files).

### 22d. Tests
`TrackKey` priority and stability (table of cases, case-insensitivity of ids, null when nothing is set); a v12 database file made by the test upgrades to v13 with data intact and the new columns null; running the step twice is harmless; a v13 file opened by "a v12 build" is refused with the newer-version result (the existing restore check, driven with a lower `CurrentSchemaVersion` in the test); backup then restore keeps the columns.

### 22e. Not in 0.7.0
Computing hashes or fingerprints, `fpcalc`, AcoustID calls, the PRIVACY.md text and the opt-in dialog (all 0.7.2; drafts already in section 1). If the owner wants a free win now: compute `ContentHash` for new imports only, offline, in the existing import step (no network, no privacy change); the duplicate finder could use it. Not planned unless asked.

### 22f. Risks
The version does not go back down (0.6.6 opens the library with a warning and keeps the new columns; backup first, already the pattern); a column added now and never filled costs nothing but a few bytes; the bump must come after the genre and year work (19) so there is one step, not two.

### 22g. Owner answers (22-Dec-2026)
1. One step 13 with all five columns, done last in 0.7.0.
2. Every filling job (content hash, fingerprint, ids, year) waits for 0.7.2.

**Decided 22-Dec-2026, replaces the number in answer 1:** four columns, no `Year`. Nothing would read or fill it, and 19g keeps the year as a tag only.

## 23. Update channel: stable or test versions (0.7.0) (spec and build 22-Dec-2026)

**Goal:** someone on a stable version can choose to get betas, and someone on a beta can go back to stable, without reinstalling.

### 23a. What exists today
- The choice is fixed by the installed build: a version with "-beta" is offered pre-releases, a stable one never is (`UpdateService`).
- Stable and beta builds are published to the same Velopack feeds (`full`, `fx`, `linux`); GitHub marks betas as "pre-release". So no new feed is needed, only the flag.

### 23b. Design
- One switch in Settings > Updates: "Also offer test versions". `Preferences.IncludePreReleases` (`bool?`): empty follows the installed build as before, so nobody sees a change after updating.
- Changing it forgets the last answer; the next check uses the new choice. The switch is locked while an update is downloading or ready to install.
- Switching off on a beta never downgrades: the next stable version is offered when it is newer.
- Hidden for Flatpak and distro packages: their package manager decides.
- Same address as today (GitHub releases), so `PRIVACY.md` does not change.

### 23c. Not part of this
- Nightly builds (12e). If they come, publish them as GitHub pre-releases to the same feeds and this switch covers them; a separate `nightly` feed would need a second setting.

### 23d. Checks (owner, by hand)
- With an installed 0.6.6: switch on, check, a newer beta is offered (needs a published beta). Switch off again: "up to date".

## 24. Cover editor (built 22-Dec-2026, behind `--dev`)

Owner request: covers work well, but some have black borders (example: "x - pastel ghost"). Wanted: a simple editor with rotate, crop and straighten, resize, undo/redo, reset, format and quality.

### Built
24b and 24c are done; 24d is as written except: the settings are in `art/edit_{id}.json`, which names the result it
made, so picking another cover or using Reset cover simply makes the old settings stop applying. Code:
`Helpers/Imaging/CoverEdit.cs`, `ImageLoad.cs`, `Services/Library/LibraryService.CoverEdit.cs`,
`Views/Controls/CropArea.cs`, `Views/Dialogs/CoverEditorDialog`. Extracted art is trimmed only when not square.
The likely cause in 24a was confirmed on the real cover: a 640x480 thumbnail saved untrimmed from the audio file.
Both questions in 24f took the default: 0.7.0 behind the flag, and the cover is written into files under the same
tag-write setting as picked covers. The owner can change either.

### 24a. What existed before
- Bars are trimmed after a thumbnail download (`Helpers/Imaging/ThumbnailCropper.cs`), then `ThumbnailEncoder` applies the format and size settings. Covers live in `<data>/art`.
- A hand-picked cover is `custom_{id}_{ticks}.jpg` (JPEG 90, at most 1200 wide) and the automatic one is kept as `orig_{id}` (`LibraryService.Covers.cs`). Reset returns to it.
- SkiaSharp 3.119.4 comes with Avalonia. There is no crop control.

Likely causes of the borders, not checked against the real file: yt-dlp embeds the raw thumbnail and `ExtractAlbumArtAsync` saves it untrimmed; or the trim was refused because less than half of one side would remain (lines 76-77 of the cropper), or a bar holds a logo or noise.

### 24b. Fix first (needed with or without an editor)
1. The playlist download trims the cover in place with no `IsCustomArt` check (`DownloadService.cs`, `TrimLetterboxInPlace` call).
2. Cut and split tracks share their source's cover path (`TrackEditService.cs`), and changing or resetting a cover deletes the old `custom_` file without checking other users.
3. `EncodeCoverJpeg` ignores photo orientation (`SKBitmap.Decode`; `SKImage.FromEncodedData` applies it) and turns transparency black. Reported from a test on 3.119.4.
4. Also trim covers read out of audio files.

### 24c. Version 1
One song at a time, behind `DevMode.ShowV07Features` until tested: **Remove borders** (automatic, with tolerance), crop (free, square, original ratio), rotate 90 degrees and flip, straighten (zooms so no empty corners), maximum size, format and quality with the resulting file size, undo/redo, reset, hold to compare with the original. No new package: a small own crop control (the only NuGet one found is circular/avatar oriented and built for Avalonia 11).

Later: apply to a whole album or selection, drop or paste an image, save a copy, pad to square with blur or colour, brightness and contrast, playlist covers.
Not planned: filters, text, layers, AI retouching, perspective.

### 24d. Data model
- The untouched source is kept as `src_{id}` with a small record of the edits; the result is always rendered from the source, so editing again loses nothing.
- The result is a new `custom_{id}_{ticks}` file, never written in place. Automatic refreshes already leave such files alone and the new name refreshes the caches.
- "Reset edits" returns to the source; the existing "Reset cover" returns to the automatic cover. `src_` must count as user art (kept by clear-all, backups and sweeps).
- The copy embedded in the audio file stays JPEG and follows the tag-write rules.

### 24e. Entry points and phases
"Edit cover..." in the track menu and on the detail panel. A dialog with the picture and crop handles on the left and the tools on the right.
1. The fixes in 24b, with tests in `CustomCoverTests`.
2. `Helpers/Imaging/CoverEdit.cs`: edit record, geometry, rendering, border detection, with tests.
3. Storage, both resets, shared paths.
4. Dialog, crop control, menu entries, English and Russian texts.

### 24f. Open questions for the owner
- 0.7.0 or later? Suggested: the fixes and Remove borders in 0.7.0, the full editor in 0.7.x.
- May NullWave write the edited cover into downloaded files, as hand-picked covers are now?

## 25. Smart features settings (0.7.0) (built 22-Dec-2026)

**Goal:** open the page and see at once which AI model is used, whether it works, and what to press if it does not.

### 25a. What is wrong today (read in the code, page seen on screen 22-Dec-2026)
1. **The picked model is not always the one used.** At start and on every power change `LocalAIService` switches to the "Plugged in" model, even when "Switch models on power change" is off (`UpdateStateAndApplyAsync`). The picked model is applied only by "Check connection" and by making a mood mix.
2. **"Model ... is ready" is not checked.** The page only asks whether Ollama answers. If the model is not downloaded, another installed one is used and only the log says so (`ResolveActiveModelAsync`).
3. The same choice is shown twice (dropdown and size cards), and the cards do not say which models are downloaded.
4. With AI off the whole page is grey, also the parts that need no AI: mood mix by tags, weather, export for a chatbot.

### 25b. The page
1. **Status card.** One sentence and one button that fits it:
   - "Qwen 2.5 7B is in use" - Check again
   - "Qwen 2.5 7B is not downloaded. Llama 3.2 3B is used instead" - Download (4.7 GB)
   - "Ollama does not answer" - Check again, link to the guide
   Below it one small line with this PC's memory and graphics card.
2. **Model list** instead of dropdown and cards. A row: name, size, how it runs here ("Runs well" / "Slow on this PC"), marks "In use", "Recommended", "Downloaded", and one button: Use or Download. First the five size steps and everything downloaded; "Show all models" opens the rest.
3. **On battery**: one switch with one dropdown (downloaded models only). "Plugged in" goes away: that is the model in use. Shown only on a PC with a battery.
4. **What AI does**: AI for mood mix. (Smart Shuffle confidence was removed 22-Dec-2026: it never did anything.)
5. **Works without AI** (never grey): location and mood mix, tagging with a chatbot.

### 25c. Steps
1. Fix 25a.1 and 25a.2 with tests: switch off or plugged in = picked model; picking applies at once; the status names the model really used. Useful even without the new page.
2. `LocalAIService` offers the list of downloaded models (the call exists, it is private).
3. The page, English and Russian texts, on-screen check in both themes.
Old settings stay readable; the saved "Plugged in" model is ignored. No new network address.

### 25d. Decided by the owner (22-Dec-2026)
1. A list with one button per row. 2. "Plugged in" is removed.

Built differently from the text above: when no AI app answers, the row offers Use (what is downloaded is unknown); the status text has no link to the guide.

### 25e. Model list, measured 22-Dec-2026 (RTX 4060 8 GB, Ollama 0.40)
Mood prompt, 6 rankings of 10 from 40 known songs without tags. "Opposite" = an energetic song for calm, or the other way round.

| Model | Right of 60 | Opposite | Download |
|---|---|---|---|
| gemma4:e4b | 56 | 0 | 6.6 GB |
| qwen3.5:9b | 55 | 0 | 6.6 GB |
| qwen3.5:2b / 4b | 49 / 49 | 3 / 2 | 2.7 / 3.3 GB |
| qwen2.5:7b (old default) | 46 | 2 | 4.7 GB |
| gemma3:4b | 44 | 3 | 3.3 GB |
| qwen2.5:3b (old battery default) | 34 | 15 | 1.9 GB |
| qwen3.5:0.8b, qwen2.5:0.5b, llama3.2:1b, gemma3:1b | 18-22 | 22-28 | not offered |

- Recommended steps: qwen3.5 2b, 4b, 9b. Bigger models are listed but were not measured. PCs without a graphics card were not measured.
- Ollama requests send `think: false`; with thinking on, qwen3.5:4b answered none of the 6 rankings. llama.cpp and KoboldCpp get `reasoning_effort: none` and `chat_template_kwargs` (tested: no answer before, a correct one after). LM Studio and Jan get the same fields, not tested; a rejected field is left out and the request repeated.
- Several songs are tagged as `{ "1": [...], "2": [...] }` with every number listed. A list of objects lost songs on qwen3.5; a two-entry example was copied by qwen2.5:7b.
- Later: a mark for tags guessed by AI (needs a database column, so not in 0.7.0).

## 26. Setup extras (0.7.0) (built 22-Dec-2026)

### 26a. "Finish later" list
- A slim card at the top of Library after setup was finished or skipped: "Finish setting up", one line per open point with one button, and a close button.
- Points are worked out from the real state, nothing is ticked by hand:
  1. No songs yet - Add music
  2. yt-dlp, FFmpeg or VLC missing - Open Updates
  3. AI is on but no AI app answers - Set up, or Turn AI off
- A point goes away when it is solved; the card goes away with the last one. Closing it, or solving everything, ends it for good (`Preferences.SetupListOpen`, set when setup ends), so later starts do not check the tools. Finishing or skipping "Run setup again" brings it back. Behind `ShowV07Features`.
- API keys and scrobbling are not listed: they are optional, and a list that never empties annoys.
- There is no Home page, so Library is the place (the roadmap said "Home").

### 26b. Live preview on the Appearance step
- Colours already change the setup window at once. Missing is how the app itself looks: a small picture of NullWave (sidebar, three songs, player bar) drawn with the same theme brushes, so it follows theme, accent and logo by itself.
- Place: in the left rail under the steps, where there is free space. No extra scrolling; hidden when the rail is narrow (window under 900 px).

### 26c. Small fixes in the same step
- Colour names (Purple, Violet & Lime ...) are translated. The saved value stays the English name.
- Step 2 is titled "Welcome to NullWave" although it is the second step. New title: "Choose your look".

### 26d. Decided by the owner (22-Dec-2026)
Card on top of Library: yes, to try. Preview: left rail.
