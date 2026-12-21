# Future design notes (written 21-Dec-2026, nothing here is built yet)

> Purpose: keep the 21-Dec-2026 discussion so the work is easy to start later. Every item has a goal, a design, risks and open questions. Items marked **UNVERIFIED** were not tested. Status: planning only. Owner decisions are in docs/PROJECT.md.

Contents: 1 Track identity and fingerprinting - 2 Song recognition - 3 Subsonic server (v0.8.0) - 4 Portable mode - 5 Website and plugin hosting - 6 Sidebar upgrade - 7 Badges - 8 Easter eggs - 8b Languages and tools - 9 Order of work - 10 Sonara ideas - 11 Sonora ideas - 12 Install channels and signing (SignPath, WinGet, AUR, nightly, Flatpak) - 13 Icon packs - 14 Settings file - 15 Sonara ideas developed - 16 Other recommendations

## 1. Track identity and fingerprinting (foundation, build before song recognition and Subsonic)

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
  3. Duplicate finder across formats and bitrates ("same song as ... 320 kbps").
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
- Options to prototype before applying: (a) sign only our own binaries (NullWave.exe, DLLs) in the published folder through the SignPath GitHub action *before* `vpk pack`, accept that Setup.exe/Update.exe stay unsigned; (b) a `--signTemplate` script that submits to SignPath and waits; (c) sign the finished Setup.exe afterward and rebuild the update feed hashes. Choose after a prototype.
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

## 12. Install channels and signing (designed 21-Dec-2026, nothing built)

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
4. Setup.exe and Update.exe come from Velopack. First prototype leaves them unsigned (option a in 4b). Then try a second signing request for `Setup.exe` after `vpk pack` and check that it still installs (Velopack stores the package inside Setup.exe; whether signing afterwards breaks it is **not tested**).
5. Test policy first: SignPath offers a test-signing policy with a test certificate; prototype on `dev/*` with it, so no approvals and no real certificate are used.
- Linux files are not signed (SignPath Foundation is for Windows Authenticode here); SHA256SUMS stays.
- Done when: a test-signed Setup.exe installs, updates from the previous version, and `Get-AuthenticodeSignature` shows our exe signed.

### 12c. WinGet (smallest public channel)

- Package id `ZenQuantDev.NullWave`, manifests in microsoft/winget-pkgs, added by a pull request there (the first one by hand, review takes days).
- Installer: the **self-contained** Setup.exe (x64 and arm64), `InstallerType: exe`, `Scope: user`, silent switch `--silent` (Velopack documents `-s/--silent`; it also stops the app from starting after install). `UpgradeBehavior: install`. The framework-dependent channel is left out because the WinGet test machine has no .NET runtime.
- Updates: Velopack keeps self-updating as today; `winget upgrade` simply runs the newer Setup.exe. **Check:** that Velopack updates the version in the Windows "Apps" entry after a self-update, or `winget list` will show the old version (not tested).
- Automation after the first approval: a release workflow step runs `wingetcreate update ZenQuantDev.NullWave --version <v> --urls <x64 url> <arm64 url> --submit`, with a fine-grained token stored as a secret (it only needs to fork and open the PR). Runs only on stable tags.
- Unsigned installers are accepted but Microsoft's virus scan may flag one; SignPath (12b) lowers that risk. README gets `winget install ZenQuantDev.NullWave`.

### 12d. AUR `nullwave-bin` (Arch and Manjaro)

- A PKGBUILD in its own AUR git repo: downloads `NullWave-<v>-Portable.tar.gz` from the GitHub release, checks its SHA-256 from SHA256SUMS, installs to `/opt/nullwave`, a `/usr/bin/nullwave` link, the `.desktop` file and icons, and writes `install-source` = `aur` (12a).
- `depends=(vlc ffmpeg)`, `optdepends=(yt-dlp)`; matches the Linux build, which plays through system VLC.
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
1. **Embedded lyrics first (S, 0.7.0 if the owner says yes).** `LyricsService` asks providers only. Add a first step: read the file's own lyrics (TagLib: MP3 USLT, FLAC/OGG `LYRICS`, M4A `©lyr`; synced SYLT or LRC text with timestamps is parsed by the existing LRC parser). Found → use it, no network. Setting "Prefer lyrics in the file" (on). Optional "Save lyrics into file" writes provider lyrics into the tag after a backup of the file, off by default. Tests: each format, synced vs plain.
2. **Save queue as playlist (S).** Queue context menu and Ctrl+S on the queue: name dialog (default "Queue <date>"), creates a normal playlist with the current order, skips radio items, toast with "Open". Reuses playlist creation code.
3. **Looks with per-effect switches (M, with density and Christmas Rose).** A "look" = palette + optional font + optional icon pack (13) + effects. Each effect (blur, glow, animated wallpaper, cover tint) has its own switch; heavy ones default off on weak hardware (the hardware detector already exists). Christmas Rose becomes the first look.
4. **Player styles (M, later).** Now Playing layouts as separate views over the same view model: Default, Lyrics stage (big synced lyrics), Clock (time + small cover), Minimal. A setting picks one; the keyboard cycles.
5. **Small switches (S each):** "Show total length instead of time left" (one formatter); **Keep PC awake while playing** (Windows `SetThreadExecutionState(ES_SYSTEM_REQUIRED)` while playing, Linux `org.freedesktop.ScreenSaver.Inhibit` / logind inhibit over D-Bus, released on pause and exit); "Plain pages" (no artwork tint).
6. **Import tally (S).** After a playlist import: matched in library / downloaded / missing, per source, with "Copy missing list". `PluginImportService` already knows each result; this is a summary dialog.
7. **Listen Together on the LAN (L, after 0.7.1 pairing).** Host makes a room (code + QR), only paired devices join; queue host-locked or open; sync by host clock offset (ping 5 times, take the median), clients seek when drift > 300 ms. Plays only files every device has (matched by the fingerprint key, section 1), otherwise the host streams over the existing Subsonic-style server (0.8.0). No internet server.
8. **Collaborative playlists without accounts (L, 0.8.0+).** Playlist changes as signed entries (device key, as profile cards), merged by time; roles editor/viewer; invites expire and can be revoked. Needs pairing and sync first.
9. **Smarter transitions (M).** `LoudnessScanner` already lowers loud tracks and `LevelEnvelope` reads levels over time with ffmpeg. Add: skip leading and trailing silence (from the envelope: first and last point above a threshold, max 10 s each) when crossfade or gapless is on. No beat matching (ONNX too heavy).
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
