# Plan and state of 0.7.2 (27-Dec-2026)

What is being built on `dev/v0.7.2`, in which order, what was found while checking the designs, and what is left. The designs are in [NEXT-FEATURES.md](NEXT-FEATURES.md), the steps in [guides/](guides/README.md).

**Committed and pushed:** 10 commits on 26-Dec-2026 (the features and the [seven audits](#audit-of-the-five-commits-26-dec-2026)), 3 on 27-Dec-2026 (the fixes of the owner's hand tests, the second speed round, the documents). What comes next: [Next](#next-27-dec-2026). For each finished feature a patch with only that feature is also in `Desktop\NullWave-0.7.2-patches`.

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
| 10 | Phone folder | [04](guides/04-phone-folder.md) | hidden | **implemented, not properly verified** (owner, 26-Dec-2026): one first try with the owner's phone and Syncthing, playlists did not work ([what comes next](#phone-what-comes-next-26-dec-2026)). **done.** Tried in the app with a copy of a real library (100 songs copied, titles and lists changed). Not tried: a phone with Syncthing, Russian and dark |
| 11 | Album version | [09](guides/09-album-version.md) | hidden | **done, lengths from MusicBrainz since 26-Dec-2026** (right for 7 of 9 public songs, two got only "busy"). Tried in the app with public songs: swap while playing, undo, dark, Russian, the count in Maintenance. Not tried: the owner's library |
| 12 | Music that learns your game | [10](guides/10-game-music.md) | hidden | **done.** Tried in the app with Steam's number set by hand. Not tried: a real game, Linux, "Start with the game" with a real start |
| 13 | Quieter while friends talk | [07](guides/07-quieter-while-talking.md) | hidden, Windows | **implemented, not properly verified** (owner, 26-Dec-2026): never run with a real Discord call. **done.** Tried in the app with a quiet tone from another program: down, and back after 1.5 s; no measurable load. Not tried: a real call, two sound devices, unplugging, sleep |
| 14 | New songs from your artists | [06](guides/06-new-songs-from-artists.md) | hidden | **done, with MusicBrainz.** Tried in the app with public artists: the question which one is meant, two real new releases with covers, "Not interested", "Listen or add". Not tried: dark, Russian, small artists |
| 15 | Downloadable wallpapers | [12](guides/12-wallpapers.md) | nowhere yet | **only the code.** Tried in a throwaway copy of the app with a made-up signed list: list, previews, download, set, remove. Pictures, repository, address and signature are missing |
| 16 | Library sync | [14](guides/14-library-sync.md) | hidden | **implemented, not properly verified** (owner, 26-Dec-2026): never run with two real devices. **done.** Tried with two copies of NullWave on this PC: pairing, preview, first sync both ways, by itself within a minute, a conflict in the settings, a playlist deleted on one side, one of them offline, Russian, black theme, nothing with `--release-view`. A look for changes takes 30 to 60 ms with 5,000 songs, the first sync under a second. Not tried: two real devices, Linux |
| - | Spotify plugin | [17](guides/17-spotify-plugin.md) | - | **dropped** by the owner (26-Dec-2026), replaced by 18 |
| 17 | Free sources instead of Last.fm | [18](guides/18-free-sources.md) | yes | **done** (26-Dec-2026), all 4 tasks. 20 public songs: 19 with tags. Tried in the app: photos with credit (light, dark, Russian, offline), similar artists, Spotify song and album link. Also fixed: no Spotify link worked at all. Not checked: the tooltip in the profile by hand, a run over a large library. |
| 18 | Playlists from Spotify's data file | [19](guides/19-spotify-playlists-file.md) | hidden | **done except the real file** (26-Dec-2026), tasks 1 to 3. 30 new public songs: 27 found, none wrong. Tried in the app with made-up files: 3 playlists with search, 30 playlists with 3,000 songs, Stop, consent refused, dark, Russian. Not checked: a real file, hundreds of searches in one go. |

After 16: 3222 tests pass, Debug and Release without warnings.

With `--dev --release-view`, every switch of 10 to 14 on and an artist due: nothing in the settings, no request, no file, no line in the log.

"Hidden" means `DevMode.ShowFutureFeatures`: only with `--dev`, and not with `--release-view`.

## Commits

Pushed to `dev/v0.7.2`, as the owner asked: 10 commits on 26-Dec-2026 (CI passed on Windows and Linux) and the last 3 rows on 27-Dec-2026.

| Commit | Rows of the table above |
|---|---|
| `feat: song history, lasting song keys, settings as a file, "A month ago" mix` | 0 to 4 |
| `feat: follow a playlist, full-screen player, system notifications, own transitions, yearly recap (hidden)` | 5 to 9 |
| `feat: phone folder, album version, music for games, quieter while friends talk, new songs, wallpapers (hidden)` | 10 to 15 |
| `feat: library sync between your own devices (hidden), MusicBrainz instead of Deezer` | 14, 16 |
| `feat: free sources instead of Last.fm, playlists from Spotify's data file (hidden)` | 17, 18 |
| `fix: data safety, sync, phone folder and followed playlists after seven audits` | [Audit](#audit-of-the-five-commits-26-dec-2026) |
| `style: one font everywhere, no cut-off texts after a language change` | [Speed](#speed-26-dec-2026), "One font" |
| `perf: faster start, sidebar, song lists, pages and imports` | [Speed](#speed-26-dec-2026) |
| `docs: state of 0.7.2, audits and measurements` | the documents |
| `test: the phone folder test blocks the copy on Linux too` | 10 |
| `fix: what the owner's hand tests of 0.7.2 found` | [First hand test](#first-hand-test-26-dec-2026), [second](#owner-feedback-second-hand-test-26-dec-2026), [code review](#code-review-of-the-hand-test-fixes-26-dec-2026) |
| `perf: remove, undo and sort thousands of songs at once` | [Speed, second round](#speed-second-round-many-songs-at-once-27-dec-2026) |
| `docs: state of 0.7.2 and what to check by hand` | the documents |

## Waits for the owner

1. **Deezer is out** (owner, 26-Dec-2026; before: its [terms](https://developers.deezer.com/termsofuse) allow only approved developers). Left for the owner: 0.7.0 and 0.7.1 still have the plugin. Take it out of the signed store list **before** it is published with 0.7.1, or it goes out once more. Artist photos now come from Wikipedia. MusicBrainz 1.2.0 and Last.fm 1.0.1 must be signed for the store.
2. **Try by hand:** `TESTING.md`, part 9. First the phone folder, a real Discord call and a real game.
3. **Quieter while friends talk:** is Discord's own Attenuation enough? Then this one can go.
4. **Wallpapers:** 39 are chosen (all of [the 40](https://claude.ai/artifact/GopDGyRfdU4aGvk4kJVhw6) except number 15). Ready in `Desktop\NullWave-wallpapers`: files, previews, `SOURCES.md` and the list. Left for the owner: make the repository, sign the list.
5. **Library sync:** the rules are approved and it is built. Left: two real devices for a week, with a backup of both libraries before.
6. **Order "Account data" at Spotify** (free, takes some days) and give Claude the ZIP: the last task of [guide 19](guides/19-spotify-playlists-file.md). Then decide whether everybody gets it.
7. **Take a look** at everything under "Decisions made while building", which was decided without the owner.

## Next (27-Dec-2026)

In this order. Nothing here is started without the owner's word.

1. **The owner tries the last fixes:** [TESTING.md](TESTING.md), part 9, "Check these first".
2. **02-Jan-2027: release 0.7.0** (the only fixed date): [HANDOFF.md](HANDOFF.md), "Next, in this order", step 4.
3. **Before 04-Jan-2027**, while the owner has time: order the Spotify "Account data" file now (it takes days); then the phone folder with Samsung Music, a real Discord call, a real game, library sync on two devices (backups first), the wallpapers repository, and signing MusicBrainz 1.2.0 and Last.fm 1.0.1 (after that, take `nullwave-store.key` out of the project folder again).
4. **Left to build in 0.7.2:** `.m3u` playlists for the phone (after the phone test) and a short Syncthing page in Help.
5. **Left to look into:** the window stops answering for 2 to 6 s during several downloads; the MusicBrainz plugin's `JsonReaderException`; games outside Steam; a choice of full-screen backgrounds; Fedora.
6. **0.7.1, about 18-Jan-2027:** Deezer out of the signed list before it is published; decide about pairing around 10-Jan.
7. **0.7.3:** send songs straight to a phone over USB.

## First hand test (26-Dec-2026)

The owner tried the full-screen player, song history, notifications and speed. Fixed or added after it (the layout stays):

| Finding | What was done |
|---|---|
| A cover changed while its song played stayed old in the player and the full-screen player | The player follows the song's cover. Everyone |
| Lyric lines changed late | They light up 0.35 s earlier. A song whose lyrics have wrong times stays wrong. Everyone |
| "Tell me about new songs" gave up when MusicBrainz was busy | A "Try again" button in the same question |
| Full-screen player: no animation in or out, or between songs | The page fades in and out; cover, background, names and lyrics fade from song to song |
| Found while testing: new lyrics stayed scrolled where the last song was | The list starts at the top. A removed scroll animation kept holding its position. Everyone |
| Full-screen player: shuffle, 10 s skips and repeat missing | Added |
| Full-screen player: plain lyric lines | Bold, more room, a soft glow on the sung line, sung lines fainter |
| A warning in the log on the Artists page | Gone |

On the Minimal effects level (NullWave picks it on battery) there is still no motion and no background, as everywhere else.

**Seen in the log, not fixed yet:** the window stopped answering for 2 to 6 seconds a few times while several downloads ran (Debug build); the YouTube API answered "BadRequest" to every request (probably the saved key).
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

**Small things found, left as they are:**

- Song history: writing happens on the UI thread and can wait for the database during a backup.
- New songs: no check for battery (one request per artist a day).
- Quieter: some Windows sound objects are released late, by the garbage collector.
- Following: a song that failed counts as a try only when the whole run ends; in a list of 2 or 3 songs, one or two gone at once wait 3 days.
- Full-screen player: after Tab or the gamepad the controls stay until a click.
- Own transition: undoing the removal of a song does not bring its transitions back. "Listen" pressed before the waveforms are drawn stops when they appear.
- System notifications: collected messages that Windows refuses come back as one summary. On Linux, a desktop that needs more than a second to answer could show a message that the window shows too.
- Song keys: a file FFmpeg cannot read is tried again at every start.
- A library that could be read only in part (rare: a damaged one is replaced by a backup at the start): changing a playlist by hand then saves it without the songs that were not read. A fix would change how playlists are saved.
- The copies `before-sync-*` and `settings-before-import-*` in `backups` are never cleared away, like the ones before an update. There is one per first sync or import.

## Audit of the five commits (26-Dec-2026)

Seven passes. Twenty-seven problems, each shown by a failing test first, then fixed; and one wrong word in a Russian text. The third pass also went through all documents; the fourth to seventh were about [speed](#speed-26-dec-2026). In the fifth to seventh a fresh reader (a second Claude without the history) read the changes: nothing critical; in the sixth two important findings (both in the phone folder) and three small ones, all fixed; in the seventh two small ones, one fixed, the other is as designed (jumping past the end of an own transition changes the song at once, [guide 13](guides/13-own-transition.md)).

| Problem | Fix |
|---|---|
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
|---|---|---|---|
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
|---|---|---|---|
| Undo after removing songs: window frozen | 0.7 s / 6.6 s | 0.14 s / 0.17 s | Each song was saved by itself and the list of removed files was rewritten for each one. Now one transaction, off the window's thread; what is left is saving the playlists |
| Remove from the library (background) | 365 ms / 2.5 s | 28 ms / 0.3 s | One save and one file write per song; now one of each (`LibraryService.Remove(ids)`) |
| Before the removal, noting where the songs sit in playlists (window frozen) | 66 / 228 ms | 6 / 15 ms | Every playlist was read once per song; now once (`PlaylistService.GetPlaces(ids)`) |
| "Sort into artist folders": the preview | 1.2 to 1.7 s | 0.2 s | The download folder was listed again for every artist |
| Saving after "favorite" or "mark as" many songs (background) | 140 ms / 1.1 s | 40 ms / 0.4 s | The background writer saved one song per transaction; now what is waiting goes together, at most 500 |

**No gain:** carrying out "Sort into artist folders" takes 5.8 to 6.5 s for 5,000 songs, as before (only less memory, 238 MB to 47 MB). The time is the disk moving files, and each song is saved right after its own move, so that a crash cannot lose it.

**Not measured again:** start, scrolling and pages; nothing they use changed.

## Bugs found on the way, not touched

- Lyrics panel: the line being sung should be 18 % larger (`LyricsView.axaml`, `scale(1.18)`), but it has the same size as the others; only the colour changes. It is so in the side panel too, not only on the new page. For 0.7.1.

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

What stands under "Waits for the owner". The Spotify plugin is dropped.

## Owner feedback, second hand test (26-Dec-2026)

Read from the code, the dev log and the dev data folder. Fixed the same evening: 1, 3, 4, 5, 7 and 9, plus lyrics timing.
The full FFmpeg build was installed on the laptop (2). Not fixed: 6 (download again) and 8 (an extra lookup, only logged).
Not tried: a real click on a notification, the hints after an import.

| # | Finding | Cause | Proposed fix |
|---|---|---|---|
| 1 | Songs can live inside `downloads/_orphans` (25 on the dev data) | Rebuild scans every download folder, `_orphans` included, so it brings swept files back and leaves them there | Rebuild does not add from `_orphans`; a file relinked from there is moved out; move the existing ones back |
| 2 | Compare by sound, the same-recording check and AcoustID do nothing on this PC | The installed FFmpeg "essentials" build has no Chromaprint (`Unrecognized option 'fp_format'`) | Install the full build; say in System dependencies what is missing and how to get it |
| 3 | Thin dark lines beside some square covers in the full-screen player | The border trim leaves covers such as 726x720: edge columns a little over `DimLuma` | A trimmed cover within 2 % of square is cut to square; trim the saved covers once. 16:9 art stays as it is |
| 4 | A saved plugin token looks lost | It is saved. Plugin key cards show faint dots and no check mark | Same check mark as the built-in keys |
| 5 | A click on a Windows notification does nothing | The sink only calls `Show`; no click handler | Handle `Activated`: restore and focus the window |
| 6 | One song was not cut | Parts are cut only while downloading; its download is older than the log | Download it again |
| 7 | YouTube API answers `BadRequest`; the key card still shows a check mark | The mark means "not empty" | Test the key on save and say when it is refused |
| 8 | `ListenBrainz did not answer: JsonReaderException` (MusicBrainz plugin) | Not looked into | Look into it |
| 9 | Users do not find the maintenance tools | No hint at the moment they would help | Owner to choose (hints, a results summary, a Help page) |

No NullWave logo on the full-screen cover (recommendation). Phone folder with Syncthing, tried 26-Dec-2026 on the owner's phone: songs arrive and play, renames and removals follow. The first copy was slow (about 1.4 MB/s). Samsung Music did not take the `.m3u8` playlist. The test setup was removed from the laptop afterwards.

Third round (26-Dec-2026): texts in the "Add track" panel were black on the dark theme (the accent button's text rule reached into its panel). Saved covers that are a square picture in a 16:9 frame, black or coloured, lose the frame at start (82 on the owner's dev data, checked by eye; 16:9 art is not cut). The repasted YouTube key works.

## Code review of the hand test fixes (26-Dec-2026)

Read by Claude before committing (own review, no second reader). Three faults, each shown by a failing test first, then fixed.

| Fault | Fix |
|---|---|
| Every start decoded every wide cover again (measured: 302 of 551 covers, 2.5 s of one processor core, growing with the library) | Only covers newer than the last pass are read (`covers-squared` in the data folder) |
| After "Find the album version" the new recording kept the lyrics timing set for the old one | The timing belongs to the song and its link; the open lyrics panel is read again. A timing saved before this change is forgotten and must be set once more |
| With "Info" messages switched off, a tip was marked as seen without ever showing | It is kept until it can be shown |

## Phone: what comes next (26-Dec-2026)

Recommended after the test with the owner's phone; the owner asked to keep it as the plan.

1. **For now:** "Send to phone" into a folder on the laptop, then drag it to the phone over the cable.
2. **0.7.2, after a test on the owner's phone:** also write the playlists as `.m3u`, which Samsung Music may read (it refused `.m3u8`).
3. **0.7.2:** Syncthing stays the advanced way, for a folder that updates by itself, with a short Help page.
4. **0.7.3, the biggest improvement:** NullWave sends straight to a phone on a USB cable and remembers what it sent, with no Syncthing. Not looked into yet: Windows shows such a phone without a drive letter, so this needs its own way of writing to it.
