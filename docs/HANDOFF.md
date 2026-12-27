# Handoff (27-Dec-2026)

The one summary of the current state; other docs point here. Read this, then [PROJECT.md](PROJECT.md) (rules and decisions), then [ROADMAP.md](../ROADMAP.md) (all open work).
Branches: `dev/v0.7.0` (release 02-Jan-2027), `dev/v0.7.1` (about 18-Jan-2027) and `dev/v0.7.2` (new features). Finished work is in [CHANGELOG.md](../CHANGELOG.md).
The docs were cleaned up on 23-Dec-2026: older records, diaries and full specs of built features are in git at commit `d6c77f2` (`git show d6c77f2:docs/<file>`).

## Start here

**What goes where (owner, 25-Dec-2026):**

| Version | What | State |
|---|---|---|
| 0.7.0, branch `dev/v0.7.0` | nothing more | **closed**: no commits, on either session. Only the release is left (step 4 below) |
| 0.7.1, branch `dev/v0.7.1` | bug fixes and similar, and what is already built there | open for fixes. No new features |
| 0.7.2, branch `dev/v0.7.2` | new features: the 14 in [NEXT-FEATURES.md](NEXT-FEATURES.md), records in [guides/](guides/README.md) | all 14 are built (26-Dec-2026, Windows laptop; the wallpapers only as code), most hidden behind `--dev`. Also built: free sources instead of Last.fm, and playlists from Spotify's data file (hidden). Then seven audits: 27 bugs fixed, a faster start, sidebar, song list and import, one font. Then the fixes of the owner's hand tests and a second speed round (remove, undo and sort thousands of songs). 3448 tests pass on Windows and Fedora, Debug and Release build without warnings on Fedora (27-Dec-2026); not tried by hand on Fedora. **All committed and pushed** (26 and 27-Dec-2026). Then a review on Fedora and the old bugs, 3523 tests pass on Fedora, version set to 0.7.2 (27-Dec-2026). What to check: [TESTING.md](TESTING.md), part 9. State and what comes next: [PLAN-0.7.2.md](PLAN-0.7.2.md) |

**What a new session does next:** nothing by itself. Ask the owner. **Review findings of 27-Dec-2026:** fixed; what is still open, and what can be done next, is in [PLAN-0.7.2.md](PLAN-0.7.2.md#review-on-fedora-27-dec-2026). Waiting are the owner's look at 0.7.2 ([PLAN-0.7.2.md](PLAN-0.7.2.md), "Waits for the owner"), the release of 0.7.0 on 02-Jan-2027 (step 4) and what is listed under "Waiting for the owner".
**Known bugs:** the ones left open after 0.7.0 are fixed in 0.7.2 (27-Dec-2026), except a rare loud start of a crossfade on Linux that could not be reproduced. See [FEDORA-BUGS.md](FEDORA-BUGS.md).

**State.** 0.7.0 is feature-complete.
There is no 0.6.7. Schema 13 is in: no more database changes in 0.7.0. Debug and Release build with 0 warnings, 2619 tests pass (25-Dec-2026, Fedora).

**Code audit, 24-Dec-2026: finished.** The back end was read for bugs, then the fixes and the code around them twice more. The list, with what is left: [FEDORA-BUGS.md](FEDORA-BUGS.md), "Code audit of 24-Dec-2026".

| Part | State |
|---|---|
| First look, 35 bugs | fixed on Windows (`5844a49`, `826ceec`), read again on Fedora |
| Second and third look, 29 + 18 points | fixed on Fedora: library and data `664720f`, downloads and track editor `0f953a8`, playback `68bf42f` |
| Website, 8 small findings | the Windows session has merged the patch into its 0.7.1 work |
| Small points left open | listed in FEDORA-BUGS.md; fixed in 0.7.2 except one (27-Dec-2026). None stops the release |
| Windows, at `f498aa0` | tests, builds, "Wipe everything" and "Restart to update" are fine. One small gap found (FEDORA-BUGS, "Left open": a link that is still looked up); it only shows with `--dev`, and is fixed in 0.7.1 |
| Fourth look, 24-Dec-2026 evening | two small bugs fixed with tests on Fedora (shuffle, "Split into parts"), and two traps in the release plan (step 4 below) |
| Fifth look, 24-Dec-2026 night | the code behind the windows, read for the first time: four small bugs fixed (seek bar, "Add to playlist", one English text, a file name) |
| Sixth look, 24-Dec-2026 night | the settings pages and the view models: nine bugs fixed with tests. The worst: changing the language could switch automatic update checks off (0.6.6 has it too) |
| Packages of `f498aa0` on Linux x64 (Windows session, Ubuntu and Arch VMs) | AppImage, tar.gz, "Installed from", locked and reset keyring, no keyring at all, a SoundCloud set of 50, tray: all pass. Three small bugs found and fixed (FEDORA-BUGS, "Found in the VMs") |
| Packages of `3d82075` on Windows x64 | WinGet update from 0.6.6, installer, portable, installer without .NET: all pass in the Sandbox. **Found:** on a small screen the title bar was off the screen. Fixed afterwards (FEDORA-BUGS, "Found on Windows"), so look at it again with new packages |

Who does what: the Windows session has the website, the front end, `dev/v0.7.1` and all testing (owner, 24-Dec-2026: the PC is stronger, and it has the Sandbox and the VMs); the Fedora session has the back end and the docs of 0.7.0.

**Shown to everyone since 23-Dec-2026:** lyrics, plugin store, all audio features, track editor, command palette with online search. To see what users see: `--dev --release-view`.
**Still hidden in 0.7.0:** cover editor, splitting long mixes, cutting non-music parts, "Finish setting up" card, access levels for paired devices. 0.7.1 shows all but the last.

**The list below is for the release of 0.7.0.** What 0.7.1 has and needs comes after it.

**Next, in this order:**
1. Owner: the hand test on Fedora of 24-Dec-2026 passed (crossfade and equalizer, Stop during a playlist download, media keys, second start, saved keys, battery model, support bundle, gamepad). What is still unticked is in [HOME-TESTS.md](HOME-TESTS.md)
   and section B of [FEDORA-CHECKLIST-0.7.0.md](FEDORA-CHECKLIST-0.7.0.md); none of it stops the release.
2. Release banner: done (owner, 24-Dec-2026: the drawn flower). Picture `docs/screenshots/release-0.7.0.webp`, source `site/banners/release-0.7.0.html`. It is at the top of the release notes and shows once the tag `v0.7.0` exists.
3. Release rehearsal: **done.** The last build is run 51749572499 from `a5c3321` (25-Dec-2026), all green, nothing published. The app code of 0.7.0 has not changed since, so these packages stand for the release.
   - **Windows x64** (Windows Sandbox): no bug. Songs and a folder dragged from Explorer onto a page and onto the sidebar, messages for a song already in the library and for a missing file, biographies, 0.6.6 to 0.7.0 with 50 songs kept, 77 of 77 steps.
   - **Linux x64** (Fedora 45, portable and AppImage, invisible GNOME screen): no bug. Checksums, 77 of 77 steps each, a song and a folder dragged together onto a page and onto the sidebar, the same two messages, a 40 s MP3 shows its length and plays, biographies for "Crystal Castles official" and "Roxy Music".
   - **ARM64** (GitHub's machines): Windows and Linux portable, 77 of 77 steps, with an empty library, so no song was played.
   - Not tried with this build: Ubuntu and Arch, and updating from 0.6.6 on Linux (both passed with the build before, run 51633644011 from `abed1cc`); the built-in updater on Linux; sound by ear.
   CI of `9a63f18` failed once on Linux (24-Dec-2026) and passed when run again: `EmptiedKeyTests` could not start, "a different thread owns it". Not an app bug: between two UI tests the first thread that asks owns Avalonia's dispatcher, and late background work of an earlier test can be that thread (same error reproduced with a test thread; which test it was on CI is not known). The test setup (`BuildAvaloniaApp` in `SettingsViewBindingTests`) now asks first: much rarer, not impossible. If it comes back, run the job again.
4. Release, 02-Jan-2027 (version, CHANGELOG date and `docs/RELEASE-NOTES-0.7.0.md` are ready; change the date in CHANGELOG if the day moves): PR to `main`, then tag `v0.7.0` on `main`.
   **Do not count on the "Rebase and merge" button:** GitHub allows it for at most [100 commits](https://docs.github.com/en/repositories/creating-and-managing-repositories/repository-limits), and this branch has more than 130, one of them a merge commit, which `main` refuses.
   **And never open the PR from `dev/v0.7.0` itself:** GitHub deletes the branch of a merged PR by itself (it did so with `dev/v0.6.6`), and this one must stay (step 5).
   The way (owner's yes, 24-Dec-2026; ask once more before the last push to `main`; 0.6.6 with its 192 commits also reached `main` by a push):
   `git fetch origin main`, `git switch -c release/v0.7.0 dev/v0.7.0`, `git rebase origin/main`, push that branch, open the PR from it, wait until CI is green, then `git push origin release/v0.7.0:main`. GitHub then shows the PR as merged.
   The owner may push there (exception in the rules of `main`). Tried on 24-Dec-2026 in a throwaway copy, without pushing: 2 seconds, no conflict, 124 commits, the same files.
   The tag builds a draft and then waits: GitHub asks the owner to approve (Actions > the run > Review deployments, within 30 days). Look at the draft first. Approve publishes it and starts the WinGet workflow; Reject leaves the draft.
   The approval comes from the environment `release` (Settings > Environments, reviewer ZenQuantDev, only `v*` tags). `verify` stops the run if the reviewer is missing.
   A failed smoke walk stops the release too. If the runner was at fault, run the job again.
5. After the release: publish the website (below). **Keep the branch `dev/v0.7.0`:** the commits get new ids on `main`, and the older docs are in git only at `d6c77f2` on this branch.

**0.7.1 (branch `dev/v0.7.1`, target about 18-Jan-2027; owner, 23-Dec-2026):** main topic **pairing**, for own devices and friends: plan, steps and ideas in [PAIRING.md](PAIRING.md) (parts may ship in 0.7.2 or 0.7.3).
**Deadline (owner, 24-Dec-2026): most features are finished by 04-Jan-2027.** After that the owner has no time for big work, so everything that needs them (trying the app, choosing designs, sign-ups, texts) comes before that day.
**Open, owner decides in January:** does 0.7.1 wait for pairing, or does pairing move to 0.7.2 if it is not tested in time? Not decided on 24-Dec-2026, and the rule of 25-Dec-2026 (new features to 0.7.2) did not name pairing; ask again around 10-Jan-2027.
**New features go to 0.7.2** (owner, 25-Dec-2026; before that five of them were to be built hidden in the 0.7.1 branch): song history, sync, full-screen player, yearly recap, downloadable wallpapers, system notifications and eight more. Designs: [NEXT-FEATURES.md](NEXT-FEATURES.md); what was built: [guides/](guides/README.md); background: [FUTURE-DESIGN 27](FUTURE-DESIGN.md).
**New rule:** compact commits, at most 10-12 a day, urgent ones not counted ([PROJECT.md](PROJECT.md), "Standing rules").
State 25-Dec-2026, pushed, with the app code of 0.7.0 merged in (Debug and Release without warnings, 2727 tests pass on Windows and Fedora); the full list is in `ROADMAP.md`:
- Shown to everyone since 24-Dec-2026: cover editor, splitting long mixes, cutting non-music parts, "Finish setting up". Tried in the app by Claude, **not yet by the owner**; to hide one again, put `DevMode.ShowV07Features` back.
- New: convert songs and covers, genre and year from the song's own file, copied links offered by a button, "Other model" box, hints on empty pages (details in `CHANGELOG.md`).
- Plugin store takes every plugin kind except `Download` and `Search`. 19 plugins are signed and ready in `artifacts/store/`, the list in `artifacts/NullWave-plugins` (branch `feat/bundled-plugins`; neither is in git, only on this PC).
  **Take Deezer out of the list first** (dropped by the owner on 26-Dec-2026, 18 plugins stay). 0.7.2 changed two of them: MusicBrainz 1.2.0 and Last.fm 1.0.1 still have to be signed ([PLAN-0.7.2.md](PLAN-0.7.2.md), "Waits for the owner").
  Publish them **together with 0.7.1, not before**: steps in `artifacts/store/PUBLISH.md`. A rebase changes the commit id in the list: run `make-list.mjs` and `Sign-StoreList.ps1` again, never pack again.
- Pairing: steps 1, 2, 4 (remote) and 5a (send a list) built, still hidden behind `--dev` ([PAIRING.md](PAIRING.md)). Left before showing it: two real machines, Tailscale, Linux; then remove the switch in `DevicesViewModel` (`ShowAccess`, `ShowLinks`). Not started: step 3 (find devices) and 5b to 9.
- **Owner's list of 24-Dec-2026** ([OWNER-LIST-24-DEC.md](OWNER-LIST-24-DEC.md)): website scenes, dragging, sidebar order, settings, plugin page, API keys, local AI, fingerprints, artist photos, offline test. Built and tested by Claude, **not yet by the owner**.
  - Fingerprints: `SongIdentifier.AppKey` is empty, so "Identify by sound" is hidden. The owner registers NullWave at acoustid.org/new-application (free) and the key goes there. Never tried with the real service.
  - Plugins leave the package with one switch: `BundlePlugins` in `NullWave.csproj` to `false`, **after** the signed list is published (`artifacts/store/PUBLISH.md`, step 6). New users then get the "Choose your plugins" window.
- Better tags: genres from MusicBrainz as suggestions wait for the owner's numbers (Settings > Maintenance > Library health > Check).
`main` allows no merge commits. After the release (step 4) move the new branch: `git rebase --onto origin/main dev/v0.7.0 dev/v0.7.1`.
0.7.1 has 0.7.0 merged in since 24-Dec-2026, so this rebase asks about the same conflicts again. Note the old tip first: at the end `git diff <old tip>` must be empty.
The owner approves the release by hand.

**Owner answers of 24-Dec-2026** (sync, phone, download button, full-screen player, bugs before a release): [PROJECT.md](PROJECT.md), "Owner answers of 24-Dec-2026".

**Waiting for the owner:**
- **0.7.1 and the fixes of 0.7.2** (27-Dec-2026): some fixes made on `dev/v0.7.2` are for bugs that 0.7.1 has too ("Sweep orphaned files" and "Repair paths" with a partly read library, "feat." in tags: [PLAN-0.7.2.md](PLAN-0.7.2.md#audit-of-the-five-commits-26-dec-2026)). Should they be ported, or does 0.7.1 ship without them?
- **Release reminder:** a scheduled task ("NullWave 0.7.0 release day") writes to the owner on 02-Jan-2027 at 10:00 (UTC+4). The PC has to be on with Remote Control running. It only reads.
  Its text still names the "Rebase and merge" button: follow step 4 above instead.
- **0.7.2:** look at the finished features. What each one waits for: [PLAN-0.7.2.md](PLAN-0.7.2.md).
- **Copied links** (0.7.1): the Add box and Profile offer what you copied, and nothing is looked up before you press the button. `PRIVACY.md` says so. In 0.7.0 reading the clipboard does nothing.
- **Website:** `pwsh site/build.ps1 -Out site-out`, look at it, best also on the S25. The changed legal texts (`PRIVACY.md`, `DISCLAIMER.md`, `SECURITY.md`, `site/legal.body.html`) need the owner's eye.
  **After** the 0.7.0 release: Settings > Pages > GitHub Actions, run the Website workflow on `main` with "publish". It refuses while the newest release is older than the source.
  Then: put the address into the repository's "Website" field, give `sitemap.xml` to Google Search Console and Bing Webmaster Tools, share a link once to see the preview,
  and add the `winget` command to the download page when the WinGet PR is merged.
  Not checked: Chrome, Safari, real phones (also how smooth the snow is), a click on "Install in NullWave" in a browser.
- **Other stores** (Scoop, Copr, Chocolatey, AUR, Flathub): rules and steps are in [PUBLISHING.md](PUBLISHING.md). For Flathub the owner writes the manifest and the pull request, not an AI session. AUR needs an account; the corrected draft on `dev/v0.7.1` (`1abf11a`) was built and installed on Arch.
- WinGet PR https://github.com/microsoft/winget-pkgs/pull/513610: validation passed, waits for a moderator (still open 23-Dec-2026). After the merge: install line in README, then the
  `WINGET_TOKEN` secret (classic token, `public_repo`) so `winget.yml` can send later versions.
- Three playlists added 21-Dec 23:16-23:17 have to be added again.
- SignPath: put off by the owner on 23-Dec-2026 (it wants independent reviews of the project first).
- Banner credit line; a pinned Discussions post; ZenQuantCode must accept the write invitations on both repos.

**Test machines for Linux:** the Fedora laptop ([LINUX.md](LINUX.md)); Ubuntu (GNOME) and Arch (KDE) in Hyper-V on the owner's PC, `nw-ubuntu` and `nw-arch`, login in `%LOCALAPPDATA%\NullWaveVM\login.txt`; start them only when needed.

**Dependencies (checked 22-Dec-2026):** all current. Newer exist only for three packages of the .NET 11 generation (`System.Drawing.Common`,
`System.Security.Cryptography.ProtectedData`, `Microsoft.Extensions.TimeProvider.Testing`); they wait until NullWave moves from .NET 10.

## Already checked: do not do it again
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
- CI `verify` runs `verify-index` from `ZenQuantDev/NullWave` at `dev/v0.7.0`: switch it to `main` after the release, then make it required.
- `plugins.json` has SomaFM and laut.fm 1.0.0 since 23-Dec-2026, signed by the owner (`serial` 1). Do not pack them again: the hashes are in the list. The clone with the zips is in
  `artifacts/` on the owner's PC, not in git. Steps for the next plugin or version (owner only, the key stays on the owner's PC): `plugins/store/README.md`.

## WinGet and AUR
- Manifests and the Sandbox test command: `packaging/winget/README.md`; the x64 Sandbox test passed 21-Dec-2026. The `..\winget-pkgs\Tools` clone is kept for later tests.
- AUR draft: `packaging/aur/`, for 0.6.6. The package must write the `install-source` file; About can say "System package" only from 0.7.0.
