# Handoff (21-Dec-2026)

Read this, then `docs/PROJECT.md` top block, then `ROADMAP.md`. Branch `dev/v0.7.0` (target 2-3 Jan 2027).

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

## Spec (21-Dec-2026): Christmas Rose theme (FUTURE-DESIGN 18)
Palette, measured contrast, logo egg, tests, checks and risks written; nothing built. Waiting for the owner's answers in 18j (full palette or accent only; TrueBlack with the edition; hero art).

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
- WinGet (12c) and AUR (12d) in 0.7.1; nightly channel (12e); Flatpak (12f) later, libvlc and ffmpeg must be built inside it.
- Icon packs (13) need semantic icon names first; after density modes and looks.
- Settings file (14): backups already carry the settings; only "Export / Import settings" is proposed.
- Sonara ideas (15): embedded lyrics and save queue as playlist are small; keep-awake, import tally, silence trimming next; Listen Together and shared playlists need pairing first.

Last checks: full tests 2165/2165, Debug and Release builds 0 warnings (after the language fix).

## Plugin index repo `ZenQuantDev/NullWave-plugins`
- Public, SHA-256 object format (`actions/checkout` does not work; the workflows fetch by hand).
- `main` is protected (ruleset "Main Branch Protection": PR required, required check `validate`, linear history, owner bypass).
- CI: `validate` (node script) and `verify` (runs `verify-index` from `ZenQuantDev/NullWave` at `dev/v0.7.0`; switch to `main` after the 0.7.0 release, then make it required).
- `plugins.json` is still empty and unsigned.
- To publish SomaFM (owner only, the key stays on the owner's PC): `pwsh plugins/store/Pack-StorePlugin.ps1 ...`, `sign-package` the zip, upload it as release `somafm-1.0.0`, PR the entry into `plugins.json`, then `sign-index`. Steps in `plugins/store/README.md`.

## WinGet (started 21-Dec-2026, uncommitted)
- `packaging/winget/manifests/z/ZenQuantDev/NullWave/0.6.6/`: three manifest files for 0.6.6 (self-contained Setup.exe x64 and arm64, silent `--silent`, hashes match SHA256SUMS). `winget validate` passes; `ZenQuantDev.NullWave` is not taken.
- Left: test install in Windows Sandbox, then the pull request to microsoft/winget-pkgs from the owner's fork, then automation in release.yml (FUTURE-DESIGN 12c).

## Open questions for the owner
- Add embedded lyrics and "Save queue as playlist" to 0.7.0?
- Commit the store plugin work now?
- SignPath: apply or not (Sonora shows it working for a similar app; pipeline in FUTURE-DESIGN 12b).
- Which of the 12-16 designs go into which release (proposal in FUTURE-DESIGN section 9)? AUR needs an AUR account; WinGet automation needs a token secret.
- Banner credit line.
- VS Code default terminal: PowerShell (set now) or Git Bash.
- Draft a pinned Discussions post?
- ZenQuantCode must accept the write invitations on both repos.

## Next 0.7.0 work
Density modes (committed, owner checks per FUTURE-DESIGN 17e), "Christmas Rose" theme (spec 18, waiting for answers), sidebar sections (6 pins), Easter eggs and hidden badges, metadata work, github.io website, fingerprint schema, and unhiding lyrics, palette, audio and plugins from `DevMode.ShowV07Features` once tested. Details in `ROADMAP.md` and `docs/FUTURE-DESIGN.md`.

## Not tested
- `verify-index --download` against a real signed zip.
- Playback of SomaFM `.pls` and laut.fm streams in the app; a live out-of-process laut.fm run.
- A store UI (none yet), Velopack + SignPath together.
- The new Windows Terminal default profile.
- Every design in FUTURE-DESIGN 12-16 is on paper only. Unchecked facts there: Velopack updating the Windows "Apps" version after a self-update (WinGet), signing Setup.exe after `vpk pack`, the Flathub .NET 10 generator flags.
