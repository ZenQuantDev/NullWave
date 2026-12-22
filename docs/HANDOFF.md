# Handoff (22-Dec-2026)

Read this, then `docs/PROJECT.md` top block, then `ROADMAP.md`. Branch `dev/v0.7.0` (target 2-3 Jan 2027).

## Start here (22-Dec-2026, afternoon)
Artist folders for downloads and the cover editor are built, committed and pushed. Debug and Release 0 warnings, all tests pass.

**Next, in this order:**
1. Owner: the boxes under "New on 22-Dec" in `docs/HOME-TESTS.md` (downloads, closing, tray icon, phone, duplicates, test versions). Fix what fails.
2. Owner: try the artist folders. Checked live in a scratch folder, including a new download with a stand-in yt-dlp. Not checked: a real library with downloads (the Linux dev library has none in its download folder), Windows, an unplugged drive. New downloads still waiting when NullWave closes are left for the Maintenance button.
3. Owner: try the cover editor with `--dev` (FUTURE-DESIGN 24). Checked in a scratch folder: Remove borders (also on a copy of the PASTEL GHOST cover, 360x360), turn and undo, save, reset. Not checked: dragging the crop with a mouse, straighten and hold-for-original on screen, Russian, Windows.
4. Owner: look at the plugin store card (`--dev`), the website preview and the new Easter eggs; run the library health button on the real library for the tag numbers.
5. Turn on lyrics, command palette, audio, plugins and the cover editor for everyone once tested (`DevMode.ShowV07Features`).
6. Last change of 0.7.0: database step 13 (FUTURE-DESIGN 22), after the owner chooses four or five columns.

**Waiting for the owner:**
- Cover editor: built with the defaults (0.7.0 behind `--dev`; written into files like a picked cover). Say if either should differ.
- Delete the leftover part files and `_orphans` in the real `downloads` folder?
- Close Dependabot PRs #19, #20, #21 (their updates are already in `7c55733`).
- WinGet PR https://github.com/microsoft/winget-pkgs/pull/513610: read 22-Dec 12:27: validation passed, waiting for a moderator, nothing to do. After the merge add the install line to README and set the `WINGET_TOKEN` secret.
- Three playlists added 21-Dec 23:16-23:17 have to be added again.
- Plugin list: sign it and decide on `serial`. Website: publish by hand.
- More under "Open questions for the owner" below.

Everything under this block is detail and history.

## Test versions switch and three small fixes, 22-Dec-2026 (pushed)
- Settings > Updates > "Also offer test versions" (FUTURE-DESIGN 23): `Preferences.IncludePreReleases`, empty follows the installed build as before. `UpdateService` makes a new Velopack manager when the choice changes. Hidden for Flatpak and distro packages.
- The scheduled update check also remembers its time in copies without the updater; "Daily" asked at every start there.
- A downloaded song's details are saved before its cover is fetched, so closing NullWave meanwhile does not lose them.
- The failed downloads title follows a language change.
- Not checked: the switch on screen; a real beta offered to an installed copy (needs a published beta).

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
- Database step 13: must be the last change of 0.7.0, older versions refuse the file afterwards, and the owner still has to choose four or five columns.
- More metadata work: the owner wants the tag numbers from the real library first.
- Release banners (made by hand), SignPath, AUR, `WINGET_TOKEN`, winget-pkgs review: need the owner.
- Showing lyrics, palette, audio and plugins to everyone: only after the owner has tested them.
- Smart Features redesign, `ILibraryStore`, `IMusicSearchProvider`, unverified plugin agreement, "Finish later" checklist: no written spec yet (the rule is spec first).
- Tray, close dialog, download queue, phone export: built by another session, see below.

## Downloads, phone export, tray, duplicates by sound, 22-Dec-2026 (pushed)
- `57e2065` downloads: `DownloadQueueStore` writes `download-queue.json` in the data folder (waiting songs, their playlists, up to 500 failures) and the app continues them at start. Closing asks (`MainWindow.Closing.cs`, `DownloadsRunningDialog`): keep open, stop and close, or finish in the background. A Windows log-off or shutdown does not ask; a paused queue is not asked about. Tray icon: `CloseToTray`, off by default. A second launch shows the open window (`SingleInstancePipe`). yt-dlp ends with the app through a Windows job (`ChildProcessJob`); Linux has no such safety net after a crash.
- `de06431` File > Send to phone: `ExportService.Phone.cs`, one folder per artist, default `Music\NullWave for phone`; `.nullwave-export.json` in that folder remembers what was copied.
- `ca96335` Settings > Maintenance > Find duplicates by sound: `SoundMatcher.cs` (Chromaprint through FFmpeg, offline, nothing stored). Groups start as "leave alone".
- `2b53b87` Christmas Rose offered in onboarding; one update text instead of two.
- These are visible to everyone (not behind `ShowV07Features`). No new network addresses.
- Checked: Debug and Release 0 warnings, 2232/2232 tests, and live in a scratch folder with a fake yt-dlp: continue after restart, all three close answers, hide to tray, forced kill, phone export, sound check.
- Not checked: the tray icon's look and menu; the close dialog and the Maintenance row after their last layout change; text colours in the download list; a real yt-dlp download; the real library; Linux; a real phone. Boxes are in `docs/HOME-TESTS.md`.
- **Open, asked for by the owner:** artist folders for the library's own `downloads` folder, with a preview before existing files move. Only the phone export has them now.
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
- Sonara ideas (15): embedded lyrics and save queue as playlist are small; keep-awake, import tally, silence trimming next; Listen Together and shared playlists need pairing first.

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
- Add embedded lyrics and "Save queue as playlist" to 0.7.0?
- SignPath: apply or not (Sonora shows it working for a similar app; pipeline in FUTURE-DESIGN 12b).
- Which of the remaining 12-16 designs go into which release (proposal in FUTURE-DESIGN section 9)? AUR needs an AUR account.
- Plugin store: keep the optional `serial` number (FUTURE-DESIGN 20g)? If yes, add it to `docs/INDEX-FORMAT.md` in the index repository before signing the first list.
- Schema step 13: four new columns, or five with an unused `Year` (FUTURE-DESIGN 22g)?
- Banner credit line.
- VS Code default terminal: PowerShell (set now) or Git Bash.
- Draft a pinned Discussions post?
- ZenQuantCode must accept the write invitations on both repos.

## Next 0.7.0 work
Density modes (committed, owner checks per FUTURE-DESIGN 17e), "Christmas Rose" theme (committed, owner checks in FUTURE-DESIGN 18h), sidebar sections and the 6-pin limit (committed; section reorder in Settings, fold memory for Filters and Sources, no drag yet, keyboard reorder built; checked on screen in light theme only, not maximized or Russian), Easter eggs and hidden badges, metadata work, github.io website, fingerprint schema, and unhiding lyrics, palette, audio and plugins from `DevMode.ShowV07Features` once tested. Details in `ROADMAP.md` and `docs/FUTURE-DESIGN.md`.

## Not tested
- `verify-index --download` against a real signed zip.
- Playback of SomaFM `.pls` and laut.fm streams in the app; a live out-of-process laut.fm run.
- A store UI (none yet), Velopack + SignPath together.
- The new Windows Terminal default profile.
- The designs in FUTURE-DESIGN 12-16 are on paper only, except 12a (built), 12c (submitted) and 12d (draft). Unchecked facts there: Velopack updating the Windows "Apps" version after a self-update (WinGet), signing Setup.exe after `vpk pack`, the Flathub .NET 10 generator flags.
