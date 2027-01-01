# Design notes for 0.7.0 and later

> Written designs: goal, design, risks, open questions. Items marked **UNVERIFIED** were not tested. For parts that are built, only what was decided, what is unusual and what is left stays here; the full specs are in git (`git show d6c77f2:docs/FUTURE-DESIGN.md`). What is due when: `ROADMAP.md`. Owner decisions: [PROJECT.md](PROJECT.md). Section numbers never change, because the code refers to them.

Contents: 1 Track identity and fingerprinting - 2 Song recognition - 3 Subsonic server (v0.8.0) - 4 Portable mode - 5 Website and plugin hosting - 6 Sidebar upgrade - 7 Badges - 8 Easter eggs - 8b Languages and tools - 9 Order of work - 10 Sonara ideas - 11 Sonora ideas - 12 Install channels and signing (SignPath, WinGet, AUR, nightly, Flatpak) - 13 Icon packs - 14 Settings file - 15 Sonara ideas developed - 16 Other recommendations - 17 Density modes - 18 Christmas Rose - 19 Better metadata - 20 Plugin store and index - 21 Website v1 - 22 Fingerprint schema - 23 Update channel - 24 Cover editor - 25 Smart features settings - 26 Setup extras

## 1. Track identity and fingerprinting (foundation, build before song recognition and Subsonic)

**State, 24-Dec-2026 (0.7.1): built.** "Find duplicates by sound" keeps the fingerprint of each song (`SoundMatcher.SavedPrintAsync`, folder `sound` in the data folder, about 8 KB for a song of 4 minutes), so a second check reads only new or changed files. "Identify by sound" in the song menu (`SongIdentifier`) asks AcoustID, shows the names, and saves only what stays ticked, together with `AcoustId` and `MbRecordingId`.
- FFmpeg makes the fingerprints, so neither `fpcalc` nor AcoustID.NET is needed. It must be a build with Chromaprint: the Windows "essentials" build has none, and comparing by sound then does nothing (seen 26-Dec-2026).
- The `Fingerprint` column stays empty (the fingerprints are files in `sound`): it would put every fingerprint into memory with the library. The MusicBrainz id is the better key anyway, because two encodings of a song have different fingerprints.
- **Hidden until the maintainer registers NullWave** (free, acoustid.org/new-application) and puts the key into `SongIdentifier.AppKey`. AcoustID says to ship this key with the app, so it is not a secret.
- **From 1 Jan 2027 AcoustID also wants a key of each user** (free, acoustid.org/api-key). It goes into Settings > API keys. Since then the user does not have to copy it: [the service](https://acoustid.org/webservice) can hand the app a link and a short code, and the user only approves (read 01-Jan-2027, not built). The key shown after signing in on the website is this one, not the application key. AcoustID is free for non-commercial use and for open-source apps.
- Not built: identifying new imports by itself, a list of all songs without tags in Maintenance, covers from the Cover Art Archive, the "possible mismatch" warning.
- Checked with made-up answers and a real fingerprint from FFmpeg. **Not checked with the real service: that needs the key.**

**Why the keys exist:** `Track.Id` is a random `Guid` made on each install, so the same song has another id on another PC. That blocks sharing links, sync, Subsonic ids and good duplicate detection. Optional keys on each track solve it; `Id` is never replaced.

| Field | What | State |
|---|---|---|
| `ContentHash` | SHA-256 of the sound only, without tags and cover (a hash of the whole file changes with every tag edit, 26-Dec-2026) | filled since 0.7.2 ([guide 15](guides/15-song-keys.md)), used by library sync |
| `Fingerprint` | Chromaprint string (same song in any format or bitrate) | column empty |
| `AcoustId`, `MbRecordingId` | ids from AcoustID and MusicBrainz | written by "Identify by sound" (hidden until the key is registered); list sending and sync use them |
| `TrackKey` (computed) | best available: MusicBrainz id, else fingerprint hash, else content hash | rule built, section 22 |

- Uses: duplicates across formats, share links that find the song on another PC, sync matching, stable Subsonic ids, scrobble matching, and filling tags (AcoustID > MusicBrainz recording > genres, tags, year).
- Chromaprint is LGPL 2.1: if `fpcalc` is ever shipped, it is a separate program with its licence in `LICENSES/` and `THIRD-PARTY-NOTICES.md`, never linked statically. Today FFmpeg does the work.

**Opt-in (owner decision 21-Dec-2026):** AcoustID lookups are off until the user turns them on, with an explanation first. Draft of the dialog and PRIVACY.md text:
- **What is sent:** a compact fingerprint of the audio (a numeric summary, not the song, it cannot be played back) and the track length. No file name, no path, no account, no device id.
- **Who gets it:** acoustid.org, then musicbrainz.org for the matching song details (name, artist, album, year, genres).
- **When:** only when you press "Identify" or turn on "Identify new imports"; never in the background without that switch.
- **What you get:** suggested tags that are shown to you and saved only after you accept.
- **How to stop:** one switch in Settings; already stored fingerprints stay on this PC and can be cleared in Maintenance.
- Fingerprints are computed on this PC (local, offline); only the lookup uses the network. The offline parts (content hash, duplicate detection by fingerprint) work without opting in.
- **Order (owner, 24-Dec-2026):** the offline keys in 0.7.2, the lookup with its window and PRIVACY.md text after the phone server (0.8.0). "Identify by sound" was built in 0.7.1 and stays hidden until the key is there.
- **Limits checked 21-Dec-2026:** the AcoustID FAQ says an application must register for its own client key; free for non-commercial use (secondary source: Wikipedia). The **3 requests per second** figure is only in the pyacoustid library code, not on an official page: throttle to 1 request per 350 ms and confirm on acoustid.org before release. AcoustID.NET (wo80) is a C# reimplementation of Chromaprint (netstandard2.0, newest NuGet version 2.5.0), its own license file was not found by search; the Chromaprint code is MIT except an FFmpeg-derived resampler (LGPL 2.1), so the whole is treated as LGPL 2.1. Read the LICENSE file in the repository before choosing it over the separate `fpcalc` program.

## 2. Song recognition (after the phone server, 0.8.0)

- **Files and downloads without good tags:** strong fit. Fingerprint -> AcoustID -> MusicBrainz, show the result for the user to accept (same "shown before saved" rule as other metadata).
- **"What is playing around me" (microphone or system loopback):** AcoustID is built to match whole tracks or long clips from the start, not a few seconds of noisy room audio like Shazam. Expect poor results. **UNVERIFIED, test with a prototype before promising it.** Free keyless alternatives for this do not exist; AudD and ACRCloud have limited free tiers with keys.
- Recommendation (owner agreed 21-Dec-2026): promise only "identify files and downloads" first; microphone mode is a later experiment.
- **Other uses of the same fingerprint work, cheaper than microphone listening:**
  1. "Identify" in Maintenance for every untagged file, shown as a list of suggestions with before/after tags.
  2. Identify on import for downloads with junk titles (opt-in switch).
  3. Duplicate finder across formats and bitrates ("same song as ... 320 kbps"). Built 22-Dec-2026 (`SoundMatcher`); since 0.7.1 it keeps the fingerprints on disk.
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

**How it fits together (one source of truth):**
- The plugin index repository (`ZenQuantDev/NullWave-plugins`) holds `plugins.json` and `plugins.json.sig` (Ed25519; the private key stays on the maintainer PC, the public key is in the app) and the plugin zips as **GitHub Release assets** with a `sha256` in the list. The app reads the list from there; no website is needed for that.
- The website is built from `site/` in the main repository and reads the same list at build time. Its "Install in NullWave" button opens `nullwave://plugin/install?id=...`; the app checks signature and hash and always asks. There is no zip download as a fallback (reason in 20g).
- The website has no accounts, no cookies and no analytics, like the app.
- Limits: GitHub Pages about 1 GB of site and 100 GB a month (soft); plugin programs go into Release assets, not onto Pages. Keep the signing key out of CI.
- **Checker:** `tools/NullWave.StoreSign verify-index` shares `StoreSignature` with the app (tested by `StoreVerifyTests`) and checks the list signature, each entry and, with `--download`, each package hash. The index repository runs it in CI. The tool must follow the rules in `PluginStore`.
- Ideas for the site that are not built: wallpaper and translation catalog, a page that checks a shared profile card or badge.
- Decided: the free `github.io` address (21g). English first, Russian later.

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

Rules: no data changes, no network, off the main path, respect reduced motion, translated, nothing that hurts performance, each written down here and tested. Also in About: tap the version 7, 14 or 21 times.

| Egg | Trigger | Effect |
|---|---|---|
| Konami (`KonamiCode`) | up up down down left right left right B A, on any page without a text box in focus (the seek bar is on every page) | the wave spells NULL for 3 s; with reduced motion a toast |
| Flower card | typing `rose` in the command palette | shows the release name and opens About |
| Midnight (badge `nightowl`) | a track starting between 00:00 and 00:59 local time (one minute would be missed by most plays) | a small moon on the sidebar logo until NullWave closes |
| Christmas logo (badge `christmasrose`) | 5 clicks on the sidebar logo in December (18f) | the logo wears the Christmas Rose colours for the session |
| `Null` cover | a playlist named exactly `Null` | a circle-off glyph instead of a track cover; a cover the user picked wins |

**Hidden badges** (decision of 21-Dec-2026): local only and unsigned, so they cannot be shared as verified; listed in the profile only after unlocking, never as locked entries with hints. Code: `BadgeKind.Hidden`, `Preferences.HiddenBadges`, `Helpers/Badges/HiddenBadges.cs`; tests `HiddenBadgeTests`, `EasterEggTests`.
Checked on screen: Konami. Not looked at: the `Null` cover, the reduced-motion toast, the flower card and the moon.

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
- **Draft written 21-Dec-2026:** `packaging/aur/` (PKGBUILD for 0.6.6 with the release hashes, `nullwave-url.desktop` named like the file the app writes so the menu shows one entry, README with the push steps). It builds and installs on Arch (23-Dec-2026, PKGBUILD header).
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

## 14. Settings file (built for 0.7.2)

- A Nix-style declarative file does not fit a desktop app with one user. Settings stay in `prefs.json`, `keymap.json`, `profile.json` and `badges.json`, and backups already hold them.
- Added: **export and import of settings** (`SettingsFile`, [guide 16](guides/16-settings-file.md)), with Undo. Only settings on a list of allowed ones, with ranges; never keys, the signing key or folders; unknown names are ignored.
- Idea, only if someone asks: a `defaults.json` next to the program that is applied on the first start.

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

### 17b. Values

The table of sizes is `ThemeService.DensityTable` (the first values, as designed, are in `git show d6c77f2:docs/FUTURE-DESIGN.md`). The rules behind it:
- One level from the two settings: super-compact switch on = SuperCompact, else the row style. `Cozy` is shown as "Relaxed"; the stored value stays `Cozy`.
- Heights, widths and art are multiples of 4; paddings and margins multiples of 2 (except the 1 px super-compact row margin); font sizes are whole pixels.
- The Font size setting owns body, secondary and header sizes.
- The row height comes from the two text lines, not the minimum height: that is why super-compact has no gap between title and artist. `Shapes.axaml` holds the Comfortable values for the first frame.

### 17c. How it applies

`ApplyDensity` writes the whole table with one `SetItems` call, so the window lays out once. Every use is a `DynamicResource`: nothing restarts. `Shapes.axaml` holds the Comfortable values for the first frame. Presets and saved looks store `Compact` or `Cozy`; only the label says "Relaxed".

### 17d. Must stay readable
- No text below 11 px at Medium font size; row fonts follow the Font size multiplier too, with 11 px as the floor.
- Click targets at least 24x24 px (WCAG 2.2 target size): row star and menu buttons, sidebar rows, player buttons. Player bar at 76 px must still fit the 40 px play button, the seek bar and the times.
- Russian labels are longer: no fixed text widths; sidebar labels trim with a tooltip; check the narrow sidebar (180 px) with Relaxed.

### 17i. Every window, not only the main one (owner, 21-Dec-2026)

Density reaches the whole app: the keys live in `Application.Current.Resources`, and the shared styles in `Themes/ControlStyles.axaml` use them. One key per role, not per style.
- Floors: `icon-btn.sm` and `help-btn` stay 24; menu items never below 24.
- Left fixed on purpose: inner spacing of single pages (onboarding, the left Profile panel, charts), the command palette search row and the downloader consent page (their edges match no key without changing Comfortable), `card-select` and `duo-chip` (their text must fit), tooltips, scroll bars, window chrome.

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

The colours of every theme key, Light and Dark, are in `ThemeService` (the surface palette of the edition). Red is coral, not pink, so errors do not look like the rose accent.

### 18d. Palette: accent and shared keys

Accent pair "Christmas Rose": primary #D4819A, secondary #B5C43F; `AccentPalette.Compute` derives the rest against the edition's page colours (18b). The Source, Mood and Status colours are unchanged on purpose.

### 18e. Measured contrast (WCAG, 21-Dec-2026)

Every text colour against every background of its mode reaches 4.5:1. Lowest: red on Dark Hover 4.64, muted text on Dark Hover 4.71. Black on the rose is 7.41 (white would be 2.84). The default theme was lower then (muted text on Hover 3.69), so Christmas Rose was the first palette that keeps 4.5:1 on Hover.

### 18f. Christmas logo Easter egg (section 8)
- Trigger: 5 clicks on the sidebar logo within 3 s, in December (local date from `DateTime.UtcNow.ToLocalTime()`, never `DateTime.Now`; the date is passed in so tests control it).
- Effect: the logo uses the petal/rose pair `LogoPalette.ChristmasRose` (#F6E4EA / #C96F8A) for the session. Not saved. Implement as a session-only override in `ThemeService` that `LogoColors` checks first, then `LogoVersion++`. Works with any accent and theme.
- One toast, translated. With reduced motion, the same (there is no animation). Unlocks the hidden badge `christmasrose` (section 8 rule: local, unsigned, shown only after unlocking).
- Built: `Helpers/Theming/ChristmasLogoEgg.cs` (counts clicks; the month is passed in), `ThemeService.OnLogoClicked` and `ChristmasLogo` (session only), `LogoPalette.ChristmasRose`; the expanded sidebar logo handles `Tapped`. The collapsed rail logo is a button that expands the sidebar, so it does not count.

## 19. Better metadata (for 0.7.1; owner answers 22-Dec-2026 in 19g; step 0 built)

**State, 24-Dec-2026 (0.7.1):** steps 1 and 2 of 19c are built (`TagNames`, `LibraryService.SetMissingTags`). Genre and year from the song's own file are kept as tags, one spelling per tag. The year is kept only together with a genre: a song with nothing but a year would count as tagged, and in a YouTube download it is the upload day. Years do not count as "similar" and are left out of the top tags. Steps 3 and 4 wait for the numbers from the owner's library.

**Goal:** songs carry enough genre, year and tags for mood playlists, "similar track" picks and search. Nothing is saved without the user seeing it first. The three built-in smart playlists use dates and play counts, never tags, so the "identical or 2-5 tracks" complaint most likely comes from mood playlists and similar-track picks. **Not measured.**

### 19b. Step 0: measure before building (built)

"Tag coverage" in Settings > Maintenance (`TagCoverage`, over all songs): tracks with at least one tag, average tags per track, the 20 most common tags, tracks with no album. Its numbers decide whether the work below is needed as written. Better tags are planned for 0.7.1 (owner, 23-Dec-2026).

### 19c. Steps (each can ship alone)

1. Keep embedded genre and year at import and rescan. **Built.**
2. One spelling per tag, from every source. **Built.**
3. MusicBrainz genres and year: optional `Year` and `Genres` on `TrackDetails` (plugins built for the old contract keep working).
4. Suggest, then save: results are shown as "Suggested tags" before and after; reuse the staging and retry code of the Last.fm backfill.
5. New smart playlists ("Genre mixes" with at least 10 songs, "Decades"): waits (19g 2).
6. AcoustID results feed the same list (after 0.8.0).

### 19d. Rules
- Network: MusicBrainz only (already listed in `PRIVACY.md`); 1 request per second, descriptive User-Agent (already done). No new address.
- Never overwrite tags the user typed. Staged values only fill empty fields unless the user chooses "replace".
- A wrong match is worse than none: keep the existing "same artist and similar title" check; show the matched title and artist in the suggestion.
- Radio, audiobooks and podcasts are skipped.

### 19e. Tests for steps 3 and 4

A suggestion is not applied until accepted; tags the user typed survive; a provider without year or genres changes nothing; an old-contract plugin still loads.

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
3. Store plugins stay radio only in 0.7.0. (Since 24-Dec-2026 the store takes every kind except `Download` and `Search`.)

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
A pure function `TrackKey.For(Track)`: `mb:<MbRecordingId>` if set, else `fp:<first 32 hex of SHA-256 of Fingerprint>`, else `sha:<ContentHash>`, else null. Lower-case, the same inputs give the same key. Meant for sharing, Subsonic ids and scrobble matching; nothing calls it yet (library sync matches by the columns themselves, [guide 14](guides/14-library-sync.md)).

### 22e. What is left
`ContentHash` is filled for all songs (26-Dec-2026). Left, after 0.8.0: AcoustID for new imports and its opt-in window (drafts in section 1).

### 22g. Owner decisions (22-Dec-2026)

- Four columns, no `Year`: nothing would read or fill it, and 19g keeps the year as a tag only.
- Every filling job (content hash, fingerprint, ids) waits for 0.7.2. Changed on 24-Dec-2026: only the content hash; the lookups come after 0.8.0.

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

## 24. Cover editor (built 22-Dec-2026, shown to everyone since 24-Dec-2026)

Owner request: covers work well, but some have black borders (example: "x - pastel ghost"). Wanted: a simple editor with rotate, crop and straighten, resize, undo/redo, reset, format and quality.

### Built
Everything under 24c, except what is listed there as "Later". The settings are in `art/edit_{id}.json`, which names the result it
made, so picking another cover or using Reset cover simply makes the old settings stop applying. Code:
`Helpers/Imaging/CoverEdit.cs`, `ImageLoad.cs`, `Services/Library/LibraryService.CoverEdit.cs`,
`Views/Controls/CropArea.cs`, `Views/Dialogs/CoverEditorDialog`. Extracted art is trimmed only when not square.
The edited cover is written into files under the same tag-write setting as picked covers. The owner can change that.

### 24c. Version 1
The owner has not tried it yet. One song at a time: **Remove borders** (automatic, with tolerance), crop (free, square, original ratio), rotate 90 degrees and flip, straighten (zooms so no empty corners), maximum size, format and quality with the resulting file size, undo/redo, reset, hold to compare with the original. No new package: a small own crop control (the only NuGet one found is circular/avatar oriented and built for Avalonia 11).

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
- A point goes away when it is solved; the card goes away with the last one. Closing it, or solving everything, ends it for good (`Preferences.SetupListOpen`, set when setup ends), so later starts do not check the tools. Finishing or skipping "Run setup again" brings it back. Shown to everyone since 24-Dec-2026; the owner has not tried it yet.
- API keys and scrobbling are not listed: they are optional, and a list that never empties annoys.
- There is no Home page, so Library is the place (the roadmap said "Home").

### 26b. Live preview on the Appearance step
- A small picture of NullWave (sidebar, three songs, player bar) drawn with the same theme brushes, so it follows theme, accent and logo by itself.
- Place: in the left rail under the steps, where there is free space. No extra scrolling; hidden when the rail is narrow (window under 900 px).

### 26d. Decided by the owner (22-Dec-2026)
Card on top of Library: yes, to try. Preview: left rail.

## 27. Built ahead and hidden: five features (owner, 24-Dec-2026)

Library sync, full-screen player, yearly recap, downloadable wallpapers and system notifications. Planned on 24-Dec-2026 for the 0.7.1 branch; on 25-Dec-2026 the owner moved new features to 0.7.2. All are built there (26-Dec-2026). Designs: [NEXT-FEATURES.md](NEXT-FEATURES.md), per feature: [guides/](guides/README.md), state and what waits for the owner: [PLAN-0.7.2.md](PLAN-0.7.2.md).

### 27b. Rules

- **An own switch,** `DevMode.ShowFutureFeatures` (only with `--dev`, not with `--release-view`), because `ShowV07Features` goes away when pairing is shown.
- **Hidden means switched off:** no network request, no timer and no notification for normal users.
- **A database change cannot be hidden.** It reaches every user with the release, so it goes in only when its feature needs it and with the usual backup.
- They never hold up a release.

### 27c. The five

| Feature | State | Missing |
|---|---|---|
| System notifications | built, hidden ([guide 05](guides/05-system-notifications.md)) | a real click on a message; a try on Linux |
| Full-screen player | built, hidden ([guide 08](guides/08-full-screen-player.md)) | upright or second screen, gamepad |
| Yearly recap | built, hidden until 0.8.0 ([guide 11](guides/11-yearly-recap.md)) | the plays of the phone |
| Downloadable wallpapers | code only ([guide 12](guides/12-wallpapers.md)); the owner chose 39 pictures | repository, signed list, address (then in `PRIVACY.md`) |
| Library sync | built, hidden ([guide 14](guides/14-library-sync.md)) | never run on two real devices: a week, with a backup of both libraries |

### 27d. Song history: why it is for everyone (owner, 24-Dec-2026)

A recap for 2027 can only show songs from the day saving starts, so the history ships switched on in 0.7.2 while the recap stays hidden. The owner chose an own table with one row per play (26-Dec-2026), not three more columns in the listening segments; [guide 01](guides/01-song-history.md) compares both. It is never sent anywhere and can be switched off and cleared.
