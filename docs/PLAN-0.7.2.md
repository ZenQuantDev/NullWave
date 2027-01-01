# Plan and state of 0.7.2 (27-Dec-2026)

What is being built on `dev/v0.7.2`, in which order, what was found while checking the designs, and what is left. The designs are in [NEXT-FEATURES.md](NEXT-FEATURES.md), the steps in [guides/](guides/README.md).

**Committed and pushed** on 26 and 27-Dec-2026 (see `git log`). What comes next: [Next](#next-27-dec-2026). For each finished feature a patch with only that feature is also in `Desktop\NullWave-0.7.2-patches`.

**State, 01-Jan-2027: 0.7.2 is finished, apart from the owner's hand tests.** It has the fixes and the speed-up of 01-Jan-2027 (`0ca625a`, `7f7cd20`), the changelog without what 0.7.1 already fixes, and its release text ([RELEASE-NOTES-0.7.2.md](RELEASE-NOTES-0.7.2.md); its name "Impression, Sunrise" is a proposal).
Checked on Windows at `7f7cd20`: Debug and Release without warnings, 3,536 tests, 0 failed. Release about 31-Jan-2027, after 0.7.1: move onto `main` then, where the newer branch wins every conflict.
Moved to 0.7.3: `.m3u` playlists and the Syncthing page (`docs/PLAN-0.7.3.md` on `dev/v0.7.3`). Hidden features stay hidden until the owner has tried them.

## State

| # | Feature | Guide | Visible | State |
|---|---|---|---|---|
| 0 | Corrections in the docs | - | - | done |
| 1 | Song history | [01](guides/01-song-history.md) | yes | **done.** 2736 tests pass, both builds without warnings; tried in the app: one row at 30 s, seconds saved when NullWave closes. Not tried by hand: holding Yes in the Clear window (tests cover the clearing), the card in Russian and dark |
| 2 | Lasting song keys | [15](guides/15-song-keys.md) | nothing to see | **done.** 2747 tests pass, both builds without warnings; tried in the app: 4 songs got a key about a second after the start. Not tried: unplugging the charger while it runs, a library of thousands of songs |
| 3 | Settings as a file | [16](guides/16-settings-file.md) | yes | **done.** 2763 tests pass, both builds without warnings; the row looks right in English, light. Not tried by hand: the two file windows and Undo (the tests cover writing, reading and undoing), Russian and dark |
| 4 | "A month ago" mix | [03](guides/03-month-ago-mix.md) | hidden | **done.** 2781 tests pass, both builds without warnings; tried in the app with made-up plays: 12 songs in the list, gone with `--release-view`. Not tried by hand: the list going away right after Clear (a test covers the list itself) |
| 5 | Follow a YouTube playlist | [02](guides/02-follow-playlist.md) | hidden | **done.** 2831 tests pass (the last one was added after the full run, together with a small fix), both builds without warnings. Tried in the app with two public lists (23 and 58 songs): following, adding, closing in the middle, the daily check, a dead link marked, dark, Russian, nothing at all with `--release-view`. "Follow this playlist" after an import was tried later ([full test](#full-test-26-dec-2026)). Not tried: the message after a week without a reading |
| 6 | Full-screen player | [08](guides/08-full-screen-player.md) | hidden | **done.** 2857 tests pass, both builds without warnings. Tried in the app: opened from a normal, maximized and full-screen window and closed with Esc, F11 and the button, each time back as before; timed lyrics, none, white cover, no cover, radio, light theme, Russian, controls gone after 3 s, nothing with `--release-view`. Pictures: `06-pictures` beside the patches. Not tried: an upright screen, a second screen, a real gamepad, 4K, reduced effects, the screen time-out, 30 minutes of memory use |
| 7 | System notifications | [05](guides/05-system-notifications.md) | hidden | **done.** 2881 tests pass, both builds without warnings. One real message shown by Windows and read back from its history, sent with the code of the app from a small test program. In the app: the switch, the message in front, the fallback into the window when Windows cannot show it, nothing with `--release-view`, media keys still register. A message from NullWave itself: shown in the Sandbox. Not tried: a click, Linux |
| 8 | Your own transition | [13](guides/13-own-transition.md) | hidden | **done.** 2912 tests pass, both builds without warnings. Tried in the app: window in English dark and Russian light, Listen, Save, the mark in the list, and a real change at 0:37 of a song set to end at 0:40, 5.5 s into the next one; nothing with `--release-view`. Not tried: how it sounds (the volume was 0), Linux, two songs with very different loudness |
| 9 | Yearly recap | [11](guides/11-yearly-recap.md) | hidden | **done.** 2943 tests pass, both builds without warnings; tried in the app with made-up plays: page and both pictures in Russian light and English dark, Georgian, Japanese and very long names, the playlist, Esc, gone with `--release-view`. The profile card saves the very same file as before. Not tried: a song with a cover on the picture, the other themes, Linux |
| 10 | Phone folder | [04](guides/04-phone-folder.md) | hidden | **built, not properly verified** (owner, 26-Dec-2026): one first try with the owner's phone and Syncthing, playlists did not work ([what comes next](#phone-what-comes-next-26-dec-2026)). Tried in the app with a copy of a real library (100 songs copied, titles and lists changed). Not tried: a phone with Syncthing, Russian and dark |
| 11 | Album version | [09](guides/09-album-version.md) | hidden | **done, lengths from MusicBrainz since 26-Dec-2026** (right for 7 of 9 public songs, two got only "busy"). Tried in the app with public songs: swap while playing, undo, dark, Russian, the count in Maintenance. Not tried: the owner's library |
| 12 | Music that learns your game | [10](guides/10-game-music.md) | hidden | **done.** Tried in the app with Steam's number set by hand. A real start of tModLoader was tried later ([full test](#full-test-26-dec-2026)). Not tried: Linux, "Start with the game" with a real start |
| 13 | Quieter while friends talk | [07](guides/07-quieter-while-talking.md) | hidden, Windows | **built, not properly verified** (owner, 26-Dec-2026): never run with a real Discord call. Tried in the app with a quiet tone from another program: down, and back after 1.5 s; no measurable load. Not tried: a real call, two sound devices, unplugging, sleep |
| 14 | New songs from your artists | [06](guides/06-new-songs-from-artists.md) | hidden | **done, with MusicBrainz.** Tried in the app with public artists: the question which one is meant, two real new releases with covers, "Not interested", "Listen or add". Not tried: dark, Russian, small artists |
| 15 | Downloadable wallpapers | [12](guides/12-wallpapers.md) | nowhere yet | **only the code.** Tried in a throwaway copy of the app with a made-up signed list: list, previews, download, set, remove. Pictures, repository, address and signature are missing |
| 16 | Library sync | [14](guides/14-library-sync.md) | hidden | **built, not properly verified** (owner, 26-Dec-2026): never run with two real devices. Tried with two copies of NullWave on this PC: pairing, preview, first sync both ways, by itself within a minute, a conflict in the settings, a playlist deleted on one side, one of them offline, Russian, black theme, nothing with `--release-view`. A look for changes takes 30 to 60 ms with 5,000 songs, the first sync under a second. Not tried: two real devices, Linux |
| - | Spotify plugin | [17](guides/17-spotify-plugin.md) | - | **dropped** by the owner (26-Dec-2026), replaced by 18 |
| 17 | Free sources instead of Last.fm | [18](guides/18-free-sources.md) | yes | **done** (26-Dec-2026), all 4 tasks. 20 public songs: 19 with tags. Tried in the app: photos with credit (light, dark, Russian, offline), similar artists, Spotify song and album link. Also fixed: no Spotify link worked at all. Not checked: the tooltip in the profile by hand, a run over a large library. |
| 18 | Playlists from Spotify's data file | [19](guides/19-spotify-playlists-file.md) | hidden | **done except the owner's try in the app**, tasks 1 to 3 (26-Dec-2026). A real file was read on 01-Jan-2027 without changes to the code: 4 playlists with 188 songs and 23 liked songs, none skipped. 30 new public songs: 27 found, none wrong. Tried in the app with made-up files: 3 playlists with search, 30 playlists with 3,000 songs, Stop, consent refused, dark, Russian. Not checked: hundreds of searches in one go. |

After the 16 features: 3222 tests passed then; now 3448 ([review](#review-on-fedora-27-dec-2026)).

With `--dev --release-view`, every switch of 10 to 14 on and an artist due: nothing in the settings, no request, no file, no line in the log.

"Hidden" means `DevMode.ShowFutureFeatures`: only with `--dev`, and not with `--release-view`.

## Review on Fedora (27-Dec-2026)

Debug and Release build without warnings and all 3448 tests pass on Fedora. Then four readers (Claude, without the history) read the 0.7.2 code against `dev/v0.7.1`. **Fixed on 27-Dec-2026**, each with the test named in "State" where there is one; "Open" says what is left. A fresh review of the fixes then found seven more gaps: four fixed (the locked keyring, future play times, and two phone folder cases), one half fixed (see R10), two left (see R5; and with a partly read library the sync and follow buttons do nothing without saying why). R16, found while fixing: the full-screen player could be opened although it is hidden; fixed, no test. 3467 tests pass on Fedora (`Five_failures_in_a_row_stop_the_search` failed once in one full run, passed in the next; not looked into). Nothing was tried in the running app or on two devices. A second round the same day fixed what was left open in the two tables and in "Small things" below; 0.7.2 still was not tried on two devices. A fresh review of that second round found eight more problems (playlist save, a stuck old backup, lost and doubled synced plays, two phone folder link cases, two queue cases); all are fixed or noted below. 3523 tests pass. "Checked" means the lines were read a second time before fixing.

**Library sync (hidden). Back up both libraries before the two-device test.**

| # | Problem | Where | Checked | State |
|---|---|---|---|---|
| S1 | "Keep mine" and "take theirs" do not look at a partly read library: they can note unread songs as taken out and save playlists without them. Nothing is sent while the library is partly read; whether it reaches the other device later was not traced | `SyncService.KeepMine`, `Answer` | the missing check | Fixed. `No_question_is_answered_while_the_library_is_only_partly_read` |
| S2 | A synced rename or new list can give two playlists one name (`UseSynced` skips `FreeName`); the next start merges them and deletes one, and that deletion syncs too | `PlaylistService.UseSynced`, `Deduplicate` | yes | Fixed. `A_rename_that_gives_two_playlists_one_name_keeps_both_after_a_restart`. With sync, two playlists of one name are no longer merged, also after sync is switched off |
| S3 | A favorite can be written back although "Favorites" is not ticked, from an old row | `SyncService.ChangeLocked` | yes | Fixed. `A_favorite_is_not_written_when_favorites_are_not_synced` |
| S4 | A restored backup goes unnoticed when this device only received changes since it, so the next sync can remove the restored songs again without a preview (guide 14 promises the opposite) | `SyncService.Load` | the check only | Fixed. `A_backup_from_before_changes_that_only_came_in_is_noticed` |
| S5 | Duplicates joined before the sync service exists are not noted, so the other device is asked to delete its song | `SyncService` constructor, `DevicesViewModel.Sync` | yes | Fixed. `Sync_is_made_at_the_start_when_it_is_on_or_joined_songs_would_go_unnoticed`. The device key is now read at start when sync is on; not with a locked keyring |
| S6 | Small: play counts can double when both devices join the same duplicates; a "last played" in the future (wrong clock) wins for ever; `LoadSync` does not notice a partial read | `SyncBook.cs`, `SyncBook.Merge.cs`, `DatabaseService.Sync.cs` | no | Fixed. `A_last_played_in_the_future_is_not_taken_over`, `Plays_do_not_double_when_both_devices_join_the_same_copies`, `A_sync_table_that_is_read_only_in_part_is_not_used`. Sync now records joined songs in a new table (`SyncJoined`); libraries already synced with a test build count **all** synced plays twice after this change (there is no migration; sync is hidden, so no user has one). Do the two-device test with libraries that were never synced |

**Everything else**

| # | Size | Problem | Where | Who sees it | Checked | State |
|---|---|---|---|---|---|---|
| R1 | important | Loading a settings file (or Undo) leaves the equalizer sliders old; moving one writes all the old values back | `SettingsViewModel.UseSettings` needs `ShowEqualizerBands()` | everyone | yes | Fixed. `Equalizer_sliders_show_the_loaded_values` |
| R2 | important | With a partly read library, the daily check of a followed playlist can rewrite it without the unread songs, or download one again | `FollowService.CheckDueAsync`, `AddPendingAsync` | hidden | yes | Fixed. `With_a_partly_read_library_no_followed_playlist_is_touched` |
| R3 | important | Linux: a game can count as running after it closed, when a helper it started stays open | `SteamGames.cs` | hidden | yes | Fixed: the game must be in the command line of Steam's `reaper`. `A_program_the_game_left_behind_is_no_running_game`; tried with Terraria on Fedora |
| R4 | small | Loading a settings file: sidebar collapsed, effects level and large lyrics apply only after a restart | `UseSettings` | everyone | no | Fixed. Effects level: `A_loaded_effects_level_is_applied_at_once`; sidebar and lyrics size have no test |
| R5 | small | When one transaction of the background writer fails (disk full, lock), the whole batch (up to 500 song saves) is dropped without a retry; before 0.7.2 it was one song | `DatabaseService.cs`, the background writer | everyone | yes | Fixed. `One_song_that_breaks_the_transaction_does_not_lose_the_other_queued_saves`. While the database is locked or the disk full, the saves wait and are tried again (`Waiting_for_the_queued_saves_gives_up_when_the_database_stays_locked`); they are lost only if NullWave closes before it can write (one row that always fails also holds back the saves behind it, see "Left as they are") |
| R6 | small | A file path with the song name is logged as a warning when Rebuild cannot move a file | `LibraryService.Rebuild.cs` | everyone | no | Fixed, no test |
| R7 | small | Start-up clean-up of swaps reads the whole list of linked files once per song folder; slow with many folders (not measured) | `SongFileSwap.CleanUp` | hidden | no | Fixed, no new test |
| R8 | small | Phone folder: the "remove these?" question can remove more songs than it listed, if more left the library meanwhile | `MainViewModel.AskPhoneRemovalAsync` | hidden | no | Fixed. `Only_the_copies_that_were_asked_about_leave`, `A_chosen_artist_that_goes_while_the_question_waits_is_asked_about_too` |
| R9 | small | Phone folder: saving "Send to phone" while a drive is offline forgets the chosen artists and playlists on it | `PhoneExportViewModel` | hidden | no | Fixed. `Saving_again_keeps_choices_whose_files_are_out_of_reach` |
| R10 | small | Phone folder, Linux: without a trash tool a removed copy moves to `.trash` inside the folder and is synced to the phone | `ExportService.PhoneSync`, `RecycleBin` | hidden | no | Fixed. `A_removed_copy_is_not_parked_inside_the_synced_folder`, `A_copy_that_is_changed_during_the_run_is_not_removed`. Without a trash tool the copy is now deleted for good. A copy that joins the library during a run, also through symlinks, is not removed (`A_copy_that_joins_the_library_during_the_run_is_not_removed`); a rename in the same run can still move it |
| R11 | small | Phone folder, Linux: a rename that only changes letter case can leave a copy that is never updated again | `ExportService.PhoneSync` | hidden | no | Fixed. `A_rename_that_only_changes_case_does_not_take_another_file_name` |
| R12 | small | Linux notifications: each one can block the window for 1 s when the service does not answer; the connection is not always closed; a click does nothing | `LinuxToastSink`, `NativeToastQueue` | hidden | no | Waiting and closing fixed (`A_desktop_that_does_not_answer_is_hung_up_on_and_left_alone_for_a_while`). A click shows the window (`A_click_on_our_message_is_reported`); not tried with a real click |
| R13 | small | The screen stays on when the full-screen player is minimized while music plays | `MainViewModel.cs` | hidden | no | Fixed, no test; not tried on a desktop |
| R14 | small | `PRIVACY.md` does not mention the saved followed lists, the phone folder, the copy of the settings made before a file is loaded, or that cover pictures come from `archive.org` servers behind `coverartarchive.org` (not tested) | `PRIVACY.md` | everyone | no | Fixed |
| R15 | trivial | `api.listenbrainz.org` is still marked "needs a key"; a `// Deezer` comment is left; `plugins/NullWave.Plugins.Deezer/` on the Windows or Fedora disk holds only build output | `NetworkHosts.cs`, `TrackSource.cs` | - | no | Fixed. The Deezer folder on disk is left |

On Linux the look for a running Steam game (noted above) also runs on the window's thread at every counted play.

**Not read:** most tests, several XAML files, the COM and WinRT details, and code that 0.7.2 did not change. The app was not started.

## Waits for the owner

1. **Deezer is out** (owner, 26-Dec-2026; before: its [terms](https://developers.deezer.com/termsofuse) allow only approved developers). Left for the owner: 0.7.0 and 0.7.1 still have the plugin. Take it out of the signed store list **before** it is published with 0.7.1, or it goes out once more. Artist photos now come from Wikipedia. MusicBrainz 1.2.0 and Last.fm 1.0.1 must be signed for the store.
2. **Try by hand:** `TESTING.md`, part 9. First the phone folder, a real Discord call and a real game.
3. **Quieter while friends talk:** is Discord's own Attenuation enough? Then this one can go.
4. **Wallpapers:** 39 are chosen (all of [the 40](https://claude.ai/artifact/GopDGyRfdU4aGvk4kJVhw6) except number 15). Ready in `Desktop\NullWave-wallpapers`: files, previews, `SOURCES.md` and the list. Left for the owner: make the repository, sign the list.
5. **Library sync:** the rules are approved and it is built. Left: two real devices for a week, with a backup of both libraries before.
6. **Playlists from Spotify:** the real file reads well (01-Jan-2027). Try the import in the app with `--dev`, then decide whether everybody gets it ([guide 19](guides/19-spotify-playlists-file.md)).
7. **Take a look** at everything under "Decisions made while building", which was decided without the owner.

## Next (27-Dec-2026)

**Done on the Fedora laptop, 27-Dec-2026:** all documents read and cleaned up; the 0.7.2 code reviewed and its findings fixed ([review](#review-on-fedora-27-dec-2026)); the bugs left open after 0.7.0 fixed ([FEDORA-BUGS.md](FEDORA-BUGS.md)); game detection tried with Terraria; the version set to 0.7.2.

**Can be done next without the owner's hands:**
- A logo in the Linux dock for the portable `tar.gz` and for a run from the source folder: GNOME shows a gear, because only the AppImage writes a `.desktop` file (seen by the owner from the source folder; the `tar.gz` by reading the code).
- The points under "Left as they are" in the review, if wanted.
- Done on 01-Jan-2027: the fixes that 0.7.1 needs too are in `dev/v0.7.1` (`docs/PLAN-0.7.1-FIXES.md` on that branch).

In this order. Nothing here is started without the owner's word. Before any hand test of sync: back up both libraries, and use libraries that were never synced.

1. **The owner tries the last fixes:** [TESTING.md](TESTING.md), part 9, "Check these first". Not tried by anyone: a SoundCloud short link against the real site, a click on a real Linux notification, the larger lyrics line and the dropped row on screen, anything of this on Windows.
2. **0.7.0 is released** (01-Jan-2027).
3. **Before 04-Jan-2027**, while the owner has time: try the Spotify import; then the phone folder with Samsung Music, a real Discord call, a real game, library sync on two devices (backups first), the wallpapers repository, and signing MusicBrainz 1.2.0 and Last.fm 1.0.1 (after that, take `nullwave-store.key` out of the project folder again).
4. **Moved to 0.7.3:** `.m3u` playlists for the phone (after the phone test) and a short Syncthing page in Help.
5. **Left to look into:** the MusicBrainz plugin's `JsonReaderException` (the plugin catches it and goes on; not seen again on 01-Jan-2027); games outside Steam; a choice of full-screen backgrounds; Fedora.
6. **0.7.1, about 18-Jan-2027:** Deezer out of the signed list before it is published; pairing stays hidden (owner, 01-Jan-2027).
7. **0.7.3:** send songs straight to a phone over USB.

## First hand test (26-Dec-2026)

The owner tried the full-screen player, song history, notifications and speed. Fixed or added after it (the layout stays):

| Finding | What was done |
|---|---|---|
| A cover changed while its song played stayed old in the player and the full-screen player | The player follows the song's cover. Everyone |
| Lyric lines changed late | They light up 0.35 s earlier. A song whose lyrics have wrong times stays wrong. Everyone |
| "Tell me about new songs" gave up when MusicBrainz was busy | A "Try again" button in the same question |
| Full-screen player: no animation in or out, or between songs | The page fades in and out; cover, background, names and lyrics fade from song to song |
| Found while testing: new lyrics stayed scrolled where the last song was | The list starts at the top. A removed scroll animation kept holding its position. Everyone |
| Full-screen player: shuffle, 10 s skips and repeat missing | Added |
| Full-screen player: plain lyric lines | Bold, more room, a soft glow on the sung line, sung lines fainter |
| A warning in the log on the Artists page | Gone |

On the Minimal effects level (NullWave picks it on battery) there is still no motion and no background, as everywhere else.

**Seen in the log:** the window stopped answering for 2 to 6 seconds a few times while several downloads ran. Fixed in 0.7.3 (01-Jan-2027): reading the output of each yt-dlp and ffmpeg blocked two threads of the shared pool, and a few at once took them all. `ProcessRunner` now reads on threads of its own; with five songs at once the longest wait fell from 12.6 s to 1.2 s (Debug build, Windows), and was 0.9 s in a Release build. Not checked on Linux. **Not fixed yet:** the YouTube API answered "BadRequest" to every request (probably the saved key).
**Open:** games outside Steam are not detected; a choice of backgrounds for the full-screen player.

## Full test (26-Dec-2026)

On the owner's development library (backup first) and a throwaway copy, after the first hand test.

**Worked:** the app's smoke test (78 steps); full-screen player (every button, fades between two covers, mouse wheel on the lyrics); game detection with a real start of tModLoader; settings as a file with Undo; "Send to phone" (231 songs); artist photos and "Fans also like"; quieter while another program makes sound; recap (too few plays, says so); follow a playlist, also from the message after an import; album version with swap and Undo; follow an artist; Spotify's file (made up).

**Found and fixed:** the album version list offered a stranger's "Acoustic" channel first and the artist's own upload last; a busy MusicBrainz was reported as "does not know how long this song is".

**Seen, not changed:** while many new songs are looked up, MusicBrainz answers "busy" and other questions to it wait longer than the 8 s limit.

**Not run again:** library sync, your own transition, "A month ago", clearing the song history (their code has not changed since they were tried). Linux.

## Decided by the owner (26-Dec-2026)

- Build everything that can be built and tested alone, as far as it goes. Song history, song keys and the settings file are for everyone, the rest stays hidden.
- Song history has its own table (design A) and a Clear button. New songs in a followed list are shown first. No system message at song changes. The recap ranks by plays. The full-screen player is design A, cover and lyrics.
- The other questions in [NEXT-FEATURES.md](NEXT-FEATURES.md) use the proposed answers.

## Decisions made while building

Each one with its reason; the owner can change them. How 10 to 15 differ from their guides is at the top of each guide. The ones that matter most:

- The six "waiting" features were built although their first step (phone, call, game, count) was still open, because the owner asked for all of them (26-Dec-2026). They stay hidden, so nobody gets them untested.
- Library sync: a song taken out of a playlist, or a favorite removed, on one device only is a normal change and is made on the other one too, without a question. Of two new places in a playlist the newer one counts. A song that was moved here and taken out there stays.
- Library sync: "Delete here too" puts NullWave's own downloads into the recycle bin; the user's own files stay where they are. There is "Keep all as they are here", but no button for the opposite, because it could delete a lot at once.
- Library sync: the language, song history, folders, covers and pins of playlists are not synced. Settings go in four groups. A change made here is noticed after at most a minute.
- Library sync: songs without a known length are asked about, one by one.
- Phone folder: up to 10 songs that left the library leave the folder without a question, as the design says. On a stick without a recycle bin they are deleted for good.
- Phone folder: a playlist deleted in NullWave also leaves the folder, unless its file was changed there.
- Album version: "Maybe another recording" can be used after listening, or with a second click.
- Games: "Never" stops the offers, but the plays still remember the game. Forgetting a game asks first.
- Quieter: switched on without a chosen app it picks Discord. The limit for "talking" is a first guess.
- New songs: MusicBrainz instead of Deezer, because of Deezer's terms. At first nothing is shown, only what comes out after following. Stopping needs no question and forgets what was found.
- Wallpapers: removed downloads do not go to the recycle bin, they can be downloaded again.
- Yearly recap: one card at the top of the profile's Activity tab, all year. It says "Your 2026" in December and January (in January for the year before), else "So far this year". "By itself" means only that name: no message, no window.
- Yearly recap: a song that exists counts under its name of today, a removed one under its saved name. A song added in the year counts as a discovery, also when the whole library was added that year.
- Own transition: removing a song from the library deletes its transitions, also when the removal is undone. A pair of a merged song goes to the one that stays, unless that one has its own.
- System notifications: a click brings NullWave to the front (added after the owner's second hand test; not tried with a real click). New songs in a followed list give no message, as decided for following. If a collected message is refused, the window shows the collected text, not every single one.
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
- **Reviews by a fresh reader** (a second Claude without the history), twice: over 0 to 9 and over 10 to 15.
  - 0 to 9: one important and eight small findings. All fixed but one, below.
  - 10 to 15: one critical, four important and nine small ones. Fixed, each with a test that failed first: a crash in the middle of a swap could cost the song its file; a plugin could choose where a cover is saved; the phone folder could remove a copy the library itself had begun to use; the swap ignored the chosen format; Steam's number was believed after Steam had crashed; tags lost without a word; full volume at every song change during a call.
  - Fixed afterwards, also with tests: an unknown kind of release, "Send to phone" by hand into a folder that updates itself, timers after "Reset preferences", a wallpaper path written with forward slashes, closing the profile while the recap is worked out. Without a test: the recycle bin helper writes paths only at the level Debug. The rest is below.

**Small things found.** Fixed 27-Dec-2026, each with a test: a playlist changed by hand with a partly read library keeps the songs that were not read; undoing the removal of a song brings its transitions back (in the same run of NullWave); "Listen" no longer stops when the waveforms appear; the sync and follow buttons say why they do nothing then.

Left as they are:

- Song history: writing happens on the UI thread and can wait for the database during a backup.
- New songs: no check for battery (one request per artist a day).
- Quieter: some Windows sound objects are released late, by the garbage collector.
- Following: a song that failed counts as a try only when the whole run ends; in a list of 2 or 3 songs, one or two gone at once wait 3 days.
- Full-screen player: after Tab or the gamepad the controls stay until a click. On purpose: whoever uses the keyboard must see where they are.
- System notifications: collected messages that Windows refuses come back as one summary. On Linux, a desktop that needs more than a second to answer could show a message that the window shows too.
- Song keys: a file FFmpeg cannot read is tried again at every start.
- The copies `before-sync-*` and `settings-before-import-*` in `backups` are never cleared away. There is one per first sync or import.
- Previous in a playlist keeps what was taken out, but still builds the queue anew, so an order made there by hand is lost.
- Database writer: it stops at the first save that fails and tries again in the same order; with a full disk it logs about twice a second. A backup made while saves are waiting does not include them and does not say so.
- Sync (hidden): saving can hold the window for up to 10 s while the database is locked; songs joined while sync is off, or when that save fails, can count twice later; each play row of a song that is not here looks through all joins.
- "Reset all preferences" keeps paired devices, so with settings sync on the default settings go to the other devices.
- A SoundCloud short link that answers with a broken address shows a general error.

## Audit of the five commits (26-Dec-2026)

Seven passes. Twenty-seven problems, each shown by a failing test first, then fixed; and one wrong word in a Russian text. The third pass also went through all documents; the fourth to seventh were about [speed](#speed-26-dec-2026). In the fifth to seventh a fresh reader (a second Claude without the history) read the changes: nothing critical; in the sixth two important findings (both in the phone folder) and three small ones, all fixed; in the seventh two small ones, one fixed, the other is as designed (jumping past the end of an own transition changes the song at once, [guide 13](guides/13-own-transition.md)).

| Problem | Fix |
|---|---|---|
| Playlists that were read only in part were not noticed (SQLite ends such a read without an error), so sync and following took them for deleted | `LoadPlaylists` counts the rows, as `LoadAll` does, and sets `LoadFailed` |
| With an unreadable library, every followed playlist was forgotten at the start | `FollowService.Start` clears nothing then |
| With a library read in part, the missing songs left the phone folder | No run by itself, and a run by hand removes nothing |
| With an unreadable library, the clean-up after a crash threw away files that belong to a song | `SongFileSwap.CleanUp` does nothing then |
| Closing "Find the album version" during the swap lost the message with Undo | The window stays open for that moment |
| First sync: what changed on the other device while the preview was open did not arrive | One more sync by itself after the yes |
| A senseless song length from the other device stopped the sync; 1:15:00 was shown as "15:00" | Lengths are checked, and shown with hours |
| "Keep all as they are here" ran once per question: 2.5 s for 100 questions and 4,000 songs, the window frozen | All in one go: 0.8 s, one refresh |
| An own transition over half of a short song was ignored when the song measured a hair shorter | The check that was made when saving is not asked twice |
| Second pass: with songs that could not be read, the start merged playlists of the same name and deleted one of them with its songs | `PlaylistService` merges nothing then |
| Second pass: with a library read in part, "Sweep orphaned files" moved files that belong to a song, and "Repair paths" could give them to another song (since 0.7.1) | Both do nothing then |
| Second pass: a phone folder on a FAT stick stood still after the clock change, because Windows then reads every file time an hour off | A gap of exactly one hour counts as the same time. Not tried on a real stick |
| Second pass: leaving the wallpaper page while the small pictures of "Download more" loaded left grey tiles until the next start | The list closes then, and its button is there again |
| Third pass: a song that got another recording under the same file name ("Find the album version", mp3 for mp3) stayed the old one on the phone until NullWave started again | The phone folder also looks at the length of a song |
| Third pass: with automatic backups off, a damaged library was replaced by the copy from the last update, although the copy made before the first sync was newer | `before-sync-*` counts like the other copies NullWave makes |
| Third pass: "Wipe everything" left downloaded wallpapers behind in a data folder the user chose | They go into `wallpaper-catalog`, the name the wipe already knew. The user's own folder `wallpapers` stays |
| Fourth pass: a folded "AI Playlists" folder opened by itself whenever a playlist changed | The sidebar keeps its rows and changes only what is different |
| Fourth pass: "A feat. B" was split into "A" and ". B": in the song details, in the recap, and in the tags written into music files. Older than 0.7.0, so 0.7.0 and 0.7.1 have it too | The dot belongs to "feat." (`TrackNormalizer`). Files tagged before keep the dot until their tags are written again |
| Fifth pass: while a song was dragged and the list scrolled, another song looked like the dragged one | `RowDrag` marks the dragged song again on every step |
| Fifth pass: with a library read in part, the playlist files in the phone folder were written without the songs that were not read | They are left alone then |
| Fifth pass: after a change of the language, texts on seven settings pages kept the width of the old language and were cut off until the page was opened again. Older than 0.7.2 | `AutoFitPanel` measured every card twice, first at a trial width; now at the real one |
| Sixth pass: when the artist of a song was changed while the phone folder was being filled, the copying ended with an error | The folder name is worked out for the song as it is at that moment |
| Sixth pass: a tag changed during the copying never reached the phone until something else changed | What the folder should look like is noted before the copying, for the whole run and for each song |
| Sixth pass: in the full-screen player the controls could stay visible, because a timer may come a few milliseconds early | The timer is set again for the rest of the time |
| Sixth pass: "The Band" and "The Music Channel" counted as the same name when a song was looked for on YouTube, so a wrong song could be taken | A name of which nothing is left counts as unknown |
| Sixth pass: after a cut connection up to 16 MB of sync data stayed in memory for each device | It goes with the connection |
| Seventh pass: a followed playlist that its owner had really made much shorter got new songs only every fourth day | Once the shorter list is believed, it stays believed until YouTube was asked about all its missing songs |

## Speed (26-Dec-2026)

Measured on the Windows laptop with a made-up library of 5,000 songs and 60 playlists, before and after, same data. Start: the packed Windows release, median of several starts. The rest: a test program that draws the real window without showing it.

| What | Before | After | Cause and fix |
|---|---|---|---|---|
| Start, first picture | 3.95 s | 1.71 s | Windows was the only package without precompiled code (`PublishReadyToRun` in `build-release.ps1`; the package grows by 34 MB); and the sidebar built 3,071 controls, now 667 |
| Start, processor time | 6.7 s | 2.7 s | the same |
| Any change of a playlist (sidebar) | about 1,100 ms | about 6 ms | All rows were thrown away and built again. `SidebarRows.Sync` changes only what is different, and only rows in sight are drawn |
| Rename / delete a playlist, all in all | 785 / 840 ms | 10 / 20 ms | the same |
| Scroll a song list by one page | 150 ms | about 50 ms | Avalonia builds each row anew. `KeptRow` hands the controls of a row to the next song, and `KeptList` keeps them attached, so their styles are not worked out again |
| Song list with new contents (another page, a search) | 186 ms | about 48 ms | the same |
| Import of 200 songs with the library open: share of the time the window is busy / longest stop | 46 to 50 % / 176 to 214 ms | 13 to 14 % / 38 to 69 ms | Every song refreshed the whole library. `RefreshPace` waits up to a second while many songs come in; a single change still shows after 0.12 s |
| Adding one of these songs | 5.7 to 6.0 ms | 1.6 to 2.1 ms | The list used to find duplicates was built anew after each change; now only the changed song is replaced |
| Open one artist (20,000 songs) | 82 ms | 2.3 ms | The key of an artist was worked out for each song each time; it is remembered now (`TrackCollections`) |
| Page with all artists / albums | 23 / 61 ms | 2 / 17 ms | the same |
| Go to Albums / Artists / the library (processor time, with the fade) | 344 / 290 / 219 ms | 188 / 195 / 165 ms | A page that was left lost its styles, and all were worked out again when it came back. `KeptPages` keeps the pages attached; it also starts endless loading bars again, which Avalonia stops when a page leaves the window. What is left is mostly drawing the fade |
| First sync of two libraries with 20,000 songs each: finding the pairs | 600 to 690 ms | 143 to 155 ms | For each song all pairs found so far were searched (`SyncBook.LinkSongs`) |
| Look whether the phone folder is up to date (5,000 songs), window blocked | 11 to 14 ms | 0.2 ms | It runs in the background now. It comes after every counted play |
| Genre shares on the profile (20,000 songs) | 41 ms, 81 MB | 3 ms, 14 KB | One look-up instead of a search through all keywords per tag (`TagTaxonomy`) |
| Playlists from a file: finding the songs of 100 lists with 100 songs each in a library of 20,000 | 4.8 s | 0.05 s | The library was read anew for each list, and each unknown song searched all of it. Now one index serves all lists (`M3uImporter.MatchAll`). Same songs found |
| Playing in a minimized window: processor time of NullWave itself per second | about 33 ms | about 21 ms | The wave in the player went on moving (`WaveSeekBar`). VLC and the sound output need about 40 ms more, so the total (about 80 ms) hardly changes |

**No gain:** the change to one font, and measuring the settings cards once instead of twice (this one only fixes the cut-off texts).

**Measured and left alone:**
- Playing in a minimized window: the position of the song still wakes the drawing four times a second (about 16 ms of processor time per second). Paused, NullWave needs about 3 ms.
- What is left of scrolling (about 50 ms a page) is placing and drawing: 21 ms of it is layout, a third of that text.
- Settings > Appearance takes about 400 ms to open, the other settings pages 20 to 120 ms. The profile window takes about 500 ms.
- Going to Radio (about 160 ms), selecting a song (about 150 ms), the queue panel (about 125 ms) and one more letter in the search (about 80 ms) have no single cause; much of it is drawing.
- The look for sync changes takes about 45 ms with 5,000 songs, once a minute and only while an own device is connected.
- Joining many duplicates while sync is on saves the sync table once per song (an estimate: about 10 s for 500 pairs and 20,000 songs, in the background). Saving once at the end would be faster, but if NullWave were closed in between, the other device would take the joined songs for deleted.
- On Linux the look for a running Steam game reads all processes at every counted play. Not measured, there is no Linux here.
- "A month ago" needs 75 to 90 ms per change with 50,000 saved plays. It is hidden; look again before it is shown.
- Importing a song (3 to 10 ms) and saving a playlist of 3,000 songs (13 to 22 ms) are fast enough.

**One font (owner, 26-Dec-2026):** everything in the app is Inter now, also codes, paths, logs and keys. It was packed before but never used: the name "Inter" was not found, so Windows showed Segoe UI. No file names a font any more (`OneFontTests`); the default of the theme is the packed Inter. Its digits get one width (`tnum`), so a running clock does not move. Letters Inter does not have (Georgian, Arabic, Japanese, Korean, emoji) still come from the system. The website keeps its own fonts.

## Speed, second round: many songs at once (27-Dec-2026)

The first round did not measure bulk actions. Measured with a Release build, 5,000 made-up songs with real small files and 60 playlists; "500 / all" is how many songs were picked.

| What | Before | After | Cause and fix |
|---|---|---|---|---|
| Undo after removing songs: window frozen | 0.7 s / 6.6 s | 0.14 s / 0.17 s | Each song was saved by itself and the list of removed files was rewritten for each one. Now one transaction, off the window's thread; what is left is saving the playlists |
| Remove from the library (background) | 365 ms / 2.5 s | 28 ms / 0.3 s | One save and one file write per song; now one of each (`LibraryService.Remove(ids)`) |
| Before the removal, noting where the songs sit in playlists (window frozen) | 66 / 228 ms | 6 / 15 ms | Every playlist was read once per song; now once (`PlaylistService.GetPlaces(ids)`) |
| "Sort into artist folders": the preview | 1.2 to 1.7 s | 0.2 s | The download folder was listed again for every artist |
| Saving after "favorite" or "mark as" many songs (background) | 140 ms / 1.1 s | 40 ms / 0.4 s | The background writer saved one song per transaction; now what is waiting goes together, at most 500 |

**No gain:** carrying out "Sort into artist folders" takes 5.8 to 6.5 s for 5,000 songs, as before (only less memory, 238 MB to 47 MB). The time is the disk moving files, and each song is saved right after its own move, so that a crash cannot lose it.

**Not measured again:** start, scrolling and pages; nothing they use changed.

## Speed, third round: adding and removing songs (0.7.3, 01-Jan-2027)

Release build on the Windows laptop. Adding: the real app with an empty library, three well-known YouTube songs, two runs each. The rest: a test program with made-up songs, one run before and two after.

| What | Before | After | Cause and fix |
|---|---|---|---|
| A YouTube link until the song shows in the library | 5.1 to 9.0 s, 7.1 s on average | 3.6 to 4.6 s, 4.0 s on average | yt-dlp was asked twice for the same link; the answer is now remembered while the app runs (at most 200). And it worked out download addresses nobody needs here; the quick question skips that, and the full one follows when it fails (`YtDlpMetadataFetcher`) |
| 2,000 songs removed while a list of 10,000 plays: window frozen | 883 ms | 17 to 19 ms | The whole list was searched, and the queue followed, once per song; now once for all (`PlayerViewModel.ForgetTracks`) |
| 20,000 / 5,000 / 500 of 20,000 songs leave 20 playlists: window frozen | 2,143 / 1,099 / 332 ms | 124 to 151 / 242 to 280 / 240 to 258 ms | The same search per song in `PlaylistService.ApplyLibraryChanges`. What is left is saving 20 playlists (6 to 12 ms each) |
| 5,000 songs out of the playing list, shuffled | 1,030 ms | 85 to 105 ms | One event for all songs (`TracksTakenOut`, `TracksPutIn`) |

**No clear gain:** the same without shuffle (97 ms before, 87 to 100 ms after); adding 5,000 songs to the playing list went from 153 to about 73 ms, shuffled from 453 to about 390 ms.

**Found in the review and fixed with it** (`ProcessRunner`): an error in the code that reads the progress stopped the reading, so the program could hang; the pipes were not closed; after a cancel the text could be read while it was still written.

**Left alone:** a program that outlives the yt-dlp that was stopped keeps two threads waiting until it ends (`shortcut:` in the code). MusicBrainz often answers "busy", so tags and covers can come late; that is its limit, not ours. A private or deleted YouTube video is asked about twice (quick, then full), so its failure can take up to 30 s.

**Second review, fixed:** an answer without its cover, or without a length (a live stream), is not remembered any more; a song listed twice left one copy behind after a merge.

**Checked at the end in the Release build:** five well-known songs added one after the other showed after 3.9 to 4.9 s each, up to four downloads ran at once, and the window always answered within 56 ms. The new picture check costs about 0.05 ms per cover (unpacking one takes about 4 ms).

**Measured and fast already** (20,000 songs, all in the background): a sorted list 1 to 29 ms, a search 3 to 26 ms, saving a playlist of 1,000 songs 6 ms. No single change makes everything 10 times faster.

## Security check of the whole app (0.7.3, 01-Jan-2027)

Fixed:
- **Pictures that claim a huge size.** A PNG of under 100 bytes made NullWave take 576 MB. The size in the header is now checked first, at most 120 megapixels (`ImageLoad.Fits`): covers, downloads, embedded covers, wallpapers and look files. Test: `PictureLimitTests`.
- **Planted programs on Windows.** A program named without a folder is looked for in the current folder first, so an `ffmpeg.exe` in the folder NullWave was started from could run (shown with a harmless program). NullWave now moves to the system folder at the start (`Program.cs`); `Waveform` finds ffmpeg the same way as the rest.

Read and found in order: pairing and TLS 1.3 between devices, shared lists, key store, encrypted backup, plugin store and its network gate, settings and look files, `nullwave:` links, arguments of yt-dlp, opening files and addresses, logs, SQL, GitHub workflows, website. No package with a known hole, no secret in git.

Accepted: updates are not code-signed, store plugins on Linux are not confined, some radio stations use plain HTTP, library and history are not encrypted on disk.

## Bugs found on the way

- Fixed 27-Dec-2026: the lyrics line being sung was not larger. The animation for a dropped row gave every control its own transform, which also switched off the press effect of buttons. The row animation is code now (`RowDrag`); the download panel only fades in, without the small slide (`LyricsViewStyleTests`).

**Explained:** missing icons in the sidebar, avatar and messages on pictures of the `nullwave-dev` tools are a fault of the tool on a screen set to 125 %, not of the app. With `scale: 1` they are there.

## Owner feedback, second hand test (26-Dec-2026)

Read from the code, the dev log and the dev data folder. Fixed the same evening: 1, 3, 4, 5, 7 and 9, plus lyrics timing.
The full FFmpeg build was installed on the laptop (2). Not fixed: 6 (download again) and 8 (an extra lookup, only logged).
Not tried: a real click on a notification, the hints after an import.

| # | Finding | Cause | Proposed fix | State |
|---|---|---|---|---|
| 1 | Songs can live inside `downloads/_orphans` (25 on the dev data) | Rebuild scans every download folder, `_orphans` included, so it brings swept files back and leaves them there | Rebuild does not add from `_orphans`; a file relinked from there is moved out; move the existing ones back |
| 2 | Compare by sound, the same-recording check and AcoustID do nothing on this PC | The installed FFmpeg "essentials" build has no Chromaprint (`Unrecognized option 'fp_format'`) | Install the full build; say in System dependencies what is missing and how to get it |
| 3 | Thin dark lines beside some square covers in the full-screen player | The border trim leaves covers such as 726x720: edge columns a little over `DimLuma` | A trimmed cover within 2 % of square is cut to square; trim the saved covers once. 16:9 art stays as it is |
| 4 | A saved plugin token looks lost | It is saved. Plugin key cards show faint dots and no check mark | Same check mark as the built-in keys |
| 5 | A click on a Windows notification does nothing | The sink only calls `Show`; no click handler | Handle `Activated`: restore and focus the window |
| 6 | One song was not cut | Parts are cut only while downloading; its download is older than the log | Download it again |
| 7 | YouTube API answers `BadRequest`; the key card still shows a check mark | The mark means "not empty" | Test the key on save and say when it is refused |
| 8 | `ListenBrainz did not answer: JsonReaderException` (MusicBrainz plugin) | The answer was not JSON; the plugin catches it and goes on without ListenBrainz. Two famous songs got a proper answer on 01-Jan-2027 | Nothing, unless it comes back |
| 9 | Users do not find the maintenance tools | No hint at the moment they would help | Owner to choose (hints, a results summary, a Help page) |

No NullWave logo on the full-screen cover (recommendation). Phone folder with Syncthing, tried 26-Dec-2026 on the owner's phone: songs arrive and play, renames and removals follow. The first copy was slow (about 1.4 MB/s). Samsung Music did not take the `.m3u8` playlist. The test setup was removed from the laptop afterwards.

Third round (26-Dec-2026): texts in the "Add track" panel were black on the dark theme (the accent button's text rule reached into its panel). Saved covers that are a square picture in a 16:9 frame, black or coloured, lose the frame at start (82 on the owner's dev data, checked by eye; 16:9 art is not cut). The repasted YouTube key works.

## Code review of the hand test fixes (26-Dec-2026)

Read by Claude before committing (own review, no second reader). Three faults, each shown by a failing test first, then fixed.

| Fault | Fix |
|---|---|---|
| Every start decoded every wide cover again (measured: 302 of 551 covers, 2.5 s of one processor core, growing with the library) | Only covers newer than the last pass are read (`covers-squared` in the data folder) |
| After "Find the album version" the new recording kept the lyrics timing set for the old one | The timing belongs to the song and its link; the open lyrics panel is read again. A timing saved before this change is forgotten and must be set once more |
| With "Info" messages switched off, a tip was marked as seen without ever showing | It is kept until it can be shown |

## Phone: what comes next (26-Dec-2026)

Recommended after the test with the owner's phone; the owner asked to keep it as the plan.

1. **For now:** "Send to phone" into a folder on the laptop, then drag it to the phone over the cable.
2. **0.7.2, after a test on the owner's phone:** also write the playlists as `.m3u`, which Samsung Music may read (it refused `.m3u8`).
3. **0.7.2:** Syncthing stays the advanced way, for a folder that updates by itself, with a short Help page.
4. **0.7.3, the biggest improvement:** NullWave sends straight to a phone on a USB cable and remembers what it sent, with no Syncthing. Not looked into yet: Windows shows such a phone without a drive letter, so this needs its own way of writing to it.
