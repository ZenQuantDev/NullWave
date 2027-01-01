# Fedora bugs

Findings from the Fedora 45 laptop (Wayland, .NET 10, system VLC 3.0.24, PipeWire), found with scratch data folders. The item numbers never change: other documents use them.
The full text of a fixed item (steps, expected, actual) is in git: `git show d6c77f2:docs/FEDORA-BUGS.md`.

## Open

### 5. One UI stall at start

- **Steps:** start the dev build on an empty scratch folder; read the log.
- **Expected:** no hang line.
- **Actual:** `[UiHangDetector] UI thread was busy for 307 ms` right after start, before the first frame (a 1 s stall was
  seen on an earlier run). It happens while the main window is built (XAML load and JIT in a dev build); the first
  Profile and Settings opens show the same. Not reproduced in playback or later.
- **Status:** **open**, minor; probably not a bug (release builds are ReadyToRun).
  Packed build checked 23-Dec-2026: the line is still there, but shorter (253 ms; the dev build 491 ms the same day).

### 6. Orca does not read Avalonia apps

- Upstream: AvaloniaUI/Avalonia issue 22697 (reported on 12.1.5, Fedora 45, GNOME 51). The app is on 12.2.2 now; Orca was not tried again with it.
- **Status:** **open**, not NullWave's code. Retest after an Avalonia upgrade.

### 19. The computer's clock jumps: what is left

Waits use a timer that does not follow the clock, and a saved date in the future no longer counts as "recent" (`UtcTime.IsRecent`); fixed 23-Dec-2026 with 15 tests. The jump was only tested with a made-up clock, not by changing the clock of a running app.

- **Still open:** pairing (`PeerNode`): a clock set back while an invite is open makes the invite valid for longer, and the limit on wrong attempts lasts longer. Low risk: the
  invite works once and the person must press Allow. For 0.7.1.
- **Fixed 24-Dec-2026:** backups dated in the future pushed out the real ones and won a recovery. They count as the oldest now (item 26).
- **Left as it is, on purpose:** the month of cover protection after a restore (a future date keeps the protection, the safe side), the artist info cache (only lives longer),
  waiting scrobbles, start and performance logs, the caches in the store plugins. Listening time was already safe.

### 27. Store plugins do not start when a proxy variable is set in both spellings

- **Steps:** Linux, `https_proxy` and `HTTPS_PROXY` both set (some desktops and shells do that); start a plugin from the store.
- **Expected:** the plugin starts.
- **Actual:** it does not: `ChildProcess.ChildEnvironment` puts the names into a list that ignores upper and lower case, and the second spelling is refused as a duplicate. Found by reading the code, not run.
- **Status:** only in 0.7.0. From 0.7.1 on a plugin gets a short list of variables, without the proxy ones, so this cannot happen there.

### Without a number

- Leaving a radio stream took 0.94 s once (laut.fm to SomaFM); the window did not freeze. Not looked into.
- Settings > Integrations right at the start: the window is busy for 1.4 s (tar.gz) to 2.6 s (Debug). Not looked into.

## Fixed

| # | Problem | Cause and fix |
|---|---|---|
| 1 | Mono MP3 length about 15 % too long (all systems) | TagLib trusts the bitrate of the Info frame. `Mp3Header` reads the frame count; a clearly wrong stored length is replaced at playback |
| 2 | Inbox imports a file that is still being copied | Linux does not enforce file locks. A file changed in the last 4 s counts as busy. A real file manager copy was not tried |
| 3 | MPRIS pointed at a hidden menu entry without an icon | `nullwave-url.desktop` is visible and has the logo, so NullWave shows in the app menu. Not seen in the GNOME media widget |
| 4 | Stream volume does not follow the slider | WirePlumber remembers one volume per program under `org.VideoLAN.VLC`, shared with VLC itself. `PushVolume` sends it again while the stream appears. The first 100 ms can still play at the old volume. `PULSE_PROP=state.restore-props=false` was tried and dropped: it starts at 100 % |
| 7 | Russian and Light theme: clipped and untranslated texts (a sidebar label, b dates and "Local", c slider units, d sort box) | Fedora has neither Inter nor Segoe UI; Noto Sans is wider. Shorter text, app language for dates and names |
| 8 | Tooling: the dev channel's `screenshot` | Not an app bug. It leaves out the sidebar icons on Linux and draws boxes with a shadow empty on a scaled screen: `"scale": 1` draws them. It can catch a page half switched: wait a second. For the real window: `import -window <id>` |
| 9 | A FLAC cut by the track editor states the length of the original; joining FLAC files could lose a whole song | FFmpeg's `-c copy` keeps the first header. FLAC is written anew (lossless, fixed block size) and joined with the `concat` filter (`MergeFlacArgs`). Files that differ in sample rate, bit depth or channels took the format of the first one; since 24-Dec-2026 they take the best of all (item 28) |
| 10 | Month names keep the old language after a switch | Avalonia gives the UI thread its own culture, so setting only the default is not enough |
| 11 | Deleting keys in one data folder broke the keys of every other one | Every folder except the normal one has its own keyring entry. Limits: a copied folder shares the key with its original; 0.6.6 cannot read the keys of a folder that is not the normal one |
| 12 | Added column: old month names on screen, date cut beside a side panel | Rows follow the language at once; all columns fit at 1280 x 780 |
| 13 | Language tests fail when only part of the suite runs | They switch the language on the UI thread now |
| 14 | A fresh invite counts as expired when the guest's clock is fast | Only the host decides whether an invite is valid |
| 15 | "Save as image" cuts the QR code; the profile card has no avatar | `RenderTargetBitmap` above 96 dpi scales the contents of a box with a `BoxShadow` twice (Avalonia 12.2.2). Painted with a `VisualBrush` at normal DPI. No automatic test; the QR was not scanned with a phone |
| 16 | A radio address without a known ending is added as a song | NullWave asks the server for its headers: "icy-" headers, or sound without a length, mean radio |
| 17 | File sizes stay English in Russian | Units are translated. The decimal sign follows the system |
| 18 | Linux: an expired invite says "refused" | On Linux the read ends with an empty answer instead of an error; treated the same now |
| 20 | NullWave opens 10 s late while the keyring is closed or missing | The identity key is made when Profile or pairing first needs it. If the keyring never answers, the key lasts until NullWave closes |
| 21 | GNOME shows a gear instead of the logo in the dock | `StartupWMClass` was missing in the menu entry. Without a menu entry (`tar.gz`, `dotnet run`) GNOME still shows the gear |
| 22 | "Member since" always shows the current month | The date of the first start is stored again |
| 23 | Linux: the same for a profile without a date | `Directory.GetCreationTimeUtc` gives the last change on Linux. The date of the first song counts when it is older. Limit: without songs Linux still shows a later month |
| 24 | A full test run left 7 keys in the real keyring | On Linux the tests run without a D-Bus session. A scratch folder deleted by hand still leaves its key behind (harmless) |
| 25 | `A_slow_keyring_does_not_hold_up_a_new_identity` failed on Windows | The test waits for `IdentityService.Saving` |
| 26 | With the clock wrong once, backups from "the future" were kept and every new one was deleted at once | `DatabaseService.IsFromTheFuture`: such files are sorted last when old backups are deleted and when a damaged library is replaced |
| 27 | Keyring locked or broken: no message, and pairing ran with a temporary identity that was gone after a restart | "Saved keys can't be read" shows, and pairing is refused with the same text until the keyring opens |
| 28 | Track editor: joining FLAC files that differ lost quality or channels | `TrackEditor.ReadFormatAsync` and `MergeFlacArgs`: best sample rate, bit depth and channel layout of all files |

## Code audit of 24-Dec-2026

The whole back end was read for bugs. Found: 20 bugs and 15 smaller ones, on all systems, not only Fedora. All are fixed (`5844a49`, `826ceec`, from the Windows PC). Each fix was read against the list on Fedora.
After that, the fixes themselves were read again and more came up (commits `664720f`, `0f953a8`, `68bf42f`): 29 points in the back end, fixed the same day (second table). A third look found 18 more (third table). A few small ones are left open (below), and 8 on the website, sent to the
Windows session with a tested patch. Fedora, 24-Dec-2026: Debug and Release without warnings, 2574 of 2574 tests, smoke walk 77 steps, 0 failed (its pictures were not looked through).

| Area | What was wrong |
|---|---|
| Playback | shuffled playlist repeated songs and rebuilt its queue; a clicked library song went on from the old place; "Add to queue" ignored songs already lined up; a fade undid Mute; merging duplicates dropped the song from the playing list |
| Playback, small | Previous in a shuffled playlist; a queued song after an audiobook; removing the playing first song skipped the next; the penalty cap needed a restart |
| Library | "Re-sync metadata" deleted tags; background tagging overwrote tags typed meanwhile; Undo lost songs on an unplugged drive; a removed inbox song came back; adding many songs saved the playlist once per song; search "Artist - Title" |
| Library, small | inbox relink with an unplugged drive; double click on a sidebar filter; the cover search at start replaced a picked cover |
| Data safety | "Wipe everything" went on without its safety copy; backups had no playlist covers or wallpapers; importing a playlist with a used name merged two playlists |
| Data safety, small | a very old library came back after a wipe (Windows); an emptied API key came back; "Restart to update" skipped the question about downloads |
| Downloads, files | WAV with a cover failed; long Japanese, Chinese or Korean titles failed on Linux (255 bytes per name); an old cover for a new song at the same path; a folder import hid failures and left half files |
| Downloads, small | SoundCloud sets added one song; M3U lines starting with `#`; an error page saved as cover; a plugin import called known songs missing |
| Start | Radio Browser missing from the catalog after a start without internet; Mood Mix on battery changed the sidebar off the UI thread; the AI state stayed "stopped" |

**Second look, fixed on Fedora the same day.** "New" means caused by a fix of the morning.

| Area | What was wrong | |
|---|---|---|
| Playback | moving or removing songs in the playing playlist lost songs (40 songs: 21 to 39 never played) | new |
| Playback | removing the playing song together with earlier ones, or merging it into a later one, skipped songs | new |
| Playback | a song that could not be faded in was skipped at the end of a playlist with Repeat All | new |
| Playback | shuffle: Next after Previous lost the song that was left; Previous during a crossfade went back two songs; switched on during a song queued by hand, the last song came again | new |
| Playback | the Repeat button threw away the waiting songs of a shuffled library; clicking a song that still downloads ended the playlist | older |
| Playback | the volume jumped to full when the slider moved, or on pause, during a fade; the loading sign could stay on after Stop | older |
| Downloads | "Restart to update", Stop, and an updater that fails: every later download was cancelled until the next start | new |
| Downloads | SoundCloud sets named songs "47127631"; pages with likes or tracks added one song; ids as long as a title broke the file name; Stop while a list was read deleted its saved failure | mixed |
| Files | an import with a very long name failed; two threads could write one cover file; the artist of a WAV from FFmpeg was "Unknown" | mixed |
| Track editor | joining WAV, M4A or OGG files that differ gave noise, a wrong speed or silence. It is refused now. Very long Japanese titles could not be cut | older |
| Undo | song and playlist removed, then both put back: the song was missing, or a removed song stayed in the list; a playlist from a deleted folder was invisible; "could not be restored" never showed | older |
| Data safety | the copy before a wipe could be damaged while the app was writing (SQLite makes it now); an API key emptied while the keyring was locked stayed | mixed |
| Names, covers, speed | "Mix " beside "Mix" merged at the next start; the SoundCloud cover search replaced a picked cover; backups no longer compress pictures (9 wallpapers: 1.1 s before, 0.05 s now) | mixed |

**Third look, fixed on Fedora the same day.** The first three rows were caused by the fixes of the second look.

| Area | What was wrong | |
|---|---|---|
| Playback | removing the playing song from its playlist skipped most of the list when the queue had been arranged by hand | new |
| Playback | adding or removing a song in the playing playlist threw away a queue arranged by hand | new |
| Playback | shuffle: Previous at the start of a new round put a song in the queue twice; a song removed and put back was left out of the round | new |
| Playback | shuffle: a song added to the playing playlist was left out of the round; removing the songs not dealt yet started a new round early | older |
| Playback | starting a playlist whose first song still downloads ended the one that played; a song removed on a sorted or filtered playlist page still played; an emptied playlist filled the queue from the library | older |
| Playback | "songs filled into the queue" at 0: removing the playing song together with earlier ones skipped songs | older |
| Downloads | a SoundCloud set could not be stopped while the name of a song was looked up (up to 15 s per song); songs already in the library were asked about again | new |
| SoundCloud | the cover search at start could replace a title or artist typed while it ran; a person's `/reposts` page added one song | older |
| Import | a file without an artist but with the album artist "Various Artists" got that as artist, and "Artist - Song" in its title was no longer split. The album artist is used for WAV only now | new |
| Covers | a cover that could not be written left a `.part` file each time | new |
| Track editor | joining WMA files with different bit rates gave noise. It is refused now | older |
| Keyring | keyring reset, or data copied from another computer: the advice "unlock it" could not help. The message now names the way out, and shows on the API keys page too. After "Delete keys", pairing waits for a restart | mixed |

**Fourth look, fixed on Fedora the same day** (each with a test that fails without the fix). Both are older than the audit.

| Area | What was wrong |
|---|---|
| Playback | whole library shuffled, "songs filled into the queue" at 0, and crossfade or gapless on: a song that cannot fade in (not downloaded yet, or too short) was left out of the round. In a test 3 of 8 songs were never played |
| Track editor | "Split into parts" that stopped half way (disk full, window closed) showed the green "Made 2 new track(s)", or nothing. It now says "Only 2 of 4 parts were made" |

**Fifth look, fixed on Fedora the same day:** the code behind the windows and controls (`Views/`), not read in the earlier looks. All are older than the audit.

| Area | What was wrong |
|---|---|
| Player bar | the running song pulled the seek bar back while the mouse button was down. Holding still for a moment before letting go sent the song to where it already was. A right click on the bar jumped back a little |
| Add to playlist | "New" while a search was typed: the new playlist was hidden by the search and not chosen, so "Add" closed the window and added nothing |
| Move to folder | "Top level (no folder)" was English in the Russian app |
| Profile picture | a user name like `AC/DC` was suggested as part of the file name, which is not allowed |

The first two have a test that failed before (`DialogAndSeekTests`).

**Sixth look, fixed on Fedora the same day:** the settings pages, the cover editor and the view models (`ViewModels/`), not read in full before.

| Area | What was wrong |
|---|---|
| Updates | changing the language set automatic update checks to "Never" when the Updates page had been opened in the same Settings window, or when setup was run again from Help. Refilling the list writes "nothing chosen", and that was taken for the first entry. **0.6.6 has this too** |
| Wallpaper | after picking a scene, painting or preset while "Auto" was on, the box with the weather switch stayed on the page |
| Audio output | "System default" kept the old language after a language change |
| Plugin store | removing the last plugin of the chosen category left an empty list with no category chosen |
| Files page | after sorting by length, a click on "Name" did nothing. "Length" is in the sort list now |
| Import a playlist file | the Import button did not follow the name box: an empty name could be imported |
| Track details | saving with an empty title left a song without a name, also in the tags of the file |
| Profile, quitting | a name or bio typed less than 2 seconds before quitting was lost |
| Profile, share picture | the QR code kept the old name after a change, so a saved pass showed the new name and carried the old one |

All have a test (`SettingsViewBindingTests`, `QrArtTests`, `DialogAndSeekTests`, `ProfileAndDetailTests`). Each failed before its fix, except the one for quitting: it tests a method that did not exist.
Looked at and left: "Reset all preferences" also forgets paired devices and shows setup again, while its text speaks only of settings; the details panel keeps the old text when a song is renamed elsewhere while it is open.

**Found on Windows, 24-Dec-2026** (Windows Sandbox, screen 1520 x 823, packages of `3d82075`), fixed in 0.7.0; the first version came from the Windows session:

| Area | What was wrong |
|---|---|
| Main window | it always opened at 1280 x 780 without looking at the screen. On Windows the title bar was 22 pixels above the top edge, so close and maximise were out of reach; by calculation also on 1366 x 768 and Full HD at 150 %. On Linux the lower 49 pixels, part of the player bar, were below the screen (1366 x 768). 0.6.6 has the same numbers in its code. Now every window with a fixed size is checked when it opens and shrinks to fit (`Helpers/Platform/ScreenFit.cs`): on Full HD at 150 % Settings, Profile and the radio directory were too high as well, by calculation |
| Logo | five quick clicks (Easter egg) did nothing, only slow ones |

Checked with the real app on Linux in GNOME's window manager without a screen (`mutter --headless`): 1366 x 768, 1280 x 672 and 1100 x 600 fit completely (main window, Settings, set-up), 1920 x 1080 is unchanged. On Windows the Sandbox check passed for the main window with the 0.7.1 build;
**not tried:** the 0.7.0 packages with this fix, real 125, 150 or 175 % scaling, two monitors.

**Found in the VMs, 24-Dec-2026** (Windows session, Ubuntu and Arch, packages of `f498aa0`), fixed on Fedora the same day:

| Area | What was wrong |
|---|---|
| Length of MP3 files | a stereo MP3 made by FFmpeg 8 or later showed double its length (80 s instead of 40 s) until it was played. The file states its own size: when that is right, its frame count is trusted now. Found on the way: a song with a cover over 16 KB in its tag was never corrected, and the Files page never corrected at all (`Helpers/Audio/Mp3Header.cs`, `Mp3HeaderTests`) |
| Play counts | "1 plays" in Profile, duplicates and the radio directory; now "Plays: 1" |
| Message about unreadable keys | it sent people to "Settings > Advanced"; the page is called Maintenance (both languages) |

An MP3 that was cut or joined afterwards still shows an estimate until it is played.

**Four small points, found by reading, fixed on Fedora the same day** (after the packages of `2741c50`), each with a test that failed before:

| Area | What was wrong |
|---|---|
| Cover editor (still hidden) | "Compare" stayed on when the key was let go in another window (Alt+Tab) or on another button |
| Wallpaper | a slideshow folder stayed listed, with its Stop button, while a scene or painting was shown. It is kept and comes back with "Custom" |
| Linux, capital letters | `Song.mp3` and `song.mp3` counted as one file when dropped on the window, in a playlist file and on the Files page. Cleaning up files without a song still ignores capital letters on purpose: too strict there could move a file that is in use |
| Files page | the bitrate of an MP3 made by FFmpeg 8 or later was half (64 instead of 128 kbps) |

**Found by the owner's hand test on Fedora, 24-Dec-2026, fixed the same day** (after the packages of `abed1cc`), each with a test that failed before:

| Area | What was wrong |
|---|---|
| Dragging files into the window | never worked since 0.6.5, on any system: the handlers waited for the event on its way down (`Tunnel`), Avalonia sends drag events only upwards (`Bubble`). Now `MainWindow.AcceptDroppedFiles`; it also hears drops that the sidebar marked as handled |
| The same, one song that is already in the library | no message at all; now "Already in your library." |
| A song whose file is gone | the player stopped without a message |
| `LinuxRootCurationTests` | failed while a USB stick was plugged in; the app was right, the test was too strict |

Tried with real drags in a second, invisible GNOME session (mutter headless, a GTK window as source): on a page and on the sidebar, two files, one with "ü" in its name. Tried again on 25-Dec-2026 with the packages of run 51749572499: on Windows by mouse, on Fedora with the portable version and the AppImage, songs and folders. All pass.
USB stick (exFAT), same session: songs added from the stick, the drive died while one played (a FUSE mount of its folder was killed, nobody pulled the real stick): the song played on for a few seconds from the buffer, then a message, no crash, all songs stay, and they play again when the drive is back.
Not tried: starting the portable version from the stick, and pulling the real stick.

**Passed by the owner's hand on Fedora, 24-Dec-2026:** crossfade and equalizer by ear, Stop during a playlist download, media keys and widget, second start, saved keys, smaller model on battery, support bundle, gamepad.

**Found after the release, 01-Jan-2027** (in 0.7.0; plan: [PLAN-0.7.1-FIXES.md](PLAN-0.7.1-FIXES.md)):
- Spotify links find nothing: Spotify gives a browser user agent no title (checked live). **Fixed in 0.7.1.**
- Rebuild adds the songs in `_orphans` to the library and leaves the files there; emptying that folder then deletes them. **Fixed in 0.7.1.**
- With a library that was read only in part, "Sweep orphaned files" and "Repair paths" still run, playlists of one name are merged, and a saved playlist loses its unread songs. **Fixed in 0.7.1.**
- "feat." leaves its dot at the guest's name in the tags. **Fixed in 0.7.1**; files tagged before keep it until their tags are written again.
- A save that finds the database busy or the disk full is lost. **Fixed in 0.7.1.**
- The window stopped answering for 2 to 6 s during several downloads: starting yt-dlp and waiting for it held threads the window needed. **Fixed in 0.7.1** (`ProcessRunner`).

**Left open, for after 0.7.0.** The queue and the page of a deleted playlist are **fixed in 0.7.1** (Task 6 of the plan); SoundCloud, 32-bit FLAC and backups are fixed in 0.7.2; the loud crossfade start on Linux could not be reproduced:
- When a song cannot start because its file is gone, the player shows the length of the song before it. **Fixed in 0.7.1**: it shows the length saved with the song, also while a song is still downloading.
- Closing NullWave or "Restart to update" in the first seconds after adding a YouTube link does not ask, and the link is gone (seen once on Windows, 24-Dec-2026). Cause, read in the code: `TrackInputViewModel.AddTrackAsync`
  waits for the lookup (needed for the "split this mix?" question) before the song is in the library, and `MainWindow.MustAsk` knows only downloads. Idea: count a running add as busy too.
  Users of 0.7.0 do not have this gap: the question is still hidden, so without `--dev` the song is saved at once (the Windows copy did run in dev mode). **Fixed in 0.7.1**: a running add counts as busy.
- The last song of a playlist plays a second time in its own place when it was queued by hand or moved up in the queue, and comes back when it was taken out of the queue. In library order the
  songs after the playing one can play again after the end when an earlier song was queued by hand.
- Moving a song in the playing playlist, or putting one back in the middle, rebuilds the automatic part of the queue, so an order made there by hand is lost.
- A song added to a playlist does not reach the queue while a sorted or filtered page of it plays. After an emptied playlist, Next goes on in the library.
- SoundCloud: a short link (`on.soundcloud.com`) to a set and the page `/albums` still add one song.
- Linux: in 1 of 3 crossfades the next song was heard at full volume for about 0.05 s at its start (measured on a silent sound device). Probably item 4: the system restores the old volume of the stream first.
- After the open playlist is deleted, the page stays empty: no text, nothing marked in the sidebar. "Undo" works. What to show there is the owner's choice (another playlist, the library, or a short text).
- Joining 32-bit FLAC files gives 24 bits. A single picture over 100 MB is put in a backup but not restored. Backups made before an upgrade are never deleted.

**Measured with real sound, 24-Dec-2026** (VLC, silent sound device): moving the volume during a crossfade takes effect at once without a jump; muted during a fade stays silent to the end; pause during a crossfade
fades from the present volume, and play comes back to the full one.
**Tried by hand in the VMs** (Windows session): a real SoundCloud set of 50 songs, a real keyring that is locked, reset or missing. All fine. On Windows the tests pass, and "Wipe everything" and "Restart to update" were tried in Windows Sandbox (`f498aa0`).

## Seen on 23-Dec-2026, but not NullWave bugs

- **The laptop's clock is 4 hours ahead after sleep.** Windows is on the same laptop and keeps the hardware clock in local time; Fedora read it as UTC. Lasting fix: hardware clock
  in UTC for both. Fedora: `sudo timedatectl set-local-rtc 0`. Windows (as administrator):
  `reg add "HKLM\SYSTEM\CurrentControlSet\Control\TimeZoneInformation" /v RealTimeIsUniversal /t REG_DWORD /d 1 /f`.
  After `set-local-rtc 0`, run `sudo hwclock --systohc --utc && systemctl reboot`: until the restart Fedora kept writing local time to the hardware clock.
  Checked 23-Dec-2026: right after the restart and 15 minutes later. The Windows half is not done yet.
- **After such a jump `dotnet build` and `dotnet test` can use old files without saying so:** the built files are dated in the future and count as newer than your changes. Delete `bin` and `obj`, or `touch` them.
- Playback pauses when the chosen output device disappears: WirePlumber's own setting `linking.pause-playback`. Play and Next then work on the normal output.
- Switching Mono during a song cuts the sound for about 0.9 s (known VLC 3 limit). A radio stream took about 6 s to start on a slow network.
- One toast was empty in a Settings screenshot: probably the screenshot fault from item 8, not checked.

## Tested on Fedora, 23-Dec-2026 (0.7.0)

Fedora 45 Workstation, GNOME on Wayland, .NET SDK 10.0.115, VLC 3.0.24, PipeWire 1.6.12, WirePlumber 0.5.19, FFmpeg 9.0.3, yt-dlp 2026.12.12,
node as JS runtime (no deno). Source: `bf234f3` plus the fixes above (all but item 14). Packages: CI run 51318159762, built from `c3b47c3`, so **not** the
newest commit. Every run used an empty scratch folder. The letters are those of [FEDORA-CHECKLIST-0.7.0.md](FEDORA-CHECKLIST-0.7.0.md).

| Part | Tested | Result |
|---|---|---|
| A1 | Debug and Release build | 0 warnings, 0 errors |
| A1 | `dotnet test`, whole suite | 2480 of 2480 before the changes, 2482 of 2482 after them, none skipped. Only part of it: item 13 |
| A1 | Smoke walk, 54 pictures looked through in English and Russian | 77 steps, 0 failed; items 7, 12 |
| A2 | Checksums; tar.gz and AppImage start, play mp3, flac, m4a, exit | passed, exit code 0, no problems logged |
| A2 | Smoke walk on the packed program | 77 steps, 0 failed |
| A2 | Start-up hang line | still there: 253 ms packed, 491 ms Debug (item 5) |
| A3 | 0.6.6 AppImage with 50 songs, then 0.7.0 AppImage on the same folder | 50 songs, language, theme and crossfade kept, backup made, schema 13, integrity ok, no `.tmp-shm` or `.tmp-wal` |
| A4 | Radio: https stream, `.pls`, `.m3u` | plays; item 16 for a plain `.aac` address |
| A4 | Stream volume after a restart | follows the slider |
| A4 | Equalizer on/off and preamp, ReplayGain switch, "Level loud tracks", near-gapless, crossfade then Next at once | no gap, freeze or error (measured, not heard). An equalizer preset was not measured |
| A4 | Output device: switch, and remove the one in use | switch works; removing it pauses (see above) |
| A5 | MPRIS over D-Bus: metadata, play/pause, seek, position, volume | passed. Next only inside the app: no queue was loaded for the MPRIS call |
| A5 | Second start | ends with "already running", code 0. That the first window comes to the front was not proven |
| A5 | Exit during a download; `kill -TERM` | asks first; ends with 0, no yt-dlp left |
| A5 | Keep-awake | on while playing, off on pause |
| A5 | Russian: 7a, 7c, 7d | seen right (7a after the fix) |
| A6 | Synced lyrics scroll, Reload | passed (LRCLIB) |
| A6 | Ctrl+K: songs, commands, online search | passed, 15 + 15 online results |
| A6 | Track editor: cut and split MP3, cut FLAC | originals unchanged (same checksums); items found and fixed: 9. FLAC join only by a test |
| A6 | Four winter pictures and Snowy night, Dark and Light | drawn, text readable |
| A6 | Downloads: one video, Stop on a playlist, restart with waiting ones | passed, no `.part` files left |
| A6 | Plugin store Refresh | clear message (list not signed), no crash |
| A7 | Rights | data folder 700, `keys.enc` 600 |
| B | Pairing over Wi-Fi: laptop 0.7.0 as host, Windows 0.7.1 (in development) as guest | same code (796 578) on both, paired, "Read only", no log errors, no firewall change needed. Windows reports it reached the laptop again after its own restart |
| B | Pairing of two copies on the laptop (loopback) | same code on both, paired |
| - | Profile: "Save as image", "Export profile card" | wrong, fixed: item 15 |
| 11 | Own key per folder, real keyring (oo7), commit `6a4c3eb` | passed: keys deleted in one folder, the other two still opened; a folder from the version before got its own key at the first start; the shared key and the real files were not touched |
| 20 | First start of a new folder with Profile open, keyring open | passed: window after 2.2 s, Profile at once, no warnings. A closed keyring was not tried |
| 22 | "Member since": new, saved date, no date | right; the third only after the fix of item 23 |
| 7b, 12 | Russian song list beside queue and lyrics, 1280 x 780; language switched with songs on screen | passed |
| 17 | File sizes on the Files page in Russian | passed (Б, КБ, МБ). Small: "1016.3 КБ" has a point, Russian uses a comma |
| 21 | Dock icon, AppImage of `613ecf9` | the menu entry it writes is valid and its `StartupWMClass` is the class of the window (`NullWave`), which is what GNOME looks for. Not seen by eye: GNOME lets no program take a picture of the dock |
| A6 | Plugin store from the real address, commit `db53474`: Refresh, install SomaFM 1.0.0 and laut.fm 1.0.0, play one station of each | passed: signed list loads, website shown before Install, both run in their own process, both stations play, both processes end with the app |
| A6 | Environment of a plugin process | no `NULLWAVE_*` variables; everything else is passed on, as `docs/PLUGINS.md` says. Idea for 0.7.1: pass only a short list of allowed variables |
| - | Leaving a radio stream (laut.fm to SomaFM) | plays, but the stop took 0.94 s, once; the window did not freeze. This is the "slow stop" of December that could not be reproduced then. Open, not looked into |
| - | Removing a store plugin (laut.fm) | passed: process ends at once, Install is offered again, folder gone after the next start. Installed again before the restart: the new copy stays, only the old folder is deleted |
| A2 | Packages of CI run 51395035237 (`613ecf9`): checksums; AppImage and tar.gz start, play mp3, flac, m4a, exit | passed, exit code 0 (tar.gz), only warnings: MusicBrainz answered 503 |
| A3 | 0.6.6 AppImage with 50 songs, then this 0.7.0 AppImage on the same folder | 50 songs, Russian, Dark and crossfade of 7 s kept, backup made, schema 13, integrity ok |
| - | `nullwave://plugin/install?id=...` with `xdg-open`, app open and app closed | passed: opens the question for the right plugin. SomaFM installed from the AppImage and started again with the next AppImage start |
| - | Settings > Integrations right at the start | window busy for 2.0 to 2.6 s (Debug, twice), 1.4 s (tar.gz). Opening it later was not timed. Open, not looked into |

**Not tested:** wipe (on purpose, item 11); updating a store plugin (there is no newer version yet); password backup and restore; that a second start brings the first window to the front; pairing with Windows as host, Deny, a used
invite; the rest of section B (listening by ear, media keys and widget, tray, drag and drop, gamepad, battery, real keys in the keyring,
`nullwave://` from the browser); section C; the fixes on Windows.

## Passed on Fedora, 2026-12-18 (for the record)

`dotnet build` 0 warnings; `dotnet test` 2068 of 2068; smoke test 77 of 77; mp3, flac and m4a play at the same level;
MPRIS play, pause, next, previous, seek, set position and volume over D-Bus; ReplayGain (a -6 dB tag plays exactly 6.0 dB
quieter); audiobook speed 1.5x and resume at the saved position after a restart; the Files page on Linux paths; Mono switches (about 0.5 to 2 s disturbance
when toggled during a track, none when a track starts with Mono on); equalizer toggle without a dropout; crossfade then
immediate Next without a freeze; Albums page, Rebuild, Ctrl+K.

On `dev/v0.6.6` at `c43bdde`: `dotnet test` 2097 of 2097; smoke test 77 of 77; album, artist and crossfade playback stay inside
their list (a 1.5 s track with a 5 s fade plays and the next follows); a removed file stays out of the library after a restart
and comes back with Rebuild (when the folder is a download folder; Rebuild does not scan the inbox folder); Light theme in Russian
for the pages listed in item 7.

## Not tested (needs a person or hardware)

Section B of [FEDORA-CHECKLIST-0.7.0.md](FEDORA-CHECKLIST-0.7.0.md), password backup and restore (the dev channel refuses password fields), Wipe everything (hold to confirm), arm64.
