# Plan and state of 0.7.2 (26-Dec-2026)

What is being built on `dev/v0.7.2`, in which order, what was found while checking the designs, and what is left. The designs are in [NEXT-FEATURES.md](NEXT-FEATURES.md), the steps in [guides/](guides/README.md).

**Nothing is committed** (owner, 26-Dec-2026): the changes are in the working folder. After each finished feature a patch with only that feature is saved in `Desktop\NullWave-0.7.2-patches`.

## State

| # | Feature | Guide | Visible | State |
|---|---|---|---|---|
| 0 | Corrections in the docs | - | - | done |
| 1 | Song history | [01](guides/01-song-history.md) | yes | **done.** 2736 tests pass, both builds without warnings; tried in the app: one row at 30 s, seconds saved when NullWave closes. Not tried by hand: holding Yes in the Clear window (tests cover the clearing), the card in Russian and dark |
| 2 | Lasting song keys | [15](guides/15-song-keys.md) | nothing to see | **done.** 2747 tests pass, both builds without warnings; tried in the app: 4 songs got a key about a second after the start. Not tried: unplugging the charger while it runs, a library of thousands of songs |
| 3 | Settings as a file | [16](guides/16-settings-file.md) | yes | **done.** 2763 tests pass, both builds without warnings; the row looks right in English, light. Not tried by hand: the two file windows and Undo (the tests cover writing, reading and undoing), Russian and dark |
| 4 | "A month ago" mix | [03](guides/03-month-ago-mix.md) | hidden | **done.** 2781 tests pass, both builds without warnings; tried in the app with made-up plays: 12 songs in the list, gone with `--release-view`. Not tried by hand: the list going away right after Clear (a test covers the list itself) |
| 5 | Follow a YouTube playlist | [02](guides/02-follow-playlist.md) | hidden | **done.** 2831 tests pass (the last one was added after the full run, together with a small fix), both builds without warnings. Tried in the app with two public lists (23 and 58 songs): following, adding, closing in the middle, the daily check, a dead link marked, dark, Russian, nothing at all with `--release-view`. Not tried: "Follow this playlist" after an import, the message after a week without a reading |
| 6 | Full-screen player | [08](guides/08-full-screen-player.md) | hidden | **done.** 2857 tests pass, both builds without warnings. Tried in the app: opened from a normal, maximized and full-screen window and closed with Esc, F11 and the button, each time back as before; timed lyrics, none, white cover, no cover, radio, light theme, Russian, controls gone after 3 s, nothing with `--release-view`. Pictures: `06-pictures` beside the patches. Not tried: an upright screen, a second screen, a real gamepad, 4K, reduced effects, the screen time-out, 30 minutes of memory use |
| 7 | System notifications | [05](guides/05-system-notifications.md) | hidden | **done.** 2881 tests pass, both builds without warnings. One real message shown by Windows and read back from its history, sent with the code of the app from a small test program. In the app: the switch, the message in front, the fallback into the window when Windows cannot show it, nothing with `--release-view`, media keys still register. A message from NullWave itself: shown in the Sandbox. Not tried: a click, Linux |
| 8 | Your own transition | [13](guides/13-own-transition.md) | hidden | **done.** 2912 tests pass, both builds without warnings. Tried in the app: window in English dark and Russian light, Listen, Save, the mark in the list, and a real change at 0:37 of a song set to end at 0:40, 5.5 s into the next one; nothing with `--release-view`. Not tried: how it sounds (the volume was 0), Linux, two songs with very different loudness |
| 9 | Yearly recap | [11](guides/11-yearly-recap.md) | hidden | **done.** 2943 tests pass, both builds without warnings; tried in the app with made-up plays: page and both pictures in Russian light and English dark, Georgian, Japanese and very long names, the playlist, Esc, gone with `--release-view`. The profile card saves the very same file as before. Not tried: a song with a cover on the picture, the other themes, Linux |

"Hidden" means `DevMode.ShowFutureFeatures`: only with `--dev`, and not with `--release-view`.

## Proposed commits

One per feature, when the owner says so.

| # | Text |
|---|---|
| 0 | `docs: plan and state of 0.7.2, corrections in the feature guides` |
| 1 | `feat: song history, saved on this device, with a switch and a clear button` |
| 2 | `feat: lasting song keys from the sound of a file, filled in the background` |
| 3 | `feat: save and load settings as a file, without anything personal` |
| 4 | `feat: "A month ago" smart playlist from the song history (hidden)` |
| 5 | `feat: follow a YouTube playlist, with new and vanished songs (hidden)` |
| 6 | `feat: full-screen player with cover and lyrics (hidden)` |
| 7 | `feat: system notifications for finished work, off by default (hidden)` |
| 8 | `feat: your own transition between two songs of a playlist (hidden)` |
| 9 | `feat: yearly recap with a picture to share (hidden)` |

## Decided by the owner (26-Dec-2026)

- Build everything that can be built and tested alone, as far as it goes. Song history, song keys and the settings file are for everyone, the rest stays hidden.
- Song history has its own table (design A) and a Clear button. New songs in a followed list are shown first. No system message at song changes. The recap ranks by plays. The full-screen player is design A, cover and lyrics.
- The other questions in [NEXT-FEATURES.md](NEXT-FEATURES.md) use the proposed answers.

## Decisions made while building

Each one with its reason; the owner can change them.

- Yearly recap: one card at the top of the profile's Activity tab, all year. It says "Your 2026" in December and January (in January for the year before), else "So far this year". "By itself" means only that name: no message, no window.
- Yearly recap: a song that exists counts under its name of today, a removed one under its saved name. A song added in the year counts as a discovery, also when the whole library was added that year.
- Own transition: removing a song from the library deletes its transitions, also when the removal is undone. A pair of a merged song goes to the one that stays, unless that one has its own.
- System notifications: a click only does what Windows does by itself; nothing is built for it. New songs in a followed list give no message, as decided for following. If a collected message is refused, the window shows the collected text, not every single one.
- Full-screen player: always white on dark, also in the light theme. The soft back is a very small copy of the cover, stretched, instead of a blur, which costs more. While it is open, only playback, volume and closing work from the keyboard and gamepad; the rest would change something behind it.
- Full-screen player: after Tab or the gamepad moved the focus, the controls stay until a click (the rule "never hidden while a control has the focus").
- The wave on the player bar now also starts when its window part is hidden at that moment; without this it stood still after the full-screen player closed.
- Following: "This video is not available" means blocked in this country, not gone (YouTube still knows the video); such a song is not marked. "This video is unavailable" is the answer for a video that does not exist; NullWave did not know that text, so failed downloads now give the right reason too.
- Following: a song without a file here gets no "gone" icon, because "you still have it" would be wrong. A song that failed counts as a try only when the whole run ends.
- Following: with 2 or 3 songs in a list, one or two gone at once already count as "too much" and are believed after 3 days.
- "A month ago": the time of the question was measured with 100,000 plays over five years: 20 to 34 ms, so nothing is kept in memory.
- Settings file: downloads, AI, language, backups and everything online stay out, only look, sound, playback, queue, sidebar and messages are in it. A wallpaper of your own is left out instead of being written as "none". Undo uses a copy in memory.
- Song keys: on battery the job stops until the next start instead of waiting; a new download also clears the key, because it can have the same path as the old file.
- Song history: the message after Clear comes from the real result; when deleting fails, it says so instead of "cleared".

## Last checks of the whole change (26-Dec-2026)

- **Upgrade, in the Windows Sandbox:** a 0.7.1 library with 31 songs opened in the new build: songs, their data, the folder and the settings unchanged, schema still 13, four new empty tables. 0.7.1 opens the same library again afterwards. Not covered: that library had no playlists and no listening time.
- **A system message from NullWave itself**, also in the Sandbox: shown by Windows and kept in its history, with the window minimised. Not tried: a click, Linux.
- **Final review: self-review**, by the same author as the code, so weaker than a fresh reviewer. No critical or important finding.

**Small things found, left as they are:**

- Following: a song that failed counts as a try only when the whole run ends; in a list of 2 or 3 songs, one or two gone at once wait 3 days.
- Full-screen player: after Tab or the gamepad the controls stay until a click.
- Own transition: undoing the removal of a song does not bring its transitions back. "Listen" pressed before the waveforms are drawn stops when they appear.
- System notifications: collected messages that Windows refuses come back as one summary. On Linux, a desktop that needs more than a second to answer could show a message that the window shows too.
- Song keys: a file FFmpeg cannot read is tried again at every start.
- Yearly recap: closing the profile while the recap is being worked out opens the recap the next time.

## Bugs found on the way, not touched

- Lyrics panel: the line being sung should be 18 % larger (`LyricsView.axaml`, `scale(1.18)`), but it has the same size as the others; only the colour changes. It is so in the side panel too, not only on the new page. For 0.7.1.
- Settings > General: after a change of the language with the page open, a heading of "Provider routing" was cut off ("Weathe"). Seen once, not looked into.

**Explained:** missing icons in the sidebar, avatar and messages on pictures of the `nullwave-dev` tools are a fault of the tool on a screen set to 125 %, not of the app. With `scale: 1` they are there.

## Tried in this pass

| Assumption | Result |
|---|---|
| A hash of only the sound ignores tags | Yes: MP3, FLAC, Opus (Ogg) and AAC (MP4) with another title, and MP3 with an ID3v1 tag at the end, keep the same value; another tone gives another. Covers and TagLib edits: tested in Task 2 |
| Public lists show deleted videos as `[Deleted video]` | **Not confirmed.** Fourteen public lists, about 2,790 entries, none deleted or private: YouTube seems to leave them out. The code works either way; that form itself is not checked against YouTube |
| With shuffle and an empty queue, the next song is known early | No: `PlaybackNavigator.PeekNext` returns null then |
| A playlist import makes a NullWave playlist | No: `ImportPlaylistAsync` only adds songs to the library |

## Gaps found, with the correction

**From the first pass**

| # | Guide | Gap | Correction |
|---|---|---|---|
| 1 | all | A `[0.7.2]` section in `CHANGELOG.md` breaks `DocsTruthTests.Changelog_top_version_matches_csproj` (the project is 0.7.1) | `## [Unreleased]`, which the test skips |
| 2 | 02 | `FailedDays` also counts days offline; after 3 a half-read list would be believed | Separate `ShortDays` (Task 5) |
| 3 | 02 | The daily check calls `EnsureConsentAsync`, which opens a window | Only a click may ask; the check needs `HasConsent() && DownloadsEnabled` |
| 4 | 04 | "Ask above 10" does not protect a small library | Also ask when all copies, or more than half, would go |
| 5 | 04 | A song's file cannot be reached (network drive off) | Leave the copy as it is |
| 6 | 05 | A collected message refused 10 s later is lost | `refused` callback (Task 7) |
| 7 | 05 | Not in front, a toast with a button would lose the button | A toast with an action always shows in the window too |
| 8 | 05 | Failures are summed up as "finished" | Counted separately |
| 9 | 06 | Owning the title song hides the whole new album | Ask "in the library" only for kind `single` |
| 10 | 08 | A new `KeyAction` shows in Help and the palette while hidden | See 28 |
| 11 | 09 | `~old-{id}.mp3` would be imported again as a new song | `~old-{id}{ext}.bak` |
| 12 | 09 | The new link can already belong to another library song | Do not swap; offer that song |
| 13 | 10 | Two buttons, but a toast has one | Toast: "Play"; "Never" on the settings card |
| 14 | 11 | Someone who first plays on 3 January 2028 would read "since 3 January" | `CountsFrom` = later of 1 January and the first play ever saved |
| 15 | 11 | Minutes exist since 0.6.6, plays since 0.7.2; the 50 plays could be radio | See 30; the 50 are music only |
| 16 | 13 | "Back to the general rules" comes after the flag is set | See 31 |
| 17 | keys | A whole-file hash changes with every tag edit | Hash only the sound |
| 18 | docs | Several files say there is no 0.7.2 branch; HANDOFF says 0.7.1 fills the song keys | Correct them |

**New in this pass**

| # | Guide | Gap | Correction |
|---|---|---|---|
| 19 | settings | A list of what to **leave out** is unsafe: `RecentWallpapers` holds paths, `SavedSearches` and `PinnedItems` are personal, `YtDlpBrowserCookies` would switch browser cookies on. A test by name misses all four | A list of what is **allowed**, with valid values; every setting must be decided |
| 20 | settings | "Numbers are limited as at a normal load" is wrong: loading has no limits. `BackupRetentionCount` or `QueueAutoFillSize` from a file would be taken as they are | The allowed list holds the range |
| 21 | settings | "Refresh like the reset does": the reset refreshes nothing | Refresh the settings page, say that a restart applies the rest |
| 22 | keys | 17 places set `Track.FilePath`; clearing the key in each will be forgotten somewhere | Once, in the setter of `Track.FilePath` |
| 23 | keys | A song removed, or given another file, while it is being hashed | Save only if the song is still in the library with the same file |
| 24 | 02 | The library refuses a song it has under another link. The entry then stays "new" forever | Match by link **and** by artist and title; put the existing song in the playlist, clear `Pending` |
| 25 | 02 | "Once in 24 hours" also after a failure: a laptop that starts without internet may never check | A failed reading is tried again after 3 hours; `FailedDays` grows at most once in 24 hours |
| 26 | 02 | An interrupted "add" saved in the download queue would import the **whole** list at the next start, removed songs too | `AddPendingAsync` never calls `_queue.AddPlaylist`; the entries are still `Pending` |
| 27 | 02 | With "add by itself", a song that cannot be downloaded is tried every day forever | Column `Tries`; after 3 only the button tries again |
| 28 | 08 | A hidden shortcut would still occupy `F` (`OwnerOf`), and `KeymapTests` expect every action to have a row | **No shortcut while hidden.** Button and palette entry only; the key comes when the feature is shown |
| 29 | 03 | History switched off a month ago: every favourite looks forgotten | Also `LastPlayed` must be empty or at least 30 days ago |
| 30 | 11 | Minutes from `ListeningSegments` are empty with the streak off and include radio | Minutes, days and busiest day come from the saved plays; the segments only give the longest streak |
| 31 | 13 | The case in 16 cannot happen: the next song is read and drawn in the same call, and unknown with shuffle and no queue | Drop step 6 of the guide; no code for it |
| 32 | 13 | "Silent files as the existing crossfade tests do": those tests have no such files | Make two short files with FFmpeg, as `EdgeSilenceTests` does |

## Not now

| Feature | Waits for |
|---|---|
| 04 Phone folder | a day with the owner's phone and Syncthing |
| 06 New songs from artists | Deezer's terms, 20 test artists, contracts 1.4 signed by the owner |
| 07 Quieter while friends talk | the owner tries Discord's Attenuation first |
| 09 Album version | the owner's count in the real library |
| 10 Music for games | the Steam value during a real game |
| 12 Wallpapers | the owner picks pictures and makes the repository |
| 14 Library sync | pairing on two real devices, an approved spec |
