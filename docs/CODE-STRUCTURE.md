# Code structure: what is double, unclear or unused (01-Jan-2027)

A check of the whole repository at `c6c7be8` (`dev/v0.7.3`). The numbers stay, so "do 13 and 14" is enough.

**State (01-Jan-2027):** the owner wants all doubles fixed. **1, 2, 4, 5, 6 and 7 are done** (marked below; the text under them describes the code as it was). Open: 8 on its own with the scrolling measured before and after, 3 needs the owner, 9 and 12 after 0.7.3, 13 to 18 as small clean-up.
- 1: `Helpers/Url/YouTubeLink.cs`. 2: `LibraryService.SortTracks`; equal songs now go from A to Z by title in both directions, also in playlists.
- 4: `Views/Controls/AccentSections.axaml`, four templates and not one control, so that the cards keep their places in the columns.
- 5: `LevelEnvelope.DecodeAsync`. 6: `Helpers/Paths/AtomicFile.cs`, used in 12 places. Left alone: keys, database backup, and the places that work on the temporary file first (covers, downloads, restoring settings).
- 7: `DurationFormatter`, `ClipboardHelper`, `PathHelper.TryDelete`, `TrackMenu.SongAt`, `AppVersionInfo.UserAgent`, `Helpers/Platform/JobObject.cs`. The one "main window" property was already there: `DialogService.Instance.MainWindow`.

- [Short answer](#short-answer)
- [Must fix: two places give different answers](#must-fix-two-places-give-different-answers)
- [Should fix: the same code twice](#should-fix-the-same-code-twice)
- [Should fix: hard to find your way](#should-fix-hard-to-find-your-way)
- [Nice to have: unused things](#nice-to-have-unused-things)
- [Documents and GitHub](#documents-and-github)
- [Looks double, but is not](#looks-double-but-is-not)
- [Suggested order](#suggested-order)
- [How it was checked, and what was not](#how-it-was-checked-and-what-was-not)

## Short answer

The structure is healthy. The folders have clear jobs (`Models`, `Services`, `ViewModels`, `Views`, `Helpers`, `plugins`), and there are few copies: 35 copied blocks, 534 lines in all, and 133 of those lines are one single block. What can confuse is smaller: a few rules are written in several places and do not agree (1 to 3), namespaces do not follow the folders (9), and a few classes are very large (10).

Size: S = under an hour, M = half a day, L = more than a day.

## Must fix: two places give different answers

1. **Done. The id of a YouTube video is read in six different ways** (size S to M)
   - **Where:** `YouTubeMetadataFetcher.ExtractYouTubeId`, `LibraryService.Maintenance.ExtractYouTubeId`, `TrackInputViewModel` (about line 525), `M3uImporter.NormalizeUrl`, `DownloadService` (about line 1084), `VersionPicker.IsLinkOf`.
   - **Problem:** they accept different links. `youtube.com/shorts/ID`, `youtube.com/live/ID` and `watch?list=...&v=ID` give an id in some and nothing in others. The one in `LibraryService.Maintenance` also takes `some-artist` out of a SoundCloud link for an id. Example: a playlist file names a song by its `/shorts/` link, the library has it as `watch?v=`. The importer does not see that it is the same song.
   - **Why it is rarely seen:** links typed into the Add box are rewritten to `watch?v=` first.
   - **Fix:** one `YouTubeLink.IdOf(url)` in `Helpers/Url`, with a test for every form of link; the six places call it.

2. **Done. Songs are sorted by two functions** (S)
   - **Where:** `LibraryService.SortTracks` and `PlaylistViewModel.SortTracks`.
   - **Problem:** equal songs come in a different order. Two songs with the same title are in artist order in a playlist; in the library they stay as they were. With "Z to A", a playlist also turns the second key around, the library does not.
   - **Fix:** one function with the playlist as an optional value (for its own date and order).

3. **Plugins can offer song suggestions, but the app never asks for them** (S to decide)
   - **Where:** `Services/Plugins/DiscoveryService.cs`, `IDiscoveryProvider` in the plugin contracts.
   - **Problem:** `PLUGINS.md` and the changelog offer this to plugin authors since API 1.2. Only the tests use the service. A plugin written for it does nothing.
   - **Fix (owner decides):** connect it to "Auto-play next", or write in `PLUGINS.md` that it is not used yet. The interface itself must stay, because published plugins may contain it.

## Should fix: the same code twice

4. **Done. The colour picker of Settings is copied into the welcome window** (S)
   - **Where:** `AppearanceTab.axaml` from line 21 and `OnboardingWindow.axaml` from line 283: 133 equal lines. Inside them the list of colour dots is there twice again.
   - **If we skip it:** a new colour or a fix has to be made in two files, and one is easily forgotten.
   - **Fix:** one control, for example `Views/Controls/AccentPicker.axaml`.

5. **Done. ffmpeg is started twice in the same way to read a song's loudness** (S)
   - **Where:** `LevelEnvelope.DecodeAsync` and `Waveform.ComputeAsync`.
   - **Already happened:** on 01-Jan-2027 the two looked for ffmpeg in different ways, and only one was safe against a planted program. That is fixed, but the copy is still there.
   - **Fix:** `Waveform` calls `DecodeAsync` with its own sample rate and no time limit.

6. **Done. "Write to a temporary file, then put it in place" is written by hand in about 20 places** (M)
   - **Where:** for example `PreferencesService`, `KeyStoreService`, `DownloadQueueStore`, `Keymap`, `LoudnessScanner`, `ScrobbleBacklog`, `FileOperationJournal`, `UserProfileViewModel` (two ways in one class).
   - **Problem:** some clean up the temporary file after a failure, some do not. Each new place can get it wrong.
   - **Fix:** one `AtomicFile.Write(path, text)` in `Helpers/Paths`. Leave `KeyStoreService` and the database backup alone: they do more than that on purpose.

7. **Done. Small helpers that exist twice** (S together)

   | What | Keep | Remove |
   |---|---|---|
   | Length as `3:24` | `DurationFormatter.Format` | `FileBrowserService.FormatDuration`, `TrackEditor.FormatTime` |
   | Clipboard of the main window | `ClipboardHelper` | the copy in `ErrorReporter` |
   | Delete a file without an error | one helper | `SongFileSwap`, `WallpaperImport`, `OnlineSearch`, `ExportService.Phone` |
   | Song under the mouse (`FindRowTrack`) | one in `Views/Controls` | `PlaylistsView`, `TrackListView` |
   | "Main window" of the app | one property | 41 lookups in 23 files |
   | Name sent to web servers | `AppVersionInfo.UserAgent` | four others: `NullWave-DepChecker`, `NullWave-UpdateCheck`, `NullWave-PluginStore`, and the one of `RadioBrowserProvider` |
   | Windows job object (ends child programs) | one declaration of the Windows calls | `ChildProcessJob` and `ChildJob` declare the same three. Their jobs differ, so keep both classes |

8. **The song rows of the library and of playlists are two nearly equal layouts** (M to L)
   - **Where:** `TrackListView.axaml` and `PlaylistsView.axaml`: columns, selection, cover, heart and menu button, about 90 equal lines in pieces.
   - **Fix:** one row control. It is the busiest part of the app, so measure the scrolling before and after. Not together with other changes.

## Should fix: hard to find your way

9. **Namespaces do not follow the folders** (M, no change in behaviour)
   - `NullWave.Services` covers 12 folders. In five folders the files do not agree with each other: `Services/Integration` (5 and 7), `Metadata` (3 and 4), `Security` (2 and 3), `Radio` (1 and 1), `FileSystem` (1 and 1). In `ViewModels/Settings` it is 20 and 14.
   - Single odd ones: `IdentityService` is in `System` but says `Security`; `PluginConfig` is in `Services/Plugins` but says `Models`; `Library/Sync` says `Services.Sync`; `SortField` has no namespace at all; three dialogs say `NullWave.Views`.
   - **Fix:** choose the rule (recommended: namespace = top folder, so `NullWave.Services` for all of them, except `Plugins`, `P2P` and `DevControl`) and write it into `CONTRIBUTING.md`. Do it in one commit with nothing else in it, right after a release.

10. **A few classes do too much** (L, step by step)

    | Class | Lines | Files | Notes |
    |---|---|---|---|
    | `SettingsViewModel` | 4,353 | 18 | One class behind every settings tab |
    | `MainViewModel` | 3,309 | 12 | `WireMaintenanceEvents` 279 lines, `WireIntegrationEvents` 198 |
    | `LibraryService` | 2,422 | 9 | Well divided by file |
    | `DownloadService` | 1,663 | 1 | Queue, yt-dlp call, playlist reading and naming in one file |
    | `TrackInputViewModel` | 914 | 1 | `AddTrackAsync` alone has 255 lines |

    Splitting a class over many files makes it easier to read, but it stays one class: everything can change everything. **Fix:** not as a project of its own. When a part is changed anyway, move it out (first: playlist reading out of `DownloadService`, then one settings tab at a time; `SyncViewModel` and `DevicesViewModel` already show how).

11. **The layers know each other in both directions** (L, mostly leave it)
    - About 20 files in `Helpers` use `Services`, mostly for translated texts and messages. Six files in `Services` open windows (`DownloadService` and `PluginHost` ask the user something), and eight use view models.
    - **Fix:** only the two that open windows: they should ask through `DialogService`. The rest costs more than it gives.

12. **Names that mislead** (S)
    - `LastFmEnrichmentService` works with every source, and MusicBrainz is the default.
    - `Services/Radio/RadioBrowserProvider` is not the radio plugin (`plugins/NullWave.Plugins.RadioBrowser`). Both look for stations at the same address, each with its own list of servers.
    - `Services/System` holds 45 files with six different topics: wallpapers (9 files), notifications, media keys, updates, preferences, themes. **Fix:** move the wallpaper files to `Services/Wallpaper`, together with item 9.

## Nice to have: unused things

13. **Code nothing uses** (S): `LocalTimeConverter` (only a test), `FileBrowserService.ReadCoverArt`, `TrackListView.OnClearSelection`, `BadgeCatalog.GetGranted` (only a test), the developer setting `DevEffectsTierOverride` (no screen shows it), `LiveNotification.IsCancellable`. Four methods are marked as commands but are only called directly: `SelectWallpaperScene`, `SelectWallpaperBuiltIn`, `ApplyLanguage`, `ShowThisPcAsync`.

14. **Style values nothing uses** (S): about 35, for example `Space1` to `Space6`, `AvatarSm/Md/Lg`, `RadiusXl`, `ColorMood...` and `ColorSource...` in `Themes/`. `Space1` to `Space6` look like the rule for distances, but no page follows them. Either use them or remove them.

15. **Converters are registered again in many views** (S): `StrEq` in 9 files, `BoolToIconKind`, `BoolNegation` and `StarBrush` in 5 each. Once in `App.axaml` is enough.

16. **Texts** (M, low value): 2,667 texts per language, both complete. Two are unused (`Settings_Appearance_BuiltIns_Title`, `Settings_Smart_Section_Title`). 143 texts are the same in English **and** Russian under several names (186 more than needed), for example "Cancel" four times. New texts should look for a `Common_...` name first; merging the old ones is not worth the risk.

17. **Small things:** 17 of 1,128 files start with an invisible mark (BOM), the others do not. `ListSink`, `FakeHandler` and six more test helpers exist two or three times, and 116 test files make their own temporary folder; one shared `TempFolder` would do. `RadioBrowserPlugin` turns the answer into stations twice (15 equal lines). Seven plugins begin with the same 10 lines; that is fine, because a plugin must work without the app.

## Documents and GitHub

18. **Plans are spread over too many files** (M). Open work is in `ROADMAP.md`, `HANDOFF.md`, `PLAN-0.7.2.md`, `PLAN-0.7.3.md`, `PLANS.md`, `FUTURE-DESIGN.md`, `NEXT-FEATURES.md`, `UX-REVIEW.md` and `OWNER-LIST-24-DEC.md`. Hand tests are in `TESTING.md`, `HOME-TESTS.md` and `FEDORA-CHECKLIST-0.7.0.md`. The same point is then updated in one and stays old in another.
    - **Fix:** one job per file. `ROADMAP.md`: what is open and when. `HANDOFF.md`: state of today, one page. `FUTURE-DESIGN.md`: designs, including `PLANS.md` and `NEXT-FEATURES.md`. `TESTING.md`: all hand tests, including the other two. `OWNER-LIST-24-DEC.md` and the 0.7.0 checklist go away when their open points have moved. The ticks are the owner's, so ask before moving them.

19. **Two kinds of .NET set-up on GitHub** (S): `ci.yml` uses the version in `global.json`, `release.yml` and `site.yml` use `10.0.x`. So the release can be built with another version than the tested one. Part of the [release plan](PLAN-RELEASE.md).

20. **Leftovers** (S, ask first): GitHub still lists a workflow "Security & CI" from a Syncthing conflict file of October; the file is not on `main` any more. On the PC there are the local branches `move/*` and `move2/*`, and the local `main` is 141 commits behind.

## Looks double, but is not

Checked, so nobody has to look again:

- `SearchKey`, `SongKey`, `Parse`, `Build`, `Clean`, `Text` and about 90 other method names exist several times. They are private helpers with different jobs.
- `PathHelper.IsInside` and `PluginTrust.IsInside`: the second one is stricter on purpose (security, capital letters on Linux).
- The patterns that clean titles (`TrackNormalizer`, `SongFinder`, `VersionPicker`, `SpotifyExport`, `ReleaseFilter`): each answers another question, and each has its tests. Only `LastFmEnrichmentService` has two simple ones that `TrackNormalizer` could take over.
- `WeatherService`, `LyricsService`, `LocalAIService` beside the plugins: they ask the plugins and do not repeat them.
- `NetworkHosts` is used only by tests on purpose: it proves that `PRIVACY.md` is complete.
- The colours in `Themes/Colors.axaml` are there twice: light and dark.

## Suggested order

1. Items 1, 2 and 5: small, and each removes a way to go wrong. Good for 0.7.3.
2. Items 4, 7 and 13 to 15: an hour or two each, no risk. Good for 0.7.3.
3. Item 18, once 0.7.1 is out.
4. Items 9 and 12 in one commit, right after the release of 0.7.3, when no other branch is open. **Not before:** moving files now makes it harder to bring 0.7.1 and 0.7.2 onto `main`.
5. Items 6, 8, 10 and 11 only when that code is changed anyway.

## How it was checked, and what was not

- Scripts over all 1,128 text files: copied blocks of 8 or more lines, equal names, names used only once, namespaces against folders, which layer uses which, texts, styles, pictures. Every item above was then read in the code. The YouTube patterns of `YouTubeMetadataFetcher` and `LibraryService.Maintenance` were run with eight kinds of links; the other four were only read.
- **Not checked:** blocks that do the same with other words (a script does not find those), the inside of the tests, the website's CSS and JavaScript, and whether unused code is meant for something planned. Items 1 to 3 were not tried in the running app.
