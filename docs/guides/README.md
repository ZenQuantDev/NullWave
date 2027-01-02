# Feature guides (27-Dec-2026)

One short record per feature of 0.7.2: what exists, where the code is, the rules that still apply and what is open. **What** a feature is for is in [NEXT-FEATURES.md](../NEXT-FEATURES.md); the state of the whole version is in [PLAN-0.7.2.md](../PLAN-0.7.2.md).

All are built except 17 (dropped). 12 has only its code, 19 read a real file well and waits for the owner's try in the app. **Hidden** means `DevMode.ShowFutureFeatures`.

## Index

| Guide | Visible | Open |
|---|---|---|
| [01 Song history](01-song-history.md) | everyone | small hand checks |
| [02 Follow a YouTube playlist](02-follow-playlist.md) | hidden | the week-without-reading message |
| [03 "A month ago" mix](03-month-ago-mix.md) | hidden | speed check before showing |
| [04 Phone folder](04-phone-folder.md) | hidden | **not properly verified**; playlists on the phone |
| [05 System notifications](05-system-notifications.md) | hidden | a real click, Linux |
| [06 New songs from your artists](06-new-songs-from-artists.md) | hidden | weeks with real artists |
| [07 Quieter while friends talk](07-quieter-while-talking.md) | hidden, Windows | **not properly verified**; maybe not needed |
| [08 Full-screen player](08-full-screen-player.md) | hidden | screens, gamepad; backgrounds |
| [09 Album version](09-album-version.md) | hidden | the owner's library |
| [10 Music that learns your game](10-game-music.md) | hidden | Linux, start with the game |
| [11 Yearly recap](11-yearly-recap.md) | hidden until 0.8.0 | phone plays |
| [12 Downloadable wallpapers](12-wallpapers.md) | hidden, no list yet | repository, signing, address |
| [13 Your own transition](13-own-transition.md) | hidden | judging by ear |
| [14 Library sync](14-library-sync.md) | hidden | **not properly verified**; two real devices |
| [15 Lasting song keys](15-song-keys.md) | everyone (nothing to see) | large library |
| [16 Settings as a file](16-settings-file.md) | everyone | Russian and dark |
| [17 Spotify as a plugin](17-spotify-plugin.md) | - | dropped, replaced by 19 |
| [18 Free sources instead of paid ones](18-free-sources.md) | everyone | signing two plugins |
| [19 Playlists from Spotify's data file](19-spotify-playlists-file.md) | hidden | the owner's try in the app |
| [20 Player in the Windows taskbar](20-taskbar-player.md), the small window when the song changes and the card on the desktop | hidden in 0.7.3 | the owner's try of the second and third round |

## How to use a guide

1. Read the feature's part in [NEXT-FEATURES.md](../NEXT-FEATURES.md), then its guide, then this page.
2. Check the names against the code; code moves.
3. When you change the feature, update the guide in the same change.

## Rules for every guide

They also apply to future features.

- **Commits:** only when the owner asks, related work together. No AI trailer, no model names. The limit per day is in [PROJECT.md](../PROJECT.md).
- **New features are hidden** behind `DevMode.ShowFutureFeatures` until the owner shows them.
- **Hidden means off:** no request, no timer, no message, no menu entry. Background work has a test for this.
- **Off by default,** also when shown, unless the guide says otherwise.
- **Deleting:** ask first; files go to the recycle bin (`RecycleBin.SendToRecycleBin`).
- **Network:** nothing before the user turned it on. Every address goes into `Helpers/NetworkHosts.cs` **and** `PRIVACY.md` in the same commit (`DocsTruthTests` compares them).
- **Downloads** only with the downloader's consent (`DownloadService.EnsureConsentAsync`).
- **Background work:** started from `StartPluginDependentWork` in `MainViewModel.Integration.cs`, work in `Task.Run`, results through `Dispatcher.UIThread.Post`, one job at a time, not on battery (`PowerStateService.ReadPowerState() == PowerState.Battery`).
- **Database:** only new tables or new nullable columns, added with `CreateTable` in `DatabaseService.Open`; `CurrentSchemaVersion` stays 13. Every method holds `_dbLock`, logs a failure and goes on. A table reaches every user, even when its feature is hidden: add it only together with the feature.
- **Time:** UTC. `DateTime.Now` is banned (RS0030). Anything that waits or compares dates takes a `TimeProvider`; tests use `FakeTimeProvider`.
- **Texts:** English and Russian in the same change (`Helpers/Localization/Locales.cs`, `Locales.ru.cs`).
- **Privacy:** no song, artist, game or friend names in log lines above Debug, and none in support bundles.
- **The main window keeps its look.** No new package without the owner's yes.
- **Never kill a running `NullWave.exe`.** Do not tick boxes in `TESTING.md` or `HOME-TESTS.md`.

## The switch for hidden features

`DevMode.ShowFutureFeatures` in `Helpers/DevMode.cs`: on in dev mode, off with `--release-view`. It is separate from `ShowV07Features`, which goes away when pairing is shown. It is off in tests; a test that needs it sets it and puts it back in `finally`.

A feature is on only when both are true: the switch and its own setting. Check it where the work **starts**, not only where the button is drawn. To show a feature to everyone: remove its checks, then `CHANGELOG.md`, `GUIDE.md`, `README.md` and the website.

## Patterns to reuse

| Need | Take it from |
|---|---|
| Settings card with a switch | `Views/Settings/DesktopTab.axaml`: `settings-card` and inside it a `controls:SettingRow` for each setting (title, text, "?" help, the control on the right; it also gives the control its name for screen readers) |
| Setting as a property | `ListeningStreakEnabled` in `SettingsViewModel.Preferences.cs` |
| Question before deleting | `ConfirmDialog(title, message, holdToConfirm: true)` |
| Entry in the song menu | `TrackMenu`, `AppMenu.Action` |
| Waiting for quiet after changes | `InboxWatcher` |
| Running a program | `ProcessRunner.RunAsync`, never a shell |
| Calling a plugin | `ProviderCaller.CallAsync` (time limit, pause after failures) |
| Comparing names | `TrackNormalizer.CleanTitle`, `NormalizeForCompare`, `NormalizeArtistKey`, `IdentityKey`; `TrackCollections.MainArtist` |
| Listening to a file without changing the queue | `PlayPreview`, `EndPreview`, `PreviewFinished` on the player |
| Player tests | `PlayerShuffleTests` (`WithPlayer`) |
| Downloader tests | `tests/FakeYtDlp`, mode in `FAKE_YTDLP_MODE` |
| Database tests | `[Collection("Database")]`, like `LibraryDataSafetyTests` |

## Checks at the end of every feature

1. In copies outside the repository: Debug build, Release build (0 warnings), and the test suite. Each copy gets its own `TEMP`.
2. The feature's own tests three times in a row, to find one that fails only sometimes. A `--filter` that matches nothing also ends without an error: look at the number of tests.
3. By eye, with a scratch folder (`NULLWAVE_HOME`): normal and maximized, light and dark, English and Russian, small screen (1366 x 768).
4. Once with `--dev --release-view`: nothing of a hidden feature is visible and the log has no line from it.
5. Docs in the same change: `CHANGELOG.md` when visible (`[Unreleased]`), `PRIVACY.md` for network or newly saved data, the guide and `NEXT-FEATURES.md`, new boxes in `TESTING.md` for what only a person can check.
6. Tell the owner what was not checked. Then ask for the commit.
