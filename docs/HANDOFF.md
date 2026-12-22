# Handoff (22-Dec-2026)

Read this, then `docs/PROJECT.md` top block, then `ROADMAP.md`. Branch `dev/v0.7.0` (target 2-3 Jan 2027).

## Start here (22-Dec-2026, end of the day)

**State.** 0.7.0 is feature-complete and in **feature freeze** (owner, 22-Dec-2026): only fixes, texts, docs, and what the owner's hand checks turn up.
New ideas go to `ROADMAP.md` for 0.7.1 or later. There is no 0.6.7. Schema 13 is in: no more database changes in 0.7.0. The library is backed up by itself
before the first start (`backups/before-<version>-schema13-...db`).

Everything is committed and pushed. Debug and Release build with 0 warnings, 2446 tests pass, CI is green.

**Done on 22-Dec-2026:** the code review of nearly everything and its fixes; closing with unfinished downloads and continuing them; failed downloads list; tray icon
with a native Windows menu; Send to phone; duplicates by sound; artist folders; Import M3U; newer AI models with one list; the setup window; complete Russian;
sidebar sections that fold with an animation; city search for the weather. User-visible list: `CHANGELOG.md`.

**The owner checked on the real library and confirmed:** library and playlists complete after the update to schema 13, songs play to the end, the Alt menu bar,
downloads go on in the background, Russian texts so far, the tray icon and its menu during a download, the city search with a mood mix.

**What is left is mostly by hand. Next, in this order:**
1. Owner: the other open boxes in `docs/HOME-TESTS.md` (tick the ones confirmed above). Fix what fails.
2. Owner: try what is hidden (`--dev`): lyrics, command palette, audio, plugins, plugin store card, cover editor, silence skipping, the "Finish setting up" card.
   Then decide what everyone gets (`DevMode.ShowV07Features`).
3. Owner: read the rest of the Russian texts; look at the Smart features page (FUTURE-DESIGN 25) and the setup window (26).
4. Fedora: pull, build, the Linux boxes in `docs/HOME-TESTS.md`, and 5, 6 and 7 in `docs/FEDORA-BUGS.md`.
5. Release: CHANGELOG date, version number, banner, PR to `main`, tag `v0.7.0`, title `NullWave v0.7.0 - "Christmas Rose"`.

**Waiting for the owner:**
- **Clipboard question.** Reading the clipboard has not worked since Avalonia 12 (`ClipboardHelper.GetTextAsync` looks for methods that no longer exist). The fix is
  one line (`await clipboard.TryGetTextAsync()`), but it was **not** made: opening the Add box would then look up a copied link online without a click, and
  opening Profile would load a copied profile code by itself. `PRIVACY.md` says nothing about it. Proposal: 0.7.1, with a small "Add this link?" message first.
- Website: `pwsh site/build.ps1 -Out site-out`, look at it, merge to `main`, Settings > Pages > GitHub Actions, run the Website workflow with "publish".
- Plugin list: look at the store card, decide on `serial` (FUTURE-DESIGN 20g), sign and publish the list (`plugins/store/README.md`).
- Close Dependabot PRs #19, #20, #21 (their updates are in `7c55733`).
- WinGet PR https://github.com/microsoft/winget-pkgs/pull/513610: validation passed, waits for a moderator. After the merge: install line in README, `WINGET_TOKEN` secret.
- Three playlists added 21-Dec 23:16-23:17 have to be added again.
- Run the library health button on the real library for the tag numbers (decides the rest of FUTURE-DESIGN 19).
- More under "Open questions for the owner" below.

## Already checked: do not do it again
- **Code read by two sessions, 22-Dec-2026:** nearly everything in Services, ViewModels, Helpers, windows, dialogs, controls, bundled plugins and `tools/BadgeIssuer`
  (lists in the two review sections below). The charts, scene drawing, `tools/logo`, `tools/NullWave.DevMcp` and
  `FakePluginHost` were read last. Not read: some window layouts. Problems found were fixed; the user-visible ones are in `CHANGELOG.md`. Read again only what changes from here.
- **Seen in the running app, 22-Dec-2026:** Russian dates, the slideshow Stop button, a playlist download stopped with "Stop and close" that went on after the restart,
  Import M3U, gapless, saving a queue, sorting Albums and Artists, the Smart features page. Details in the sections below.
- **False alarms:** the support bundle does redact private data (`SettingsViewModel.BuildDiagnosticsText`); a playlist that "closed halfway" was only waiting for the close question.
- **Reviewed and left as is:** commands without a button in `LibraryViewModel` (FocusSearch, SortByLastPlayed, FilterBySource) and `FileBrowserViewModel` (ShowThisPc);
  no connect-time guard in `UrlGuard` (reason in the file); `LoudnessScanner` measures files without a result again on each scan (`shortcut:` comment in the code).
- **Not checked by anyone yet:** the tray and its menu on Linux, the tray menu while Windows is in light mode, a real USB stick or network drive, a real phone, a screen reader, Linux since 21-Dec.

**Owner's first test, 22-Dec-2026 evening (real dev library):** library and playlists complete, song ends, menu bar, continuing downloads and Russian are fine.
Found and fixed: the tray icon never appeared (since Avalonia 12 an icon must be in `TrayIcon.Icons` of the application; `TrayService`), so a hidden NullWave could not be
reached or closed; a song that arrived while finishing in the background was started (`PlayerViewModel.PlaysFinishedDownloads`); a fresh download could be locked for a moment.
Sidebar sections and folders fold with an animation (`FoldPanel`). Tray checked in a scratch copy on Windows: icon, click, menu, Quit. Not checked: the tray on Linux
(GNOME shows no tray icons without an extension; starting NullWave again brings the window back).
The owner confirmed the tray and these fixes. Then, at the owner's request:
- The tray menu is a native Windows menu (`WindowsTrayMenu`: takes the right click from Avalonia's message window, message `WM_USER + 1024`; check it after each Avalonia update,
  Avalonia's own menu shows if it changed). A WinUI menu would need the Windows App SDK, so it was not used. Linux uses the same entries (`TrayService.Entries`) in the system's menu.
- The weather location is found by city name (`CitySearch`, `SettingsViewModel.Location.cs`, Open-Meteo geocoding). Coordinates typed in earlier keep working. Seen in English and Russian.
- The owner tried both that evening (menu during a playlist download, city and mood mix): they work.
- More AI models: skipped by the owner for 0.7.0 (idea in `ROADMAP.md`).

Everything below is detail and history.

## Code review of the leftovers, 22-Dec-2026
- Read: services in Audio, Plugins, Radio, P2P, Security, SmartSorting and System; the settings, profile and dialog view models; the main window, sidebar, setup and track editor windows; the Ollama and weather plugins. User-visible fixes are in `CHANGELOG.md`.
- `RecycleBin`: a drive that is not a fixed one (USB stick, network) uses the hidden `.trash` folder beside the song. A wipe keeps `downloads` while songs are still in it.
- `WeatherService` keeps the coordinates with the cached weather. `DurationFormatter.Format` is the one way to show a song length.
- Second round the same day: merges and removals go through one ordered queue (`MainViewModel.QueueLibraryChange`, `PlaylistService.ApplyLibraryChanges`), so each playlist is saved once and a merge cannot run after its removal; an import reads a file's tags once (`LocalTagCache.Details`). `ThumbnailEncoder` uses `ImageLoad.Upright` (white behind see-through covers, camera rotation kept); `LyricsView` lets go of its window. `ToastService` locks its list of shown messages. Settings nothing read were removed (`MoodRefreshInterval`, `AIConfidenceThreshold`, `EnableSoundCloud`, `ComposeMode`).
- Third round: "Auto-play next" works (`PlayerViewModel.StopsAtEnd`; off = stop after the song, except repeat-one, songs queued by hand and audiobook chapters), `RadioStationCatalog` compares whole site names, `KeyCapsView` shows + and / keys.
- Tests: `RadioStationCatalogTests`, `PlayerShuffleTests`, `LeftoverAuditTests`, new cases in `ToastServiceTests` and `SecureDeleteServiceTests`. Debug and Release 0 warnings, 2442 tests pass at the end of the day.
- Not checked: the changes in the running app, a real USB stick or network drive, Ollama in Docker, Linux.

## Code review of the remaining parts, 22-Dec-2026
- Read in full: Services/Database, Library, Download, FileSystem, Metadata, Integration; ViewModels/Tools, Library, Playlists and most of Shell and Playback (`SavedSearches`, `PlayerViewModel.Commands` and `.Listening` were read later that day). User-visible fixes are in `CHANGELOG.md`.
- `DownloadService.ActiveJobs` is changed only under `_jobsLock`; `DownloadManagerViewModel` moves changes to the UI thread.
- `TrackNormalizer.NormalizeForCompare` remembers up to 50,000 results: 200 imports into 10,000 songs took 1862 ms, now 529 ms.
- `LibraryService.SaveAll` saves a maintenance run in one transaction; `DatabaseService.CopyIfValid` is the one way to write a backup.
- Tests: `LibrarySearchTests`, and new cases in `DownloadServiceTests`, `DatabaseSafetyTests`, `FileBrowserTests`, `AutoFetchMetadataTests`. Debug and Release 0 warnings, 2415 tests pass.
- Not checked: the changes in the running app, a USB drive on Fedora, relinking by hand.

## Step 13, Import M3U, ends of songs, 22-Dec-2026
- Schema 13: `ContentHash` (indexed), `Fingerprint`, `AcoustId`, `MbRecordingId` on `Track` and `TrackRecord`, and `TrackKey.For`. Nothing fills or reads them before 0.7.2. sqlite-net's `CreateTable` adds the columns and the index, so the step only raises the version. 0.6.6 still opens such a library, with a warning; it refuses to restore a backup made from it.
- The backup before an upgrade looked only at the app version, which is still 0.6.6 here, so step 13 would have run without one. The marker now includes the schema version.
- The menu bar was 0 pixels high since it was added (`MenuBarView` had no theme; `StyleKeyOverride` fixes it, `MenuBarViewTests`). Seen in the dev app, English and light: Alt shows it, the File menu opens, Import M3U in it opens the import window.
- Import M3U: `MainViewModel.ImportM3uCommand`, used by the File menu, the sidebar "+" menu and the Playlists page.
- Old bug, also in 0.6.6: DirectSound threw away about the last second of local songs. `--file-caching=200` lowers that to 0.25-0.29 s (`AudioSettings.EngineArgs`, `EndLossSeconds`; numbers in PLANS.md, audio system).
- Old bug: gapless never triggered, because the position updates are too far apart. `CheckCrossfadeLaterAsync` sets a timer for the exact moment.
- Pauses inside an album are now kept in library playback too (`PlaybackNavigator.PeekNext`).
- Russian: `TrackWordConverter` (forms of "трек"), `Toast_Title_*`, `Sort_Custom`. The Russian sidebar row of a playlist shows only the count.
- Review of all uncommitted changes, 22-Dec-2026: M3U import uses `PlaylistService.CreateFrom` (one save); "N tracks" texts come from `LocalizationService.TrackCount`; a skipped crossfade puts the drawn shuffle song back (`CheckCrossfade`, `PlayerShuffleTests`).
- `SourcePassportTests` failed now and then: the test deleted a song while `Add` was still reading its cover. It now waits (`DeleteWhenFree`), 0 failures in 40 runs. The app was not wrong.
- Seen in the dev app at volume 0: import from the "+" menu, message counts, gapless between songs and inside an album. Not checked: listening to it, slow or network drives, Linux.

## AI models and AI search, 22-Dec-2026
- New model list and measurements: FUTURE-DESIGN 25e. Defaults: `qwen3.5:4b`, on battery `qwen3.5:2b`.
- `AiCandidates` chooses the songs the AI sees (mood mix and `ai:` search). `SuggestTagsForRequestAsync` turns an `ai:` request into tags first. Keyword ranking no longer pads with songs that do not match.
- Seen in the app: `ai: rainy evening drive` with gemma3:4b on 40 songs without tags gave 5 fitting songs. Not checked: mood mix in the app, a large library, a PC without a graphics card.

## Smart features page and setup extras, 22-Dec-2026
- AI: `LocalAIService.ConfigureModels` (picked model, or the battery model on battery with switching on); `PickInstalled` is the one rule for a missing model, used by the service and the page. `AIModelCatalog.FitOn` rates a model for this PC. `Preferences.PerformanceModel` is gone; old settings files still load.
- Setup: `SettingsViewModel.SetupList.cs` with `SetupListCard`, `AppPreview`, `AccentNameConverter` (saved accent names stay English).
- Seen on screen: the page in English dark and Russian light, AI off, picking a model; preview in both themes; the card with no songs, gone after adding songs. Not checked: a model download, LM Studio, a PC with a battery, the tools and AI lines of the card, Linux.

## Albums/Artists, save queue, lyrics from the file, 22-Dec-2026 evening
- Albums and Artists: sort menu, spacing, empty page, language change. Sidebar: Files, Favorites, Recently added and sources have a selected row.
- Save queue as playlist: queue header button, right-click, Ctrl+S (`KeyAction.QueueSave`), `PlaylistService.CreateFrom`.
- Lyrics from the song file: `Services/Metadata/FileLyrics.cs`; the LRC parser moved to `plugins/NullWave.Plugins.Lrclib/LrcText.cs`, which the app compiles too (the plugin API did not change). Setting `PreferFileLyrics`. Lyrics stay behind `ShowV07Features`.
- Seen on screen with 9 test songs, light theme, English: sorting, sidebar row, saving a queue and opening it, timed and plain lyrics, "no lyrics" text. Not checked: dark theme, maximized, Linux, real songs with lyrics.

## Keep the PC awake while playing, 22-Dec-2026
- `Services/System/KeepAwake.cs`, `Preferences.KeepAwakeWhilePlaying` (off), switch in Settings > Audio, wired in `MainViewModel`. Windows: `SetThreadExecutionState`; Linux: `org.freedesktop.ScreenSaver.Inhibit`, ended by closing the D-Bus connection.
- Checked: the switch on screen (English, light), Windows accepts and releases the request. Not checked: a PC that really stays awake, Linux.
- The lost 22-Dec lines in `ROADMAP.md` and `docs/PROJECT.md` are back.

## Import summary and skipping silence, 22-Dec-2026
- `Services/Library/ImportTally.cs`: one message for plugin links, M3U files and YouTube lists. M3U and YouTube used English-only texts before.
- `Services/Audio/EdgeSilence.cs`, used in `PlayerViewModel.CheckCrossfade`; `CrossfadeToAsync` takes a start position.
- Seen in the dev app (English, light): M3U import with one missing song, the copy button, a 2 s crossfade that skipped 5.9 s and 3.9 s of silence. Not checked: listening to it, gapless, a real plugin link or YouTube list, Russian, Linux.
- `EdgeSilenceTests` uses `FfmpegTheory` from `FfmpegFactAttribute.cs` (changed with the lyrics work): commit that first.

## Test versions switch and three small fixes, 22-Dec-2026 (pushed)
- Settings > Updates > "Also offer test versions" (FUTURE-DESIGN 23): `Preferences.IncludePreReleases`, empty follows the installed build as before. `UpdateService` makes a new Velopack manager when the choice changes. Hidden for Flatpak and distro packages.
- The scheduled update check also remembers its time in copies without the updater; "Daily" asked at every start there.
- A downloaded song's details are saved before its cover is fetched, so closing NullWave meanwhile does not lose them.
- The failed downloads title follows a language change.
- Seen on screen in English and Russian (22-Dec, 950x680, light). Known: after a language change with Settings open, "Check all dependencies" stays cut off until Settings is opened again.
- Not checked: a real beta offered to an installed copy (needs a published beta).

## Pushed on `dev/v0.7.0`
- `7c55733` dependency bump (Avalonia 12.2.2 and others), v0.7.0 plan, `CLAUDE.md`.
- `b7ba45c` pull request template and contribution guide.
- `7927d17` `verify-index` command in `tools/NullWave.StoreSign` (checks a plugin list and its signatures without the private key) and `StoreVerifyTests`.

CI was green after these pushes.

## Pushed 21-Dec-2026 (1fa275d, 8dc091f, 236fa96, 093c6fd)
- `plugins/store/NullWave.Store.SomaFm/`: first store plugin (SomaFM channels, keyless, `allowedDomains` somafm.com).
- `plugins/store/NullWave.Store.LautFm/`: second store plugin (laut.fm search and top stations, keyless, api.laut.fm).
- `plugins/store/Pack-StorePlugin.ps1`: builds a store plugin and writes `<id>-<version>.zip` plus its SHA-256 (needs `pwsh`).
- `plugins/store/README.md`: the plugins, the owner's release steps, the tests.
- Tests: `tests/NullWave.Tests/SomaFmStorePluginTests.cs`, `LautFmStorePluginTests.cs`, `StoreChainTests.cs` (pack, sign with a throwaway key, verify, install, update, downgrade and tamper refused).
- `tests/NullWave.Tests/NullWave.Tests.csproj`, `NullWave.slnx`: the two plugin projects.
- `docs/PROJECT.md`: "First store plugin" note.
- `docs/FUTURE-DESIGN.md`: section 9 moved into order and extended; sections 10-11 (Sonara, Sonora analysis); sections 12-16 (designs: install source, SignPath pipeline, WinGet, AUR, nightly, Flatpak, icon packs, settings file, Sonara ideas developed, other recommendations).
- `ROADMAP.md`: new "Never started" rows for those designs. `docs/PROJECT.md`: notes and Flatpak line. `docs/CODE-SIGNING-POLICY.md`: points to 12b.
- This file, and the "Start here" line in `CLAUDE.md`.

All pushed; `origin/dev/v0.7.0` was at 093c6fd at the start of this session.

## Committed and pushed 21-Dec-2026: install source detection (FUTURE-DESIGN 12a)
- `f2a7bda` "feat(updates): detect how the app was installed and update only where that belongs". CI green (secret-scan, Ubuntu, Windows).
- Still to check by hand: the Russian About row and the update card; a real installed copy, Portable.zip and AppImage; real Flatpak and AUR installs (the AUR package must write the `install-source` file).

## Committed and pushed 21-Dec-2026: saved language lost on restart (b02dde5; docs b35aa12)
- Cause: onboarding opens on every start until completed; its constructor set the language from the OS, replacing a language saved in Settings. Not the dev launcher.
- Fix: `Models/Settings/Preferences.cs` (`Language` defaults to ""), `ViewModels/Settings/SettingsViewModel.cs` (`HasChosenLanguage`), `Views/Windows/OnboardingWindow.axaml.cs` (OS language only when none was chosen). Test: `SettingsViewBindingTests.Onboarding_keeps_a_language_the_user_already_picked` (failed before, passes now).
- Checks: Debug and Release 0 warnings, tests 2165/2165. On screen: Russian kept after exit and relaunch; Settings > Appearance > Density in Russian at 950x680 and maximized 1920x1009, labels fit.
- Fixed in the next commit: the clipped Russian labels (Settings nav "Разработчикам", theme-mode titles and the profile-frame warning now wrap) and the sidebar-width text (180 / 240 / 300 px, English and Russian).

## Committed and pushed 21-Dec-2026: Christmas Rose spec (b35aa12), CI green

## Committed 21-Dec-2026: `2ef3585` "fix(ui): Russian labels that were cut off and the sidebar width text"
- Settings nav "Разработчикам"; theme-mode titles and the profile-frame warning wrap (Grid, not a horizontal StackPanel); sidebar-width text 180 / 240 / 300 px. Checked in Russian at 950x680 and maximized.

## Committed 22-Dec-2026: Christmas Rose theme (FUTURE-DESIGN 18); owner checks still open
- Code: `Services/System/ThemeService.cs` (edition palettes, `SurfacePaletteFor`, `ApplySurfacePalette`, `OxeyeDaisyAccent`, preset, logo egg state), `Services/System/AccentPalette.cs` (optional page, `DefaultPage`), `Helpers/Theming/ChristmasLogoEgg.cs`, `Helpers/Imaging/LogoPalette.cs`, `Services/System/WallpaperScenes.cs` + `Views/Controls/SceneView.axaml` (Frost), `Views/Settings/AppearanceTab.axaml` (signature card, preset card), `Views/Controls/SidebarView.axaml(.cs)` (logo tap), `ViewModels/Settings/SettingsViewModel.Updates.cs` (14 taps keep the daisy), English and Russian strings.
- Tests: `ChristmasRoseTests`, `ChristmasRoseApplyTests`; `WallpaperAppearanceTests` preset count 4 to 5.
- Checked on screen (dev app, seeded tracks): Library, Albums, Artists, Radio, Files, a playlist, Profile, Settings > Appearance; Dark, Light, TrueBlack; 1280x780 and maximized; English and Russian. The Russian signature text was shortened to fit on one line.
- Also checked later: a track context menu, the Add to playlist dialog (dark) and Audiobooks (empty). Not checked: Now Playing and the player with a track playing (seeded tracks have no audio); an OS light/dark flip in System mode; the logo egg on screen (the dev tool cannot click the logo; logic covered by tests); light theme dialogs and menus.
- Found, not fixed (older): the sort dropdown label in the track list ("Date added") does not follow a live language switch.

## Committed 22-Dec-2026: sidebar sections, pin limit, hidden badges, tag coverage
- **Specs written 22-Dec-2026 (no code):** FUTURE-DESIGN 19 better metadata, 20 plugin store and index, 21 website v1, 22 fingerprint schema. Each ends with questions for the owner. Findings: embedded genre and year are read and thrown away on import; the app never fetches the plugin index (and `PRIVACY.md` has no address for it); the schema bump (13) should carry the fingerprint columns and `Year` in one step at the end of 0.7.0. Nothing was built from them yet.
- Sidebar (FUTURE-DESIGN 6): pin limit 6 (`NavigationViewModel.MaxPins`, toast `Toast_PinLimit`; users with more keep theirs); `Helpers/SidebarSections.cs`; Settings > Appearance > Sidebar sections (up/down, show switch, Reset sidebar); Filters and Sources fold from their headers (`SidebarCollapsedSections`). Tests `SidebarSectionsTests`, two in `PinnedSearchTests`. Checked on screen: reorder, order kept after restart, fold header labels. Not checked: hiding a section, Reset, the pin-limit toast, maximized, Russian, dark theme. Not built: drag or keyboard reorder of sections, fold memory for Folders and Playlists.
- Hidden badges and eggs (FUTURE-DESIGN 8): `BadgeKind.Hidden`, `Preferences.HiddenBadges`, `Helpers/Badges/HiddenBadges.cs`; Christmas logo unlocks "Christmas Rose", first play between 00:00 and 00:59 unlocks "Night Owl" (no moon on the logo yet). Konami (seek bar spells NULL) and the `Null` playlist cover are built too (FUTURE-DESIGN 8, tests `EasterEggTests`); Konami checked on screen, the cover and the reduced-motion toast not. Tests `HiddenBadgeTests`. Not checked on screen (a real December click or midnight play).
- **Tag coverage (FUTURE-DESIGN 19b):** Settings > Maintenance > the library health button also shows how many songs have tags and albums. Not checked on screen. Run it on the real library, then decide the rest of section 19.

## Night work, 22-Dec-2026: done, committed and pushed
All seven are built with tests. Details and what was not checked: FUTURE-DESIGN 8, 20g and 21h.
1. **Plugin store card** (FUTURE-DESIGN 20), behind `DevMode.ShowV07Features`: client for the signed list, browse, install, update, hints off by default. The app reads an optional `serial` number and refuses an older list than it has seen; lists without one still work. The index repository is not changed.
2. **Labels that keep the old language** after a live switch (sort dropdown, update options).
3. **Sidebar sections by keyboard** (Alt+Up / Alt+Down in Settings > Appearance).
4. **"Run setup again"** in Settings > Help.
5. **Translation coverage table** in the README, kept true by a test; "What NullWave is not"; outdated 0.6.6 text in the README.
6. **Website v1** (FUTURE-DESIGN 21): `site/` and a build script; the workflow only builds a preview, publishing stays a manual step for the owner.
7. **Moon on the logo** for the Night Owl egg; the flower card in the command palette.

Also fixed: change notes in About were cut at the line end; the guide still offered macOS builds.

**For the owner:** look at the store card (dev mode), the site preview and the two new eggs; decide on `serial`; publish the site.

Not done, and why:
- More metadata work: the owner wants the tag numbers from the real library first.
- Release banners (made by hand), SignPath, AUR, `WINGET_TOKEN`, winget-pkgs review: need the owner.
- Showing lyrics, palette, audio and plugins to everyone: only after the owner has tested them.
- `ILibraryStore`, `IMusicSearchProvider`, unverified plugin agreement: no written spec yet (the rule is spec first).
- Tray, close dialog, download queue, phone export: built by another session, see below.

## Downloads, phone export, tray, duplicates by sound, 22-Dec-2026 (pushed)
- `57e2065` downloads: `DownloadQueueStore` writes `download-queue.json` in the data folder (waiting songs, their playlists, up to 500 failures) and the app continues them at start. Closing asks (`MainWindow.Closing.cs`, `DownloadsRunningDialog`): keep open, stop and close, or finish in the background. A Windows log-off or shutdown does not ask; a paused queue is not asked about. Tray icon: `CloseToTray`, off by default. A second launch shows the open window (`SingleInstancePipe`). yt-dlp ends with the app through a Windows job (`ChildProcessJob`); Linux has no such safety net after a crash.
- `de06431` File > Send to phone: `ExportService.Phone.cs`, one folder per artist, default `Music\NullWave for phone`; `.nullwave-export.json` in that folder remembers what was copied.
- `ca96335` Settings > Maintenance > Find duplicates by sound: `SoundMatcher.cs` (Chromaprint through FFmpeg, offline, nothing stored). Groups start as "leave alone".
- `2b53b87` Christmas Rose offered in onboarding; one update text instead of two.
- These are visible to everyone (not behind `ShowV07Features`). No new network addresses.
- Checked: Debug and Release 0 warnings, 2232/2232 tests, and live in a scratch folder with a fake yt-dlp: continue after restart, all three close answers, hide to tray, forced kill, phone export, sound check.
- Not checked: the tray icon's look and menu; the close dialog and the Maintenance row after their last layout change; text colours in the download list; a real yt-dlp download; the real library; Linux; a real phone. Boxes are in `docs/HOME-TESTS.md`.
- Artist folders for the library's own `downloads` folder followed the same day (`9823271`).
- Phone copy: 22-Dec-2026 all 576 files (575 songs and one playlist) were copied to the S25 (`Music/NullWave for phone`) by script and match in size; playing them there was not checked.

## Review of everything since v0.6.6, 22-Dec-2026
- `THIRD-PARTY-NOTICES.md`: 14 Avalonia links pointed to a commit that does not exist; SystemEvents and MicroCom.Runtime were behind; the Linux SkiaSharp and HarfBuzzSharp packages were missing. `DocsTruthTests` now compares the notices with the restored packages.
- An unknown accent name fell back to Christmas Rose (without its surfaces) instead of the default Oxeye Daisy.
- 0.7.x now has its codename in About; the About heading no longer names Oxeye Daisy.
- laut.fm plugin: top stations could take longer than the 8 s after which NullWave stops a plugin; it now returns what it has after 4 s. Its cache is safe for parallel calls. laut.fm and SomaFM no longer throw on answers of the wrong shape.
- Removed colours and a style for sliders; the app has no slider control.
- Checked: smoke run over every page, 77 steps, no failures. Not checked by eye: About, Settings > Appearance.

## Review fixes, 22-Dec-2026
- Library: removing a track marked the duplicate index as current even when it was stale or never built, so a song could be added twice. It is now rebuilt on the next check.
- Shuffle (library and playlists) stopped when it drew a track that had been deleted; it now draws again.
- Generating a mood mix deleted any playlist whose name starts with "Mood:", also the user's own. Now only the generator's names (`IsGeneratedMoodMix`).
- A playlist import could stay "already importing" when the Mix dialog failed; a download that failed with an exception stayed "Downloading...".
- Pin limit toast says how many pins to remove; the tag count runs where tags are edited and counts a repeated tag once.
- `winget.yml` uses wingetcreate 1.28.1.0 with a checked SHA-256 instead of the newest build.
- New tests cover each of these except the two shuffle and import paths in the view models (playlist shuffle, Mix dialog) and the download row.

## Committed and pushed 21-Dec-2026: density modes (FUTURE-DESIGN 17, 17i)
- `567f91d` "feat(ui): density modes reach every window through shared size keys". CI green (secret-scan, Ubuntu, Windows).
- `Services/System/ThemeService.cs`: `DensityLevel`, `DensityOf`, `DensityTable` (36 keys, incl. `RowTextSpacing`: the two text lines set the row height) and `DensityFontTable` (row fonts, follow Font size, floor 11 px); `ApplyDensity` writes all keys in one batch; `ApplyFontScale` re-applies row fonts.
- `Themes/Shapes.axaml`: Comfortable defaults for every key (row margin 8,4, player bar 92). `Themes/ControlStyles.axaml`: 23 fixed values now keys (buttons, chips, inputs, combo items, menus, tabs, icon and play buttons, banner, separator, panel header, danger card).
- Views: all 12 Settings tabs (`PagePadding`), Settings header now `DynamicResource`, What's New, 16 dialogs (`DialogPadding` / `DialogPaddingTight`), album and artist cards (`CollectionCardSize` / `CollectionCardWidth`), sidebar icons (`NavIconSize`); inline `Padding="16,8"` removed from dialog buttons so the style applies.
- Labels (English and Russian): section "Density", "Cozy" shown as "Relaxed" (stored value `Cozy` kept), new card and switch descriptions.
- Tests: `DensityTests` (level mapping, every key per level, ordering, 4/2 px grid, row fonts ≥ 11, Shapes defaults = Comfortable, no `StaticResource` for density keys).
- Checks: Debug and Release builds 0 warnings, tests 2164/2164.
- On screen (dev app, 1280x780, light theme, English), measured with control bounds: track-row pitch 33 / 39 / 52 / 72 (spec 32 / 40 / 52 / 72), sidebar pitch 36 / 40 / 52 / 64 (spec the same); Settings at super-compact and Relaxed (header 64 vs 96, nav pitch 59 vs 75, card padding 12 vs 24); track context menu 236 vs 364 px tall; Add to playlist dialog at super-compact; Library at Relaxed (no clipping); Profile (tabs and cards change, left panel fixed).
- Not checked: dark theme; Russian beyond the Density section; maximized and small windows; album and artist cards with real albums (seeded tracks have none); Radio, Files, Playlists, Now Playing panels, onboarding, keymap editor, What's New; the player bar at 76 px with a track actually playing. Left fixed on purpose: onboarding inner steps, left Profile panel, `card-select`, `duo-chip`, command palette, downloader consent page.
- Owner decisions taken as proposed (spec 17h): fonts stay with Font size; super-compact stays a switch; Cozy shown as Relaxed.

## Designs waiting for the owner (FUTURE-DESIGN 9 and 12-16)
- Install source detection (12a): committed f2a7bda (see above).
- SignPath (12b): prototype with the test policy on `dev/*`; real application only after the owner says yes.
- WinGet (12c): submitted, see below. AUR (12d) and the nightly channel (12e) in 0.7.1; Flatpak (12f) later, libvlc and ffmpeg must be built inside it.
- Icon packs (13) need semantic icon names first; after density modes and looks.
- Settings file (14): backups already carry the settings; only "Export / Import settings" is proposed.
- Sonara ideas (15): embedded lyrics and save queue as playlist are small; keep-awake, import tally and silence trimming are built; Listen Together and shared playlists need pairing first.

Last checks (22-Dec-2026): full tests 2254/2254 with both sessions' work merged, Debug and Release builds 0 warnings (after the review fixes).

## Plugin index repo `ZenQuantDev/NullWave-plugins`
- Public, SHA-256 object format (`actions/checkout` does not work; the workflows fetch by hand).
- `main` is protected (ruleset "Main Branch Protection": PR required, required check `validate`, linear history, owner bypass).
- CI: `validate` (node script) and `verify` (runs `verify-index` from `ZenQuantDev/NullWave` at `dev/v0.7.0`; switch to `main` after the 0.7.0 release, then make it required).
- `plugins.json` is still empty and unsigned.
- To publish SomaFM (owner only, the key stays on the owner's PC): `pwsh plugins/store/Pack-StorePlugin.ps1 ...`, `sign-package` the zip, upload it as release `somafm-1.0.0`, PR the entry into `plugins.json`, then `sign-index`. Steps in `plugins/store/README.md`.

## WinGet and AUR (started 21-Dec-2026, committed 22-Dec-2026)
- `packaging/winget/manifests/z/ZenQuantDev/NullWave/0.6.6/`: three manifest files for 0.6.6 (self-contained Setup.exe x64 and arm64, silent `--silent`, hashes match SHA256SUMS). `winget validate` passes.
- `.github/workflows/winget.yml`: after a stable release is published, opens the WinGet update PR with wingetcreate. Skips until the `WINGET_TOKEN` secret exists and until the package is accepted.
- Windows Sandbox is enabled and works on the owner's PC. Microsoft's `Tools` folder is cloned at `..\winget-pkgs` (outside this repo). Exact test command: `packaging/winget/README.md`. **Sandbox tests 21-Dec-2026 (unattended): passed.** x64 Setup.exe downloaded, hash matched, `--silent` exit 0, Apps entry NullWave 0.6.6 by publisher NullWave, `winget list --name NullWave` finds it, the app started and kept running 20 s. Microsoft's ARP-compare step errors in a fresh Sandbox (their script; install unaffected). Not tested: arm64, updating from an older version, `.github/workflows/winget.yml` (its PowerShell parses; it has not run). Details in FUTURE-DESIGN 12c.
- **Submitted 21-Dec-2026 by the owner: https://github.com/microsoft/winget-pkgs/pull/513610** (0.6.6, x64 + arm64, via `wingetcreate submit` with a browser sign-in; the tool is installed and the GitHub login is cached on the owner's PC). CLA signed and passed 21-Dec. Checked 22-Dec 00:53: open, no labels, no new comments, validation pipeline not reported yet; "merging is blocked" is normal until a Microsoft reviewer approves. If a check fails, paste the bot comment to Claude. After it is accepted: add `winget install ZenQuantDev.NullWave` to README.md, then create the classic `public_repo` token and the `WINGET_TOKEN` secret so `winget.yml` can send later versions.
- Sandbox closed, its cache and memory process are gone (22-Dec); the `..\winget-pkgs\Tools` clone is kept for later tests.
- Submit steps: `packaging/winget/README.md`.
- Left: the review of winget-pkgs PR 513610, then the README install line and the `WINGET_TOKEN` secret.
- AUR draft in `packaging/aur/` (FUTURE-DESIGN 12d): needs an AUR account and a makepkg test on Arch before publishing. The draft is for 0.6.6: it does not update itself from a package folder (it only shows a link), but About cannot say "System package" before 0.7.0.

## Open questions for the owner
- SignPath: apply or not (Sonora shows it working for a similar app; pipeline in FUTURE-DESIGN 12b).
- Which of the remaining 12-16 designs go into which release (proposal in FUTURE-DESIGN section 9)? AUR needs an AUR account.
- Plugin store: keep the optional `serial` number (FUTURE-DESIGN 20g)? If yes, add it to `docs/INDEX-FORMAT.md` in the index repository before signing the first list.
- Banner credit line.
- VS Code default terminal: PowerShell (set now) or Git Bash.
- Draft a pinned Discussions post?
- ZenQuantCode must accept the write invitations on both repos.

## 0.7.0 work list of 21-Dec-2026 (history)
Density modes (committed, owner checks per FUTURE-DESIGN 17e), "Christmas Rose" theme (committed, owner checks in FUTURE-DESIGN 18h), sidebar sections and the 6-pin limit (committed; section reorder in Settings, fold memory for Filters and Sources, no drag yet, keyboard reorder built; checked on screen in light theme only, not maximized or Russian), Easter eggs and hidden badges, metadata work, github.io website, fingerprint schema, and unhiding lyrics, palette, audio and plugins from `DevMode.ShowV07Features` once tested. Details in `ROADMAP.md` and `docs/FUTURE-DESIGN.md`.

## Not tested
- `verify-index --download` against a real signed zip.
- Playback of SomaFM `.pls` and laut.fm streams in the app; a live out-of-process laut.fm run.
- Velopack + SignPath together.
- The new Windows Terminal default profile.
- The designs in FUTURE-DESIGN 12-16 are on paper only, except 12a (built), 12c (submitted) and 12d (draft). Unchecked facts there: Velopack updating the Windows "Apps" version after a self-update (WinGet), signing Setup.exe after `vpk pack`, the Flathub .NET 10 generator flags.
