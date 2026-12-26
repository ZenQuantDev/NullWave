# Implementation guides (25-Dec-2026)

One guide per feature of [NEXT-FEATURES.md](../NEXT-FEATURES.md). That file says **what** a feature does and why (the design). The guides say **how** to build it: files, names, tests, order of work.

They are for **0.7.2**, branch `dev/v0.7.2`. Work began on 26-Dec-2026: state, order and corrections are in [PLAN-0.7.2.md](../PLAN-0.7.2.md). The order below is the older proposal. Written against `dev/v0.7.1` at `7aad2e8`.

## Index

**State (26-Dec-2026):** all are built except 17, which was dropped; 12 has only its code, no repository yet, and 19 waits for a real file. What is open is at the top of each guide. The table is the plan from before.

The number is the feature's name. The order is a proposal.

| Order | Guide | Size | Tasks | First step, before any code | Waits for |
|---|---|---|---|---|---|
| 1st | [01 Song history](01-song-history.md) | S | 5 | choose one of two designs | the owner |
| 2nd | [02 Follow a YouTube playlist](02-follow-playlist.md) | M-L | 6 | read a list that contains a deleted video | - |
| 3rd | [04 Phone folder](04-phone-folder.md) | M | 5 | a day with the real phone | the owner's phone |
| 4th | [05 System notifications](05-system-notifications.md) | S-M | 5 | does a click reach the running app? | - |
| 5th | [09 Album version](09-album-version.md) | M | 6 | count how many songs it would help | the owner's library |
| 6th | [03 "A month ago" mix](03-month-ago-mix.md) | S | 3 | - | 01 and two months of history |
| 7th | [08 Full-screen player](08-full-screen-player.md) | M | 5 | the owner picks design A, B or C | the owner |
| 8th | [06 New songs from your artists](06-new-songs-from-artists.md) | M | 5 | ask MusicBrainz about 20 of the owner's artists | - |
| 9th | [07 Quieter while friends talk](07-quieter-while-talking.md) | M | 4 | try Discord's own setting | the owner |
| 10th | [11 Yearly recap](11-yearly-recap.md) | M | 4 | - | 01; shown only after 0.8.0 |
| 11th | [10 Music that learns your game](10-game-music.md) | M | 5 | watch the Steam value during a game | 01, better with 05 |
| 12th | [12 Downloadable wallpapers](12-wallpapers.md) | M | 5 | 40 pictures, the owner picks | the owner, a repository |
| 13th | [13 Your own transition](13-own-transition.md) | M | 4 | - | - |
| 14th | [14 Library sync](14-library-sync.md) | L | 7 | done | two real devices |
| - | [15 Lasting song keys](15-song-keys.md) | S | 1 | - | - |
| - | [16 Settings as a file](16-settings-file.md) | S | 1 | - | - |
| - | [17 Spotify as a plugin](17-spotify-plugin.md) | L | 6 | - | dropped by the owner, replaced by 19 |
| - | [18 Free sources instead of paid ones](18-free-sources.md) | M | 4 | done | built; the owner signs two plugins |
| - | [19 Playlists from Spotify's data file](19-spotify-playlists-file.md) | M | 4 | done | tasks 1 to 3 built; a real file |

The order is a proposal; the owner decides.

## How to use a guide

1. Read the feature's part in [NEXT-FEATURES.md](../NEXT-FEATURES.md), then its guide, then this page.
2. **Check the names first.** Code moves. If a method in the guide is gone or has other parameters, fix the guide before the code.
3. Do the "First step" when there is one. A bad result changes or stops the feature: tell the owner, do not work around it.
4. Work task by task: write the test, see it fail, write the code, see it pass. Look at the number of tests that ran: a `--filter` that matches nothing also ends without an error.
5. Open question without an answer: use the proposal in the guide and say so.

## Rules for every guide

They are part of every task and are not repeated in the guides.

- **Commits:** none per task. One at the end, only when the owner asks. No AI trailer, no model names. At most 10-12 a day, compact; urgent ones are not counted.
- **Hidden:** all but 01, 15 and 16 stay behind `DevMode.ShowFutureFeatures` (below).
- **Hidden means off:** no request, no timer, no message, no menu entry for normal users. Every guide that adds background work has a test for this.
- **Off by default,** also when it is shown one day, unless the guide says otherwise.
- **Deleting:** ask first; files go to the recycle bin (`RecycleBin.SendToRecycleBin`).
- **Network:** nothing before the user turned it on. Every address goes into `Helpers/NetworkHosts.cs` **and** `PRIVACY.md` in the same commit (`DocsTruthTests` compares them).
- **Downloads** only with the downloader's consent (`DownloadService.EnsureConsentAsync`).
- **Background work:** started from `StartPluginDependentWork` in `MainViewModel.Integration.cs`, work in `Task.Run`, results through `Dispatcher.UIThread.Post`, one job at a time, not on battery (`PowerStateService.ReadPowerState() == PowerState.Battery`).
- **Database:** only new tables or new nullable columns, added with `CreateTable` in `DatabaseService.Open`. `CurrentSchemaVersion` stays 13. Every method holds `_dbLock`, logs a failure and goes on, as in `DatabaseService.Listening.cs`. A table reaches every user with the release, even when its feature is hidden: add it only together with the feature.
- **Time:** UTC. `DateTime.Now` is banned (RS0030). Anything that waits or compares dates takes a `TimeProvider`; tests use `FakeTimeProvider`.
- **Texts:** English and Russian in the same change (`Helpers/Localization/Locales.cs`, `Locales.ru.cs`). Short, plain words.
- **Privacy:** no song, artist, game or friend names in log lines above Debug, and none in support bundles.
- **The main window keeps its look.** No new package without the owner's yes.
- **Never kill a running `NullWave.exe`.** Do not tick boxes in `TESTING.md` or `HOME-TESTS.md`; add new ones there.

## The switch for hidden features

The first feature that is built adds it, in `Helpers/DevMode.cs` next to `ShowV07Features`:

```csharp
/// <summary>Features built ahead for a later version (docs/guides). Visible in dev mode only; "--release-view" hides them.</summary>
public static bool ShowFutureFeatures { get; set; } = IsEnabled && !Environment.GetCommandLineArgs().Contains("--release-view");
```

It is separate from `ShowV07Features`, because that one goes away when pairing is shown. In the tests it is off; a test that needs it sets it and puts it back in `finally`, as `SettingsViewBindingTests` does for the other one.
A feature is on only when both are true: `DevMode.ShowFutureFeatures && _prefs.Current.<its switch>`. Check it where the work **starts**, not only where the button is drawn.

To show a feature to everyone later: remove its checks, then `CHANGELOG.md`, `GUIDE.md`, `README.md` and the website.

## Patterns to reuse

| Need | Take it from |
|---|---|
| Settings card with a switch | `Views/Settings/GeneralTab.axaml`, the listening streak card: `Border Classes="settings-card"`, `setting-title`, `setting-desc`, `ToggleSwitch` with `AutomationProperties.Name` |
| Setting as a property | `ListeningStreakEnabled` in `SettingsViewModel.Preferences.cs`: `_prefsService.Update(p => p.X = value)`, then `OnPropertyChanged()` |
| Question before deleting | `ConfirmDialog(title, message, holdToConfirm: true)` |
| Entry in the song menu | `TrackMenu`, `AppMenu.Action(text, icon, action)` |
| Waiting for quiet after changes | `InboxWatcher`: `Timer.Change(_quiet, …)`, one run at a time with `Interlocked`, `quiet` as a parameter for tests |
| Running a program | `ProcessRunner.RunAsync(file, args, timeout, ct, …)`, never a shell |
| Calling a plugin | `ProviderCaller.CallAsync(provider, t => …, ct: ct)` (time limit and pause after failures) |
| Comparing names | `TrackNormalizer.CleanTitle`, `NormalizeForCompare`, `NormalizeArtistKey`, `IdentityKey`; `TrackCollections.MainArtist` |
| Listening to a file without changing the queue | `Player.PlayPreview`, `EndPreview`, `PreviewFinished`, as in `TrackMenu` "Cut" |
| Player tests | `PlayerShuffleTests`: `WithPlayer`, `Set`, `Get`, `Songs`, `Next` |
| Downloader tests | `tests/FakeYtDlp`, mode in `FAKE_YTDLP_MODE` |
| Database tests | `[Collection("Database")]`, set up like `LibraryDataSafetyTests` |

## Checks at the end of every feature

1. In copies outside the repository, at the same time: Debug build, Release build (0 warnings), and the test suite split into about four parts with `--filter`. Each copy gets its own `TEMP`.
2. The feature's own tests three times in a row, to find a test that fails only sometimes.
3. By eye, with a scratch folder (`NULLWAVE_HOME`): normal and maximized window, light and dark, English and Russian, small screen (1366 x 768).
4. Once with `--dev --release-view`: nothing of the feature is visible and the log has no line from it.
5. Docs in the same change: `CHANGELOG.md` when it is visible (section `[Unreleased]`; the version changes only in the release commit), `PRIVACY.md` when it uses the network or saves something new, `NEXT-FEATURES.md` and this index (state), new boxes in `TESTING.md` for what only a person can check.
6. Tell the owner what was not checked. Then ask for the commit.
