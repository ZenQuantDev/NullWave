# Handoff (02-Jan-2027)

The one summary of the current state; other docs point here. Read this, then [PROJECT.md](PROJECT.md) (rules and decisions), then [ROADMAP.md](../ROADMAP.md) (all open work).
Finished work is in [CHANGELOG.md](../CHANGELOG.md).
The docs were cleaned up on 23-Dec-2026: older records, diaries and full specs of built features are in git at commit `d6c77f2` (`git show d6c77f2:docs/<file>`).

## Progress at a glance (02-Jan-2027)

**Done**

| What | Where |
|---|---|
| 0.7.0 is released, with the website | `main` |
| 0.7.1 "The Great Wave": finished, in pull request 37, on top of `main`, with its banner | `release/v0.7.1` |
| 0.7.2 "Impression, Sunrise": prepared on top of 0.7.1, with its banner, the Spotify link fix and the date 31-Jan-2027. Its pull request is opened only after 0.7.1 is public | `release/v0.7.2` |
| No more stalls during several downloads; adding, removing and undoing many songs is much faster; two security gaps closed | 0.7.1, 0.7.2 and 0.7.3 |
| A Spotify link finds the song and not a long mix | 0.7.1 (pull request 37), 0.7.2 (`release/v0.7.2`) and 0.7.3 |
| Small fixes of part 3 of [PLAN-0.7.3.md](PLAN-0.7.3.md): download button on links, lyrics as `.lrc`, `.m3u`, readable messages, help for the phone and more | 0.7.3 |
| The bugs from the owner's tests (3.13, 3.15 to 3.19) and choice boxes in the old language (3.20) | 0.7.3 |
| **Clean-up and speed (02-Jan-2027):** Settings no longer stay in memory, no more freeze of 3 s in Integrations, less work while playing in the background, unused code and styles removed (3.21 to 3.24) | 0.7.3 |
| Settings (02-Jan-2027): Appearance in a clearer order, a page "Taskbar and desktop", one kind of row for its settings (3.25). A new NullWave starts with the accent Christmas Rose | 0.7.3 |
| The same code written twice is there once (points 1, 2 and 4 to 7 of [CODE-STRUCTURE.md](CODE-STRUCTURE.md)) | 0.7.3 |
| One-click release: merge, then one approval | on `main` (pull request 36) |
| Every push is tested on Windows, Ubuntu, Fedora and Arch | GitHub |
| New website with seasons and scenes is public | `main` (pull request 38) |
| Banners for 0.7.1, 0.7.2 and 0.7.3 "The Starry Night" | `docs/screenshots/` |
| 17 plugin packages made, list signed | on the owner's PC, `artifacts/`, and in the owner's backup (02-Jan-2027) |

**Only `dev/v0.7.3` is worked on** (owner, 01-Jan-2027: no going back to the older branches). 0.7.1 and 0.7.2 get only their release steps.

**Answered by the owner (02-Jan-2027)**
- The player in the taskbar is for having a small player always on the screen. Compact mode, moving it, TranslucentTB beside it, the wave, and the ideas from the pictures of FluentFlyout were added to the wish.
- A Microsoft Store version without downloads is fine. The owner only makes the account and reserves the name, nothing else for now (does not like the selfie and the ID).
- The AcoustID application key is in the code.
- Taskbar player, after trying it: no problems found, but it needs animations, more settings, and the wave in place of the thin line. All built the same day. Not shown to everyone in 0.7.3. Then: "Start working on all of those ideas": volume on the line, buttons only under the mouse, sung line, choice of screen, and the first desktop widget, a card with the song ([third round](PLAN-TASKBAR-PLAYER-3.md)).

**Open questions**
1. Plays from the phone: yes to the [design](PLAN-PHONE-PLAYS.md), and its three questions?
2. Settings: move online lookups and scrobbling to Integrations, the switch for experimental features to Smart features, and remove the card "Sharing and devices", which has only text? (B3 to B5 in [UX-REVIEW](UX-REVIEW.md#settings-and-the-new-parts-02-jan-2027))
3. The owner thinks about: a search in the settings, ready looks for the taskbar player, star and next song in the full-screen player.
4. The folder `NullWave-0.7.0.1` has 5 files that were never committed: look at them before it is deleted.

**Started, not finished**

| What | What is missing |
|---|---|
| Website looks broken after an update, if the browser kept the old style file | repaired on `dev/v0.7.3` and in pull request 37; goes online with 0.7.1 |
| Plugins leave NullWave (0.7.3) | 0.7.1 released, then the list published, then `BundlePlugins` to `false` |
| Plays from the phone (3.11) | the [design](PLAN-PHONE-PLAYS.md) is written (02-Jan-2027); the owner's yes |
| **Player in the Windows taskbar** ([guide 20](guides/20-taskbar-player.md)) | three rounds, the small window at a song change (5.9) and the card on the desktop (5.11) are built; stays hidden in 0.7.3 (owner, 02-Jan-2027). The owner tried the second and third round: four faults, repaired the same day; another try is open |
| "Identify by sound" | the application key is in and the service accepts it; a first real try with the owner's own user key |
| Full-screen player, recap, Spotify import, "A month ago" | the owner tries them, then they are shown to everyone |
| Same code in the song rows (point 8 of CODE-STRUCTURE) | measure scrolling before and after |
| Plugins can suggest songs, but the app never asks them (3.14) | the owner wants it kept and improved (02-Jan-2027); a design |
| WinGet, [pull request 513610](https://github.com/microsoft/winget-pkgs/pull/513610) | Microsoft; then the README line and `WINGET_TOKEN` |
| Fedora and Arch checks | make them blocking after several green runs |

**Next, by date**

| When | Owner | Claude |
|---|---|---|
| now | done: `artifacts/` and the key are copied (02-Jan-2027) | works on `dev/v0.7.3` only |
| before 10-Jan | tests 1 to 7 of [HOME-TESTS.md](HOME-TESTS.md) (folder `Desktop\NullWave-tests`) | asks first if they show a serious bug |
| 18-Jan | "Rebase and merge" pull request 37, approve, publish the plugin list | gives the commands, then takes the plugins out of 0.7.3 |
| before 31-Jan | tests of 0.7.2 ([HOME-TESTS.md](HOME-TESTS.md), part 2) | after 0.7.1 is public: puts `release/v0.7.2` on top of `main` and opens its pull request |
| before 12-Feb | tries the hidden features, `.m3u` in Samsung Music, the logo in the Fedora dock | shows the features, raises the version to 0.7.3, `release/v0.7.3` |
| now | tries the taskbar player ([HOME-TESTS.md](HOME-TESTS.md), part 4) | the other ideas and widgets, when the owner has chosen ([list](PLAN-TASKBAR-PLAYER-2.md)) |

## Start here

**Only `dev/v0.7.3` is worked on.** It has all code of 0.7.1 and 0.7.2; its version number still says 0.7.2. The list of what can go in: [PLAN-0.7.3.md](PLAN-0.7.3.md). The owner starts each topic; a new session asks first.

| Version | Branch for its release | Finished work branch (no commits) | Release |
|---|---|---|---|
| 0.7.0 "Christmas Rose" | `main` | `dev/v0.7.0` (kept: the older documents are in git only there, at `d6c77f2`) | 01-Jan-2027, done |
| 0.7.1 "The Great Wave" | `release/v0.7.1`, pull request 37 | `dev/v0.7.1` | 18-Jan-2027 |
| 0.7.2 "Impression, Sunrise" | `release/v0.7.2`, no pull request before 0.7.1 is public | `dev/v0.7.2` | 31-Jan-2027 |
| 0.7.3 "The Starry Night" | not made yet | `dev/v0.7.3` | 12-Feb-2027 |

- **The order stays 0.7.1, 0.7.2, 0.7.3:** the updater only offers higher numbers.
- **How a release works:** [PLAN-RELEASE.md](PLAN-RELEASE.md). The owner merges ("Rebase and merge"), GitHub builds a hidden draft, the owner approves, then release, tag and website go public. Nothing else may be merged onto `main` between the merge and the approval.
- **Traps:** a pull request never comes from a `dev/` branch (GitHub deletes the branch of a merged one); at most 100 commits and no merge commits; CodeQL has to be green too. If CI on a release branch fails with "a different thread owns it" (`EmptiedKeyTests`, seen once), run the job again; on `dev/v0.7.3` all tests share one app since 02-Jan-2027, which should end it.
- **What the owner tests now, and how:** [HOME-TESTS.md](HOME-TESTS.md).

**Plugins**
- NullWave still comes with its plugins in 0.7.1 and 0.7.2. **They leave in 0.7.3** (owner, 01-Jan-2027). Order: 0.7.1 is public, the owner publishes the signed list, then `BundlePlugins` in `NullWave.csproj` becomes `false`. New users then get the "Choose your plugins" window.
- 17 packages (without Deezer) are in `artifacts/store/`, the list with 19 entries, signed with the real key on 01-Jan-2027, is in `artifacts/NullWave-plugins`. Both are **only on the owner's PC, not in git**. Never pack again: that changes the hashes.
- Not before 0.7.1 is on `main`: the checker of 0.7.0 knows only radio plugins, and the website would not build with this list. Steps 3 to 6: [plugins/store/README.md](../plugins/store/README.md).
- MusicBrainz is in the list twice: 1.0.0 for 0.7.1, and 1.2.0, which needs plugin API 1.4 (from 0.7.2). Each NullWave takes the newest one it can run.
- Tried without the built-in plugins: all tests pass, and each of the 16 packages starts in its own process (about 1 s, about 10 MB; it ends after 3 minutes without work).

**Hidden, only with `--dev`** (to see what users see: `--dev --release-view`)
- Full-screen player, recap, Spotify import and "A month ago" are shown to everyone in 0.7.3, after the owner has tried them.
- Library sync and pairing with access levels stay hidden: never tried on two real devices ([PAIRING.md](PAIRING.md)).
- The player in the taskbar, the small window when the song changes and the card on the desktop: stay hidden in 0.7.3.

**"Identify by sound"** is visible since the application key is in `SongIdentifier.AppKey` (02-Jan-2027; it is public by design). Each user needs an own, free user key. A real song was never looked up.

**Website:** <https://zenquantdev.github.io/NullWave/>. A change goes onto `main` by pull request, then Actions > Website > Run workflow with "publish". It refuses while the newest release is older than the source. Keep the Google tag in `site/template.html`.

**Known in 0.7.1 and 0.7.2, fixed only in 0.7.3** (owner, 02-Jan-2027: the older branches are not touched): covers and remixes of Spotify links; lyrics up to 3 s late and jumps beside the chosen place in MP3 files; the details panel opens with every new song; messages in the old language after a switch. 0.7.2 also: "Sooner" and "Later" are invisible, although its changelog names them.

**Tested by the owner on 02-Jan-2027, all fine:** 0.7.1: playlist download, queue, convert, undo. 0.7.2: clear song history, settings file, playlist folder in the sidebar.

**Keep an eye on** `SettingsViewBindingTests.A_painting_ends_the_slideshow...`: it failed once on 0.7.1 and the error was not written down. Save the output if it happens again.
**Known bug:** a rare loud start of a crossfade on Linux that could not be reproduced ([FEDORA-BUGS.md](FEDORA-BUGS.md)).

**Waiting for the owner:**
- The tests in [HOME-TESTS.md](HOME-TESTS.md). After 04-Jan-2027 the owner has little time (owner, 24-Dec-2026), so the ones for 0.7.1 come first.
- The four open Dependabot pull requests (27, 28, 30, 35): never merge them; Claude makes the change by hand if wanted. 27 and 28 belong to .NET 11 and wait.
- Website: read the legal pages (`PRIVACY.md`, `DISCLAIMER.md`, `SECURITY.md`, `site/legal.body.html`); Bing Webmaster Tools.
- WinGet, <https://github.com/microsoft/winget-pkgs/pull/513610>: sent for 0.6.6, schema 1.28.0 since 01-Jan-2027, waits for Microsoft. After the merge: the install line in README and on the download page, then the `WINGET_TOKEN` secret (classic token, `public_repo`), so that `winget.yml` sends later versions.
- Other stores (Scoop, Copr, Chocolatey, AUR, Flathub): [PUBLISHING.md](PUBLISHING.md). For Flathub the owner writes the manifest and the pull request, not an AI session.
- Three playlists added on 21-Dec-2026, 23:16 to 23:17, have to be added again. Banner credit line; a pinned Discussions post; ZenQuantCode must accept the write invitations on both repos.
- SignPath: put off by the owner on 23-Dec-2026 (it wants independent reviews of the project first).

**When everything is released:** clean up old branches and folders, and ask before deleting on GitHub. Keep `dev/v0.7.0`.

**Test machines for Linux:** the Fedora laptop ([LINUX.md](LINUX.md)); Ubuntu (GNOME) and Arch (KDE) in Hyper-V on the owner's PC, `nw-ubuntu` and `nw-arch`, login in `%LOCALAPPDATA%\NullWaveVM\login.txt`; start them only when needed. The i3 laptop is no test machine for now.

Older state (audits of 24-Dec-2026, the work on 0.7.1 and 0.7.2 day by day): `git show de58067:docs/HANDOFF.md`.

## Already checked: do not do it again
- **Claude, 01-Jan-2027, Windows, `release/v0.7.2` (`37e9ed6`):** Debug and Release without warnings, 3,542 tests. Packages for Windows and Linux, x64 and ARM64, built on GitHub and started there. In Windows Sandbox, from 0.7.1 and from 0.7.0, with the installer and with the update package: 5 songs, a playlist, its order and the settings stay. The package is 17 MB larger than 0.7.1 on purpose (precompiled, starts faster).
  Not tried: the update button itself, which needs the public release; Linux by hand.
- **Claude, 01-Jan-2027, Windows, `release/v0.7.1`:** 0.7.0 to 0.7.1 the same way, all 163 settings stay. `dev/v0.7.3`: 3,612 tests.
- **Claude, 02-Jan-2027, Windows, `dev/v0.7.3`:** Debug and Release without warnings, also for Linux and Windows ARM64; 3,710 tests, run twice. Memory, freezes and processor time were measured in the running app before and after: all settings pages (8 rounds), 60 song changes with lyrics and covers, language and theme 10 times each, profile and full-screen player. Not measured: the track editor and other dialogs, right-click menus, the taskbar program over many hours. The taskbar player, three rounds ([second](PLAN-TASKBAR-PLAYER-2.md#results-02-jan-2027), [third with the card](PLAN-TASKBAR-PLAYER-3.md#results-02-jan-2027)): reviewed and fixed, tried in Windows Sandbox with the real NullWave, and the small program alone on the owner's laptop beside TranslucentTB ([results](PLAN-TASKBAR-PLAYER.md#results)).
- **Claude, 02-Jan-2027, settings (3.25):** Debug and Release without warnings, also for Linux and Windows ARM64; 3,719 tests. Looked at: Appearance (light, dark, English, Russian), "Taskbar and desktop", step 2 of the welcome window. Not tried: keyboard only, a screen reader, Linux by hand.
- **Claude, 01-Jan-2027, website:** all pictures load, front page looked at live in winter; spring, autumn, 390 px and the plugins page before publishing (Firefox).
- **Claude, 24-Dec-2026, Fedora, with all fixes of the audit:** Debug and Release without warnings, 2574 tests, smoke walk 77 steps with 0 failures (its pictures were not looked through).
  Volume, mute and pause during a crossfade, measured on a silent sound device after the second look.
- **Claude, 24-Dec-2026, Windows, `f498aa0`:** Debug and Release without warnings, 2574 tests; "Wipe everything" in Windows Sandbox while a song played: the copy in Documents has the library, the settings
  and the preferences, and NullWave starts as new. GitHub CI is green on Windows and Linux.
  Updating in the Sandbox with test builds that take updates from a local folder: "Restart to update" also while a download runs (all three answers), a test version offered and taken back. About names a Portable.zip copy correctly.
  WinGet in the Sandbox, 0.6.6 to 0.7.0: works, the data stays. With local manifests and the packages of 23-Dec-2026, like the Portable.zip check.
- **Claude, 23-Dec-2026, Fedora 45 laptop:** tar.gz and AppImage, update from 0.6.6, radio, sound settings (measured, not heard), MPRIS, downloads, lyrics, palette, track editor, winter pictures, file rights;
  the plugin store from its real address (install, play, remove SomaFM and laut.fm).
  Pairing over Wi-Fi with the laptop as host and the PC as guest (same code on both, no firewall change needed). Details and what was not tried: [FEDORA-BUGS.md](FEDORA-BUGS.md).
- **Owner, 23-Dec-2026:** update from 0.6.5 to 0.6.6 in the app, equalizer, Wipe everything.
- **Claude, 23-Dec-2026, packages of the release rehearsal** (this PC and Windows Sandbox without .NET and VLC; `tools/sandbox/Test-Sandbox.ps1`): install 0.6.6 and update to 0.7.0 (songs, settings,
  language kept; backup made; schema 13), delta package gives the same 400 files as the full one, clean install, all 77 smoke steps, Framework installer fetches .NET, uninstall (app, shortcuts and
  link handler gone, music data stays), `nullwave://` link with the app closed and open, pairing PC and Sandbox (same code, Deny, used invite refused).
  Not tried: the download of the update from GitHub inside the app, the approve step, arm64, the Sandbox joining the PC.
- **Owner, 22-Dec-2026, real library:** schema 13 with its backup, songs to the last second, gapless, network drive, menu bar, close question and continuing downloads,
  failed downloads list, tray and its menu, Send to phone on the S25, duplicates by sound, artist folders, Albums and Artists, save queue, lyrics from the file,
  AI models, `ai:` search, mood mix, city search, setup again, test versions switch, cover editor, keep awake, Import M3U and YouTube messages, Download on Add,
  Auto-play next, undo of removed songs, audiobook import, Russian.
- **Code read by two sessions, 22-Dec-2026:** nearly everything in Services, ViewModels, Helpers, windows, dialogs, controls, bundled plugins and tools.
  Not read: some window layouts. Read again only what changes from here.
- **Test run that aborted now and then, with a crash report on the desktop:** fixed 23-Dec-2026. The timer in `LibraryService.OnLibraryChanged` ran while the headless tests swapped the app. It now stops when there is no app, and
  tests no longer install the crash handler (`App.RegisterAntiCrashSystem`), checked with a test that crashed on purpose. A report on the desktop now always comes from the real app: take it seriously.
- **False alarms:** the support bundle does redact private data (`SettingsViewModel.BuildDiagnosticsText`); a playlist that "closed halfway" was only waiting for the close question.
- **Reviewed and left as is:** commands without a button in `LibraryViewModel` (FocusSearch, SortByLastPlayed, FilterBySource) and `FileBrowserViewModel` (ShowThisPc);
  no connect-time guard in `UrlGuard` (reason in the file); `LoudnessScanner` measures files without a result again on each scan (`shortcut:` comment in the code).

## Not checked by anyone yet
- Settings > Integrations in true black, and an outside author on a card in the running app (needs an outside plugin).
- Linux: the tray and its menu (GNOME shows no tray icons without an extension; starting NullWave again brings the window back); the dock icon of the 0.7.0 AppImage, by eye.
- Owner, 24-Dec-2026: there is no ARM64 machine and no SignPath licence. ARM64 was started on GitHub's machines only: playing a song, the installer and the AppImage are not tried. SignPath stays untested. A USB stick is there for the test below.
- The tray menu while Windows is in light mode; a real USB stick; a screen reader; Ollama in Docker; LM Studio.
- Updating: the check against GitHub itself; AppImage, Flatpak and AUR copies naming their install source; Velopack with SignPath.
- Plugin store: an update from the real list (there is no newer version yet).
- WinGet: arm64, the real WinGet source (after the PR is merged), `winget.yml` itself.
- On screen: the logo egg in December, the `Null` playlist cover, the pin-limit message, density modes in the dark theme.
- Known and left: after a language change with Settings open, "Check all dependencies" stays cut off until Settings is opened again; the colour names in Appearance too (right after a restart).

## Good to know when changing code
- **Tray:** since Avalonia 12 an icon must be in `TrayIcon.Icons` of the application (`TrayService`). `WindowsTrayMenu` takes the right click from Avalonia's message
  window (message `WM_USER + 1024`): **check it after each Avalonia update**; if it changed, Avalonia's own menu shows. Linux uses the same `TrayService.Entries`.
- **Closing:** `MainWindow.Closing.cs`, `DownloadQueueStore` (`download-queue.json`), `PlayerViewModel.PlaysFinishedDownloads`. A Windows shutdown does not ask.
  yt-dlp ends with the app through `ChildProcessJob` on Windows; Linux has no such safety net after a crash.
- **Library:** merges and removals go through one ordered queue (`MainViewModel.QueueLibraryChange`, `PlaylistService.ApplyLibraryChanges`); `LibraryService.SaveAll`
  saves a run in one transaction; `DatabaseService.CopyIfValid` is the one way to write a backup; `DownloadService.ActiveJobs` changes only under `_jobsLock`.
- **Schema 13:** `ContentHash`, `Fingerprint`, `AcoustId`, `MbRecordingId`, `TrackKey.For`. 0.7.0 and 0.7.1 neither fill nor read them; 0.7.2 fills `ContentHash` ([guide 15](guides/15-song-keys.md)). 0.6.6 opens such a library with a
  warning and refuses to restore a backup made from it. The marker for the backup before an upgrade includes the schema version.
- **Playback:** `--file-caching=200` keeps the end of songs (`AudioSettings.EngineArgs`; numbers in PLANS.md); `CheckCrossfadeLaterAsync` times gapless;
  `EdgeSilence` skips silence; pauses inside an album are kept (`PlaybackNavigator.PeekNext`); `PlayerViewModel.StopsAtEnd` is "Auto-play next".
- **AI:** `LocalAIService.ConfigureModels` and `PickInstalled` choose the model, `AiCandidates` the songs it sees; list and measurements in FUTURE-DESIGN 25e.
- **Weather:** `CitySearch` and `SettingsViewModel.Location.cs`; coordinates typed in earlier keep working; `WeatherService` keeps them with the cached weather.
- **One way to do it:** `DurationFormatter.Format` (song length), `LocalizationService.TrackCount` and `TrackWordConverter` ("N tracks"), `ImageLoad.Upright`,
  `PlaylistService.CreateFrom` (new playlist, one save), `ImportTally` (import messages), `FoldPanel` (folding), `RecycleBin` (`.trash` folder on drives that are not fixed).
- **Speed (0.7.2):** `KeptList`/`KeptRow` (rows of long lists are used again; styles in a row use the class `selected`, not `ListBoxItem:selected`), `KeptPages` (pages stay in the window: call `Show`, do not set `Content`),
  `SidebarRows.Sync` (changes only the rows that differ; never clear and refill), `RefreshPace` (many library changes in a row). Numbers: [PLAN-0.7.2.md](PLAN-0.7.2.md#speed-26-dec-2026).
- **Font:** no file names a font; the default is the packed Inter (`OneFontTests`).
- **Lyrics parser:** `plugins/NullWave.Plugins.Lrclib/LrcText.cs`, compiled into the app too.

## Plugin index repo `ZenQuantDev/NullWave-plugins`
- Public, SHA-256 object format (`actions/checkout` does not work; the workflows fetch by hand). `main` is protected: PR and the check `validate` required, owner bypass.
- CI `verify` runs `verify-index` from `ZenQuantDev/NullWave` at `dev/v0.7.0`. The switch to `main` is made in the clone in `artifacts/NullWave-plugins` and goes online with the new list; then make it required.
- The public `plugins.json` has SomaFM and laut.fm 1.0.0 since 23-Dec-2026, signed by the owner (`serial` 1); the new one is `serial` 2. Do not pack them again: the hashes are in the list. The clone with the zips is in
  `artifacts/` on the owner's PC, not in git. Steps for the next plugin or version (owner only, the key stays on the owner's PC): `plugins/store/README.md`.

## WinGet and AUR
- Manifests and the Sandbox test command: `packaging/winget/README.md`; the x64 Sandbox test passed 21-Dec-2026. The `..\winget-pkgs\Tools` clone is kept for later tests.
- AUR draft: `packaging/aur/`, for 0.6.6. The package must write the `install-source` file; About can say "System package" only from 0.7.0.
