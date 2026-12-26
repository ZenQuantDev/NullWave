# Design notes for 0.7.0 and later

> Written designs: goal, design, risks, open questions. Items marked **UNVERIFIED** were not tested. For parts that are built, only what was decided, what is unusual and what is left stays here; the full specs are in git (`git show d6c77f2:docs/FUTURE-DESIGN.md`). What is due when: `ROADMAP.md`. Owner decisions: [PROJECT.md](PROJECT.md). Section numbers never change, because the code refers to them.

Contents: 1 Track identity and fingerprinting - 2 Song recognition - 3 Subsonic server (v0.8.0) - 4 Portable mode - 5 Website and plugin hosting - 6 Sidebar upgrade - 7 Badges - 8 Easter eggs - 8b Languages and tools - 9 Order of work - 10 Sonara ideas - 11 Sonora ideas - 12 Install channels and signing (SignPath, WinGet, AUR, nightly, Flatpak) - 13 Icon packs - 14 Settings file - 15 Sonara ideas developed - 16 Other recommendations - 17 Density modes - 18 Christmas Rose - 19 Better metadata - 20 Plugin store and index - 21 Website v1 - 22 Fingerprint schema - 23 Update channel - 24 Cover editor - 25 Smart features settings - 26 Setup extras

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
| `ContentHash` | SHA-256 of the sound only, without tags and cover (changed 26-Dec-2026: a hash of the whole file changes with every tag edit; [guide 15](guides/15-song-keys.md)) | cheap, read the file once |
| `Fingerprint` | Chromaprint string (same song in any format/bitrate) | needs `fpcalc` or a managed port, a few seconds per file, background job |
| `AcoustId` / `MbRecordingId` | ids from AcoustID and MusicBrainz | one lookup per track, 1 request/s politeness |
| `TrackKey` (computed) | best available: MB recording id, else fingerprint hash, else content hash | none |

- Run as a low-priority background job with a progress row in Maintenance, resumable, skipped on battery saver. Store in new columns (migration with backup, like earlier schema changes).
- Uses: dedupe across formats, share links that find the song on another PC, sync matching, stable Subsonic string ids, scrobble matching, and **metadata enrichment** (AcoustID -> MusicBrainz recording -> genres/tags/year) which is the planned fix for the small, identical smart playlists.
- Chromaprint is LGPL 2.1: ship `fpcalc` as a separate executable with its license text in LICENSES/ and THIRD-PARTY-NOTICES, do not link statically. A managed port (AcoustID.NET on NuGet) exists; its license was not found, check before use. **UNVERIFIED.**
- AcoustID needs an application API key registered by the maintainer (free for non-commercial use per a secondary source; confirm on acoustid.org). The key is the app's, not the user's, but treat it like other keys: not in the repo, see PRIVACY.md for the new network address.
- Privacy: fingerprints are sent to acoustid.org; make it opt-in with a clear line in PRIVACY.md and the first-run lookup dialog.

**Schema:** built in 0.7.0 as step 13, with the `TrackKey` rule (section 22). Nothing fills or reads the columns yet.

**Opt-in (owner decision 21-Dec-2026):** AcoustID lookups are off until the user turns them on, with an explanation first. Draft of the dialog and PRIVACY.md text:
- **What is sent:** a compact fingerprint of the audio (a numeric summary, not the song, it cannot be played back) and the track length. No file name, no path, no account, no device id.
- **Who gets it:** acoustid.org, then musicbrainz.org for the matching song details (name, artist, album, year, genres).
- **When:** only when you press "Identify" or turn on "Identify new imports"; never in the background without that switch.
- **What you get:** suggested tags that are shown to you and saved only after you accept.
- **How to stop:** one switch in Settings; already stored fingerprints stay on this PC and can be cleared in Maintenance.
- Fingerprints are computed on this PC (local, offline); only the lookup uses the network. The offline parts (content hash, duplicate detection by fingerprint) work without opting in.
- **Order (owner, 24-Dec-2026):** the offline keys in 0.7.2, the lookup with its window and PRIVACY.md text after the phone server (0.8.0).
- **Limits checked 21-Dec-2026:** the AcoustID FAQ says an application must register for its own client key; free for non-commercial use (secondary source: Wikipedia). The **3 requests per second** figure is only in the pyacoustid library code, not on an official page: throttle to 1 request per 350 ms and confirm on acoustid.org before release. AcoustID.NET (wo80) is a C# reimplementation of Chromaprint (netstandard2.0, newest NuGet version 2.5.0), its own license file was not found by search; the Chromaprint code is MIT except an FFmpeg-derived resampler (LGPL 2.1), so the whole is treated as LGPL 2.1. Read the LICENSE file in the repository before choosing it over the separate `fpcalc` program.

## 2. Song recognition (after the phone server, 0.8.0)

- **Files and downloads without good tags:** strong fit. Fingerprint -> AcoustID -> MusicBrainz, show the result for the user to accept (same "shown before saved" rule as other metadata).
- **"What is playing around me" (microphone or system loopback):** AcoustID is built to match whole tracks or long clips from the start, not a few seconds of noisy room audio like Shazam. Expect poor results. **UNVERIFIED, test with a prototype before promising it.** Free keyless alternatives for this do not exist; AudD and ACRCloud have limited free tiers with keys.
- Recommendation (owner agreed 21-Dec-2026): promise only "identify files and downloads" first; microphone mode is a later experiment.
- **Other uses of the same fingerprint work, cheaper than microphone listening:**
  1. "Identify" in Maintenance for every untagged file, shown as a list of suggestions with before/after tags.
  2. Identify on import for downloads with junk titles (opt-in switch).
  3. Duplicate finder across formats and bitrates ("same song as ... 320 kbps"). Built 22-Dec-2026 without stored fingerprints (`SoundMatcher`, compares on request); reuse the stored column once something fills it.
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

**Effort (estimate, not measured):** about 15 endpoints cover most clients: ping, getLicense, getOpenSubsonicExtensions, getMusicFolders, getArtists, getArtist, getAlbum, getSong, getAlbumList2, search3, stream, download, getCoverArt, getPlaylists, getPlaylist, star/unstar, scrobble, getRandomSongs. Embedded HTTP: Kestrel (adds the ASP.NET shared framework, bigger install) or a small `HttpListener`/`TcpListener` handler (the same as for a LAN remote, [PLANS.md](PLANS.md)). Read-only MVP about 2-3 weeks including tests with 2-3 real clients; full set with playlists, ratings, lyrics, cover scaling and transcoding about 5-6 weeks. Risk: every client has quirks, plan a test matrix.

**Ids:** clients want stable string ids; use `TrackKey` from section 1, so the offline keys come first.
**To solve in the spec:** `TrackKey` changes when a better source appears (content hash, then fingerprint, then MusicBrainz id), and the content hash changes when tags are written. A phone would then lose its favorites and cached songs. So the id given to a phone must be stored and never change.

**Ideas to make it unique (not just another Navidrome):**
1. **Smart playlists as Subsonic playlists:** NullWave's mood, weather and time-of-day playlists show up in any client. Navidrome has no such thing.
2. **Keys per device with scopes and expiry** (e.g. "guest key for 2 hours, read only") instead of accounts.
3. **Pair by QR from the app** (no typing URL, key and username into the phone).
4. **Honest offline story:** the server shows which tracks are only links (not files) and skips them.
5. **Listening data stays with the owner:** client plays count into NullWave streaks and badges (opt-in), without sending anything elsewhere.
6. **Lyrics from the app's LRCLIB cache** via the `songLyrics` extension.
7. Later: Tailscale/WireGuard hint page for use outside the home, no port forwarding advice.

**Owner, 24-Dec-2026:** wanted for the phone, at home and outside. Clients may write favorites and play counts. It also runs from the tray. Smaller files for the phone (transcoding with ffmpeg): yes, after asking the user.
This changes the first version: play counts and favorites are not read-only, and "outside" needs a safe way in (proposal: Tailscale), because the design keeps the server on the private network.

**Open questions:** Kestrel vs a small handler. Proposal for the tray: the icon shows when a phone is connected, the PC stays awake only while a song is sent, and one click stops the server.

## 4. Portable mode (not for 0.7.0; analysis only)

**Meaning:** one folder holds the app and all its data (settings, library database, covers, keys, logs), so a USB stick or a synced folder carries everything, and nothing is written to AppData or the registry. Today the Windows portable zip and Linux tar.gz exist as downloads, but data still goes to the user profile.

**Already helps:** `NULLWAVE_HOME` overrides the data folder (`Helpers/Paths/NullWavePaths.cs`), `Program.cs` already skips registry work on a portable run, `WindowsAppName` makes a "NullWave (portable)" shortcut, `PathHelper` stores paths as `token/relative` so a moved library survives.

**Design:**
- Detect portable mode when a file `portable.flag` (or a folder `data/`) sits next to the executable; then `DataDir` = `<exe folder>/data`. Same for AppImage (`<name>.AppImage.home` convention). A `--data-dir` argument and the existing env var stay for dev and tests.
- Never write: registry (`nullwave://` scheme, uninstall entries), Start Menu, autostart. Show "Portable" in About.
- **Keys:** DPAPI is bound to the Windows user and PC, so stored keys do not work on another PC. Portable mode needs a different store: a password-protected key file (the app already has password-protected backups) or "ask on every start".
- **Identity:** the signing key for profile cards is per machine (risk 3 in [PLANS.md](PLANS.md#p2p-research)); a portable identity would travel with the stick. Decide if that is wanted.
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

**Decided and built (sections 20 and 21):** website on GitHub Pages; plugins come from the signed list, in the app or through the website's "Install in NullWave" button.

**Recommended layout (one source of truth):**
- Repo `ZenQuantDev/NullWave-plugins` (already the planned name) holds `plugins.json` + `plugins.json.sig` (Ed25519, private key stays on the maintainer PC, public key already in the app) and plugin zips as **GitHub Release assets** with `sha256` in the index. The app can read the index from there (jsDelivr/raw) with no website needed.
- The website (Pages from the main repo `/site` folder or a separate `ZenQuantDev.github.io`) **reads the same `plugins.json`** at build time (GitHub Action regenerates pages when the index changes). No duplicate data.
- **Hybrid:** the website's "Install in NullWave" button opens `nullwave://plugin/install?id=...`; the app fetches the entry, verifies signature and sha256, and always asks for confirmation. There is no zip download as a fallback (reason in 20g). Browsing in-app store tab is the same index, so build one index reader.
- Unverified (third-party) plugins keep the warning flow already planned.

**What else the website can hold:** product overview with screenshots (README screenshots reused); download page that picks the OS and shows file names and SHA-256; documentation (user guide, keyboard shortcuts, FAQ, troubleshooting, Linux notes); changelog and release notes feed; **privacy page and code signing policy page** (SignPath requires a published policy, `docs/CODE-SIGNING-POLICY.md` is the draft); plugin directory and plugin developer docs (from `docs/PLUGINS.md`); wallpaper and translation catalog (both planned); a "verify a shared profile card/badge" page (offline check in the browser); roadmap and known issues page; security contact (SECURITY.md). Keep it static: no accounts, no cookies, no analytics (matches the app's privacy stance).
**Risks:** GitHub Pages limits (about 1 GB site, 100 GB/month soft); do not host plugin binaries on Pages, use Release assets; keep the signing key out of CI unless the secret is scoped to the index repo.
**Checker (built 21-Dec-2026):** `tools/NullWave.StoreSign verify-index` (C#, shares `StoreSignature` with the app, tested by `StoreVerifyTests`) checks the index signature, each entry signature and, with `--download`, each package hash. The plugin index repo runs it in CI next to the small JavaScript structure gate. The store tab rules live in `PluginStore`; the tool must follow them.

**Decided:** the free `github.io` address (21g). English first, Russian later.

## 5b. Release banners and key art (owner idea, 21-Dec-2026)

A poster series, one per major flower codename (Blue Orchid, Oxeye Daisy, Christmas Rose, then the next flowers), made by hand in Affinity (no generated images). Uses: GitHub release page header, repository social preview image (1280x640), website hero and release archive, wallpapers (later), About page. Not for inside the app (size).
- **Rules:** use only your own artwork, photos you took, or public-domain / CC0 botanical images (Wikimedia Commons, museum open-access collections); never reuse another designer's poster layout or flower cutouts, and keep a credits file listing each image source and license. Fonts must be free for commercial use (SIL OFL, for example Anton or Bebas Neue); add them to THIRD-PARTY-NOTICES if shipped.
- **Style:** same grid for every release (flower cutout, one tall condensed word, a small details row such as version and date), the release's accent colors from the theme, so posters and the signature edition match. Christmas Rose: the flower in its own tones with spruce, frost and candle gold, not white with red.
- **Files:** 2x PNG/WebP under about 400 KB each in `site/img/` (website) and the original Affinity file kept outside the repo; add the social preview through GitHub Settings (a manual owner step).
- **Owner, 24-Dec-2026:** Claude helps with the banner. Drawn shapes (SVG) and the free pictures already in the app are fine; still no generated images.
- **Open:** how to credit the maker in the repository (the maintainer), and whether the same art becomes an in-app wallpaper (separate licensing check per image).

## 6. Sidebar upgrade (built for 0.7.0)

- `SidebarSections`: Filters, Sources, Folders and Unpinned can be moved, hidden and folded; the order is saved in preferences. Unknown or missing ids are repaired, hiding a section never loses its data, and a user who changes nothing sees the old layout.
- **Pin limit: 6** (owner range was 5-7), a constant in `NavigationViewModel`. Users with more pins keep them but cannot add. The message at the limit was not looked at on screen.

## 7. Badges (ideas, no date)

Keep signed badge rules (pinned issuer, full-hash binding) unchanged. Built: progress to the next badges and a toast when one is earned. Candidates: category filter in the profile; tiers (bronze/silver/gold) for counters like listening hours; a "next badge" hint on Home; a shareable badge card image (reuses signed profile cards). Each needs a one-paragraph spec before building (what counts, when it resets, what is shown if the app was offline).

## 8. Easter eggs (built 22-Dec-2026)

Rules: no data changes, no network, off the main path, respect reduced motion, translated, nothing that hurts performance, each documented here and in the tests (so they do not break silently). Existing: tap the version in About 7 / 14 / 21 times.
| Draft | Trigger | Effect | Notes |
|---|---|---|---|
| Konami on Now Playing | up up down down left right left right B A | the seek wave spells NULL once, then returns | one animation, reduced motion = a toast instead |
| Flower card | typing `rose` in the command palette | shows the codename card for this release | depends on the palette |
| Midnight | playing a track at 00:00 local time | a tiny moon icon on the logo until next launch | local clock, no storage |
| Christmas logo | clicking the logo 5 times in December | logo wears the Christmas Rose colors for the session | no particles, no snow |
| Hidden playlist cover | a playlist named exactly `Null` | uses a special cover | cosmetic only |
Decision (21-Dec-2026): eggs may unlock **hidden badges**. They are local-only and unsigned (they cannot be shared as verified), listed in the profile only after unlocking, never as locked entries with hints. Each needs an id, a trigger, a one-line description and a test.

**Built 22-Dec-2026:** `BadgeKind.Hidden` in `badges.catalog.json` (no rule), `Preferences.HiddenBadges` (ids), `Helpers/Badges/HiddenBadges.cs` (`Unlock` records the id and shows one "Badge earned" toast; unknown ids and repeats do nothing). Profile `RefreshBadges` lists only unlocked hidden badges and never adds them to the "next badges" hints. Eggs wired: Christmas logo (`christmasrose`, from `SidebarView.OnLogoTapped`) and Midnight (`nightowl`, from the track-started hook in `MainViewModel`, local hour 0). **Differences from the draft:** Midnight covers the whole 00:00-00:59 hour (a single minute would be missed by most plays). Tests: `HiddenBadgeTests` (kinds, hour rule, both languages). **Also built 22-Dec-2026:** Konami (`Helpers/Theming/KonamiCode.cs`, fed from `MainWindow.OnAnyKeyDown`; works on any page when no text box has focus, because the seek bar sits in the player bar on every page, not only on Now Playing; `WaveSeekBar.SpellNull()` draws NULL in 5x7 dots for 3 s; with reduced motion the toast `Toast_Konami` is shown instead; an extra wrong key restarts the code) and the `Null` cover (`Playlist.IsNullCover`, name exactly `Null`, case-sensitive: the sidebar tile, playlist list and page header show a circle-off glyph instead of a track cover; a cover the user picked still wins). Tests `EasterEggTests`. Checked on screen: Konami in the dev app (letters pale because the bar is idle). Not checked on screen: the `Null` cover, reduced-motion toast. Flower card and moon built 22-Dec-2026: typing `rose` in the command palette shows "NullWave 0.7 Christmas Rose" and opens About; the Midnight egg puts a small moon on the sidebar logo until NullWave closes (`ThemeService.ShowMoon`). Neither was looked at on screen.

## 8b. Languages and tools evaluated (21-Dec-2026)

- **Rattle** (Anthropic research preview, Rust-like, proofs down to machine code): rejected for now. Unmaintained, not production-ready, no .NET interop, and NullWave has no need for machine-code proofs. Revisit only for a tiny security-critical piece, never for the app or plugins.
- **Plugin index checks:** small JavaScript gate (fast, no setup) plus the C# `verify-index` tool that shares code with the app. TypeScript, Python, Go: no benefit here.
- **Scripting inside the app** (user scripts): not planned; if ever wanted, evaluate an embeddable .NET engine such as Mond or WattleScript (not tested).

## 9. Order of work

Moved to [ROADMAP.md](../ROADMAP.md), which has the release for every open item.

## 10. Ideas from other apps: Sonara (read 21-Dec-2026)

Source: the README of github.com/Inventor365/Sonara (pasted by the owner; the code was not read). **Sonara is GPL-3.0 and NullWave is MIT: take ideas only, never code or assets.**

The ideas that fit (local-first, no accounts, free keyless) are designed in section 15. Not designed further:
- **Release and docs habits:** later an `.rpm` for Fedora.
- **Website:** a "looks" preview by link (`?look=winter`), a tour and an install guide page.

**Not for NullWave:** Google sign-in or any account, a hosted backend, YouTube Music Premium cookie sign-in and stream extraction inside the app (terms risk), Spotify Canvas / Apple motion artwork (third-party assets), macOS builds, Android apps.

## 11. Ideas from other apps: Sonora by sonorahq (read 21-Dec-2026)

Source: the README of github.com/sonorahq/sonora (pasted by the owner; code not read). GPL-3.0 or later: ideas only.

**What it is:** a native streaming client (Rust) for macOS, Linux and Windows that plays YouTube Music and local files, and refuses downloading.

**Taken from it:** signing through SignPath from GitHub Actions (12b), more install channels (12c to 12f), nightly builds (12e), the translation table in the README (built), icon packs (13), a settings file (14).
Community: GitHub Discussions first (already on); Matrix or Discord only if people ask.

**Not for NullWave:** a YouTube Music streaming client inside the app, macOS builds, install counters that phone home (would conflict with PRIVACY.md unless opt-in).

## 12. Install channels and signing (designed 21-Dec-2026; 12a built, 12c submitted, 12d drafted, the rest not built)

Rules, state and steps per store: [PUBLISHING.md](PUBLISHING.md).

Order by cost: SignPath prototype (put off by the owner on 23-Dec-2026) → WinGet → AUR → nightly → Flatpak (largest).

### 12a. Install source: the app knows how it was installed (built for 0.7.0)

- `InstallSource` (`Velopack, PortableZip, AppImage, TarGz, Flatpak, Aur, Dev`), found once at start: `FLATPAK_ID` or `/.flatpak-info`; a file `install-source` next to the executable, written by the package (`aur`, `deb`...), so no code per distro; Velopack (WinGet installs the same Setup.exe, so it counts as Velopack); otherwise the portable checks.
- Self-update only for `Velopack` and `AppImage`. For Flatpak and packages the update card says where updates come from and shows only the new version number. Portable keeps the link. The yt-dlp updater works everywhere, because it writes into the data folder.
- Shown in About and in "Copy diagnostics". Not seen yet with real portable, AppImage, Flatpak and AUR copies.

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
- **Submitted 21-Dec-2026:** [microsoft/winget-pkgs pull request 513610](https://github.com/microsoft/winget-pkgs/pull/513610), manifests for 0.6.6 in `packaging/winget/`. Tested in Windows Sandbox (x64): install, Apps entry (key and publisher `NullWave`) and start. `winget list --id ZenQuantDev.NullWave` finds nothing until the package is accepted; that is expected. How to run the Sandbox test: `packaging/winget/README.md`. Not tested: arm64, an update from an older version.
- Unsigned installers are accepted but Microsoft's virus scan may flag one; SignPath (12b) lowers that risk. README gets `winget install ZenQuantDev.NullWave`.

### 12d. AUR `nullwave-bin` (Arch and Manjaro)

- A PKGBUILD in its own AUR git repo: downloads `NullWave-<v>-Portable.tar.gz` from the GitHub release, checks its SHA-256 from SHA256SUMS, installs to `/opt/nullwave`, a `/usr/bin/nullwave` link, the `.desktop` file and icons, and writes `install-source` = `aur` (12a).
- `depends=(vlc ffmpeg)`, `optdepends=(yt-dlp)`; matches the Linux build, which plays through system VLC.
- **Draft written 21-Dec-2026:** `packaging/aur/` (PKGBUILD for 0.6.6 with the release hashes, `nullwave-url.desktop` named like the file the app writes so the menu shows one entry, README with the push steps). Not built with makepkg (no Arch machine here).
- Update by a small script after each release (version and hash). Needs an AUR account; **owner decision**. Fedora users stay on the AppImage; an `.rpm` stays an idea (section 10).

### 12e. Nightly / pre-release channel

- Velopack channels already exist (`--channel`). Add a scheduled workflow (once a day, only if `dev/*` changed) that builds with version `<version>-nightly.<yyyyMMdd>` and publishes a GitHub **pre-release** tagged `nightly` (replaced each time; old nightly assets deleted so the repo does not grow).
- Publish to the same feeds as stable versions: the switch "Also offer test versions" then covers them (23c). Switching back waits for the next stable version (no downgrade).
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
- Self-update off (12a).

## 13. Icon packs (designed, low priority: 0.8.x or later)

Today icons are `Material.Icons.Avalonia` kinds used directly: about 115 different kinds in AXAML and 95 in code. A pack system needs one indirection first; that is the real cost.
1. **Semantic names:** a static `AppIcon` list (`Play`, `Pause`, `Library`, `Radio`...) mapping to geometry. Today's Material kind stays the default for each name. A markup extension `{icon:Icon Play}` and a code helper replace `MaterialIconKind.X` gradually; a test fails if any AXAML still uses a raw kind once migration ends.
2. **Packs:** each pack is a folder `icons/<pack>/` with one SVG path per semantic name plus `LICENSE`. Candidates with MIT-compatible licenses: Lucide (ISC), Phosphor (MIT), Tabler (MIT). A missing icon falls back to Material, so a pack can be partial.
3. **Setting:** Appearance > Icons, live switch (icons re-resolve on change like the theme does). Stroke packs need one stroke width per density mode.
4. Plugins may ship packs later (same folder format, no code).
- Not before: density modes and the "looks" work (section 15 item 3), so icons are changed once.

## 14. Settings file (verdict: mostly already there)

- Settings live in `prefs.json` (about 140 values) plus `keymap.json`, `profile.json`, `badges.json`; `SettingsSnapshot` already zips them into every backup and `EncryptedBackup` protects them with a password. A Nix-style declarative file does not fit a desktop app with one user.
- What is still worth adding (small): **Export settings / Import settings** in Settings > Advanced, reusing `SettingsSnapshot` without the library database. Import rules: never import API keys or the profile signing key, no folders at all (changed 26-Dec-2026: only settings from a list of allowed ones, [guide 16](guides/16-settings-file.md)), ignore unknown names, clamp numbers to valid ranges, keep a copy of the current settings first (Undo). Use: moving to a new PC, sharing a setup, portable mode later.
- Optional for power users: a `defaults.json` next to the executable (or in a portable folder) applied only on first start. Only if someone asks.

## 15. Sonara ideas developed (from section 10)

Each has goal, logic and where it hooks in. Sizes: S = a day, M = a few days.
1. **Embedded lyrics first (S). Built 22-Dec-2026** (`FileLyrics`; "Save lyrics into file" not built). Turned off, the file is still used when no online source has lyrics. Left: "Save lyrics into file" writes provider lyrics into the tag after a backup of the file, off by default.
2. **Save queue as playlist (S). Built 22-Dec-2026**, also as a button in the queue header; the song playing now is not part of it.
3. **Looks with per-effect switches (M, with density and Christmas Rose).** A "look" = palette + optional font + optional icon pack (13) + effects. Each effect (blur, glow, animated wallpaper, cover tint) has its own switch; heavy ones default off on weak hardware (the hardware detector already exists). Christmas Rose becomes the first look.
4. **Player styles (M, later).** Now Playing layouts as separate views over the same view model: Default, Lyrics stage (big synced lyrics), Clock (time + small cover), Minimal. A setting picks one; the keyboard cycles.
5. **Small switches (S each):** "Show total length instead of time left" (one formatter); **Keep PC awake while playing: built 22-Dec-2026** (`KeepAwake`, Settings > Audio, off by default; Linux uses only the ScreenSaver call, no logind); "Plain pages" (no artwork tint).
6. **Import tally (S). Built 22-Dec-2026** (`ImportTally`: a message with a "Copy missing list" button, no dialog; plugin links, M3U and YouTube lists).
7. **Listen Together on the LAN (L, after 0.7.1 pairing).** Host makes a room (code + QR), only paired devices join; queue host-locked or open; sync by host clock offset (ping 5 times, take the median), clients seek when drift > 300 ms. Plays only files every device has (matched by the fingerprint key, section 1), otherwise the host streams over the existing Subsonic-style server (0.8.0). No internet server.
8. **Collaborative playlists without accounts (L, 0.8.0+).** Playlist changes as signed entries (device key, as profile cards), merged by time; roles editor/viewer; invites expire and can be revoked. Needs pairing and sync first.
9. **Smarter transitions (M). Skipping silence built 22-Dec-2026** (`EdgeSilence`; decodes only the first and last 10 s; not between songs of one album; silence at the start is skipped only when the next song is known: always, except with shuffle). No beat matching (ONNX too heavy).
10. **Troubleshooting and "Copy log" (S).** README section (AppImage FUSE2 on Ubuntu 24.04+, VLC missing on Linux, SmartScreen warning) and a "Copy log" item in the player's error toast reusing "Copy diagnostics".
11. **Website looks preview:** later, with section 5.

## 16. Other recommendations (from both apps and this review)

- **Translation coverage table:** built (README, between the `i18n` markers; a test counts the keys). Groundwork for community translations.
- **"What it is not":** built (README and DISCLAIMER.md).
- **Repology:** once WinGet and AUR exist, a Repology badge in the README shows every package for free.
- **No install counters:** GitHub release download counts are enough; nothing in the app reports installs.

## 17. Density modes (built for 0.7.0)

**Goal.** Comfortable, Compact, Cozy and the super-compact switch should look clearly different on every main page, not only in the track list. Same three cards and the same switch in Settings > Appearance. `ThemeService.DensityTable` holds every key and value; `DensityTests` checks that no key is missing and that sizes only grow from level to level. The global font sizes belong to the Font size setting.
Density modes in the dark theme were not looked at on screen (HANDOFF).

### 17b. Values of the first design (the code is right when they differ)
One level from the two settings: super-compact switch on = SuperCompact, else the row style (Cozy is shown as "Relaxed", the stored value stays `Cozy`). Sizes (heights, widths, art) are multiples of 4; paddings and margins are multiples of 2 (except the 1 px super-compact row margin); font sizes are whole pixels.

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
| Body / secondary / headers (`FontSizeBody` 14, `FontSizeSm` 12, `FontSizeHeading` 24 at Medium) | unchanged: the Font size setting owns them | | | |

Comfortable keeps today's look except the row spacing (8,5 → 8,4), the player bar (90 → 92) and What's New (24 all round → 24,20). The row pitch is set by the two text lines, not by the minimum height: that is why super-compact needs no gap between title and artist and a 1 px row margin. `Shapes.axaml` defaults stay equal to Comfortable so the first frame matches.

### 17c. How it applies

`ApplyDensity` writes the whole table with one `SetItems` call, so the window lays out once. Every use is a `DynamicResource`: nothing restarts. `Shapes.axaml` holds the Comfortable values for the first frame. Presets and saved looks store `Compact` or `Cozy`; only the label says "Relaxed".

### 17d. Must stay readable
- No text below 11 px at Medium font size; row fonts follow the Font size multiplier too, with 11 px as the floor.
- Click targets at least 24x24 px (WCAG 2.2 target size): row star and menu buttons, sidebar rows, player buttons. Player bar at 76 px must still fit the 40 px play button, the seek bar and the times.
- Russian labels are longer: no fixed text widths; sidebar labels trim with a tooltip; check the narrow sidebar (180 px) with Relaxed.

### 17i. Every window, not only the main one (owner, 21-Dec-2026)
The owner asked that density reach the whole app: Settings, Profile, onboarding, What's New, the keymap editor, every dialog, menus and popups. The keys are already app-wide (`ThemeService` writes `Application.Current.Resources`, which every window and popup reads). Fixed values blocked it, so the shared styles in `Themes/ControlStyles.axaml` use keys now; that one file reaches every window. One key per role, not per style. Comfortable keeps today's exact values (the 7 and 9 px paddings are the only odd ones; the test allows them).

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

## 18. Christmas Rose theme (built for 0.7.0; owner, 21-Dec-2026: full palette, TrueBlack keeps black, daisy art stays)

The 0.7.0 signature edition. Palette from the flower (white petals with a pink flush, green-yellow stamens, dark leaves) mixed with winter (spruce green, frost grey-blue, candle gold, dusty rose). Not all white with red. Static only: no snow, particles, timers or extra animation, so nothing costs old PCs anything.

### 18b. How it works
- **A full palette, not only an accent.** Picking the signature card selects the accent "Christmas Rose" (#D4819A dusty rose / #B5C43F stamen) **and** the edition surfaces below, on top of Light or Dark. Other accents keep the normal surfaces.
- **How it applies (built):** root-level overrides, the same proven way as TrueBlack (`ThemeService.ApplySurfacePalette`). `SurfacePaletteFor(mode, accent, light)` picks TrueBlack, then the edition for Light or Dark, else nothing; the old overrides are removed first, so leaving the edition restores the XAML theme exactly. Re-applied on theme-mode changes, accent changes and OS light/dark flips in System mode.
- **Stored as** the accent name only (`AccentColor = "Christmas Rose"`); no new setting. Look files carry it because the name joins the `LookFile` accent list.
- **TrueBlack + Christmas Rose:** TrueBlack wins for surfaces (pure black stays pure black for OLED); only the accent applies.
- **`AccentPalette.Compute` gets an optional page colour** (and Dim/Glow mix target). Today's accents pass nothing and do not change. Christmas Rose passes its Hover colour, the lightest dark background and the darkest light one, so accent text keeps 4.5:1 on every surface, hover included.
- **Oxeye Daisy** moves from the signature card to the end of `BaseAccents`, so people who use it keep it (duplicate-name check in tests). `CodenameAccent` is Christmas Rose, also the fallback for an unknown name. The About 14-tap reward still gives Oxeye Daisy (`OxeyeDaisyAccent`), because its toast says "Oxeye Daisy, forever" and About keeps the daisy art. The default accent for new installs stays Oxeye Daisy.
- **Preset:** `ChristmasRose` replaces nothing; added next to OxeyeClassic: Dark, "Christmas Rose", Comfortable, Medium, scene `frost`, wallpaper 35.
- **Scene `frost`** (built; static, OLED-safe = false, lite = yes): a green wash from the bottom, a frost glow top left and one small candle glow. Scenes may only use theme resources (`SceneDefinitionTests`), so it uses `ColorGreen`, `ColorBlue` and `ColorAmber`: with the edition these are the spec's green, frost blue and candle gold; with other themes it follows their colours.
- **Hero art:** About keeps the daisy art; Christmas Rose art would be a new asset.
- **Left to check by eye:** the rose accent next to the coral error red, and whether selected rows look too weak in Light (AccentDim #F9ECF0 on frost).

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

### 18f. Christmas logo Easter egg (section 8)
- Trigger: 5 clicks on the sidebar logo within 3 s, in December (local date from `DateTime.UtcNow.ToLocalTime()`, never `DateTime.Now`; the date is passed in so tests control it).
- Effect: the logo uses the petal/rose pair above for the session. Not saved. Implement as a session-only override in `ThemeService` that `LogoColors` checks first, then `LogoVersion++`. Works with any accent and theme.
- One toast, translated. With reduced motion, the same (there is no animation). Unlocks the hidden badge `christmasrose` (section 8 rule: local, unsigned, shown only after unlocking).
- Built: `Helpers/Theming/ChristmasLogoEgg.cs` (counts clicks; the month is passed in), `ThemeService.OnLogoClicked` and `ChristmasLogo` (session only), `LogoPalette.ChristmasRose`; the expanded sidebar logo handles `Tapped`. The collapsed rail logo is a button that expands the sidebar, so it does not count.

## 19. Better metadata (for 0.7.1; owner answers 22-Dec-2026 in 19g; step 0 built)

**State, 24-Dec-2026 (0.7.1):** steps 1 and 2 are built (`TagNames`, `LibraryService.SetMissingTags`). The year is a tag, kept only together with a genre: a song with nothing but a year
would count as tagged, and in a YouTube download it is the day of the upload. Years do not count as "similar" and are left out of the top tags. Steps 3 and 4 wait for the numbers from the owner's library.

**Goal:** tracks carry enough genre, year and tags that mood playlists, "similar track" picks and search have something to work with. Nothing is written to a file or saved without the user seeing it first (the existing rule).

### 19a. What exists today (checked 22-Dec-2026)
- `Track` has `Title`, `Artist`, `Album`, `TrackNumber` and `Tags` (a list of strings). **No genre field, no year field.**
- Local files: `LocalMetadataFetcher.DetectMediaType` reads `file.Tag.Genres` only to tell music from audiobooks and podcasts, then drops them. Embedded genre and year are never kept. `FetchAlbumAndTrackNumber` keeps album and track number only. This is the cheapest missing data: free, offline, no network address.
- Online: `MetadataLookup.GetTrackInfoAsync` asks the active provider (MusicBrainz is the default) and returns a `TrackDetails` (`Tags`, `Album`, art URL, summary). Tags are filtered by `TagDenylist` and capped at `MaxTags = 5`. `FindAlbumAsync` checks the other providers and keeps a hit only when artist and title match.
- `LastFmEnrichmentService` is a backfill for tracks with no tags (optional plugin, needs a Pro key, off by default). It has a retry-after list and staged tags.
- `TagsRaw` is in the full-text index, so tags already help search. `PlaybackNavigator` picks the next similar track by shared tags.
- The three built-in smart playlists (Recently Added, Most Played, Forgotten Favorites) use dates and play counts only, never tags. So the "identical or 2-5 tracks" complaint in `docs/PROJECT.md` most likely comes from mood playlists and similar-track picks. **This is not measured yet**: the owner sends the numbers first (19b).

### 19b. Step 0: measure before building (built)

"Tag coverage" in Settings > Maintenance (`TagCoverage`, over all songs): tracks with at least one tag, average tags per track, the 20 most common tags, tracks with no album. Its numbers decide whether the work below is needed as written. Better tags are planned for 0.7.1 (owner, 23-Dec-2026).

### 19c. Proposal (in this order, each step shippable alone)
1. **Keep embedded genre and year when a local file is imported or rescanned.** Genres go into `Tags` (normalised, de-duplicated, same cap and denylist). The year is kept as a tag too: no new column (19g 3).
2. **Tag clean-up map:** one small table that folds spellings together ("hip hop", "hip-hop", "Hip-Hop" to one form; "r&b" and "rnb"), applied to every source. Unit tests.
3. **MusicBrainz genres and year:** add optional `Year` and `Genres` to `TrackDetails` (new init properties with defaults; plugins built for the old contract keep working, see the plugin API version rule in `docs/PLUGINS.md`). The MusicBrainz plugin fills them from the recording's genres and first release date.
4. **Suggest, then save:** results from steps 1 to 3 are staged and shown as "Suggested tags" with the track list before and after; the user accepts all or picks. Reuses the Last.fm backfill's staging and retry-after code; do not build a second one.
5. **Smart playlists that use it:** only after the numbers from 19b: "Genre mixes" (one playlist per genre with at least 10 tracks) and "Decades". Waits (19g 2).
6. **AcoustID (after 0.8.0)** feeds the same staging list; nothing in this spec waits for it.

### 19d. Rules
- Network: MusicBrainz only (already listed in `PRIVACY.md`); 1 request per second, descriptive User-Agent (already done). No new address.
- Never overwrite tags the user typed. Staged values only fill empty fields unless the user chooses "replace".
- A wrong match is worse than none: keep the existing "same artist and similar title" check; show the matched title and artist in the suggestion.
- Radio, audiobooks and podcasts are skipped.

### 19e. Tests to add
Coverage function; tag clean-up map (spellings, denylist, cap); import keeps embedded genres and year from a small test file made in the test (TagLib can write one); staged suggestion is not applied until accepted; user-typed tags survive; a provider that returns no year or genres leaves the track unchanged; old-contract plugin still loads.

### 19f. Risks
MusicBrainz genres are sparse for new or obscure music (expect gaps); crowd tags can be noisy (denylist plus cap); rate limit makes a big library slow (background, resumable, shows progress, pauses on battery saver).

### 19g. Owner answers (22-Dec-2026)
1. Measure first (step 0), then decide the rest from the numbers.
2. Better tags for the existing features first. No new smart playlists yet (19c step 5 waits).
3. Genre and year are kept as tags only. No new columns and no new list columns.

## 20. Plugin store and index (built for 0.7.0; owner answers 22-Dec-2026 in 20f)

**Goal:** a user can browse, install and update signed plugins inside the app, and the website lists the same plugins. Security first: nothing installs without a valid signature, the right hash and the user's confirmation.

### 20c. Rules
- One address, listed in `PRIVACY.md` with what is sent (a plain GET: IP address and the app's User-Agent, no id, no list of installed plugins). Prefer the raw file of the index repo; a second address (a CDN) only if the first is blocked, and then listed too.
- Public key is in the app; private key stays on the maintainer PC (`nullwave-store.key`, never opened by any tool in this repo's sessions).
- Download addresses must be GitHub release assets of the index repo's owner; the app checks the host against a short allowlist before downloading.

### 20e. Rollback protection

An old signed list served again would be valid, so the list carries a top-level `serial` number that rises with every signed list; the app refuses a lower one than it has seen. The app and `validate.mjs` ignore fields they do not know.

### 20g. Built 22-Dec-2026 (shown to everyone since 23-Dec-2026)
- `PluginStoreClient`: fetches `plugins.json` and `.sig` from raw.githubusercontent.com on Refresh only, checks the signature first, keeps the last good copy, 1 MB and 30 s limits, packages only from this index repository's releases. `StoreListException` tells apart: unreachable, not signed, bad signature, older list; each has its own text.
- **`serial`:** the app reads an optional top-level number and refuses a lower one (or none after one). Owner, 23-Dec-2026: use it, starting at 1. `verify-index` asks for it on a signed list; it is described in `INDEX-FORMAT.md` in the index repository.
- **Radio directory:** asks every radio plugin that is on, not only the active one; the user's plugins come before Radio Browser. Stations are tagged `<plugin id>:<station id>`; only Radio Browser stations are repaired.
- `PluginStoreViewModel`: one row per plugin with its newest version that this NullWave can run, Install / Update, installed state. Removing stays in the installed list. Update hints once a day are off by default and run at start.
- Checked 23-Dec-2026: the whole path with a throwaway key and a local server (install, play, update, uninstall, old list and swapped package refused; Windows); install from the real signed list on Windows and Fedora, played there on Fedora. Not tried: an update from the real list (there is no newer version yet).
- **Website button (built 23-Dec-2026):** `nullwave://plugin/install?id=<id>` opens Settings > Integrations, loads the signed list and does what the row's Install button does, so it always asks.
  The link carries only an id (`ShareLink.TryParsePluginInstall`); any page can open one, but it can only name a plugin from the signed list. `site/build.ps1` runs `verify-index --download` before it writes buttons.
  No zip download as a fallback (section 5 planned one): a zip installed by hand runs inside NullWave with full rights, a store install does not. The page shows the steps in the app instead.
- **Websites before Install (23-Dec-2026):** every entry has `allowedDomains`; the row and the website show it, and the app refuses a package whose `plugin.json` lists others. `verify-index` checks it too.
- Not built: the agreement text for unverified plugins ([PLANS.md](PLANS.md#small-leftovers)), the package hash in the confirmation dialog.

### 20f. Owner answers (22-Dec-2026)
1. The index is the raw file in the index repository only. No jsDelivr copy.
2. Update checks are off by default.
3. Store plugins stay radio only in 0.7.0.

## 21. Website v1 (public since 01-Jan-2027; owner answers 22-Dec-2026 in 21g)

Builds on section 5 (what else it can hold) and 5b (banners). Look and rules: [DESIGN-SYSTEM.md](DESIGN-SYSTEM.md).

### 21d. Rules
Privacy page and the app's `PRIVACY.md` are one file; every network address on the site is fetched at build time, never by the visitor's browser from a third party; the download page links only to this repository's releases.

### 21h. Built 22-Dec-2026
- `site/`: `build.ps1`, `template.html`, `index.body.html`, `style.css`. Try it: `pwsh site/build.ps1 -Out site-out`, then open `site-out/index.html`.
- Pages: Home, Download (names, sizes and SHA-256 from the latest release), Guide, Changelog, Privacy, Code signing policy. Markdown is rendered by PowerShell's own `ConvertFrom-Markdown`, so there is no new dependency. System fonts, so no font files.
- The script stops on broken links or sections, missing images or alt text, scripts, and anything loaded from another site.
- `.github/workflows/site.yml` builds a preview on every change. **To publish (owner):** merge to `main`, Settings > Pages > Source: GitHub Actions, then run the Website workflow on `main` with "publish" ticked.
- **Redesigned 23-Dec-2026:** new front page (Anton headlines, self-hosted in `site/fonts`; a waveform that fills while the page scrolls, CSS only; download buttons that point to
  the newest files), "On this page" list on the text pages, a page for missing addresses, link previews. Pictures are WebP in `site/img`, taken from the app in the Christmas Rose look;
  the site went from 5.8 MB to 0.4 MB. To renew one, for each look: `ffmpeg -i shot.png -quality 90 site/img/library-dark.webp`.
- The front page describes 0.7.0, so a publish run stops while the newest GitHub release is not the version in `NullWave.csproj`.
- **Second pass 23-Dec-2026** (`docs/DESIGN-SYSTEM.md`): looks Auto, Light, Dark and True black (`theme.js`, the only script; the build refuses any other), page and band colours, layout from 320 to
  5120 px, pages Plugins (reads the signed list when the site is built), Legal, Disclaimer, Security and Third-party notices, content security policy, CC0 pictures.
- **Third pass 23-Dec-2026:** search engine data, sitemap, link preview, questions, palette demo, lyrics, download help (`docs/DESIGN-SYSTEM.md` 6c).
- Not checked: screen reader, a real phone, Safari and Chrome.

### 21g. Owner answers (22-Dec-2026)
1. `github.io` project page, built from `site/` in this repository.
2. No Plugins page until the in-app store is checked. (Replaced 23-Dec-2026: the page exists and reads the signed list.)
3. The docs pages reuse `GUIDE.md`.

## 22. Fingerprint schema (built 22-Dec-2026; builds on section 1; owner answers in 22g)

0.7.0 has the schema and the rule only. The offline job ships in 0.7.2, the lookup and its dialog after 0.8.0 (owner, 24-Dec-2026, section 1).

### 22a. Schema step 13

- `CurrentSchemaVersion` is 13. Older builds show the "newer version" warning and refuse to restore a backup of such a library; 0.6.6 opens it and keeps the new columns.
- Columns on `Tracks`, nullable text: `ContentHash` (indexed, not unique: copies exist), `Fingerprint`, `AcoustId`, `MbRecordingId`. `CreateTable` adds them before the steps run; step 13 only raises the version, after the backup. `Track.Id` is never replaced.
- Backup and restore carry the columns; CSV and M3U export ignore them; "Copy diagnostics" leaves them out (they identify files).

### 22b. `TrackKey` rule
A pure function `TrackKey.For(Track)`: `mb:<MbRecordingId>` if set, else `fp:<first 32 hex of SHA-256 of Fingerprint>`, else `sha:<ContentHash>`, else null. Lower-case, stable, never changes for the same inputs. Used later by sharing, sync, Subsonic ids and scrobble matching; nothing in 0.7.0 reads it.

### 22e. Left for 0.7.2
Computing hashes or fingerprints, `fpcalc`, AcoustID calls, the PRIVACY.md text and the opt-in dialog (drafts in section 1). A small first step would be: compute `ContentHash` for new imports only, offline, in the existing import step (no network, no privacy change); the duplicate finder could use it. Not planned unless asked.

### 22g. Owner decisions (22-Dec-2026)

- Four columns, no `Year`: nothing would read or fill it, and 19g keeps the year as a tag only.
- Every filling job (content hash, fingerprint, ids) waits for 0.7.2.

## 23. Update channel: stable or test versions (built 22-Dec-2026)

**Goal:** someone on a stable version can choose to get betas, and someone on a beta can go back to stable, without reinstalling.

### 23b. How it works
- Stable and beta builds are published to the same Velopack feeds (`full`, `fx`, `linux`); GitHub marks betas as "pre-release". So no new feed is needed, only the flag.
- One switch in Settings > Updates: "Also offer test versions". `Preferences.IncludePreReleases` (`bool?`): empty follows the installed build as before, so nobody sees a change after updating.
- Changing it forgets the last answer; the next check uses the new choice. The switch is locked while an update is downloading or ready to install.
- Switching off on a beta never downgrades: the next stable version is offered when it is newer.
- Hidden for Flatpak and distro packages: their package manager decides.
- Same address as today (GitHub releases), so `PRIVACY.md` does not change.

### 23c. Not part of this
- Nightly builds (12e). If they come, publish them as GitHub pre-releases to the same feeds and this switch covers them; a separate `nightly` feed would need a second setting.

### 23d. Checks (owner, by hand)
- With an installed 0.6.6: switch on, check, a newer beta is offered (needs a published beta). Switch off again: "up to date".

## 24. Cover editor (built 22-Dec-2026, hidden; to be shown in 0.7.1)

Owner request: covers work well, but some have black borders (example: "x - pastel ghost"). Wanted: a simple editor with rotate, crop and straighten, resize, undo/redo, reset, format and quality.

### Built
Everything under 24c, except what is listed there as "Later". The settings are in `art/edit_{id}.json`, which names the result it
made, so picking another cover or using Reset cover simply makes the old settings stop applying. Code:
`Helpers/Imaging/CoverEdit.cs`, `ImageLoad.cs`, `Services/Library/LibraryService.CoverEdit.cs`,
`Views/Controls/CropArea.cs`, `Views/Dialogs/CoverEditorDialog`. Extracted art is trimmed only when not square.
The edited cover is written into files under the same tag-write setting as picked covers. The owner can change that.

### 24c. Version 1
One song at a time, behind `DevMode.ShowV07Features` until tested: **Remove borders** (automatic, with tolerance), crop (free, square, original ratio), rotate 90 degrees and flip, straighten (zooms so no empty corners), maximum size, format and quality with the resulting file size, undo/redo, reset, hold to compare with the original. No new package: a small own crop control (the only NuGet one found is circular/avatar oriented and built for Avalonia 11).

Later: apply to a whole album or selection, drop or paste an image, save a copy, pad to square with blur or colour, brightness and contrast, playlist covers.
Not planned: filters, text, layers, AI retouching, perspective.

### 24d. Data model
- The untouched source is kept as `src_{id}` with a small record of the edits; the result is always rendered from the source, so editing again loses nothing.
- The result is a new `custom_{id}_{ticks}` file, never written in place. Automatic refreshes already leave such files alone and the new name refreshes the caches.
- "Reset edits" returns to the source; the existing "Reset cover" returns to the automatic cover. `src_` must count as user art (kept by clear-all, backups and sweeps).
- The copy embedded in the audio file stays JPEG and follows the tag-write rules.

## 25. Smart features settings (built 22-Dec-2026)

**Goal:** open the page and see at once which AI model is used, whether it works, and what to press if it does not.

### 25b. The page
Two differences from the text below: when no AI app answers, a row offers Use, because what is downloaded is unknown; the status text has no link to the guide.

1. **Status card.** One sentence and one button that fits it:
   - "Qwen 2.5 7B is in use" - Check again
   - "Qwen 2.5 7B is not downloaded. Llama 3.2 3B is used instead" - Download (4.7 GB)
   - "Ollama does not answer" - Check again, link to the guide
   Below it one small line with this PC's memory and graphics card.
2. **Model list** instead of dropdown and cards. A row: name, size, how it runs here ("Runs well" / "Slow on this PC"), marks "In use", "Recommended", "Downloaded", and one button: Use or Download. First the five size steps and everything downloaded; "Show all models" opens the rest.
3. **On battery**: one switch with one dropdown (downloaded models only). "Plugged in" goes away: that is the model in use. Shown only on a PC with a battery.
4. **What AI does**: AI for mood mix. (Smart Shuffle confidence was removed 22-Dec-2026: it never did anything.)
5. **Works without AI** (never grey): location and mood mix, tagging with a chatbot.

### 25d. Decided by the owner (22-Dec-2026)
1. A list with one button per row. 2. "Plugged in" is removed.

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

## 26. Setup extras (built 22-Dec-2026)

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
- A small picture of NullWave (sidebar, three songs, player bar) drawn with the same theme brushes, so it follows theme, accent and logo by itself.
- Place: in the left rail under the steps, where there is free space. No extra scrolling; hidden when the rail is narrow (window under 900 px).

### 26d. Decided by the owner (22-Dec-2026)
Card on top of Library: yes, to try. Preview: left rail.

## 27. Built ahead and hidden: five features (owner, 24-Dec-2026)

**Changed by the owner on 25-Dec-2026: new features go to 0.7.2, not into the 0.7.1 branch.** Where this section says 0.7.1, the plan of 24-Dec-2026 speaks.
The owner wanted these built in the `dev/v0.7.1` branch to save time later, and hidden until a later version: library sync, full-screen player, yearly recap, downloadable wallpapers, system notifications.
This is the plan, not the spec. Each one gets a short spec, approved by the owner, before its code.
Worked out since (25-Dec-2026): designs in [NEXT-FEATURES.md](NEXT-FEATURES.md), build guides in [guides/](guides/README.md).

### 27a. When it starts

What is built now is checked first (owner). As a list (proposal): 0.7.0 is released; the owner has tried what is new in 0.7.1; pairing has been tried between two real machines.

### 27b. Rules (proposal)

- **An own switch.** 0.7.1 will drop `DevMode.ShowV07Features` when pairing is shown, and that would show these too. They get a second one, for example `DevMode.ShowFutureFeatures`, on only with `--dev`.
- **Hidden means switched off:** no network request, no timer and no notification for normal users.
- **A database change cannot be hidden.** It reaches every user with the release, so it goes in only when its feature needs it and with the usual backup.
- They never hold up a release. If 0.7.1 is ready first, it ships with them hidden.

### 27c. The five

| Feature | Exists | Missing | Needs |
|---|---|---|---|
| **System notifications** | `NotificationRouter` with tests, not wired; plan in [PLANS.md](PLANS.md) | sending on Windows and Linux, a switch (off by default), only when the window is not in front | - |
| **Full-screen player** | lyrics, covers, controls, gamepad | the page itself; it must not change the look of the main window | designs for the owner to choose from |
| **Yearly recap** | seconds listened per day (`ListeningSegments`, since 0.6.6), play count and last play per song | **which song was played when.** Nothing saves it, so top songs or artists of a year cannot be worked out afterwards | song history first (27d), in 0.7.2 |
| **Downloadable wallpapers** | `WallpaperCatalog`: safe download with size and SHA-256 check; the address is a placeholder | a repository with the list, the page, a limit for the cache | pictures with a clear licence, chosen by the owner; the address in `PRIVACY.md` |
| **Library sync** | the owner's rules ([PAIRING.md](PAIRING.md), "Sync") | step 8 of pairing: change stamps, deletions, preview, backup | pairing steps 5b and 7 first; a spec, because a mistake here can lose data |

### 27d. Song history: the one with a date (owner, 24-Dec-2026: yes, it may be saved for everyone)

A recap for December 2027 can only show songs from the day saving starts. So this part ships switched on in 0.7.2 (first planned for 0.7.1), while the recap itself stays hidden. It is built after the present work is checked, like the rest.

**Two designs exist, the owner chooses one:** this one, and an own table with one row per play ([guide 01](guides/01-song-history.md#two-designs-one-to-choose), which compares both). Do not build both.

**Design (smallest way).** `ListeningSegments` already gets a row for every stretch of listening. Each row also gets the song; no second table.

- Three new nullable columns in `ListeningSegmentRecord`: `TrackId`, `Title`, `Artist`. Title and artist are copied, so the recap can still name a song that was deleted later.
- `ListeningRecorder.Tick` also gets the song and closes the open row when the song changes, as it already does for a new day or media type.
- `CreateTable` adds missing columns by itself, so schema 13 stays and old rows keep an empty song. To check: 0.7.0 opens such a library, and a backup made before it can be restored.
- A switch "Remember which songs I play" under the listening streak in Settings > General, on by default. Off: the three columns stay empty. It has no effect while the streak is off, because then nothing is saved at all.
- "Delete song history" next to it empties the three columns and keeps the days of the streak.
- Never sent anywhere, not part of profile sharing. `PRIVACY.md`, the paragraph on the listening streak, says so in the same commit.

**The recap counts** listened seconds per song and artist, not plays: a pause makes two rows. Same song, new id (merged or added again): group by artist and title when the id is gone.

**Tests:** a song change closes the row; crossfade gives one row per song; the switch off leaves the columns empty; the streak shows the same days as before; deleting the history keeps the days; an old database opens and gets the columns.
