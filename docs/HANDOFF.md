# Handoff (23-Dec-2026)

Read this, then `docs/PROJECT.md` (block "Update, 21-Dec-2026"), then `ROADMAP.md`. Branch `dev/v0.7.0` (target 2-3 Jan 2027).
Shortened at the end of 22-Dec-2026: finished work is in `CHANGELOG.md`, the details of each step in the git history of this file.

## Start here

**State.** 0.7.0 is feature-complete and in **feature freeze** (owner, 22-Dec-2026): only fixes, texts and docs. New ideas go to `ROADMAP.md` for 0.7.1 or later.
There is no 0.6.7. Schema 13 is in: no more database changes in 0.7.0. Debug and Release build with 0 warnings, 2514 tests pass (23-Dec-2026, Fedora).

**Done 23-Dec-2026** (details in `CHANGELOG.md`):
- Stop button for a running playlist download. Tried with the fake downloader; owner: try it once with a real playlist.
- Shown to everyone: lyrics, plugin store, all audio features, track editor, command palette with online search. Tried on a copy of the real library with `--dev --release-view`
  (shows what users see). Not judged by ear: equalizer, mono, ReplayGain, level loud tracks, output device.
  Still hidden in 0.7.0: cover editor, splitting long mixes, cutting non-music parts, "Finish setting up" card, access levels for paired devices.
- Radio directory with the stations of every radio plugin; .pls and .m3u stations play.
- Settings > Integrations: buttons on the right, "More" menu, cards of equal size, Russian texts, websites of a store plugin shown before Install.
- Website with its design system (`docs/DESIGN-SYSTEM.md`), store guide (`docs/PUBLISHING.md`).
- Winter (asked for by the owner): snow on the website's front page from 1 December to 31 January (`docs/DESIGN-SYSTEM.md` 6b), four CC0 winter wallpapers and the scene "Snowy night".
  Seen in headless Firefox from 320 to 5120 px and in the app on Windows. Not checked: Chrome, Safari, real phones (also how smooth the snow is), Linux.
- Website, second part: search engine data, `sitemap.xml`, link preview picture, clearer downloads with "Check your download", palette demo, lyrics, questions, "Take part" (`docs/DESIGN-SYSTEM.md` 6c).

**Next, in this order:**
1. Owner: the boxes still open in `docs/HOME-TESTS.md` (support bundle, laptop battery, audio by ear; upgrade and wipe were confirmed 23-Dec-2026).
2. Fedora: Claude's part of [FEDORA-CHECKLIST-0.7.0.md](FEDORA-CHECKLIST-0.7.0.md) was run on 23-Dec-2026; results and bugs are in [FEDORA-BUGS.md](FEDORA-BUGS.md) (items 9 to 25 and the table
   "Tested on Fedora"). All bugs of the app in that list are fixed (open by choice: the pairing clock in item 19; 5 and 6 are not ours). FLAC and "Save as image" were also checked on Windows. Left: section B (owner).
   Test machines for Linux: Ubuntu (GNOME) and Arch (KDE) in Hyper-V on the owner's PC, `nw-ubuntu` and `nw-arch`, login in `%LOCALAPPDATA%\NullWaveVM\login.txt`; start them only when needed.
3. The release banner (the README screenshots are new since 23-Dec-2026); publish the website after the release (below).
4. Release rehearsal: done again 23-Dec-2026 after the last fixes (run 51395035237 from `613ecf9`, all green, nothing published). Windows x64: hashes match and the portable build walked
   through every screen without a warning. Linux: see FEDORA-BUGS. Not started by anyone: the ARM64 packages.
   Only docs changed since then; after any change of code, build and start the packages once more.
5. Release, 02-Jan-2027 (version, CHANGELOG date and `docs/RELEASE-NOTES-0.7.0.md` are ready; change the date in CHANGELOG if the day moves): banner, PR to `main` ("Rebase and merge"), tag `v0.7.0` on `main`.
   The tag builds a draft and then waits: GitHub asks the owner to approve (Actions > the run > Review deployments, within 30 days). Look at the draft first. Approve publishes it and starts the WinGet workflow; Reject leaves the draft.
   The approval comes from the environment `release` (Settings > Environments, reviewer ZenQuantDev, only `v*` tags). `verify` stops the run if the reviewer is missing.
   A failed smoke walk now stops the release too (since 23-Dec-2026; it was only a warning before). If the runner was at fault, run the job again.

**0.7.1 (branch `dev/v0.7.1`, target about 18-Jan-2027; owner, 23-Dec-2026).** State 24-Dec-2026, commits only on the owner's PC until the owner says push:
- Shown to everyone since 24-Dec-2026: cover editor, splitting long mixes, cutting non-music parts, "Finish setting up". Tried in the app by Claude, **not yet by the owner**; to hide one again, put `DevMode.ShowV07Features` back.
- New: convert songs and covers, genre and year from the song's own file, copied links offered by a button, "Other model" box, hints on empty pages (details in `CHANGELOG.md`).
- Plugin store takes every plugin kind except `Download` and `Search`. 19 plugins are signed and ready in `artifacts/store/`, the list in `artifacts/NullWave-plugins` (branch `feat/bundled-plugins`; neither is in git, only on this PC).
  Publish them **together with 0.7.1, not before**: steps in `artifacts/store/PUBLISH.md`. A rebase changes the commit id in the list: run `make-list.mjs` and `Sign-StoreList.ps1` again, never pack again.
- Pairing: steps 1, 2, 4 (remote) and 5a (send a list) built, still hidden behind `--dev` ([PAIRING.md](PAIRING.md)). Left before showing it: two real machines, Tailscale, Linux; then remove the switch in `DevicesViewModel` (`ShowAccess`, `ShowLinks`). Not started: step 3 (find devices) and 5b to 9.
- **Owner's list of 24-Dec-2026** ([OWNER-LIST-24-DEC.md](OWNER-LIST-24-DEC.md)): website scenes, dragging, sidebar order, settings, plugin page, API keys, local AI, fingerprints, artist photos, offline test. Built and tested by Claude, **not yet by the owner**.
  - Fingerprints: `SongIdentifier.AppKey` is empty, so "Identify by sound" is hidden. The owner registers NullWave at acoustid.org/new-application (free) and the key goes there. Never tried with the real service.
  - Plugins leave the package with one switch: `BundlePlugins` in `NullWave.csproj` to `false`, **after** the signed list is published (`artifacts/store/PUBLISH.md`, step 6). New users then get the "Choose your plugins" window.
- Better tags: genres from MusicBrainz as suggestions wait for the owner's numbers (Settings > Maintenance > Library health > Check).
Fixes for 0.7.0 go to `dev/v0.7.0` first and are then taken over into `dev/v0.7.1`.
`main` allows no merge commits: use "Rebase and merge" for 0.7.0, then move the new branch: `git rebase --onto origin/main dev/v0.7.0 dev/v0.7.1`. The owner approves the release by hand.

**Waiting for the owner:**
- Website (rebuilt 23-Dec-2026 with the design system: light, dark and true black, Plugins and Legal pages, CC0 pictures): `pwsh site/build.ps1 -Out site-out`, look at it,
  best also on the S25. The changed legal texts (`PRIVACY.md`, `DISCLAIMER.md`, `SECURITY.md`, `site/legal.body.html`) need the owner's eye. **After** the 0.7.0 release: Settings > Pages > GitHub Actions, run the Website workflow on `main`
  with "publish". It refuses while the newest release is older than the source.
  Then: put the address into the repository's "Website" field, give `sitemap.xml` to Google Search Console and Bing Webmaster Tools, share a link once to see the preview,
  and add the `winget` command to the download page when the WinGet PR is merged.
- Plugin list: `serial` decided 23-Dec-2026 (yes, starts at 1). SomaFM and laut.fm 1.0.0 packed (`artifacts/store/`), and the first list with
  `INDEX-FORMAT.md`, `validate.mjs` and `README.md` changed in `artifacts/NullWave-plugins` (a clone; `artifacts/` is not in git, so it exists only on this PC). Do not pack again: the hashes are in the list.
  **Signed by the owner on 23-Dec-2026** and **published the same day**: releases `somafm-1.0.0` and `lautfm-1.0.0`, list merged with PR 4 in NullWave-plugins,
  strict check on `main` green. Both were installed in the app from the real addresses (Windows). Left: step 6, building the website with the list.
  The website's Plugins page has "Install in NullWave" buttons as soon as the list is signed (FUTURE-DESIGN 20g). Tried with links given to a test build, not with a click in a browser.
  Tried 23-Dec-2026 with a throwaway key: list, install, play (both plugins), update, uninstall, old list and swapped package refused. Not tried: Linux.
  Added later that day: `allowedDomains` in both entries (the websites a plugin contacts, shown before Install). The zips did not change.
- **Other stores** (Scoop, Copr, Chocolatey, AUR, Flathub): rules and steps are in `docs/PUBLISHING.md`. For Flathub the owner writes the manifest and the pull request, not an AI session.
- WinGet PR https://github.com/microsoft/winget-pkgs/pull/513610: validation passed, waits for a moderator (still open 23-Dec-2026). After the merge: install line in README, then the
  `WINGET_TOKEN` secret (classic token, `public_repo`) so `winget.yml` can send later versions.
- Three playlists added 21-Dec 23:16-23:17 have to be added again.
- SignPath: put off by the owner on 23-Dec-2026 (it wants independent reviews of the project first). AUR (12d) needs an account and a makepkg test on Arch.
- Banner credit line; a pinned Discussions post; ZenQuantCode must accept the write invitations on both repos.

**Dependencies (checked 22-Dec-2026):** all current. Newer exist only for three packages of the .NET 11 generation (`System.Drawing.Common`,
`System.Security.Cryptography.ProtectedData`, `Microsoft.Extensions.TimeProvider.Testing`); they wait until NullWave moves from .NET 10.

## Already checked: do not do it again
- **Claude, 23-Dec-2026, Fedora 45 laptop:** tar.gz and AppImage, update from 0.6.6, radio, sound settings (measured, not heard), MPRIS, downloads, lyrics, palette, track editor, winter pictures, file rights.
  Pairing over Wi-Fi with the laptop as host and the PC as guest (same code on both, no firewall change needed). Details and what was not tried: [FEDORA-BUGS.md](FEDORA-BUGS.md).
- **Owner, 23-Dec-2026:** update from 0.6.5 to 0.6.6 in the app, equalizer, Wipe everything.
- **Claude, 23-Dec-2026, packages of the release rehearsal** (this PC and Windows Sandbox without .NET and VLC; `tools/sandbox/Test-Sandbox.ps1`): install 0.6.6 and update to 0.7.0 (songs, settings,
  language kept; backup made; schema 13), delta package gives the same 400 files as the full one, clean install, all 77 smoke steps, Framework installer fetches .NET, uninstall (app, shortcuts and
  link handler gone, music data stays), `nullwave://` link with the app closed and open, pairing PC and Sandbox (same code, Deny, used invite refused).
  Not tried: the download of the update from GitHub inside the app, the approve step, arm64, Linux, the Sandbox joining the PC.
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
- Settings > Integrations in true black, and the "Contacts" line and an outside author on a card in the running app (need the signed list or an outside plugin).
- Linux since 21-Dec: tray and its menu (GNOME shows no tray icons without an extension; starting NullWave again brings the window back), and everything new that day.
- The tray menu while Windows is in light mode; a real USB stick; a screen reader; Ollama in Docker; LM Studio.
- Updating: a beta offered to an installed copy; Portable.zip, AppImage, Flatpak and AUR copies naming their install source; Velopack with SignPath.
- Plugin store: `verify-index --download` with a real signed zip; SomaFM and laut.fm streams played in the app.
- WinGet: arm64, updating from an older version, `winget.yml` itself.
- On screen: the logo egg in December, the `Null` playlist cover, the pin-limit message, density modes in the dark theme.
- Known and left: after a language change with Settings open, "Check all dependencies" stays cut off until Settings is opened again; the colour names in Appearance too (right after a restart).

## Good to know when changing code
- **Tray:** since Avalonia 12 an icon must be in `TrayIcon.Icons` of the application (`TrayService`). `WindowsTrayMenu` takes the right click from Avalonia's message
  window (message `WM_USER + 1024`): **check it after each Avalonia update**; if it changed, Avalonia's own menu shows. Linux uses the same `TrayService.Entries`.
- **Closing:** `MainWindow.Closing.cs`, `DownloadQueueStore` (`download-queue.json`), `PlayerViewModel.PlaysFinishedDownloads`. A Windows shutdown does not ask.
  yt-dlp ends with the app through `ChildProcessJob` on Windows; Linux has no such safety net after a crash.
- **Library:** merges and removals go through one ordered queue (`MainViewModel.QueueLibraryChange`, `PlaylistService.ApplyLibraryChanges`); `LibraryService.SaveAll`
  saves a run in one transaction; `DatabaseService.CopyIfValid` is the one way to write a backup; `DownloadService.ActiveJobs` changes only under `_jobsLock`.
- **Schema 13:** `ContentHash`, `Fingerprint`, `AcoustId`, `MbRecordingId`, `TrackKey.For`. 0.7.0 neither fills nor reads them; 0.7.1 does. 0.6.6 opens such a library with a
  warning and refuses to restore a backup made from it. The marker for the backup before an upgrade includes the schema version.
- **Playback:** `--file-caching=200` keeps the end of songs (`AudioSettings.EngineArgs`; numbers in PLANS.md); `CheckCrossfadeLaterAsync` times gapless;
  `EdgeSilence` skips silence; pauses inside an album are kept (`PlaybackNavigator.PeekNext`); `PlayerViewModel.StopsAtEnd` is "Auto-play next".
- **AI:** `LocalAIService.ConfigureModels` and `PickInstalled` choose the model, `AiCandidates` the songs it sees; list and measurements in FUTURE-DESIGN 25e.
- **Weather:** `CitySearch` and `SettingsViewModel.Location.cs`; coordinates typed in earlier keep working; `WeatherService` keeps them with the cached weather.
- **One way to do it:** `DurationFormatter.Format` (song length), `LocalizationService.TrackCount` and `TrackWordConverter` ("N tracks"), `ImageLoad.Upright`,
  `PlaylistService.CreateFrom` (new playlist, one save), `ImportTally` (import messages), `FoldPanel` (folding), `RecycleBin` (`.trash` folder on drives that are not fixed).
- **Lyrics parser:** `plugins/NullWave.Plugins.Lrclib/LrcText.cs`, compiled into the app too.

## Plugin index repo `ZenQuantDev/NullWave-plugins`
- Public, SHA-256 object format (`actions/checkout` does not work; the workflows fetch by hand). `main` is protected: PR and the check `validate` required, owner bypass.
- CI `verify` runs `verify-index` from `ZenQuantDev/NullWave` at `dev/v0.7.0`: switch it to `main` after the release, then make it required.
- `plugins.json` has SomaFM and laut.fm 1.0.0 since 23-Dec-2026. Steps for the next plugin or version (owner only, the key stays on the owner's PC): `plugins/store/README.md`.

## WinGet and AUR
- Manifests and the Sandbox test command: `packaging/winget/README.md`; the x64 Sandbox test passed 21-Dec-2026. The `..\winget-pkgs\Tools` clone is kept for later tests.
- AUR draft: `packaging/aur/`, for 0.6.6. The package must write the `install-source` file; About can say "System package" only from 0.7.0.
