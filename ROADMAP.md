# NullWave - Roadmap

> Last updated: 24-Dec-2026. This file lists open work only. What is finished is in [CHANGELOG.md](CHANGELOG.md); the old list of phases 1 to 34 is in git at commit `d6c77f2`.

## Release plan

| Version | Name | What |
| --- | --- | --- |
| v0.5.0 to v0.6.6 | "Blue Orchid" (0.5.0), "Oxeye Daisy" (0.6.0) | Shipped, 0.6.6 on 20-Dec-2026. See [CHANGELOG.md](CHANGELOG.md) |
| **v0.7.0** | "Christmas Rose", target 2-3 Jan 2027 | Feature-complete, **feature freeze** since 22-Dec-2026: fixes, texts and docs only |
| **v0.7.1** | "The Great Wave", target about 18 Jan 2027, end of January is fine too | **Pairing** for own devices and friends is the main topic ([docs/PAIRING.md](docs/PAIRING.md); parts may move to 0.7.2 or 0.7.3). Also: finish and show what is still hidden behind `--dev`, better tags, convert songs and covers |
| **v0.7.2** | a painting | Lasting song keys (computed on the PC, no network), which the phone server needs; quality-of-life items |
| **v0.8.0** | a flower | **Phone server** (Subsonic, without accounts). After it: opt-in file recognition (AcoustID), then portable mode and microphone recognition if still wanted |

Major releases get flower names, minor ones painting names ([docs/PROJECT.md](docs/PROJECT.md), "Releases and names").

## How to use this roadmap

1. Current state and next steps: [docs/HANDOFF.md](docs/HANDOFF.md). Decisions: [docs/PROJECT.md](docs/PROJECT.md). Manual test list (owner's): [docs/TESTING.md](docs/TESTING.md).
2. The tables below hold every open item. "Design" names the section of [docs/FUTURE-DESIGN.md](docs/FUTURE-DESIGN.md) unless another file is given.
3. Rules for every item: write a short spec first, build behind `DevMode.ShowV07Features` if it is not ready for users, add tests, run Debug and Release builds plus
   `dotnet test tests/NullWave.Tests`, update the docs, never change user data without a backup.
4. Do not rebuild what exists: search the code first. Most ideas from 2026 are already built.

## 0.7.0: what is left

| Item | Left | Design |
| --- | --- | --- |
| Hand checks | the open boxes in [docs/HOME-TESTS.md](docs/HOME-TESTS.md) and section B of [docs/FEDORA-CHECKLIST-0.7.0.md](docs/FEDORA-CHECKLIST-0.7.0.md) | - |
| ARM64 | tested 24-Dec-2026 on GitHub's ARM64 machines (job `smoke-arm64`): Windows portable and Linux tar.gz walk through all 77 steps, 0 failed. Left: playing a song, the installer and the AppImage; needs a real ARM64 machine | - |
| Release rehearsal | built 24-Dec-2026, all green, and the x64 packages passed on Windows (Sandbox) and Linux (Ubuntu, Arch). Built again with the last four fixes, passed as well. Built a third time with the fix for dragging files and two fixes for artist names and biographies (run 51749572499, 25-Dec-2026, all green). Its x64 packages passed on Windows; the Linux ones of this build were not tried ([HANDOFF](docs/HANDOFF.md), step 3) | - |
| Density modes, Christmas Rose | owner review (17e, 18) | 17, 18 |
| Website | publish it after the release | 21 |
| Stable or test versions switch | check with a real published beta | 23 |
| Getting 0.7.0 onto `main` | the "Rebase and merge" button takes at most 100 commits, the branch has more than 130: use the steps in [HANDOFF](docs/HANDOFF.md), step 4; the owner agreed to the way, the last push needs one more yes | - |
| WinGet | [PR 513610](https://github.com/microsoft/winget-pkgs/pull/513610) waits for a moderator; then the README line and the `WINGET_TOKEN` secret | 12c |

## 0.7.1

| Area | Item | Design |
| --- | --- | --- |
| Pairing | Own devices and friends: reconnect, remote, sending, permissions | [PAIRING.md](docs/PAIRING.md) |
| Hidden features | Finish, test and show: cover editor, splitting long mixes, cutting non-music parts (SponsorBlock), "Finish setting up" card, access levels for paired devices | 24, 26 |
| Library | **Better tags** (genre, year), so that smart playlists differ more: measure with the library health button first, then a part or all of the design; no new columns | 19 |
| Library | **Convert songs and covers** to another format (MP3, M4A, OGG, Opus, FLAC; JPEG, PNG, WebP), one or several at once, with FFmpeg. The original stays, tags, cover and lyrics are carried over, and the window says that lossy to lossy loses quality and that MP3 to FLAC gains none. Needs a short spec first | - |
| Add | Download button on a song that is only a link | [PROJECT](docs/PROJECT.md) |
| Website | GIF or short video of the app, also for README and Reddit | - |
| Back end | Small points left open by the code audit: a song queued by hand that plays twice, short SoundCloud links to sets, a loud start of 0.05 s in some crossfades on Linux, and others | [FEDORA-BUGS](docs/FEDORA-BUGS.md), "Left open" |
| Add | "Add this link?" message for a link in the clipboard (reading the clipboard is broken since Avalonia 12, see HANDOFF) | - |
| AI | "Other model" box: type the name of any Ollama model that is not in the list | 25 |
| Plugins | Give a plugin's process only a short list of environment variables. Today it gets all but `NULLWAVE_*`, and some systems keep passwords or keys there | - |
| Plugins | Unverified plugin install with warning and no-liability agreement (`StoreSafety.ConsentKey` is ready) | [PLUGINS.md](docs/PLUGINS.md) |
| Plugins | `IMusicSearchProvider` interface, search ranking | [research 14](docs/RESEARCH.md#14-online-search-and-import-17-dec-2026) |
| Storage | `ILibraryStore` interface plus contract tests (today `DatabaseService` is concrete; only an architecture test guards `using SQLite;`) | [PLANS.md](docs/PLANS.md) |
| Interface | Toasts: longer text stays longer, "x3" on repeats, errors stay until closed | [UX-REVIEW 7e](docs/UX-REVIEW.md) |
| Interface | Empty states for the remaining pages (track list, Albums and Artists have one); larger text mode | - |
| Accessibility | Narrator and NVDA pass; **goal WCAG 2.2 AA**: text 4.5:1, icons 3:1, every control reachable by keyboard, visible focus, no traps, checked page by page and kept by tests. Linux screen readers wait for an Avalonia fix | [research 17](docs/RESEARCH.md#17-voice-search-and-accessibility-17-dec-2026) |
| Packaging | AUR `nullwave-bin` (draft in `packaging/aur/`), nightly pre-release channel | 12d, 12e |

Not everything here has to fit into 0.7.1.

### Built ahead in the 0.7.1 branch, hidden (owner, 24-Dec-2026)

Work starts only when what is built now has been checked. They stay hidden until the owner shows them, in a later version. Start conditions, what exists and open questions: [FUTURE-DESIGN 27](docs/FUTURE-DESIGN.md).

| Order (proposal) | Item | Size |
| --- | --- | --- |
| 1 | System notifications | S |
| 2 | Song history, which the yearly recap needs. **Not hidden:** it ships in 0.7.1, with a switch (owner, 24-Dec-2026) | S |
| 3 | Full-screen player with a big cover and lyrics (this is "TV mode") | M |
| 4 | Yearly recap with a picture to share, made only on the PC | M |
| 5 | Downloadable wallpapers | M |
| 6 | Library sync between your own devices | L |

## 0.7.2 and later

| Area | Item | Design | When |
| --- | --- | --- | --- |
| Library | Job that fills the song keys, offline | 1, 22 | 0.7.2 |
| Library | "Identify" for files and downloads (AcoustID, opt-in) | 1, 2 | after 0.8.0 |
| Settings | Export and import settings only, reusing `SettingsSnapshot` | 14 | 0.7.2 |
| Settings | Settings-only and library-only reset as one guided flow (Wipe everything exists) | - | later |
| Server | Subsonic server (opt-in, LAN only, no accounts) | 3 | 0.8.0 |
| Interface | Icon packs over semantic icon names; looks with per-effect switches and player styles | 13, 15 | 0.8.x |
| Interface | Press feedback, staggered row entry (`StaggerStep`), interruptible transitions, a small completion pulse on undo; shared cover transition (waits for a full Now Playing page) | [UX-REVIEW.md](docs/UX-REVIEW.md) | later |
| Interface | True two-layer filter crossfade, only if the present pulse feels wrong | - | later |
| Interface | Follow the system's reduced-motion setting on Linux | - | later |
| Packaging | Flatpak / Flathub (libvlc and ffmpeg built in the manifest); Scoop, Copr, Chocolatey | 12f, [PUBLISHING.md](docs/PUBLISHING.md) | 0.8.0+ |
| Signing | SignPath: put off by the owner on 23-Dec-2026 | 4b, 12b | when the project has independent reviews |
| Library | Phone library sync, batch export and archiving | [PAIRING.md](docs/PAIRING.md) | later |
| Files | **Files Browser v2**, in-place tag editing: retained write-ahead backup, atomic replace with FAT/exFAT fallback and free-space check; removable media known by volume serial and relative path (never write to another device that reuses a drive letter); warning for read-only media and cloud placeholder files; writes through `TagWritePolicy` with journal entries and "revert last tag edit" | - | later |
| Languages | Community translations: a file format translators can use, a platform. Georgian first | - | later |
| Listen | Song recognition "what is playing around me" | [research 15](docs/RESEARCH.md#15-song-recognition-17-dec-2026) | later |
| Listen | Music for the game you are playing: opt-in, Steam first, suggests and never switches by itself; no injected overlay (anti-cheat bans) | [research 16](docs/RESEARCH.md#16-music-for-the-game-you-are-playing-17-dec-2026) | later |
| Listen | Several audio outputs: different music per device first, then the same music with a delay per device | [research 18](docs/RESEARCH.md#18-several-audio-outputs-at-once-17-dec-2026) | later |
| Listen | Voice search: offline, push-to-talk, Whisper.net | [research 17](docs/RESEARCH.md#17-voice-search-and-accessibility-17-dec-2026) | later |
| Sources | Discord Rich Presence, portable mode | 4 | not planned now |
| Platform | macOS build | - | decided against |

**Worked-out designs (25-Dec-2026):** 14 features, among them the five hidden ones and the song history, with order and limits in [docs/NEXT-FEATURES.md](docs/NEXT-FEATURES.md), and one build guide each in [docs/guides/](docs/guides/README.md). None is started.
More ideas without a date: the parking lot in [docs/PROJECT.md](docs/PROJECT.md).

## Never tried or measured

- Playing a song on ARM64 (the packages start and every screen opens); the gamepad on a real controller (GameSir Tegenaria Lite).
- A Release-build baseline on an old, slow laptop: cold start, idle memory, scrolling 5,000 songs.
- Which local containers the bundled playback engine opens (webm, matroska): decide and write it down.

---

## Legend

| Symbol | Meaning                       |
| ------ | ----------------------------- |
| ✅     | Done - merged to main         |
| 🔄     | In progress - active branch   |
| 🔜     | Up next - ready to start      |
| 📋     | Planned - scoped, not started |
| 💡     | Future - idea, not yet scoped |

---

## Release Plan

| Version     | Codename / Focus        | Key Deliverables                                                                                                                                                                                                                                                                                                                                                                                      |
| ----------- | ----------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| **v0.5.1**  | Stability               | Metadata fixes, playlist URL interception, skip-penalty decay, AI playlist padding.                                                                                                                                                                                                                                                                                                                   |
| **v0.5.2**  | QoL & Polish            | Shipped 17-Aug-2026 (toasts, multi-select groundwork, proxy, onboarding).                                                                                                                                                                                                                                                                                                                             |
| **v0.6.0**  | "Oxeye Daisy"           | Shipped 19-Sep-2026: light theme, audiobooks + radio, sleep timer, crossfade, profile badges, RU localization, backups, onboarding polish.                                                                                                                                                                                                                                                            |
| **v0.6.1**  | "Stability & Safety"    | Shipped 23-Sep-2026: xUnit test foundation (196 tests), P0 data safety (atomic writes/quarantine), P0 security (badge pinning), P1 download stability.                                                                                                                                                                                                                                                |
| **v0.6.2**  | Correctness             | Shipped 02-Oct-2026: DownloadService concurrency fixes, Mood AI prompt schema, unified TagTaxonomy, Spotify bridge fixes.                                                                                                                                                                                                                                                                             |
| **v0.6.3**  | Responsiveness          | Shipped 11-Oct-2026: Async hardware detection, LibraryService hot-path optimization, clean-machine first-run onboarding.                                                                                                                                                                                                                                                                              |
| **v0.6.4**  | "Foundations"           | Shipped 24-Oct-2026: Architecture overhaul, O(1) duplicate detection, strict UTC enforcement, badge catalog, radio hardening, download reliability.                                                                                                                                                                                                                                                   |
| **v0.6.5**  | Hardening & File Safety | Stable tag is pending deletion/recreation; current main contains post-tag close-out. Landed work includes the motion pass (timing tokens, structural convergence, sidebar promotion, filter dip-dissolve, ControlStyles tokenization), smart-playlist fixes, Ubuntu overlay fix, README badges, Phase 28 docs, the release matrix scaffold, license compliance, library quality-of-life (drag-and-drop import, M3U export, Delete key), and the track-deletion/queue audit fixes. |
| **v0.6.6**  | Launch Readiness        | Plugins, wallpaper system, expanded audio, keyboard, gamepad, media keys, pairing, streaks and lyrics, then docs, release smoke test, clean-machine check and feature freeze. Shipped 20-Dec-2026. |
| **v0.7.0**  | "Christmas Rose" (target 2-3 Jan 2027) | Feature freeze since 22-Dec-2026, fixes only. Dependency updates (done), density modes, Christmas Rose theme, sidebar sections + pin limit 6, Easter eggs with hidden badges, better metadata, website + plugin index/store, release banners, fingerprint schema, unhide lyrics / command palette / audio / plugin system, SignPath prototype. Everything tested by hand first. |
| **v0.7.1**  | painting name (minor release), target about 18 Jan 2027 (pairing parts may move to 0.7.2 or 0.7.3) | Finish and show what is still hidden behind `--dev`, improve what exists, convert songs and covers. **Pairing** is the main topic: own devices and friends, steps and ideas in [docs/PAIRING.md](docs/PAIRING.md). |
| **v0.7.2**  | painting name (minor release) | Hybrid "Install in NullWave" links, quality-of-life items, and what pairing leaves open. (Fingerprints moved to 0.7.1.) |
| **v0.8.0**  | flower name (major release) | Subsonic server without accounts (docs/FUTURE-DESIGN.md section 3); then portable mode and microphone recognition if still wanted. |

---

## How to use this roadmap (22-Dec-2026)

1. Read the table above for the order of releases; major releases get flower names, minor ones painting names (docs/PROJECT.md, release naming rule).
2. The "Never started" table below lists every open item with its phase and target. For each big item there is a written design with goal, steps, risks and open questions in **docs/FUTURE-DESIGN.md** (fingerprinting, Subsonic, portable mode, website and plugin hosting, sidebar, badges, Easter eggs, banners). Smaller older plans stay in docs/PLANS.md, docs/PLUGINS.md and docs/IMPROVEMENT-RESEARCH.md.
3. Current state and next steps: top of **docs/HANDOFF.md**. Decisions: docs/PROJECT.md, "Update, 21-Dec-2026". Manual test list (owner's): docs/TESTING.md.
4. Rules for every item: write a short spec first, build behind `DevMode.ShowV07Features` if it is not ready for users, add tests, run Debug and Release builds plus `dotnet test tests/NullWave.Tests`, update the docs, never change user data without a backup.

## Never started (checked against the code, 18-Dec-2026)

Rows that say "built" are done and wait only for what follows "Left". The others were not found in the code. Do not rebuild anything outside this list; everything else in the phases below already exists in some form.

| Area | Item | Phase | Planned for |
| ---- | ---- | ----- | ----------- |
| Downloads | **Safe closing, saved queue, failed list, tray icon** built 22-Dec-2026 (57e2065): downloads continue after a restart, closing asks first. Left: hand checks in docs/HOME-TESTS.md; ending yt-dlp after a crash on Linux | - | 0.7.0 |
| Library | **Send to phone** (de06431) and **Find duplicates by sound** (ca96335) built 22-Dec-2026. Left: hand checks on the real library and a phone | - | 0.7.0 |
| Library | **Artist folders for the library's own downloads** built 22-Dec-2026. Left: hand checks in docs/HOME-TESTS.md | - | 0.7.0 |
| Library | **Cover editor** (remove borders, crop, rotate, straighten, resize, undo, format). Built 22-Dec-2026 behind `--dev` (docs/FUTURE-DESIGN.md section 24). Left: hand checks in docs/HOME-TESTS.md, then turn on for everyone; the "later" list in 24c | - | 0.7.0 |
| UI | **Onboarding extras** (six-step redesign shipped in 0.6.6, 19-Dec; "Run setup again" in Settings > Help built 22-Dec-2026; "Finish setting up" card on Library (`--dev`), live preview on the Appearance step and translated accent names built 22-Dec-2026; docs/FUTURE-DESIGN.md section 26; owner check open) | 28 | 0.7.0 |
| UI | **Smart Features tab redesign** (built 22-Dec-2026: one model list, the status names the model really used, both bugs of 25a fixed; docs/FUTURE-DESIGN.md section 25; owner check open) | 28 | 0.7.0 |
| UI | **Density modes** built 21-Dec-2026, committed 567f91d, CI green (Compact / Comfortable / Relaxed plus the super-compact switch, one table in `ThemeService` that reaches every window, dialog and menu through the shared styles; spec docs/FUTURE-DESIGN.md section 17). Left: owner checks per 17e; Onboarding inner steps and the left Profile panel keep their own fixed layout | 28 | 0.7.0 |
| UI | **Christmas Rose theme** (0.7.0 flower codename; signature edition with its own palette, no snow or particle effects so old hardware is fine; spec in docs/FUTURE-DESIGN.md section 18; built 21-Dec-2026, committed 22-Dec-2026: edition surfaces for Light and Dark, accent on the signature card, Oxeye Daisy moved to the base colours, accent text measured on the real background, the December logo egg, the static Frost scene and preset. Left: owner review, checks in 18h) | 30 | 0.7.0 |
| Fix | **Saved language lost on restart** fixed 21-Dec-2026, committed b02dde5: onboarding (still open while `HasCompletedOnboarding` is false) replaced a saved language with the OS language. `Preferences.Language` now defaults to empty, and onboarding picks the OS language only when none was chosen. Test `Onboarding_keeps_a_language_the_user_already_picked` | - | 0.7.0 |
| Fix | **Russian labels cut off and sidebar width text** fixed 21-Dec-2026: "Для разработчиков" is now "Разработчикам" in the Settings nav; theme-mode titles and the profile-frame warning wrap (no smaller font); the sidebar-width text says 180 / 240 / 300 px like the code | - | 0.7.0 |
| Library | **Better metadata** (smart playlists come out identical or with 2-5 tracks because tracks carry little genre/year/mood; see docs/PROJECT.md research note). Spec written 22-Dec-2026: docs/FUTURE-DESIGN.md section 19 (measure tag coverage first; keep embedded genre and year; tag clean-up; MusicBrainz genres; suggest then save), owner answered 22-Dec-2026 | 30 | 0.7.0 |
| Signing | **SignPath Foundation** application (draft in docs/CODE-SIGNING-POLICY.md; see PROJECT.md checklist) | 30 | 0.7.0 |
| Web | **The website through the year:** seasons, holidays and special days (docs/SITE-SEASONS.md). Built 24-Dec-2026: all seasons, special days, the days of Georgia, a "Season" menu. Left: sky by the hour, advent calendar (Dec 2027), the ideas the owner picks | owner, 24-Dec-2026 | from 0.7.1 on |
| Web | **Release banners** (hand-made flower posters for release pages, social preview and the website; docs/FUTURE-DESIGN.md section 5b) | 30 | 0.7.0 |
| Web | **Website** on GitHub Pages plus plugin index and store (docs/FUTURE-DESIGN.md section 5). Built 22-Dec-2026: the plugin store card in Settings > Integrations (section 20, shown to everyone since 23-Dec-2026) and the website in `site/` (section 21; redesigned 23-Dec-2026 with docs/DESIGN-SYSTEM.md, winter look, search engine data, palette demo and questions; preview only). Left for the owner: sign and publish the plugin list, look at the site preview, enable Pages and run the workflow with "publish" | 28, 30 | 0.7.0 |
| Library | **Track fingerprint foundation** (stable track keys, Chromaprint, AcoustID; docs/FUTURE-DESIGN.md sections 1-2; schema work list in section 22, schema and `TrackKey` built 22-Dec-2026) | 30 | 0.7.0 schema; 0.7.1: saved fingerprints and "Identify by sound" built 24-Dec-2026, hidden until the owner registers NullWave at AcoustID (`SongIdentifier.AppKey`) |
| UI | **Sidebar upgrade** (no redesign; dynamic sections with reorder/hide, collapse memory, keyboard reorder, pin limit 6) | 28 | 0.7.0, built 22-Dec-2026, with Alt+Up / Alt+Down in Settings > Appearance (no drag of sections) |
| UI | **Light-theme accents** darker than intended (needs the user to name the control) | 33 | 0.6.6 fix if named |
| UI | Press feedback, staggered row entry (`StaggerStep`), shared cover transition | 29, 33 | 0.7.0+ |
| UI | Empty states: Albums and Artists since 22-Dec-2026, Radio, Audiobooks, Favorites and searches since 24-Dec-2026. Left: larger text mode | 33, 34 | 0.7.1+ |
| UI | README screenshots on demo data: built 23-Dec-2026 (Library, Lyrics, Palette, Track editor, Audio, Appearance; CC0 music and covers). Left, if wanted: Profile with badges, Radio, pairing | 33 | 0.7.0 |
| Updates | **Stable or test versions** built 22-Dec-2026 (docs/FUTURE-DESIGN.md section 23): one switch in Settings > Updates. Left: check with a real published beta | 28 | 0.7.0 |
| Storage | `ILibraryStore` interface plus contract tests (today `DatabaseService` is concrete, 11 users; only an architecture test guards `using SQLite;`) | PLANS.md | 0.7.1+ |
| Notifications | `NotificationService` router, native OS sink, per-source categories | 25 | after 0.6.6 |
| Settings | Settings-only and library-only reset tiers as one guided flow | 26 | after 0.6.6 |
| Plugins | Unverified plugin install with warning and no-liability agreement | 28 | 0.7.1+ |
| Updates | **Install source detection** built 21-Dec-2026, committed f2a7bda, CI green (`InstallSource` in Helpers/Platform; Velopack builds (installer, AppImage, Windows Portable.zip) update themselves; Flatpak and distro packages show only the new version; About and Copy diagnostics show it; docs/FUTURE-DESIGN.md 12a). Left: the AUR package must write the `install-source` file; check on a real Flatpak and AUR install | 28 | 0.7.0 |
| Signing | SignPath pipeline prototype with the test policy (sign our files before `vpk pack`; 12b) | 30 | 0.7.0 |
| Packaging | **WinGet** `ZenQuantDev.NullWave` (12c): 0.6.6 submitted 21-Dec-2026 (winget-pkgs PR 513610, in review); left: README install line and the `WINGET_TOKEN` secret once accepted | 28 | 0.7.0 |
| Packaging | **AUR** `nullwave-bin` (12d, draft in `packaging/aur/`), **nightly** pre-release channel (12e) | 28 | 0.7.1 |
| Packaging | **Flatpak / Flathub** (libvlc and ffmpeg built in the manifest; 12f). Scoop, Copr, Chocolatey: `docs/PUBLISHING.md` | 28 | 0.8.0+ |
| UI | Icon packs over semantic icon names (13); looks with per-effect switches and player styles (15) | 33 | 0.8.x |
| Settings | Export / import settings only, reusing `SettingsSnapshot` (14) | 26 | 0.7.2 |
| Playback | Lyrics from the song file, save queue as playlist, keep PC awake, import summary and skipping silence between songs: built 22-Dec-2026 (15), shown to everyone since 23-Dec-2026, left: hand checks | 30 | 0.7.0-0.7.2 |
| Docs | Translation coverage table: built 22-Dec-2026 (README, checked by `DocsTruthTests`) | 34 | 0.7.0 |
| Plugins | `IMusicSearchProvider` plugin interface, search ranking | 30 | 0.7.1+ |
| AI | "Other model" box: type the name of any Ollama model that is not in the list. Built 24-Dec-2026 | owner, 22-Dec-2026 | 0.7.1 |
| Library | **Convert songs and covers** to another format (MP3, M4A, OGG, Opus, FLAC; JPEG, PNG, WebP), one or several at once, with FFmpeg. Today only new downloads can choose a format, and the cover editor saves one cover at a time. Rules to keep: the original stays, tags, cover and lyrics are carried over, and the window says that lossy to lossy loses quality and that MP3 to FLAC gains none. Built 24-Dec-2026: right-click > "Convert..." (`TrackConverter`, `ConvertDialog`) | owner, 23-Dec-2026 | 0.7.1 |
| Downloads | Stop button for a running playlist download: built 23-Dec-2026, left: hand check | 28 | 0.7.0 |
| Sources | Discord Rich Presence, portable mode (analysis in docs/FUTURE-DESIGN.md; dropped from 0.7.0 on 21-Dec-2026; not planned now) | 30 | later |
| Server | Subsonic server (opt-in, LAN only, no accounts; design in docs/FUTURE-DESIGN.md) | 30 | 0.8.0 |
| Platform | macOS build: decided against (no hardware, no budget) | 30 | not planned |
| Library | Track editor (split, crop, merge, chapters), duplicate resolver, visual keymap editor, internet and phone library sync, wallpaper catalog, TV mode, community translations | 30 | 0.7.0+ |
| Library | Batch export and archiving, tag sync (sharing between devices: docs/PAIRING.md) | 29 | later |
| Badges | Locked badges with progress bars and unlock toasts | 29 | later |
| Sidebar | Sections reorderable and hideable (`TODO(customize-sidebar)`) | 29 | later |
| Files | Files Browser v2: write-ahead backup, volume-serial identity, read-only and cloud-placeholder warnings, tag-edit revert | 32 | later |
| Listen | Song recognition (wanted: prepare for or after 0.7.2),  game-aware music, several audio outputs, voice search | 34 | later |
| Accessibility | Narrator and NVDA pass; WCAG 2.2 AA goal | 33, 34 | 0.7.1+ |
| Security | Checked 22-Dec-2026: gitleaks in CI, image size cap (10 MB, `UrlGuard`) and the pairing attempt limit (`PeerNode`) exist. The connect-time guard stays out on purpose (reason in `UrlGuard`) | 33 | done |
| Library | **Better tags** (genre, year), so that smart playlists differ more: measure with the library health button first, then a part or all of docs/FUTURE-DESIGN.md 19; no new columns. Built 24-Dec-2026: genre and year from the song's own file, one spelling per tag. Open: genres from MusicBrainz as suggestions, after the owner's numbers | owner, 23-Dec-2026 | 0.7.1 |
| Plugins | Built 24-Dec-2026: a plugin's process gets only a short list of environment variables. The store takes every kind except `Download` and `Search`, so the plugins that ship with NullWave can get updates there. **Next:** publish their packages with 0.7.1; later stop bundling them | Fedora run and owner, 23-Dec-2026 | 0.7.1 |
| Polish | Labels after a language change: sort names fixed 22-Dec-2026; the update options already follow it (test added) | - | done |
| Easter eggs | Built 22-Dec-2026: hidden badges (new `BadgeKind.Hidden`, stored in `Preferences.HiddenBadges`, local and unsigned, shown in the profile only after unlocking) with two eggs: Christmas logo (5 clicks in December) unlocks **Christmas Rose**, first play between 00:00 and 00:59 local unlocks **Night Owl**. Also built: Konami (the seek bar spells NULL for 3 seconds; a toast with reduced motion) and the `Null` playlist cover. Built 22-Dec-2026 as well: a moon on the sidebar logo after a song started between 00:00 and 00:59, and typing `rose` in the command palette (shown to everyone since 23-Dec-2026). Nothing open | - | 0.7.0 |

### Started but not finished

Playback hardening manual checks (27), Visual audit (27), Plugin system steps 5-7 (28), Expanded audio (shown since 23-Dec-2026; listened to by the maintainer 19-Dec: most of it works), Multi-source search (shown since 23-Dec-2026), Accessibility (34), Release packaging signing and smoke launch (28), Clean-machine check (28), Gamepad and Fedora first run (28).

---

## Phase 1 - Core Foundation ✅

**Goal:** Working music library with local file playback and metadata reading.

- ✅ Track model + `LibraryService` (SQLite-backed via `DatabaseService`)
- ✅ TagLib# ID3 tag reading on import
- ✅ LibVLC playback via `PlaybackService` (Fedora: symlinks in `/usr/lib`)
- ✅ yt-dlp URL download to `<data directory>/downloads/` as MP3 (`DownloadService`)
- ✅ AES-256-GCM encrypted `KeyStore` for API credentials
- ✅ Last.fm API integration (`LastFmService`)
- ✅ YouTube Data API v3 integration (`YouTubeService`)
- ✅ Serilog with redaction enricher (file + console sinks)
- ✅ 23 unit tests passing

---

## Phase 2 - MVVM + UI Shell ✅

**Goal:** Full MVVM wiring with sidebar, track list, detail panel, and mini player.

- ✅ `MainViewModel` orchestrating all child ViewModels
- ✅ `LibraryViewModel` - sort, filter, search, favorites, PlayTrackRequested event
- ✅ `PlayerViewModel` - PlayTrack, PlayPause, Stop, PlayPauseIcon binding
- ✅ `TrackDetailViewModel` - slide-in panel, editable Title/Artist/tags/notes
- ✅ `ImportViewModel` - progress strip, ImportCompleted → Library.Refresh
- ✅ `BoolToOpacityConverter` for star favorite display
- ✅ Right-click context menu via `ListBox.ItemContainerTheme`
- ✅ ⋮ button `MenuFlyout` with `CommandParameter="{Binding}"`

---

## Phase 3 - Refactor / Split Views ✅

**Goal:** Thin MainWindow shell; each panel is its own UserControl.

- ✅ `MenuBarView.axaml` - extracted top menu bar (hidden by default, Alt-toggle)
- ✅ `SidebarView.axaml` - nav, filters, sources, Discord-style profile bar at bottom
- ✅ `TrackListView.axaml` - search bar, ListBox, ContextMenu, import progress
- ✅ `TrackDetailView.axaml` - 0→320px `DoubleTransition` slide panel
- ✅ `MiniPlayerView.axaml` - Spotify-style 3-column bar (art, controls, volume)
- ✅ `ImportProgressView.axaml` - import progress strip with fraction counter
- ✅ MainWindow reduced to thin DockPanel shell with Alt-key handler
- ✅ Bump Avalonia 12.0.3 → 12.0.4
- ✅ Merge `refactor/split-views` → `main`

---

## Phase 4 - Advanced Logging ✅

**Branch:** `feature/4-advanced-logging`
**Goal:** Every action logged, every startup state visible, every error attributed to its source.

- ✅ `NullWavePaths.cs` - single source of truth for platform-specific data-directory paths
- ✅ `NullActionLogger.cs` - static helper: `User()`, typed convenience methods, `Error()`, `StartupLine()`
- ✅ `NullWaveLogConfig.cs` - three Serilog sinks: System, UserActions, Errors (channel-filtered)
- ✅ `StartupDiagnosticsService.cs` - logs version, runtime, OS, library load time, API key status, connectivity, VLC + yt-dlp versions
- ✅ `PlayerViewModel` - all playback events emit structured `NullActionLogger` calls
- ✅ `MainViewModel` - exit, settings, navigation all logged
- ✅ `Program.cs` - `EnsureDirectories()` + log init as first operations; `CloseAndFlush()` on exit
- ✅ Separate log files: `NullWave-*.log`, `UserActions-*.log`, `Errors-*.log`
- ✅ `ImportViewModel` - `NullActionLogger.ImportStarted/Completed/Failed` calls are wired
- ✅ `LibraryViewModel` - add `TrackAdded`, `TrackRemoved`, `FavoriteToggled`, `SearchPerformed`
- ✅ `TrackDetailViewModel` - add `TrackEdited` on save
- ✅ `PlaylistViewModel` - add `PlaylistCreated`, `PlaylistDeleted`, `PlaylistTrackAdded`
- ✅ `SettingsViewModel` - add `SettingChanged` on key save

---

## Phase 5 - UI Redesign ✅

**Branch:** `feature/5-ui-redesign`
**Goal:** Visual polish - proper color scheme, icon library, larger type, UI depth, Alt menu toggle, local profile bar.

- ✅ `Themes/Colors.axaml` - dark navy/purple palette, all brushes defined
- ✅ `Themes/Typography.axaml` - xs→3xl type scale, semantic aliases
- ✅ `Themes/Shapes.axaml` - radii, spacing tokens, dimension constants
- ✅ `Themes/ControlStyles.axaml` - nav/icon-btn/primary/ghost buttons, ListBoxItem, TextBox, ProgressBar, Slider, Menu, ScrollBar
- ✅ `App.axaml` - thin shell, merges all theme files
- ✅ Alt-key menu bar toggle (Firefox-style, `MainWindow.axaml.cs`)
- ✅ Discord-style local profile bar in `SidebarView` (avatar, username, bio, gear → Settings)
- ✅ `UserProfileViewModel` - loads/saves the data-directory profile, avatar picker
- ✅ Spotify-style `MiniPlayerView` - 3-column, art thumbnail, controls, volume slider
- ✅ All hardcoded colors/sizes/radii replaced with theme tokens
- ✅ Replace remaining emoji in nav buttons with proper SVG icon set (`Assets/Icons/Icons.axaml`)
- ✅ `OpacityTransition` on menu bar show/hide (150ms fade)
- ✅ Profile edit UI (inline in sidebar or dedicated Settings tab)
- ✅ `AppearanceTab` - accent color, row style, font scale, sidebar width, compact mode
- ✅ `PreferencesService` - auto-saves General + Appearance settings to the data-directory preferences file
- ✅ Wire appearance settings to actual UI (live accent color, row height, font scale, sidebar width, density)
- ✅ Logo placeholder in `SidebarView` - 32×32 accent square beside wordmark
- ✅ Replace placeholder with real SVG logo (`Assets/Icons/logo.svg`)
- ✅ `TrackListView` uses theme brush and dimension tokens; no hardcoded hex colors remain
- ✅ `TrackDetailView` uses theme brush and dimension tokens; no hardcoded hex colors remain

---

## Phase 6 - Now Playing Redesign 💡 (Deferred to v0.6.0)

**Branch:** `feature/6-now-playing`
**Goal:** Spotify-inspired Now Playing panel with album art and blur background.

- ✅ YouTube thumbnail fetching via `img.youtube.com` (no API key required)
- ✅ SoundCloud thumbnail fetching via yt-dlp
- ✅ Startup backfill for existing tracks missing thumbnails
- ✅ `AlbumArtService` - unified art fetching with priority chain (YouTube → SoundCloud → Last.fm → Placeholder)
- ✅ `TrackTitleParser` - shared helper to clean messy YouTube titles for accurate Last.fm queries
- ✅ Cache key: `SHA256(Artist + Album)` truncated to 16 chars (currently uses URL/ID hashing)
- ✅ Fallback: `Assets/placeholder-art.png`
- ❌ `BlurredArtBackground.axaml` never written (no file in the code); the wallpaper system's album-art background covers it
- ✅ Letterbox-crop YouTube thumbnails before caching (`ThumbnailCropper.TrimLetterboxInPlace`)
- ❌ (not in the code; replaced by the Track details panel) `NowPlayingPanelView.axaml` - album art (240×240), title, artist, like/more buttons, Last.fm bio, tag chips
- ❌ (not in the code) `NowPlayingPanelViewModel` - binds to `PlayerViewModel.CurrentTrack`, loads art + bio async
- 📋 Replaces or sits alongside `TrackDetailView` (decision pending)
- ✅ "Now Playing" accent bar indicator on track rows via `TrackIdEqualsConverter` (persists across filtered views)
- ❌ Full-width progress bar as accent underline beneath player bar
- ✅ Tinted/dim source badges + offline indicator restyle
- ✅ Art thumbnail in `MiniPlayerView` wired to `AlbumArtPath`

---

## Phase 7 - Custom Windows + Full Wiring 💡

**Branch:** `feature/7-custom-windows`
**Goal:** Custom About/Update windows, full backend wiring, code splitting.

- ✅ `AboutWindow.axaml` - version, build date, GitHub link, license
- ✅ `UpdateWindow.axaml` - GitHub Releases API check, current vs latest, download button
- ✅ `SettingsWindow.axaml` - dedicated window with tabs: General, API Keys, Profile, Advanced
- 🔄 Audit all `Button`, `MenuItem`, `MenuFlyout` items - confirm every Command is wired
- ✅ Implement: Queue track, Add to playlist, Open file location, Copy track info, clipboard support
- ✅ Wire "About NullWave" → `AboutWindow`; "Check for updates" → `UpdateWindow`
- ✅ `MetadataService` → `YouTubeMetadataFetcher`, `LastFmMetadataFetcher`, `LocalMetadataFetcher`
- ✅ `TrackSource` enum (now `Models/Library/TrackSource.cs`)
- ✅ Converters live in `Helpers/Converters/` (grouped Booleans, Formatting, Media, Profile)
- 💡 Prefer splitting files when responsibilities become hard to maintain; line-count targets
  are advisory, not a merge gate.
- ✅ Playlist CRUD - create, rename, delete; drag tracks into playlists
- ✅ Queue system - play next, play later
- ✅ Last.fm scrobble (track > 50% played)
- ✅ Theme switcher - light / dark / accent color picker
- ✅ Global keyboard shortcuts - play/pause, next/prev, search focus
- ✅ Export playlist (M3U/M3U8 format)
- ✅ SQLite database persistence - `DatabaseService` + `TrackRecord`, fully wired into `LibraryService`

---

## Phase 8 - Smart Sorting & AI Integration ✅

**Branch:** `feature/8-smart-sorting`
**Goal:** Context-aware playlist generation using local weather and on-device AI.

- ✅ `HardwareDetector` - reads `/proc/meminfo`, `nvidia-smi`, and `rocm-smi` to recommend optimal Ollama model
- ✅ `LocalAIService` - Ollama HTTP API integration for mood-based track ranking
- ✅ `WeatherService` - OpenWeather API integration with 1-hour caching
- ✅ `WeatherMoodMap` - maps weather conditions and time of day to real Last.fm community tags
- ✅ `MoodPlaylistService` - full pipeline orchestrator (weather → tags → filter → AI rank)
- ✅ `LastFmEnrichmentService` - startup backfill for missing tags and album art
- ✅ Smart Sorting settings tab (hardware info, model download, coordinates)
- ✅ Auto-generate first mood playlist after enrichment backfill completes
- ✅ "AI returns too few tracks" padding fix implemented
- ✅ **Local AI Model Fallback** - auto-switches to safe installed models (e.g. `gemma3:4b`) if the configured model is missing

---

## Phase 9 - Stability, Feedback & Naming Audit 🔄

**Goal:** Fix confirmed playback/data bugs, make every action give visible feedback, and replace vague descriptions with actual component names.

- ✅ `LibraryService.ReimportAssets` - fixed substring false-positive matching.
- ✅ `LibraryService.VerifyLinks` - new: cross-checks stored track titles against embedded file tags.
- ✅ `NullWaveLogConfig` - Default vs Advanced/Verbose logging modes, live-switchable.
- ✅ `PlaybackService.CrossfadeToAsync` / `OnPlaying` - fixed the "silent playback" bug and event-handler attach order.
- ✅ `LocalAIService.RankTracksForMoodAsync` - fixed silent fallbacks and HTTP IO exceptions.
- ✅ `TitleSanitizer.cs` and `TrackTitleParser.cs` - candidate for consolidation under Phase 7.3 Code Splitting.
- ✅ `LibraryService.ForceCleanTitles` - fixed non-idempotency with `Track.TitleForceCleaned` bool.
- ✅ `LibraryService.VerifyLinks` - `NormalizeForCompare` now decomposes Unicode diacritics.
- ✅ `TrackDetailViewModel.RelinkFileCommand` - new: file picker to manually repoint a track's `FilePath`.
- ✅ `ImportViewModel.ImportFolderAsync` - fixed duplicate imports via `TitleSanitizer.Sanitize()`.
- ✅ `LibraryService.RemoveDuplicates` - new maintenance tool (Preview/Remove).
- ✅ `LibraryViewModel.FetchLibraryDataInternal` - fixed core search bug ignoring source filters.
- ✅ `LibraryViewModel.ApplySmartSearch` - new smart query syntax (`artist:`, `title:`, `-word`, etc.).
- ✅ `Views/Controls/TrackListView.axaml` - toolbar redesigned with clear button, help flyout, sort toggle, and clickable headers.
- ✅ `Views/MainWindow.axaml.cs` - fixed hotkey bug intercepting keystrokes while typing in search box.
- ✅ `LibraryService.ForceCleanTitles` successfully stripping artist names and junk from raw YouTube download titles.
- ✅ `DownloadService` rate-limit throttling implemented between bulk downloads.
- ✅ `LocalAIService.GenerateTagsForTrackAsync` / `GenerateTagsBulkAsync` - fixed `KeyNotFoundException` crashes with `TryGetProperty` guards and markdown stripping.
- ✅ `YouTubeMetadataFetcher.FetchAsync` - replaced `EnsureSuccessStatusCode()` with manual HTTP status check.
- ✅ `LibraryService.VerifyLinks` - drastically reduced false positives (27 → 6) with `FeatureArtistRegex` and `BracketContentRegex`.
- ✅ Single-host toast routing (`SetActiveHost`) - fixes double-toast when Settings dialog is open.
- ✅ Toast cap (max 4, oldest non-live dropped) to prevent stacking walls.
- ✅ Undo pattern extended: playlists and folders.
- ✅ Hover-pause, Dismiss-all, queue-clear Undo, "Added to playlist" Undo, mood-gen dedupe via scope.
- ✅ Core user actions (`TrackEdited`, `FavoriteToggled`, `SearchPerformed`, `TrackAdded`, `TrackRemoved`, `SkipPenalty`, `SettingChanged`) emitting structured `[ACTION]` logs.
- 📋 Audit remaining user-triggered actions for live/toast notifications.
- 💡 Modular/independent feature architecture (e.g. profile removable without breaking core) - large architectural change, own future phase
- 💡 Top bar / Add-track flow redesign - frontend, after 9.1-9.2 land per "backend first" priority
- 💡 `SidebarView` padding/spacing pass
- 💡 Unique/creative differentiator features - ideas welcome, not yet scoped

---

## Phase 10 - Customizable Navigation & Playlist System ✅

**Branch:** `feature/nav-redesign-and-more`
**Goal:** Replace the hardcoded sidebar with a data-driven, user-customizable nav system; consolidate Stats into the Profile Window; move Queue to a slide-in panel.

- ✅ New `NavItem` model: type (`Core`/`PinnedPlaylist`/`SavedSearch`), display order, label, icon, target
- ✅ `SidebarView` rewritten as data-driven `ItemsControl` bound to `ObservableCollection<NavItem>`
- ✅ Core items (Library, Playlists) are reorderable but not hideable/removable
- ✅ Order persisted via `PreferencesService`
- ✅ True drag-and-drop reordering implemented natively via Avalonia `DragDrop.DoDragDropAsync`
- ✅ Pinned playlists fully wired (`PinPlaylist`, `UnpinPlaylist`, `AutoSuggestPinEnabled`)
- ✅ First pinned slot defaults to an auto-suggested playlist (most tracks)
- ✅ "Pin to sidebar" action wired via `PinPlaylistCommand`
- ✅ Saved searches: the search-box menu keeps them, and each can be pinned to the sidebar (click runs it in the Library)
- ✅ `QueueViewModel` + `QueueView` slide-in panel mechanics mirror `TrackDetailView` exactly
- ✅ `LibraryService.MoveQueueItem(fromIndex, toIndex)` implemented
- ✅ In-queue drag-and-drop reordering implemented in `QueueView.axaml.cs`
- ✅ Mutually exclusive panels: Queue and Track Detail panels cannot be open simultaneously
- ✅ `QueueEntry` model distinguishes manual vs auto-filled entries
- ✅ Remove the separate `StatsPage`/`PlaceholderPageViewModel` wiring from `MainViewModel`
- ✅ Profile stats use track durations for total listening time, longest/shortest track, and
  average track length (`UserProfileViewModel.Stats`)
- ✅ Brought multi-select (`SelectionMode="Multiple"`), floating bulk action bar (Queue, Remove), and queue integration to the track list inside a selected playlist
- ✅ Reused `SortFieldDisplayConverter`/`BoolToSortIconConverter` for sortable headers.
- ✅ `Duration` exists on `Track` and `TrackRecord`
- ✅ Adopt flower codenames for major releases alongside semver (since 20-Dec-2026 minor releases such as 0.7.1 get a painting name; see "Release names" in docs/PROJECT.md)

---

## Phase 11 - Queue/Shuffle Integration & Polish ✅

**Goal:** Unify the manual Queue with the shuffle/repeat navigation system, and fix known interaction bugs.

- ✅ `LibraryViewModel.AddToQueue` reads SelectedTrack instead of the CommandParameter passed from context menu
- 📋 Window resizing behavior reported as "terrible" - needs a repro
- ✅ Skip penalty tracking active
- ✅ Shuffle deck generation active
- ✅ Pre-fill the queue with ~10 upcoming tracks based on the active navigation mode
- ✅ UI: distinguish auto-filled queue entries from user-added ones

---

## Phase 12 - Navigation Redesign & Detail Polish ✅

**Branch:** `feature/nav-redesign-and-more`
**Goal:** Replace hardcoded sidebar with data-driven nav, consolidate stats, and polish track details.

- ✅ `NavItem` model and data-driven `SidebarView`
- ✅ Pill-based navigation (Playlists/Artists) with drag-and-drop reordering
- ✅ `NavigationViewModel` with pinned playlist support
- ✅ `TrackDetailViewModel` redesign with Last.fm Artist Info integration
- ✅ Artist grouping in library view

---

## Phase 13 - Plugin Architecture & Service Isolation ✅

**Goal:** Make all external dependencies optional, disconnectable, and independently replaceable.

- ✅ 13.1 Core Plugin System (`IPlugin`, `PluginManager`, `PluginState`)
- ✅ 13.2 Extract Existing Services (`YtDlpDownloadProvider`, `LastFmMetadataProvider`, `OllamaAIProvider`, `OpenWeatherProvider`)
- 💡 13.3 Process isolation is not shipped; plugins use an isolated AssemblyLoadContext,
  not an OS process sandbox. Process sandboxing remains deferred.
- ✅ 13.4 UI & Management (Plugins tab in Settings with live toggles and toast feedback)
- ✅ 13.5 Install from folder, uninstall, install-time permission prompt and SHA-256 tamper check for user plugins; downloads and metadata routed through `ProviderRegistry` (v0.6.5)

---

## Phase 14 - Stability, Persistence & UI Polish ✅

**Goal:** Fix critical playback bugs, persist AI playlists, and improve user feedback.

- ✅ Queue auto-fill hybrid system (`QueueEntry` model with manual/auto distinction)
- ✅ History-based "Previous" button to prevent track oscillation
- ✅ Fixed crossfade queue desync bug
- ✅ Fixed crossfade PipeWire segfault on Linux (delayed native disposal)
- ✅ Smart Shuffle candidate pool floor (prevents 2-track loop under skip pressure)
- ✅ AI prompt playlists (`ai:`) now always persist as real `Playlist` entities in "AI Playlists" folder
- ✅ Offline-ready indicator added to track list
- ✅ Playlist folders support (`CreateFolderDialog`, `PlaylistFolderRecord`)
- ✅ Plugin toggle now shows connect/fail toast feedback
- 📋 Window resizing behavior audit (carried over from Phase 11.1)

---

## Phase 15 - v0.5.0 "Blue Orchid" Final Polish ✅

**Branch:** `feature/15-ui-polish`
**Goal:** Final UI refinements, bug fixes, and cross-platform testing before release.

- ✅ Sidebar drag & drop for playlist reordering and folder organization
- ✅ Active playlist context (playback continues through playlist even after queue clear)
- ✅ Instant sidebar refresh on playlist deletion (no reboot required)
- ✅ Live play count and last played updates via `LibraryChanged` event
- ✅ Slim scrollbars with hover reveal
- ✅ Unified context menus (right-click and 3-dot menu parity)
- ✅ Ghost pin purging on sidebar rebuild
- ✅ Windows compatibility testing and `.csproj` adjustments
- ✅ YouTube Playlist bulk download routing
- ✅ Documentation and CHANGELOG finalization
- ✅ `Ctrl+L` keyboard shortcut for search focus
- ✅ Hover preview flyouts on collapsed sidebar icons
- ✅ Deduplicate mood generation double-toast

---

## Phase 16 - v0.5.2 Quality of Life & Polish ✅

**Goal:** Immediate UX improvements, better network handling, and user onboarding.

- ✅ **Notification Rework:** Grouped toasts with action buttons (Cancel download, View error, Undo).
- ✅ **Multi-select & Bulk Actions:** `SelectionMode.Multiple` (Ctrl/Shift) in track list with floating action bar.
- ✅ **Proxy Support:** HTTP/SOCKS5 proxy routing for yt-dlp and metadata calls.
- ✅ **Help Tab & Onboarding:** Dedicated Help tab with API setup guides and a first-run onboarding wizard.

---

## Phase 17 - v0.6.0 "Oxeye Daisy" Major Features ✅

**Goal:** The big feature drop for the next major version, focusing on media types, UI polish, and localization.

- ✅ **Audiobook Mode:** Playback speed, resume-from-position, chapter navigation, and sleep timer.
- ✅ **Light Theme & Oxeye Daisy:** Dark/Light/System modes with theme-aware accent mixing; new signature accent.
- ✅ **Live Radio Page:** Dedicated library page, SomaFM catalog + mood picker, and ICY now-playing metadata.
- ✅ **Profile Window Overhaul:** Signed + computed badges, custom banner images, managed avatar assets, and Install ID.
- ✅ **Crossfade & Sleep Timer:** Dual long-lived MediaPlayer engine with generation-guarded transitions; 15-60 min sleep timer.
- ✅ **Multi-select & Bulk Actions:** Ctrl/Shift selection with floating bulk bar for queue, favorite, playlist, and remove.
- ✅ **Localization:** Full English/Russian string tables with live language switching.
- ✅ **Database Safety:** Rolling auto-backups with retention and restore-from-backup.
- ✅ **Onboarding & Proxy:** First-run wizard for setup; yt-dlp proxy and geo-proxy fields.
- ✅ **Download Manager:** UI for tracking active/failed downloads with retry actions.
- ✅ **Onboarding & Help Polish:** Unified UI styles, hidden API keys, Ollama dependency tracking, and installation guides.
- ✅ **Download Manager Stability:** Fixed fatal XAML resource crash and improved active/failed job tracking.
- ✅ **Library Maintenance:** Force-clean titles, orphaned file sweeping, and duplicate removal tools.
- ✅ **Local AI Fallback:** Auto-switches to safe installed models if configured Ollama model is missing.
- ✅ **Settings ViewModel refactor:** split `SettingsViewModel` into domain partial files.

---

## Phase 18 - v0.6.2 "Correctness" ✅

**Goal:** Fix download concurrency, mood AI reliability, and unify tag vocabularies.

- ✅ **DownloadService (C4)**: Fix stuck URLs, prevent `SemaphoreSlim` drift, fix playlist hang, add 20-min hard timeout.
- ✅ **Mood Ranking (C5)**: Add explicit JSON output schema to Ollama prompt, pre-select candidates, cap `num_ctx`.
- ✅ **Unified Tag Taxonomy (C6)**: Consolidate `WeatherMoodMap`, `ExternalAITagService`, and local AI prompts.
- ✅ **Metadata & Spotify Bridge (C7, C11)**: Route Spotify metadata through `SpotifyPageParser`, fix `SplitArtistCredits`.
- ✅ **Local AI & Library (C8, C10)**: Fix Ollama connection refused detection, remove file paths from prompts.
- ✅ **Unified `ProcessRunner` (P9)**: Replace fragmented `Process.Start` calls with a single robust helper.
- ✅ **In-App Log Viewer (Help Tab)**: Bind `InAppLogSink` to a UI with text/level filters.
- ✅ **"What's New" Screen**: Render the latest `CHANGELOG.md` section as a markdown popup.
- ✅ **UI & Startup Polish**: Fixed VLC console popup, sidebar drag-arming, Settings header clipping.
- ✅ **P2P Sharing Foundation**: Introduced `nullwave://` URI scheme generation.
- ✅ **Custom WaveSeekBar**: Replaced standard MiniPlayer slider with custom animated wave seek bar.

---

## Phase 19 - v0.6.3 "Responsiveness & First Run" ✅

**Goal:** Eliminate UI thread blocking, optimize library hot-paths, and ensure a smooth clean-machine install.

- ✅ **Hardware Detection (P1-P4)**: Move `DetectHardware` to background thread, enforce RAM limits, add AVX/AVX2 gate.
- ✅ **Library Performance (P5, P6)**: Added SQLite FTS5 global search, disk thumbnail sidecars, in-flight decode deduplication.
- ✅ **First-Run Friction (P7, P8)**: Added VLC location probing, cached tool-version checks, post-first-frame audio initialization.

---

## Phase 20 - v0.6.4 "Quick Wins" ✅

**Branch:** `fix/ui-search-quick-wins`
**Goal:** Small, visible, low-risk UI and search improvements that ship immediate value.

- ✅ **1.1 Multi-word search AND logic**: `BuildFtsQuery` and `ApplySmartSearch` fallback both require all terms to match.
- ✅ **1.2 Artist filter persistence**: Guard flag prevents `OnSearchQueryChanged` from clearing the artist filter.
- ✅ **1.3 Valid sorts per view**: `SortFieldCatalog` ensures each page only offers valid sort options.
- ✅ **1.4 Length sort & honest headers**: New `SortField.Length` with zero-duration sinking; Length header is now sortable.
- ✅ **1.5 Column alignment**: Header and row grids now share identical margins and column 0 spacer dimensions.
- ✅ **1.6 Global search routing**: Query reaches Library, Radio, Audiobooks, and Playlist VMs.
- ✅ **1.7 Clipboard pre-fill**: Add Track flyout pre-fills HTTP/HTTPS URLs from clipboard.

---

## Phase 21 - v0.6.4 "Data Safety" ✅

**Branch:** `fix/data-safety`
**Goal:** Protect user data with non-destructive merges, schema versioning, and safe backups.

- ✅ **2.1 Playlist rename safety**: Blocked renames to existing names in UI; made `Deduplicate` merge tracks instead of deleting.
- ✅ **2.2 Migration runner**: Introduced schema version via `user_version`; migrations run once in order.
- ✅ **2.3 Safe manual backup**: Used `VACUUM INTO` for consistent backups; validated with integrity check.
- ✅ **2.4 Playlist persistence**: Tokenized cover paths on save; unique timestamped filenames; old files deleted and cache invalidated.
- ✅ **2.5 Cascading deletes**: Removing a track cleans Queue and Playlists; Undo captures and restores memberships.
- ✅ **2.6 Radio detection**: One-time repair migration for misclassified tracks (e.g., "Radiohead" URLs).
- ✅ **2.7 Small fixes**: WAL flush on dispose; FTS rebuild after vacuum; background migration cancellation prevents test crashes.

---

## Phase 22 - v0.6.4 "Settings Foundation" ✅

**Branch:** `feature/20-settings-foundation`
**Goal:** Adding a setting becomes cheap; every setting can be wired the same way.

- ✅ **One save path**: `Update(...)` is the only way to change a setting; removed all `ScheduleSave()` calls.
- ✅ **Single "changed" signal**: `Changed` event tells subscribers which setting names changed.
- ✅ **Preferences versioning**: Defined version 2; migrate on load with backup.
- ✅ **Setting descriptors**: Generic row templates (toggle, segmented, slider) for new pages.
- ✅ **Experimental Features System**: Added `EnableExperimentalFeatures` toggle in Advanced tab.

---

## Phase 23 - v0.6.4 "Code Cleanup & Standardization" ✅

**Branch:** `fix/data-safety` (combined with Phase 21)
**Goal:** Eliminate duplicate systems and standardize core utilities.

- ✅ **D3+D4 Track Normalization**: Created unified `TrackNormalizer` class consolidating 6+ duplicate implementations.
- ✅ **D9 Time Standardization**: Changed `LibraryService.RecordPlay` to use `DateTime.UtcNow`.
- ✅ **D17 Shell Helper**: Created cross-platform `ShellHelper` with `OpenFolder`, `OpenFile`, `OpenUrl` methods.
- ✅ **Experimental Features System**: Gated in-development features behind visual badges and warning banners.
- ✅ **Crossfade Stability**: Removed experimental banner from AudioTab - feature is now stable.

---

## Phase 24 - v0.6.4 "Architecture & Performance Refactor" ✅

**Branch:** `refactor/architecture-overhaul`
**Goal:** Eliminate technical debt, enforce strict UTC rules, and optimize hot paths for large libraries.

- ✅ **Folder Reorganization**: Moved files into logical subfolders (`Models/Library`, `Helpers/Imaging`, `ViewModels/Shell`, `Services/Database`).
- ✅ **DatabaseService Split**: Split the 800+ line `DatabaseService` into 5 focused partial classes.
- ✅ **O(1) Duplicate Detection**: `LibraryService` now uses an in-memory Identity Index for instant duplicate checks.
- ✅ **ProcessRunner Unification**: Migrated all raw `Process.Start` calls to the unified, deadlock-free `ProcessRunner`.
- ✅ **Memory Leak Fixes**: Implemented strict `Dispose()` patterns in `MainViewModel` and `PlayerViewModel`.
- ✅ **RelayCommand Safety**: Unified `RelayCommand` to inherit from `SafeRelayCommand` for global exception handling.
- ✅ **Banned Symbols Analyzer**: Added `BannedSymbols.txt` and Roslyn analyzers to enforce UTC-only `DateTime` usage.
- ✅ **Shared INPC Base**: Introduced `NotifyBase` to eliminate duplicated `INotifyPropertyChanged` boilerplate.
- ✅ **UTC Enforcement**: Replaced all remaining `DateTime.Now` usages with `DateTime.UtcNow`.
- ✅ **Last.fm Credential Reloading**: `LastFmService` now reloads credentials in-place when connecting/disconnecting.
- ✅ **Sync & Dedupe Fixes**: Fixed dry-run mutations in `SyncOne`, and routed `RemoveDuplicates` through `Remove()`.
- ✅ `RadioBrowserProvider`: DNS server discovery, per-server timeouts, http/https-only streams, URL dedupe.
- ✅ Mini-player buffering indicator; ICY fallback no longer shows the station name as the song.
- ✅ Badge catalog JSON with v2 signing, KeyId rotation support and expired-badge handling.
- ✅ v9/v10 migrations (UTC LastPlayed) run synchronously in one transaction.
- ✅ yt-dlp JS runtime auto-detection; silent duplicate clicks; playback-hijack guard; duplicate import guard with YouTube URL canonicalization; "- Topic" stripping on single imports.

---

## Phase 25 - Notifications (slipped from v0.6.4, unscheduled, post-0.6.6) 📋

**Branch:** `feature/20-notifications`
**Goal:** Configurable, localized notifications with in-app and native OS support.

- ✅ **Categories and preferences**: Settings > General > Notifications turns information, success and warning toasts on or off (errors always show), with a Test button. Per-source categories are not built.
- 📋 **Router in front of ToastService**: `NotificationService` decides which sinks to use.
- 📋 **Native sink**: Windows and Linux native toasts with focus rule.
- 📋 **Settings page**: Control all notification settings with a Test button.

---

## Phase 26 - Factory Reset (slipped from v0.6.4, unscheduled, post-0.6.6) 📋

**Branch:** `feature/20-factory-reset`
**Goal:** Safe wipe with three tiers (Settings, Library, Factory).

- ✅ **Reset on next start**: Wipe everything leaves a `wipe.pending` marker; the next start empties the data folder (except the lock) before anything opens a file (14-Dec). The settings-only and library-only tiers stay separate buttons.
- ✅ **Backup**: Wipe everything copies the library and settings (no keys) to Documents first (14-Dec); since 18-Dec it is a box that is ticked by default. Two more boxes keep music or settings; songs go to the Recycle Bin, never hard-deleted.

---

## Phase 27 - v0.6.5 "Hardening & File Safety" 🟡 (release gates open)

**Goal:** Ship N1-N6 file safety, playback hardening, settings reorganization, and the Windows/Ubuntu CI matrix in v0.6.5; these items belong to v0.6.5, not v0.6.6.
The `v0.6.5` tag will be recreated after final verification.

- ✅ **Wallpaper v1 pulled forward into v0.6.3**: Whole-window wallpaper, class-gated chrome, readability floors, presets.
- ✅ **File safety N1–N6**: unified FileNamer, TagWriteMode, import modes, Recycle Bin removal, safe export pipeline; regression coverage included
- 🔄 **Playback hardening**: native Stop off UI thread, consent-before-add, UI watchdog; manual smoke checks remain
- ✅ **Settings reorganization**: Plugins+Sources merged into Integrations, Downloads tab, Maintenance absorbs diagnostics
- ✅ **CI matrix**: Windows + Ubuntu with banned-API gate.
- ✅ **Effects Tier**: Auto / Standard / Minimal in Settings > Appearance, plus an animation-speed setting (Reduced / Normal / Relaxed). Reading the OS reduce-motion flag is not built (Avalonia has no cross-platform API for it).
- 🔄 **Visual Audit**: Display-size, HiDPI-aware async decoding, sidecars, and bitmap prewarming are in place. Audit done 13-Dec: no blur effects are used anywhere; track and playlist lists are virtualized and their rows have no shadows (only the logo tile and a few sidebar rows do, and Minimal clears those).
- ✅ **Motion consistency pass (close-out)**: `Motion.axaml` timing tokens; page/panel/sidebar/Files convergence; sidebar Filters+Sources promotion; filter-switch dip-dissolve; `ControlStyles` fully tokenized + sidebar easing unified to `Cubic`.
- ✅ **Ubuntu CI green**: overlay/overlayfs allowlist + OS-aware stable-id test.
- ✅ **Smart-playlist correctness**: header gating, rename-reset, 30-day recency window, NameKey/locale parity (regression-tested).
- ✅ **README badge cluster** + license/packaging wording.
- ✅ **CI green**: run #46 passed on `windows-latest` and `ubuntu-latest`; the Linux symlink reparse-point regression test passed on Ubuntu.
- 🟡 **Runtime verification pending**: dip feel and a look inside an exported support bundle (the redaction itself is unit-tested incl. paired devices; listed in [HOME-TESTS.md](docs/HOME-TESTS.md)).
- 🟡 **OS-aware path identity**: local implementation preserves path casing on non-Windows systems; Linux CI validation is pending.
- ✅ **Unix symlink-loop guard**: `FileBrowserService.GetIsReparsePoint` uses `Directory.ResolveLinkTarget` on non-Windows; `Linux_symlink_back_to_parent_is_reparse_point` passed on Ubuntu CI.
- ✅ **Library quality-of-life**: drag-and-drop import, M3U export from the sidebar, Delete key in library and queue, Open File Location / Copy File Path, volume wheel, Escape clears search, fading Alt menu bar.
- ✅ **License compliance**: bundled `LICENSES/` texts and `THIRD-PARTY-NOTICES.md` copied to build output; About tab link.
- ✅ **Audit fixes (regression-tested)**: deleted tracks no longer re-inserted by background saves; removal leaves playlists and Undo restores them; locked queue; exact queue-entry removal; fast M3U preview; mute/volume sync; Refresh weather and Storm Detector rewired; dead code removed.
- 🟡 **Runtime verification pending** for the items above (drag-and-drop, Storm Detector, Refresh weather).

---

## Phase 28 - v0.6.6 "Launch Readiness" 🔄

**Goal:** Survive the first impression on Reddit.

- 🔄 **Plugin system (main focus)** (steps 1-4 done, 5-7 open): Nuclear comparison and the ordered plan (debt, Contracts 1.0 with every provider kind public, settings/HTTP/events host API, lyrics/playlist-import/discovery kinds, store with signed builds, SDK and template) in [plugin system nullwave vs nuclear and the v066 plan](docs/PLUGINS.md#plugin-system-nullwave-vs-nuclear-and-the-v066-plan).
- ✅ **Wallpaper system**: decode width from the window, wallpaper history, high-contrast suppression, album-art background, accent from the music, readability guard, auto mode, shareable looks; see [wallpaper system what exists and the v066 plan](docs/PLANS.md#wallpaper-system-what-exists-and-the-v066-plan).
- 🔄 **Expanded audio** (loudness scan and near-gapless built 14-Dec, shown to everyone since 23-Dec-2026; listened to by the maintainer 19-Dec: most of it works): equal-power crossfade, 10-band equalizer, ReplayGain and loudness scan, output-device picker, smart crossfade and near-gapless, mono/balance; see [audio system what exists and the v066 plan](docs/PLANS.md#audio-system-what-exists-and-the-v066-plan).

- 🔄 **Status**: the current state and what remains is in [docs/HANDOFF.md](docs/HANDOFF.md); which feature ships when is in [docs/RELEASE-FEATURES.md](docs/RELEASE-FEATURES.md).
- 🔄 **Documentation**:
  - ✅ Install, sources, Mood Mix, architecture and troubleshooting are sections of `docs/GUIDE.md` (merged 14-Dec; they were separate files before)
  - ✅ `docs/README.md` (index) and `docs/PROJECT.md` (state and decisions)
- ✅ **Repo Hygiene**: issue templates added and `.gitignore` ignores `TestResults/`.
- ✅ **Repo Hygiene**: issue templates, `THIRD-PARTY-NOTICES.md`, and bundled license texts landed; license verification items remain listed in the notices.
- 🟡 **Release Packaging**: `release.yml` scaffold landed, but workflow_dispatch smoke is needed (`fetch-depth: 0` is already set).
- 🔄 **Feature Freeze**: from 18-Dec only fixes; the feature list for v0.6.6 is in [docs/RELEASE-FEATURES.md](docs/RELEASE-FEATURES.md).
- 📋 **Clean-machine verification**: install verification pending.
- 📋 Portable-build audio verification: local mp3/flac/m4a, https radio, first-try YouTube import on a clean data dir.
- ✅ _(motion + launch-hardening landed in v0.6.5)_
- 🔄 **Installer matrix**: Windows (Setup.exe + portable zip) and Linux (AppImage + portable tar.gz), x64 and ARM64 each, all come from `build-release.ps1` in one workflow matrix with SHA256SUMS and CHANGELOG-filled draft notes and delta updates; still open: signing, a post-build smoke launch; macOS (.dmg) still pending and must build on its own runner — do not attempt from a Windows host (the reverted `hdiutil`/`tar`/`packId` failures were exactly this).
- 📋 **Follow-ups from maintainer answers (2026-12-07, [maintainer answers 2026 12 07](docs/PROJECT.md#maintainer-answers-2026-12-07))**:
  - ✅ Licence decision and README/CONTRIBUTING wording ([nullwave licence review 2026 12 07](docs/RESEARCH.md#nullwave-licence-review-2026-12-07)); the hand-written SDL licence texts match upstream (checked 17-Dec)
  - ✅ Version bump to 0.6.6
  - ✅ Space always plays/pauses (text boxes excepted); key labels as "← Left"
  - ✅ Streak: Profile only, hover-only fire icon by the home-page avatar (replaces the toolbar dot)
  - ✅ Thumbnail format and resolution settings (Settings > Downloads; default unchanged)
  - ✅ aria2c: detection status and install help (Settings > Downloads)
  - ✅ YouTube mix: choose how many tracks to import (after research R2)
  - 📋 Unverified plugin install for all users, with warning and no-liability agreement
  - ✅ Accessible names on icon-only buttons (tooltip text becomes the name: `Helpers/AccessibleNames.cs`)
  - 🔄 CI smoke test through the dev channel (open)
  - ✅ Library performance at 5k and 10k tracks (18-Dec): seeding 10k blocks the UI 1.2 s once (dev tool only); page changes, search and Settings open show no hang warning; first Profile open 0.5 s (known first-open cost)
  - 📋 Test the gamepad with a GameSir Tegenaria Lite; first Fedora run
  - ✅ Media keys and OS media controls (moved from Phase 30): SMTC on Windows (verified live), MPRIS on Linux (not run yet), on by default ([D16](docs/PROJECT.md#research-decisions-and-implementation-order))

---

## Phase 29 - Post-Launch / Deferred Features 💡

**Goal:** Highly requested features deferred to ensure a stable v0.6 launch.

- ✅ **Synced Lyrics**: built in v0.6.6 (LRCLIB, lyrics panel), released in v0.7.0.
- 📋 **Advanced Audio**: moved into v0.6.6, see [audio system what exists and the v066 plan](docs/PLANS.md#audio-system-what-exists-and-the-v066-plan).
- ✅ **M3U Import/Export**: M3U/M3U8 import and export (shipped in beta.1).
- ✅ **Smart Playlists**: SQL-driven dynamic playlists (forgotten, most played, recently added).
- ✅ **More Sources**: Bandcamp, Audiomack, Archive.org, and Mixcloud shipped in beta.1.
- 💡 **Export & Sharing**: Batch export/archiving, P2P/Torrent-like sharing, embedded tag sync.
- ✅ YouTube Data API BadRequest fallback to yt-dlp embedded metadata shipped in beta.1.
- 💡 Locked badges with progress bars and unlock toasts (persisted seen-set).
- ✅ yt-dlp child-process kill watchdog on cancel (no leaked processes): process tree killed, exit confirmed and logged (v0.6.5).
- 💡 **Sidebar section customization**: promote Filters/Sources/Folders/Unpinned to a data-bound section collection (like `Nav.Items`) reusing the existing reorder/drag commands, so users can reorder/hide sections (the in-code `TODO(customize-sidebar)`).
- 💡 **One icon style for all** (idea, 19-Dec): an Appearance option to give every icon and similar button the same style (accent tile, or the coloured one); today Favorites, Recently Added and sources keep their own colours on purpose, the rest use the accent tile.
- 💡 **True two-layer filter crossfade**: the shipped dip is a floored pulse; a literal old+new overlap needs re-instantiating the list per filter (throws away scroll/selection/realization) — only if the pulse still reads off after living with it.
- ✅ **MotionScale preference**: `Services/System/MotionScale.cs` plus the animation-speed setting (Phase 27). Reading the OS reduce-motion flag on Linux is still open.
- 💡 **Stagger + follow-through + peak-end principles** (3, 11, 19): per-item entrance offset via a `StaggerStep` token; a small completion pulse on undo / "added to library".
- ✅ **Ctrl+K command palette** (jump to any track/playlist/folder/command), built 12-Dec.

---

## Phase 30 - v0.7.0 "Ecosystem" (Name TBD) 💡

**Goal:** Deep OS integration, cross-device sync, and community features.

- 💡 **OS Integration**: Discord Rich Presence, portable mode. (Media keys moved to v0.6.6, Phase 28.)
- 💡 **macOS Build**: Test-only via friend's Mac + CI, replace Linux-specific code, map Ctrl to Cmd.
- 💡 **Subsonic Server**: Opt-in, LAN-only, authenticated server for downloaded tracks.
- 🔄 **Multi-Source Search**: YouTube and SoundCloud search with add or download built 17-Dec (hidden; [research 14](docs/RESEARCH.md#14-online-search-and-import-17-dec-2026)). Left: ranking, the `IMusicSearchProvider` plugin interface.
- 💡 **From maintainer answers (2026-12-07)**, research first (R3-R14 in [research decisions and implementation order](docs/PROJECT.md#research-decisions-and-implementation-order)): unified search / Ctrl+K palette, track editor (split, crop, merge; chapters for mixes and audiobooks), duplicate resolver, visual keymap editor with conflict checker, internet library sync between NullWave apps, phone library sync, plugin store with verified and unverified plugins, wallpaper catalog on the website, download queue improvements. Later: TV mode, community translations.

---

## Phase 31 - Files Browser v1 (shipped in v0.6.5) ✅

**Goal:** Browse external folders and removable media without changing the file-safety
invariant.

- ✅ Browse drives, Music and pinned folders using the existing track-list UI.
- ✅ Play, queue and add files to the library as references; no in-place edits.
- ✅ Handle unavailable drives and removable-media disconnects without losing library data.
- ✅ Verify drive-letter changes and read-only media behavior.

## Phase 32 - Files Browser v2 "Consent-first editing" 💡

**Goal:** Add carefully gated in-place metadata editing only after the v1 browser is stable.

- 💡 Retained write-ahead backup, atomic replace with FAT/exFAT fallback and free-space check.
- 💡 Identify removable media by volume serial and relative path; never write to a different
  device merely because it reuses a drive letter.
- 💡 Detect read-only media and warn about cloud placeholder files.
- 💡 Route writes through `TagWritePolicy`, record `TagWrite` journal entries, and support
  reverting the last tag edit.

---

## Phase 33 - UI/UX pass across the whole app 💡 (proposal, to be discussed)

Full reasoning, what to add, what not to add and the open questions: [docs/UX-REVIEW.md](docs/UX-REVIEW.md).
- [x] Small logo master for 16-36 px (taskbar, title bars), used in the `.ico` and the runtime window icon (check on a real taskbar)
- [x] Contrast: accent text colour, muted text, status colours and the danger button reach WCAG AA, with tests
- [x] Hold-to-confirm on destructive actions (delete file, wipe, reset, orphan sweep, delete folder)
- [ ] **Goal for 0.7.0: WCAG 2.2 AA** for contrast (text 4.5:1, icons 3:1) and keyboard access (every control reachable, visible focus, no keyboard traps), checked page by page and kept by tests
- [x] One body font (Inter) and one mono font, four named weights, no literal sizes (open: whether to add a separate title face)
- [x] Empty state on the track list (skeleton rows dropped on purpose: the library loads before the window opens, so they would only flash; open: empty states for the other pages)
- [x] Focus ring everywhere, contrast audit (WCAG AA), follow the OS reduced-motion setting (17-Dec: the Light focus ring now uses the readable accent; Linux motion is still not read; see research 17)
- [ ] Press feedback, staggered row entry on page change, interruptible transitions
- [x] Rolling numbers (sidebar count), menu and flyout open motion, hold-to-confirm for Wipe everything
- [ ] Shared cover transition (player bar to Now Playing): waits for a full Now Playing page
- [x] Security and privacy checks that fit a desktop app: history scan, URL guard, file-name audit, Dependabot, vulnerable-package gate in CI (open: gitleaks in CI, connect-time guard, image size caps, pairing attempt limit)
- [x] README screenshots: seven pictures with CC0 music and covers (23-Dec-2026)

## Phase 34 - Listen, play along, speak 💡 (asked for 17-Dec; only accessibility is started)

Order suggested: accessibility first (it helps people now), then recognition, game mood, voice.

- 🔄 **Accessibility for everyone**: built 17-Dec: names across the app, keys for the seek, volume and settings sliders, announced toasts, visible focus in Light. Left: larger text, a Narrator and NVDA pass. Task list in [research 17](docs/RESEARCH.md#17-voice-search-and-accessibility-17-dec-2026). Linux screen readers wait for an Avalonia fix.
- 💡 **Song recognition** ("what is playing?") that feeds the online search: [research 15](docs/RESEARCH.md#15-song-recognition-17-dec-2026). Needs a decision: a user's own AudD token (paid after 300 tries) or the unofficial Shazam protocol (terms risk).
- 💡 **Music for the game you are playing**: opt-in, Steam first, suggests and never switches by itself: [research 16](docs/RESEARCH.md#16-music-for-the-game-you-are-playing-17-dec-2026). Later an always-on-top mini player; no injected overlay (anti-cheat bans).
- 💡 **Several audio outputs**: different music per device first, then the same music on several with a delay per device: [research 18](docs/RESEARCH.md#18-several-audio-outputs-at-once-17-dec-2026).
- 💡 **Voice search**: offline, push-to-talk, Whisper.net: [research 17](docs/RESEARCH.md#17-voice-search-and-accessibility-17-dec-2026).

---

## Architecture Guidelines

### File size targets (advisory)

| File type        | Target    |
| ---------------- | --------- |
| ViewModel        | 300 lines |
| Service          | 300 lines |
| View (.axaml)    | 200 lines |
| View code-behind | 50 lines  |

These are maintainability signals, not hard limits or merge gates. Split files when a clear
responsibility boundary improves comprehension; do not refactor solely to satisfy a line
count.

### Naming conventions

- ViewModels: `{Name}ViewModel.cs` in `ViewModels/`
- UserControls: `{Name}View.axaml` + `{Name}View.axaml.cs` in `Views/Controls/`
- Services: `{Name}Service.cs` in `Services/`
- Models: `{Name}.cs` in `Models/`
- Converters: `{Name}Converter.cs` in `Helpers/Converters/`
- Theme files: `{Category}.axaml` in `Themes/`

`main` is always stable and changes only by pull request. Work happens on `dev/v<version>`; `feature/*`, `refactor/*` and `fix/*` branches are possible for larger pieces.

## Dependency versions

| Package                   | Version       | Notes                                 |
| ------------------------- | ------------- | ------------------------------------- |
| .NET                      | 10.0          | LTS (supported until Nov 2028)        |
| Avalonia                  | 12.2.2        |                                       |
| LibVLCSharp               | 3.10.2        | Linux: uses the system's VLC, no symlinks needed (`LinuxLibVlcResolver`) |
| TagLib#                   | 2.3.0         |                                       |
| Serilog                   | latest stable | + Serilog.Filters.Expressions         |
| sqlite-net-pcl            | 1.11.285      | In use for all persistence            |
| SQLitePCLRaw.bundle_green | 2.1.11        | Native SQLite provider for Linux      |
| CommunityToolkit.Mvvm     | 8.4.2         | RelayCommand, ObservableProperty      |
