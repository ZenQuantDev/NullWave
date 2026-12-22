# Handoff (22-Dec-2026)

Read this, then `docs/PROJECT.md` (block "Update, 21-Dec-2026"), then `ROADMAP.md`. Branch `dev/v0.7.0` (target 2-3 Jan 2027).
Shortened at the end of 22-Dec-2026: finished work is in `CHANGELOG.md`, the details of each step in the git history of this file.

## Start here

**State.** 0.7.0 is feature-complete and in **feature freeze** (owner, 22-Dec-2026): only fixes, texts and docs. New ideas go to `ROADMAP.md` for 0.7.1 or later.
There is no 0.6.7. Schema 13 is in: no more database changes in 0.7.0. Everything is committed and pushed, CI is green, Debug and Release build with 0 warnings,
2446 tests pass.

**Next, in this order:**
1. Owner decides which hidden features everyone gets (`DevMode.ShowV07Features`). Tested by the owner with `--dev`: lyrics from the file, cover editor, silence
   skipping, setup again and the "Finish setting up" card. Not confirmed yet: command palette, plugins, plugin store card.
   Then take "with `--dev` until tested" out of `CHANGELOG.md` for the ones that are shown.
2. Owner: the boxes still open in `docs/HOME-TESTS.md` (upgrade from 0.6.5, wipe, pairing two devices, support bundle, laptop battery, Fedora).
3. Fedora: pull, build, the Linux boxes, and 5, 6 and 7 in `docs/FEDORA-BUGS.md`.
4. Release rehearsal: run `release.yml`, start the portable build on a clean data folder.
5. Release: CHANGELOG date, version number, banner, PR to `main`, tag `v0.7.0`, title `NullWave v0.7.0 - "Christmas Rose"`.

**Waiting for the owner:**
- **Clipboard question.** Reading the clipboard has not worked since Avalonia 12 (`ClipboardHelper.GetTextAsync` looks for methods that no longer exist). The fix is
  one line (`await clipboard.TryGetTextAsync()`), but it was **not** made: opening the Add box would then look up a copied link online without a click, and
  opening Profile would load a copied profile code by itself. `PRIVACY.md` says nothing about it. Proposal: 0.7.1, with a small "Add this link?" message first.
- Website: `pwsh site/build.ps1 -Out site-out`, look at it, merge to `main`, Settings > Pages > GitHub Actions, run the Website workflow with "publish".
- Plugin list: decide on the optional `serial` (FUTURE-DESIGN 20g; if yes, add it to `docs/INDEX-FORMAT.md` in the index repository first), then sign and publish.
- Dependabot PRs #19, #20, #21: close them. They target `main`, which still has the old versions; `dev/v0.7.0` has the same updates (`7c55733`).
- WinGet PR https://github.com/microsoft/winget-pkgs/pull/513610: validation passed, waits for a moderator. After the merge: install line in README, then the
  `WINGET_TOKEN` secret (classic token, `public_repo`) so `winget.yml` can send later versions.
- Three playlists added 21-Dec 23:16-23:17 have to be added again.
- Library health button on the real library: the tag numbers decide the rest of FUTURE-DESIGN 19 (metadata).
- SignPath: apply or not (FUTURE-DESIGN 12b). AUR (12d) needs an account and a makepkg test on Arch.
- Banner credit line; a pinned Discussions post; ZenQuantCode must accept the write invitations on both repos.

**Dependencies (checked 22-Dec-2026):** all current. Newer exist only for three packages of the .NET 11 generation (`System.Drawing.Common`,
`System.Security.Cryptography.ProtectedData`, `Microsoft.Extensions.TimeProvider.Testing`); they wait until NullWave moves from .NET 10.

## Already checked: do not do it again
- **Owner, 22-Dec-2026, real library:** schema 13 with its backup, songs to the last second, gapless, network drive, menu bar, close question and continuing downloads,
  failed downloads list, tray and its menu, Send to phone on the S25, duplicates by sound, artist folders, Albums and Artists, save queue, lyrics from the file,
  AI models, `ai:` search, mood mix, city search, setup again, test versions switch, cover editor, keep awake, Import M3U and YouTube messages, Download on Add,
  Auto-play next, undo of removed songs, audiobook import, Russian.
- **Code read by two sessions, 22-Dec-2026:** nearly everything in Services, ViewModels, Helpers, windows, dialogs, controls, bundled plugins and tools.
  Not read: some window layouts. Read again only what changes from here.
- **False alarms:** the support bundle does redact private data (`SettingsViewModel.BuildDiagnosticsText`); a playlist that "closed halfway" was only waiting for the close question.
- **Reviewed and left as is:** commands without a button in `LibraryViewModel` (FocusSearch, SortByLastPlayed, FilterBySource) and `FileBrowserViewModel` (ShowThisPc);
  no connect-time guard in `UrlGuard` (reason in the file); `LoudnessScanner` measures files without a result again on each scan (`shortcut:` comment in the code).

## Not checked by anyone yet
- Linux since 21-Dec: tray and its menu (GNOME shows no tray icons without an extension; starting NullWave again brings the window back), and everything new that day.
- The tray menu while Windows is in light mode; a real USB stick; a screen reader; Ollama in Docker; LM Studio.
- Updating: a beta offered to an installed copy; Portable.zip, AppImage, Flatpak and AUR copies naming their install source; Velopack with SignPath.
- Plugin store: `verify-index --download` with a real signed zip; SomaFM and laut.fm streams played in the app.
- WinGet: arm64, updating from an older version, `winget.yml` itself.
- On screen: the logo egg in December, the `Null` playlist cover, the pin-limit message, density modes in the dark theme.
- Known and left: after a language change with Settings open, "Check all dependencies" stays cut off until Settings is opened again.

## Good to know when changing code
- **Tray:** since Avalonia 12 an icon must be in `TrayIcon.Icons` of the application (`TrayService`). `WindowsTrayMenu` takes the right click from Avalonia's message
  window (message `WM_USER + 1024`): **check it after each Avalonia update**; if it changed, Avalonia's own menu shows. Linux uses the same `TrayService.Entries`.
- **Closing:** `MainWindow.Closing.cs`, `DownloadQueueStore` (`download-queue.json`), `PlayerViewModel.PlaysFinishedDownloads`. A Windows shutdown does not ask.
  yt-dlp ends with the app through `ChildProcessJob` on Windows; Linux has no such safety net after a crash.
- **Library:** merges and removals go through one ordered queue (`MainViewModel.QueueLibraryChange`, `PlaylistService.ApplyLibraryChanges`); `LibraryService.SaveAll`
  saves a run in one transaction; `DatabaseService.CopyIfValid` is the one way to write a backup; `DownloadService.ActiveJobs` changes only under `_jobsLock`.
- **Schema 13:** `ContentHash`, `Fingerprint`, `AcoustId`, `MbRecordingId`, `TrackKey.For`. Nothing fills or reads them before 0.7.2. 0.6.6 opens such a library with a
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
- `plugins.json` is still empty and unsigned. Steps to publish SomaFM and laut.fm (owner only, the key stays on the owner's PC): `plugins/store/README.md`.

## WinGet and AUR
- Manifests and the Sandbox test command: `packaging/winget/README.md`; the x64 Sandbox test passed 21-Dec-2026. The `..\winget-pkgs\Tools` clone is kept for later tests.
- AUR draft: `packaging/aur/`, for 0.6.6. The package must write the `install-source` file; About can say "System package" only from 0.7.0.
