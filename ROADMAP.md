# NullWave - Roadmap

> Last updated: 27-Dec-2026. This file lists open work only. What is finished is in [CHANGELOG.md](CHANGELOG.md); the old list of phases 1 to 34 is in git at commit `d6c77f2`.

## Release plan

| Version | Name | What |
| --- | --- | --- |
| v0.5.0 to v0.6.6 | "Blue Orchid" (0.5.0), "Oxeye Daisy" (0.6.0) | Shipped, 0.6.6 on 20-Dec-2026. See [CHANGELOG.md](CHANGELOG.md) |
| **v0.7.0** | "Christmas Rose", target 2-3 Jan 2027 | Feature-complete and **closed** since 25-Dec-2026: no more commits, only the release is left |
| **v0.7.1** | "The Great Wave", target about 18 Jan 2027, end of January is fine too | **Bug fixes and similar, no new features** (owner, 25-Dec-2026). Already planned or built: **pairing** for own devices and friends, the main topic ([docs/PAIRING.md](docs/PAIRING.md); parts may move to 0.7.2 or 0.7.3). Also: finish and show what is still hidden behind `--dev`, better tags, convert songs and covers, saved fingerprints, more plugins in the store |
| **v0.7.2** | a painting | **New features**: the 14 in [docs/NEXT-FEATURES.md](docs/NEXT-FEATURES.md) (parts may come later). Also lasting song keys (computed on the PC, no network), which the phone server needs; quality-of-life items |
| **v0.7.3** | a painting | Planned so far: "Send to phone" straight to a phone on a USB cable, remembering what was sent, without Syncthing (not looked into yet) |
| **v0.8.0** | a flower | **Phone server** (Subsonic, without accounts). After it: opt-in file recognition (AcoustID), then portable mode and microphone recognition if still wanted |

Major releases get flower names, minor ones painting names ([docs/PROJECT.md](docs/PROJECT.md), "Releases and names").

## How to use this roadmap

1. Current state and next steps: [docs/HANDOFF.md](docs/HANDOFF.md). Decisions: [docs/PROJECT.md](docs/PROJECT.md). Manual test list (owner's): [docs/TESTING.md](docs/TESTING.md).
2. The tables below hold every open item. "Design" names the section of [docs/FUTURE-DESIGN.md](docs/FUTURE-DESIGN.md) unless another file is given.
3. Rules for every item: write a short spec first, build behind `DevMode.ShowFutureFeatures` if it is not ready for users, add tests, run Debug and Release builds plus
   `dotnet test tests/NullWave.Tests`, update the docs, never change user data without a backup.
4. Do not rebuild what exists: search the code first. Most ideas from 2026 are already built.

## 0.7.0: what is left

| Item | Left | Design |
| --- | --- | --- |
| Hand checks | the open boxes in [docs/HOME-TESTS.md](docs/HOME-TESTS.md) and section B of [docs/FEDORA-CHECKLIST-0.7.0.md](docs/FEDORA-CHECKLIST-0.7.0.md) | - |
| ARM64 | tested 24-Dec-2026 on GitHub's ARM64 machines (job `smoke-arm64`): Windows portable and Linux tar.gz walk through all 77 steps, 0 failed. Left: playing a song, the installer and the AppImage; needs a real ARM64 machine | - |
| Release rehearsal | **done** 25-Dec-2026 (run 51749572499, all green): the x64 packages passed on Windows and on Fedora, the ARM64 ones walked through all steps on GitHub ([HANDOFF](docs/HANDOFF.md), step 3) | - |
| Density modes, Christmas Rose | owner review (17e, 18) | 17, 18 |
| Website | publish it after the release | 21 |
| Stable or test versions switch | check with a real published beta | 23 |
| Getting 0.7.0 onto `main` | the "Rebase and merge" button takes at most 100 commits, the branch has more than 130: use the steps in [HANDOFF](docs/HANDOFF.md), step 4; the owner agreed to the way, the last push needs one more yes | - |
| WinGet | [PR 513610](https://github.com/microsoft/winget-pkgs/pull/513610) waits for a moderator; then the README line and the `WINGET_TOKEN` secret | 12c |

## 0.7.1

| Area | Item | Design |
| --- | --- | --- |
| Pairing | Own devices and friends: reconnect, remote, sending, permissions | [PAIRING.md](docs/PAIRING.md) |
| Hidden features | Cover editor, splitting long mixes, cutting non-music parts, "Finish setting up": shown since 24-Dec-2026. Left: the owner tries them; access levels for paired devices stay hidden with pairing | 24, 26 |
| Library | **Better tags** (genre, year), so that smart playlists differ more. Built 24-Dec-2026: genre and year from the song's own file, one spelling per tag. Left: genres from MusicBrainz as suggestions, after the owner's numbers from the library health button | 19 |
| Library | **Fingerprints**: saved, and "Identify by sound" (AcoustID), built 24-Dec-2026. Hidden until the owner registers NullWave at AcoustID (`SongIdentifier.AppKey`); never tried with the real service | 1, 2, 22 |
| Library | **Convert songs and covers**: built 24-Dec-2026, right-click > "Convert..." (`TrackConverter`, `ConvertDialog`). Left: the owner tries it | - |
| Add | Download button on a song that is only a link | [PROJECT](docs/PROJECT.md) |
| Website | GIF or short video of the app, also for README and Reddit | - |
| Website | **The website through the year**: seasons, holidays, special days and the days of Georgia, built 24-Dec-2026. Left: sky by the hour, advent calendar (Dec 2027), the ideas the owner picks | [SITE-SEASONS](docs/SITE-SEASONS.md) |
| Back end | A loud start of 0.05 s in some crossfades on Linux: not reproduced on 27-Dec-2026. The other small points of the code audit are fixed in 0.7.2 | [FEDORA-BUGS](docs/FEDORA-BUGS.md), "Left open" |
| Plugins | **Own plugins in the store.** Built 24-Dec-2026: the store takes every kind except `Download` and `Search`, and a plugin's process gets only a short list of environment variables. **Next:** publish the signed packages with 0.7.1 (18, without Deezer), then stop bundling them (`BundlePlugins`) | [HANDOFF](docs/HANDOFF.md) |
| Plugins | Unverified plugin install with warning and no-liability agreement (`StoreSafety.ConsentKey` is ready) | [PLUGINS.md](docs/PLUGINS.md) |
| Plugins | `IMusicSearchProvider` interface, search ranking | [research 14](docs/RESEARCH.md#14-online-search-and-import-17-dec-2026) |
| Storage | `ILibraryStore` interface plus contract tests (today `DatabaseService` is concrete; only an architecture test guards `using SQLite;`) | [PLANS.md](docs/PLANS.md) |
| Interface | Toasts: longer text stays longer, "x3" on repeats, errors stay until closed | [UX-REVIEW 7e](docs/UX-REVIEW.md) |
| Interface | Larger text mode | - |
| Accessibility | Narrator and NVDA pass; **goal WCAG 2.2 AA**: text 4.5:1, icons 3:1, every control reachable by keyboard, visible focus, no traps, checked page by page and kept by tests. Linux screen readers wait for an Avalonia fix | [research 17](docs/RESEARCH.md#17-voice-search-and-accessibility-17-dec-2026) |
| Packaging | AUR `nullwave-bin` (draft in `packaging/aur/`), nightly pre-release channel | 12d, 12e |

Not everything here has to fit into 0.7.1.

## 0.7.2 and later

### New features (owner, 25-Dec-2026: they go to 0.7.2)

Begun on 26-Dec-2026: all 14 are built (12 only its code), all but the song history hidden. Also built, for everyone: lasting song keys ([guide 15](docs/guides/15-song-keys.md)), settings as a file ([guide 16](docs/guides/16-settings-file.md)) and [free sources instead of Last.fm](docs/guides/18-free-sources.md); and [playlists from Spotify's data file](docs/guides/19-spotify-playlists-file.md), hidden until a real file was tried. State: [PLAN-0.7.2.md](docs/PLAN-0.7.2.md). All 14 with order, size and open questions: [NEXT-FEATURES.md](docs/NEXT-FEATURES.md). What exists of each: [guides](docs/guides/README.md).
Among them are the five the owner asked for on 24-Dec-2026: system notifications, full-screen player ("TV mode"), yearly recap, downloadable wallpapers and library sync. The song history comes first, because the recap needs it.

Open before release: what is still open from the review of 27-Dec-2026 ([PLAN-0.7.2.md](docs/PLAN-0.7.2.md#review-on-fedora-27-dec-2026)).

### The phone, after its first test (26-Dec-2026)

Why and in which order: [docs/PLAN-0.7.2.md](docs/PLAN-0.7.2.md), "Phone: what comes next".

| Item | When |
| --- | --- |
| "Send to phone" also writes `.m3u` playlists for Samsung Music, after a test on the owner's phone | 0.7.2 |
| A short Help page for Syncthing, the advanced way | 0.7.2 |
| Send straight to a phone on a USB cable and remember what was sent, without Syncthing | 0.7.3 |

### The rest

| Area | Item | Design | When |
| --- | --- | --- | --- |
| Library | "Identify" for files and downloads (AcoustID, opt-in) | 1, 2 | after 0.8.0 |
| Settings | Settings-only and library-only reset as one guided flow (Wipe everything exists) | - | later |
| Server | Subsonic server (opt-in, LAN only, no accounts) | 3 | 0.8.0 |
| Interface | Icon packs over semantic icon names; looks with per-effect switches and player styles | 13, 15 | 0.8.x |
| Interface | Press feedback, staggered row entry (`StaggerStep`), interruptible transitions, a small completion pulse on undo; shared cover transition (possible since the full-screen player of 0.7.2, still hidden) | [UX-REVIEW.md](docs/UX-REVIEW.md) | later |
| Interface | True two-layer filter crossfade, only if the present pulse feels wrong | - | later |
| Interface | Follow the system's reduced-motion setting on Linux | - | later |
| Packaging | Flatpak / Flathub (libvlc and ffmpeg built in the manifest); Scoop, Copr, Chocolatey | 12f, [PUBLISHING.md](docs/PUBLISHING.md) | 0.8.0+ |
| Signing | SignPath: put off by the owner on 23-Dec-2026 | 4b, 12b | when the project has independent reviews |
| Library | Phone library sync, batch export and archiving | [PAIRING.md](docs/PAIRING.md) | later |
| Files | **Files Browser v2**, in-place tag editing: retained write-ahead backup, atomic replace with FAT/exFAT fallback and free-space check; removable media known by volume serial and relative path (never write to another device that reuses a drive letter); warning for read-only media and cloud placeholder files; writes through `TagWritePolicy` with journal entries and "revert last tag edit" | - | later |
| Languages | Community translations: a file format translators can use, a platform. Georgian first | - | later |
| Listen | Song recognition "what is playing around me" | [research 15](docs/RESEARCH.md#15-song-recognition-17-dec-2026) | later |
| Listen | Several audio outputs: different music per device first, then the same music with a delay per device | [research 18](docs/RESEARCH.md#18-several-audio-outputs-at-once-17-dec-2026) | later |
| Listen | Voice search: offline, push-to-talk, Whisper.net | [research 17](docs/RESEARCH.md#17-voice-search-and-accessibility-17-dec-2026) | later |
| Sources | Discord Rich Presence, portable mode | 4 | not planned now |
| Platform | macOS build | - | decided against |

**Worked-out designs (25-Dec-2026):** 14 features, among them the five hidden ones and the song history, with order and limits in [docs/NEXT-FEATURES.md](docs/NEXT-FEATURES.md), and one record each in [docs/guides/](docs/guides/README.md). All are built since 26-Dec-2026 (above).
More ideas without a date: the parking lot in [docs/PROJECT.md](docs/PROJECT.md).

## Never tried or measured

- Playing a song on ARM64 (the packages start and every screen opens); the gamepad on a real controller (GameSir Tegenaria Lite).
- A Release-build baseline on an old, slow laptop: cold start, idle memory, scrolling 5,000 songs.
- Which local containers the bundled playback engine opens (webm, matroska): decide and write it down.

---

## Conventions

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
