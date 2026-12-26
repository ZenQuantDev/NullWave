# Next features: 14 worked-out designs (25-Dec-2026)

From the brainstorm of 25-Dec-2026, checked against the code of `dev/v0.7.1` (`7aad2e8`). They are planned for **0.7.2** (owner, 25-Dec-2026: 0.7.1 gets bug fixes, new features go to 0.7.2). Work began on 26-Dec-2026; what is built and what was corrected: [PLAN-0.7.2.md](PLAN-0.7.2.md).
This file says what each feature does and why. **How to build it, task by task: [guides/](guides/README.md)**, one guide per feature. Each part is approved by the owner before its code. Numbers are names, not the order; the order is in the table.

Sizes: S = small, M = medium, L = large. **(memory)** = not checked on 25-Dec-2026. **(proposal)** = Claude's choice, the owner can change it.

## Contents

- [Overview and order](#overview-and-order)
- [Questions for the owner](#questions-for-the-owner)
- [Rules for all 14](#rules-for-all-14)
- [1. Song history](#1-song-history)
- [2. Follow a YouTube playlist](#2-follow-a-youtube-playlist)
- [3. "A month ago" mix](#3-a-month-ago-mix)
- [4. Phone folder that updates itself](#4-phone-folder-that-updates-itself)
- [5. System notifications](#5-system-notifications)
- [6. New songs from your artists](#6-new-songs-from-your-artists)
- [7. Quieter while friends talk](#7-quieter-while-friends-talk)
- [8. Full-screen player](#8-full-screen-player)
- [9. Album version instead of the music video](#9-album-version-instead-of-the-music-video)
- [10. Music that learns your game](#10-music-that-learns-your-game)
- [11. Yearly recap](#11-yearly-recap)
- [12. Downloadable wallpapers](#12-downloadable-wallpapers)
- [13. Your own transition between two songs](#13-your-own-transition-between-two-songs)
- [14. Library sync](#14-library-sync)
- [What was checked, and what was not](#what-was-checked-and-what-was-not)

## Overview and order

| Order (proposal) | Feature | Size | Needs first | State | Guide |
|---|---|---|---|---|---|
| 1st | 1. Song history | S | - | **Decided** (owner): for everyone, with a switch; in 0.7.2, own table. **Built**, not released | [01](guides/01-song-history.md) |
| 2nd | 2. Follow a YouTube playlist | M-L | - | **Built**, hidden | [02](guides/02-follow-playlist.md) |
| 3rd | 4. Phone folder that updates itself | M | a test with the phone | **Built**, hidden; not tried with a phone | [04](guides/04-phone-folder.md) |
| 4th | 5. System notifications | S-M | a click on a message, by hand | **Built**, hidden | [05](guides/05-system-notifications.md) |
| 5th | 9. Album version instead of the video | M | - | **Built**, hidden | [09](guides/09-album-version.md) |
| 6th | 3. "A month ago" mix | S | 1, and two months of history | **Built**, hidden | [03](guides/03-month-ago-mix.md) |
| 7th | 8. Full-screen player | M | - | **Built**, hidden | [08](guides/08-full-screen-player.md) |
| 8th | 6. New songs from your artists | M | - | **Built**, hidden, with MusicBrainz | [06](guides/06-new-songs-from-artists.md) |
| 9th | 7. Quieter while friends talk | M | try Discord's own setting first | **Built**, hidden; not tried with a call | [07](guides/07-quieter-while-talking.md) |
| 10th | 11. Yearly recap | M | 1; phone plays (0.8.0) | **Built**, hidden until 0.8.0 | [11](guides/11-yearly-recap.md) |
| 11th | 10. Music that learns your game | M | 1, 5 | **Built**, hidden; not tried with a real game | [10](guides/10-game-music.md) |
| 12th | 12. Downloadable wallpapers | M | a repository | **Code built**, hidden; 39 pictures chosen and ready on the laptop | [12](guides/12-wallpapers.md) |
| 13th | 13. Your own transition | M | listening to it | **Built**, hidden | [13](guides/13-own-transition.md) |
| 14th | 14. Library sync | L | pairing steps 1, 2, 5b, 7, tested on two real devices; lasting song keys (0.7.2) | built 26-Dec-2026, hidden, one of the five | [14](guides/14-library-sync.md) |

**Three to start with:** 1, 2 and 4. They fit how the owner listens: songs from YouTube, mostly on the phone.
**When:** for 0.7.2, after what 0.7.1 has now is tested; the owner starts each one (24 and 25-Dec-2026).

What reading the code changed since the first list:

- **2 is bigger than first said.** Importing a YouTube playlist today only adds its songs to the library. It makes no playlist in NullWave, and it does not remember the link.
- **4 cannot do everything.** Songs can reach the phone by themselves; Samsung Music playlists are probably imported by hand.
- **7 partly exists in Discord.** Its "Attenuation" setting lowers all other apps, so also the game. NullWave would lower only the music.
- **10 has a catch.** During a full-screen game nobody sees a message in NullWave's window.

## Questions for the owner

**Answered on 26-Dec-2026: the proposals are used, for all of them.**

| For | Question | Proposal |
|---|---|---|
| 1 | Own table for plays (A), or three columns in the streak's table (B)? See [guide 01](guides/01-song-history.md#two-designs-one-to-choose-a-is-chosen) | A |
| 1 | A "Clear song history" button beside the switch? | yes |
| 2 | New songs in a followed list: add by themselves, or tell first? | tell first; a tick per list for "add by itself" |
| 3 | Its own list in the sidebar, or only a button? | in the sidebar, once it has 10 songs |
| 4 | A song you removed from NullWave: also remove it from the phone folder? | yes, but ask when it is more than 10 songs at once |
| 5 | Also a message at every song change? | no, Windows and Linux already show the song |
| 6 | How many artists at most? | 50 |
| 8 | Which design: A, B or C? | A |
| 9 | Swap one song at a time, or a list? | one song first, then the list |
| 10 | May NullWave start music by itself for a game you ticked? | yes, only for games you ticked |
| 11 | Rank by number of plays or by minutes? | plays |
| 12 | Who picks the pictures? | Claude suggests 40, the owner picks |
| 14 | How long is "no answer" before the newer change wins? | 7 days |

## Rules for all 14

- **Hidden until the owner shows it.** They get their own switch, `DevMode.ShowFutureFeatures`, because `ShowV07Features` goes away when pairing is shown. Song history is the exception: it is decided for everyone.
- **Hidden means off:** no request, no timer, no message for normal users.
- **Nothing is deleted without asking,** and files go to the recycle bin (`RecycleBin`).
- **Network:** nothing before the user turned the feature on. Every address goes into `Helpers/NetworkHosts.cs` and `PRIVACY.md` (`DocsTruthTests` compares them).
- **Background work:** late after the start, one job at a time, not on battery (as `StartLoudnessScan` does), and downloads only with the downloader's consent.
- **Database:** only new tables or new columns. sqlite-net's `CreateTable` adds both, so older versions still open the library. A new app version makes a backup before it opens the library (`BackupBeforeUpgrade`).
- **Texts** in English and Russian (`Locales.cs`, `Locales.ru.cs`; tests compare them). Times are saved in UTC.
- **The main window keeps its look** (owner's rule).

---

## 1. Song history

**What the user gets.** NullWave remembers which song was played when. By itself it shows nothing new. It is the base for 3, 10, 11 and the play counts in 14. It cannot be filled in later, so it comes first.

**Today.** A song counts as played after 30 s, or earlier for short songs (`PlayerViewModel.CheckPlayRecorded`, and `FinishCurrentTrack` at the end). That raises `PlayCount` and overwrites `LastPlayed`. `ListeningSegments` saves how long music played each day, but not which song.

**Logic.**
- One row per counted play: song, title and artist as they were, start time, seconds heard, day, kind. The moment is the same as for the play count, so the two never disagree.
- The row is written when the play counts, and its seconds are corrected when the song ends. After a crash the play is still there, only its seconds are too low.
- Previews in dialogs do not count. A song on repeat makes one row each time.
- Merging duplicates moves the rows to the song that stays. Removing a song keeps its rows, or the recap would forget it; title and artist are saved for that.
- The day is the streak's day (a new day starts at 04:00) and is written once. A later change of time zone does not move old plays.
- Switch off: nothing new is saved, old rows stay until "Clear song history".

**Limits.** Plays on the phone are not in it until the phone server (0.8.0). Old plays have no dates. Backups contain the history; `PRIVACY.md` must say so. Size: about 10 MB a year at 100 songs a day (estimate).

**Build:** task by task in [guide 01](guides/01-song-history.md).

---

## 2. Follow a YouTube playlist

**What the user gets.** A playlist in NullWave that belongs to a YouTube playlist. Once a day NullWave looks for new songs. It also says which songs are gone: "Gone from YouTube, you still have it."

**Today.** `DownloadService.DownloadPlaylistAsync` reads the list with yt-dlp (`--flat-playlist --dump-json`) and downloads what is missing. Songs the library has are skipped. No NullWave playlist is made, and the link is forgotten.

**Logic.**
1. After an import, or by right-click on a playlist: "Follow this YouTube playlist". NullWave makes or takes a playlist and puts in **all** songs of the list, also those the library already had (found by link; the library's index has a `url:` key).
2. For every entry it saves link, title, first seen, last seen and state: *there*, *not in the list any more*, *gone from YouTube*.
3. A check compares the new reading with the saved one:

| Case | What happens |
|---|---|
| New link | "3 new songs" on the playlist page, with "Add". With "add by itself" ticked they are downloaded |
| Entry listed, but private or deleted | state "gone from YouTube" |
| Entry missing | ask YouTube once about that one video. Unavailable: "gone from YouTube". Available: "not in the list any more" |
| Reading failed, came back empty, or lost more than half its entries | nothing changes; "Could not check today". After 7 failed days one message. A short but not empty list that stays the same for 3 days is believed, or a list the user really shortened would never be checked again |
| A song the user removed in NullWave | it was seen before, so it is not offered again |

4. A song that is gone is never deleted here. If its file is missing too: "Find another version" (the online search).

**Not possible.** YouTube Mixes (`RD...`) are made fresh each time, so they cannot be followed. Private lists need browser cookies; not in the first version. If the title of a gone video was never saved, it cannot be brought back, so the first reading matters.

**When it checks.** At most once in 24 hours per list, at the earliest 60 s after the start.

**Data.** `FollowedLists` (Id, Url, ListId, PlaylistId, AutoAdd, LastCheckedUtcMs, LastGoodCount, FailedDays) and `FollowedItems` (FollowId, Url, Title, Channel, FirstSeenUtcMs, LastSeenUtcMs, State).

**Build.**
1. Split the reading out of `DownloadPlaylistCoreAsync` into its own method that returns the entries or the reason it failed. Existing imports use it unchanged.
2. `PlaylistDiff`: old entries and new reading in, changes out. No network and no database, so every row of the table above gets a test.
3. The two tables, and "Follow" after an import. The playlist is filled in the order of the list.
4. The daily check, the line on the playlist page, the mark on a song.
5. `PRIVACY.md`: followed lists contact youtube.com once a day.

**Checked 25-Dec-2026.** Lists of 182, 200, 29 and 11 entries were read without an error. A list that does not exist ends with exit code 1 and "The playlist does not exist", so a failure can be told from an empty list. yt-dlp says that it lists unavailable videos too ([README](https://github.com/yt-dlp/yt-dlp#differences-in-default-behavior)). **Not seen:** a list that contains a deleted video, so how it is marked must be tested first.

**Why it is worth it.** People use separate tools only for this: [playlist-backup](https://github.com/SCRedstone/playlist-backup) and [YT-PMK](https://github.com/remixer-dec/YT-PMK) for vanished songs, [Pinchflat](https://github.com/kieraneglin/pinchflat) for new ones.

---

## 3. "A month ago" mix

**What the user gets.** A smart playlist of songs they played a lot and then stopped playing.

**Today.** "Forgotten Favorites" takes songs with at least 2 plays, the last one over 90 days ago. It knows only the last play, so one play after half a year removes a song, and it cannot see that a song was once played every day.

**Logic (proposal).**
- *Loved then:* at least 3 plays on at least 2 different days, between 120 and 30 days ago.
- *Quiet now:* no play in the last 30 days.
- Most plays first, at most 50 songs. Radio and audiobooks stay out.
- Shown only when at least 10 songs qualify, so there is no empty list for months.
- "Forgotten Favorites" stays: it covers what is older than 90 days, and it works without the history.

**Limits.** History starts with 0.7.2 (no date yet), so the first real list comes about two months after that release. **Songs heard only on the phone look forgotten** until 0.8.0 brings the phone's plays. For the owner, who listens mostly on the phone, that is a real weakness: another reason not to build it first.

**Build.** `DatabaseService`: plays and different days per song between two dates. `SmartPlaylistService`: one more definition whose filter reads those numbers; a fixed id in `SmartPlaylistIds`, a name and an icon. Sidebar and playlist page already show everything in `All`. Tests with a fixed clock: 29, 30, 120 and 121 days ago, all plays on one day, a removed song.

---

## 4. Phone folder that updates itself

**What the user gets.** "Send to phone" once, then never again: the folder stays up to date, and Syncthing carries it to the phone.

**Today.** Built on 26-Dec-2026, hidden (see the top of [guide 04](guides/04-phone-folder.md)). Before that: `ExportService.ExportForPhoneAsync` copies songs into artist folders, writes playlists with relative paths, and keeps a list (`.nullwave-export.json`) of what it copied. The folder is remembered; which artists or playlists were ticked is not.

**Missing.** It runs only by hand. A corrected title or cover never reaches a copy that exists. Removed songs stay forever. "Only new" skips songs that were moved away.

**Logic.**
- New tick in the dialog: "Keep this folder up to date". It saves the folder and the choice (all, artists or playlists).
- A run starts 2 minutes after the last change in the library, and at the start of the app; the quiet-time pattern of `InboxWatcher`.
- **Changed song:** the list also saves size, date and the tags that were written. If one differs, the copy is made again under the same name.
- **Removed song:** only a file that is in NullWave's own list and was not changed since is taken away, to the recycle bin. More than 10 at once: ask first. This stops an empty or wrong library from emptying the phone.
- If the folder cannot be reached (a stick was pulled out), nothing is done and nothing is marked as removed.
- The old form of the list (song to path) must still be readable. The new facts go into a second file, so the old one does not change.

**The way to the phone.** NullWave only fills a folder. Syncthing runs beside it, on the PC and on the phone, set up by the user; a short guide goes into `GUIDE.md`. A phone on a cable has no normal path in Windows, so NullWave cannot write to it.

**Limits.**
- **Playlists.** Samsung Music imports `.m3u` files from its own menu ([help page](https://www.samsung.com/levant/support/apps-services/how-to-import-and-export-samsung-music-playlists/)). Whether an imported playlist follows later changes of the file is not known. Test this before building.
- **Syncthing on Android.** The official app was [archived in Dec 2024](https://github.com/syncthing/syncthing-android). The follow-up, Syncthing-Fork, is still [on F-Droid](https://f-droid.org/en/packages/com.github.catfriend1.syncthingfork/), but its maintainer changed and [people asked questions about that](https://forum.syncthing.net/t/does-anyone-know-why-syncthing-fork-is-no-longer-available-on-github/25661). The user should know this before installing it.
- A second copy of the music: about 3 GB for 600 songs (estimate). Links instead of copies do not work, because the copies get other tags.
- The phone server of 0.8.0 will do much of this without a copy. This feature is the simple way until then, and for players without a server.

**Build.** 1. **Test with the phone first:** Syncthing-Fork, one folder, one changed song, one changed playlist. 2. New list format that reads the old one. 3. Compare-and-copy with tests: changed, removed, more than 10, folder gone, a file the user changed. 4. The tick, the saved choice, the timer. 5. The guide.

---

## 5. System notifications

**What the user gets.** A message from Windows or Linux when something finished while NullWave was not in front: a playlist was imported, a download failed, a followed list has new songs.

**Today.** Built on 26-Dec-2026, hidden (see the top of [guide 05](guides/05-system-notifications.md)). A click brings NullWave to the front (added after the first hand tests). Open: a real click, and a try on Linux.

**Logic.**
- One switch, "Also show as system notifications", **off by default**, under the three switches that exist.
- The router's rules stay: NullWave in front means only in the window; not in front means only the system; errors always in the window too.
- Not everything goes out: only results that took a while (imports, downloads, conversions, checks), errors and the streak reminder. Never progress, and never "Link copied".
- At most one message in 10 seconds; more become "4 downloads finished".
- No message at song changes (proposal): the systems show the song already.
- A click brings NullWave to the front.

**Windows.** `ToastNotificationManager` through the raw calls that `SmtcMediaControls` uses already, so no new package. Its helpers (`ActivationFactory`, `Slot`, `Check`, `SetString`) move into a shared file. Windows needs a Start menu shortcut with the app's id ([Microsoft](https://learn.microsoft.com/en-us/windows/win32/shell/enable-desktop-toast-with-appusermodelid)). `WindowsAppName` makes one for portable and development runs; the installer makes its own.
**The open point is the click.** Without a registered COM class, Windows can show a message but does not call the running program back (from a Microsoft page that is gone now, so test it; the older page on [reacting to a click](https://learn.microsoft.com/en-us/previous-versions/windows/desktop/win32_tile_badge_notif/respond-to-toast-activations) still exists). If the click starts NullWave again, `SingleInstancePipe` should bring the open window to the front; if not, the first version only shows.

**Linux.** `org.freedesktop.Notifications` over the D-Bus library that `MprisMediaControls` uses. `replaces_id` changes a message instead of stacking a second one.

**Build.** 1. A throwaway test on Windows: installed and portable, message and click. 2. `INativeToastSink` with a Windows and a Linux version. 3. `ToastService.Show` asks the router; tests with a fake sink count one call per route. 4. The switch and its texts. 5. By hand: Windows, GNOME, KDE.

---

## 6. New songs from your artists

**What the user gets.** A "New" list with fresh releases of artists they chose, each with "Listen" and "Add".

**Today.** Built on 26-Dec-2026, hidden (see the top of [guide 06](guides/06-new-songs-from-artists.md)). Before that: The Deezer plugin finds artists and covers without a key. Online search and "Listen without adding" exist. Nothing looks at release dates.

**Logic.**
- "Tell me about new songs" on an artist. The first time NullWave shows picture and name of what it found, because two artists can share a name. The user confirms once and the id is saved.
- Once a day per artist: ask MusicBrainz (first design: Deezer) for the releases, keep those since the day of following and not older than 60 days.
- **Leave out what is not new.** The test artist's "newest" releases were all anniversary and special editions of a 2013 album. So: skip titles with words like *remaster, anniversary, deluxe, edition, live, karaoke, instrumental, outtakes*, and skip songs the library has (`TrackNormalizer.IdentityKey`).
- Each release is shown once. "Not interested" hides it for good.
- "Add" searches online for artist and title and prefers a hit with the same length (within 3 s). The user sees the hit before it is added. **Nothing is downloaded by itself.**

**Data.** `FollowedArtists` (ArtistKey, Name, SourceId, Source, SinceUtcMs, LastCheckedUtcMs) and `SeenReleases` (ReleaseId, ArtistKey, Title, Date, State).

**Build.** 1. A new flag and two methods with an empty default on `IMetadataProvider`, which the Deezer plugin fills (contracts 1.4, `docs/PLUGINS.md`). A new plugin kind would need a class for every combination of kinds. With the plugin off, the feature is off. 2. `ReleaseFilter` without network, tested with saved answers. 3. The daily check. 4. The list: a filter in the library or a card on the artist page, not a new main page (proposal). 5. `PRIVACY.md`: Deezer gets the ids of followed artists once a day.

**Checked.** `api.deezer.com/artist/{id}/albums` gave date and kind (album, single) without a key, tried with one artist. **Not checked:** small and Georgian artists, how many requests are allowed, Deezer's terms for this use. MusicBrainz is the second source if Deezer does not fit.

---

## 7. Quieter while friends talk

**What the user gets.** Someone talks in Discord, the music goes down; they stop, it comes back. The game stays as loud as it is.

**Try this first.** Discord has "Attenuation" in Voice & Video ([help page](https://support.discord.com/hc/en-us/articles/206342888-How-do-I-stop-Discord-from-lowering-my-volume-when-someone-else-is-talking)). It lowers **other apps**, so the game too. If that is good enough for the owner, this feature is not needed. Built on 26-Dec-2026 all the same, hidden (see the top of [guide 07](guides/07-quieter-while-talking.md)). [Autogoose](https://zen-ben.itch.io/autogoose) is a separate tool that does it.

**Logic.**
- The user picks the apps, from a list of what makes sound right now. A game is not suggested: it is never silent.
- Louder than a small limit for 150 ms: music goes to 30 % in 0.2 s. Silent for 1.5 s: back in 0.8 s. So short pauses between words do not pump, and a single click does not trigger.
- The volume control does not move, and the volume the user set never changes. Changing the volume during this works as always.
- Runs only while music plays. Off by default.

**Limits.** Voice chat inside a game cannot be told apart from the game. A friend who streams their screen with sound keeps the music low. Discord on another sound device: all active devices must be read, not only the default one. If Discord's own setting is on as well, the music is lowered twice. Windows only at first; on Linux PipeWire would need its own way.

**Where in the code.** `PlaybackService` uses `_targetVolume` in about ten places (setting, fading, crossfade). A second number, `_duck` (1.0 to 0.1), is multiplied in where a value goes to VLC. The getter `Volume` reads the player and must return the user's value instead, or the slider would jump.

**Build.** 1. Test with real Discord, about an hour of play. 2. `DuckRule`: levels over time in, factor out; no Windows calls, all times tested. 3. `AppSoundLevels` (Windows Core Audio, raw calls as in `SmtcMediaControls`): 10 readings a second, the list of apps every 5 s. 4. The factor in `PlaybackService`; tests that slider and saved volume stay. 5. The settings card.

**Checked.** On the owner's PC Windows gave a program the level of a sound session without special rights, 100 readings in 1 ms. Only the system's own session was open, so a real app is untested. It only reads levels and never touches a game's process; no anti-cheat vendor was asked.

---

## 8. Full-screen player

**What the user gets.** F11 fills the screen today with the normal window. New: a page only for the song, for a TV, a second screen or the sofa.

**Today.** Lyrics with moving lines (`LyricsView`, with a large size), covers, controls, gamepad (`GamepadRouter`), protection for OLED screens (`PixelShiftBehavior`) and full screen itself exist.

**Three designs, the owner picks one:**

```
A  Cover and lyrics            B  Lyrics first                C  Calm
+--------------------------+   +--------------------------+   +--------------------------+
|  +--------+   line        |  |      earlier line        |   |                          |
|  | cover  |   line        |  |   THE LINE BEING SUNG    |   |        +------+          |
|  |        | > THIS LINE   |  |       next line          |   |        | cover|   21:40  |
|  +--------+   line        |  |                          |   |        +------+          |
|  Title                    |  |  blurred cover behind    |   |     Title - Artist       |
|  Artist   ----o------     |  |  Title - Artist  --o---  |   |   scene or wallpaper     |
+--------------------------+   +--------------------------+   +--------------------------+
```

- **A (proposal):** useful for every song. Without lyrics the cover moves to the middle.
- **B:** best for singing along, empty for songs without lyrics.
- **C:** best for a TV in the background, hardly any controls.

**Logic.**
- Opens with a button on the player bar and a key; F11 keeps its meaning. Esc or the gamepad's back button closes it and restores the window's size.
- It lies over the main window, so the main window keeps its look and nothing is loaded twice.
- Controls and the mouse pointer disappear after 3 s without movement, but not while a control has the keyboard focus.
- The screen stays on while music plays and the page is open. Closed or paused: normal again.
- Covers from YouTube can be small (480 x 360 px). They are enlarged at most twice; the rest is a blurred copy.
- Narrow or upright windows: cover on top, lyrics below. Reduced effects: no blur, no movement.

**Build.** 1. The owner picks a design. 2. `NowPlayingView` as a layer in the main window, using `LyricsView` and the existing player commands. 3. Hiding controls, Esc, gamepad. 4. Keeping the screen on: `KeepAwake` gets a second request on Windows; the call it uses on Linux already keeps the screen on. 5. Checked at 1280 x 720, 1920 x 1080, ultrawide, upright, and with large text.

---

## 9. Album version instead of the music video

**What the user gets.** Songs taken from music videos often have an intro, talking or a pause. NullWave finds the clean version and swaps the file. Plays, playlists, favourite and cover stay. Lyrics fit better too, because their times are made for the album version.

**Today.** Built on 26-Dec-2026, hidden (see the top of [guide 09](guides/09-album-version.md)). Before that: "Cut non-music parts" removes what SponsorBlock users marked, so only for marked videos. Nothing compares lengths; the Deezer plugin throws the length away (`ParseTrack`).

**Logic.**
1. **Is it a video version?** Ask MusicBrainz (first design: Deezer) for artist and title. The names must match after normalising, or the answer is ignored. The file must be at least **15 s longer** than the album version.
2. **Find it.** Online search gives 15 hits with their lengths. Keep those within 3 s of the album length, drop *live, karaoke, cover, remix, sped up, slowed, 8D, nightcore*, and prefer "Artist - Topic" channels and "Official Audio".
3. **Prove it.** Download it to a temporary file and compare the sound with `SoundMatcher` (0.91 or more = same recording). Below that it is only shown as "maybe".
4. **The user decides.** Both can be heard before the swap.
5. **Swap.** The song keeps its id; file, link and length change. The old file goes to the recycle bin, and "Undo" brings it back.

**Limits.** `SoundMatcher` shifts by at most 15 s, so an intro of 40 s would not be recognised; this comparison needs a larger limit. Many official videos are as long as the album version (checked: 214 s against 213 s); those are fine already and are not offered. Songs Deezer does not know are left alone.

**Build.** 1. **Count first** (as for better tags): a button in Library health, "How many songs are longer than their album version?" If it is only a handful, stop here. 2. `Duration` as an optional value in `TrackDetails`; the Deezer plugin fills it. 3. `VersionPicker` without network, tested with saved search results. 4. Right-click a song > "Find the album version". 5. Later: a list of all of them.

**Checked.** Deezer gave lengths for two of three test songs (213 s and 354 s); the third search came back empty. A YouTube search gave lengths and channels for 8 hits: the right ones at 213-214 s, live and karaoke at 234-307 s.

---

## 10. Music that learns your game

**What the user gets.** NullWave notices that a game runs and offers what they usually play with it.

**Today.** Built on 26-Dec-2026, hidden (see the top of [guide 10](guides/10-game-music.md)). Before that: only the plan. [Research 16](RESEARCH.md) has the plan for detection (Steam first: `RunningAppID` on Windows, `SteamAppId` on Linux) and the rule "suggest, never switch by itself".

**What the history adds.** The plan let the user pick a mood per game. With the history NullWave can learn it: every play gets the game that was running.

**Logic.**
- Opt-in. A new column `GameId` in the history: the Steam number, or empty.
- Learned after at least 20 plays on 3 different days in the same game. The mix is the 30 songs played most in that game, without songs that are mostly skipped.
- The user's own choice for a game (a playlist or a mood) always wins over the learned mix.
- At most one offer per start of a game. "Never for this game" is remembered.

**The catch.** When a game starts, NullWave's window is behind it, and a message there is not seen. Windows can hold system notifications back during full-screen games (memory). So a pure suggestion mostly comes too late. Way out (proposal, **the owner decides**): for each game a tick "Start this music with the game". The user ticked it, so it is no surprise. It never interrupts music that already plays.

**Limits.** Steam only at first. No drawing over games, because of anti-cheat. Game names and numbers stay on the PC, out of logs and support bundles.

**Build.** 1. `IGameDetector` with a Steam version, tested with a fake. 2. The column, written with each play. 3. `GameMix` (plays in, songs out). 4. The settings card: list of seen games, choice, tick. 5. A try with a real game on Windows and Linux.

**Checked.** The value `RunningAppID` exists on the owner's PC and is 0 without a game. Not tried with a running game.

---

## 11. Yearly recap

**What the user gets.** "Your 2027": top songs and artists, minutes, the busiest day, and a picture to share. Made on the PC; nothing is sent.

**Today.** Minutes per day exist since 0.6.6 (`ListeningSegments`). Which songs is missing until 1 is there. Saving a view as a picture works in `ProfileWindow`.

**Content (proposal).**

| Card | From |
|---|---|
| Minutes and days with music | `ListeningSegments` |
| Top 5 songs, top 5 artists | history; by plays, seconds decide a tie |
| Song of each month | history |
| Busiest day, longest streak | `ListeningSegments`, `ListeningStreaks` |
| Discovery of the year | the most played song that was added this year |
| Comeback | a song that came back after at least 90 quiet days |

**Rules.**
- The year goes by the saved day, so New Year's night counts for the evening before.
- Songs are grouped by song; if it was removed, by the saved title and artist. "A, B" counts for the main artist (`TrackCollections.MainArtist`).
- Fewer than 50 plays: no recap, but a friendly line that says why.
- Shown from 1 December to 31 January; "So far this year" can be opened at any time.
- It says "played on this PC" as long as the phone is missing.
- 2027 starts on the day the user gets 0.7.2, not on 1 January. The recap says from which day it counts.

**Limits.** The owner listens mostly on the phone, so without the phone server (0.8.0) the recap shows a small part of the truth. The server receives the phone's plays and writes them into the same history. **That is why it should not be shown before 0.8.0.**

**Build.** 1. `RecapBuilder`: rows and a year in, one record out; tested with fixed rows (tie, removed song, New Year's night, too few plays). 2. The page, reached from the profile. 3. Take the picture export out of `ProfileWindow` so both use it; 1080 x 1920 and 1080 x 1350. 4. Checked in all themes and in Russian.

---

## 12. Downloadable wallpapers

**What the user gets.** A gallery of free paintings and space photos; one click downloads and sets a picture.

**Today.** The code is built (26-Dec-2026), hidden (see the top of [guide 12](guides/12-wallpapers.md)). Before that: `WallpaperCatalog.DownloadAsync` is finished: https only, at most 8 MB, size and SHA-256 checked, safe file names. The address is a placeholder and no page uses it. 12 candidates with their licences are in [RESEARCH.md](RESEARCH.md), "Wallpaper sources".

**Logic.**
- The list lives in its own repository, with small previews (320 px wide). It loads only when the gallery is opened.
- **The list itself must be signed**, like the plugin store's. The SHA-256 protects the pictures, but whoever could change the list could change the hashes too. The store's signing and checking code is reused.
- Per picture: title, artist, year, licence, source, colours (dark or bright), "good for OLED".
- Downloaded pictures count as the user's own: they work offline and in the slideshow. Limit 300 MB, the oldest unused go first, never the one that is set.
- Credits are always visible, also where the licence does not ask for it.

**Pictures.** Only public domain or CC0. Good sources: The Met, Cleveland, Chicago, the National Gallery of Art, NASA. **Not allowed:** Unsplash and Pexels forbid this use, Pixabay is treated the same. Rules for choosing (dark enough for text, no signatures, no faces) are in RESEARCH.md.

**Build.** 1. Claude suggests 40 pictures as one preview page; the owner picks. 2. A last licence check per picture, saved with its source. 3. The repository, the signed list, hosting (the owner publishes). 4. The gallery page and the limit. 5. `NetworkHosts` and `PRIVACY.md`.

---

## 13. Your own transition between two songs

**What the user gets.** They decide how song A goes into song B, once, and hear it like that every time. Spotify added [custom transitions](https://newsroom.spotify.com/2025-12-29/year-in-features) in 2025.

**Today.** Built on 26-Dec-2026, hidden (see the top of [guide 13](guides/13-own-transition.md)); how it sounds is for the owner to judge. Before that: crossfade with silence skipping exists for all songs alike. `PlaybackService.CrossfadeToAsync(next, duration, startSeconds)` can already start the next song in the middle. The track editor draws a waveform.

**Logic.**
- Three numbers per pair: where A stops, where B starts, how long they overlap (0 to 12 s).
- Used when B really follows A, in a playlist or the queue. It wins over the general crossfade, also when crossfade is off, and over "do not cut into an album".
- In the wrong order (B, then A) nothing happens.
- If a file changed its length (converted, cut, swapped), the pair is not used until the user looks at it again.

**Limits.** The pair is used only when NullWave knows B before A ends. That is the usual case, also with shuffle, because the queue is filled 20 songs ahead (`QueueAutoFillSize`). With an empty queue and shuffle on, B is drawn at the last moment and the pair is not used. The start is accurate to about a fifth of a second (estimate), so no beat matching. Only on the PC; the phone never hears it.

**Editor.** Right-click a song in a playlist > "Transition to the next song". Two waveforms one above the other, B can be dragged. "Listen" plays the last 8 seconds of A into B: FFmpeg mixes a short temporary file, which plays as a normal preview, so the player itself does not change.

**Data.** `Transitions` (FromId, ToId, FromEndMs, ToStartMs, FadeMs, both lengths). Merging duplicates moves pairs; removing a song removes them.

**Build.** 1. Table and lookup. 2. `CheckCrossfade` takes the pair's numbers, tests beside the existing crossfade tests. 3. The editor. 4. By ear on Windows and Linux.

**Why late in the order.** Much work for a detail that is heard only on the PC.

---

## 14. Library sync

**Built on 26-Dec-2026, hidden.** The owner agreed to the proposals below. Two things became different while building: a table that is compared with the library instead of a journal of changes (b), and the language is not synced (f). How it works now: [guide 14](guides/14-library-sync.md).

**What the user gets.** Two of their own devices with the same favorites, playlists and play counts. The owner's rules are in [PAIRING.md](PAIRING.md), "Sync": the user chooses what is synced, all devices are equal, a conflict asks and otherwise the newer change wins, deleting always asks, preview and backup before the first run.

**The hard parts, and a proposal for each.**

**a) The same song has a different id on each device.** Songs are matched once and the pair is saved (`SongLinks`): first by the sound (`ContentHash`), then by MusicBrainz or AcoustID, then by link, last by artist and title with at most 10 s difference in length. Unsure matches are shown, never guessed. This is why the lasting song keys (0.7.2) come first.

**b) What changed since last time.** Not by clock. Every device numbers its own changes: 1, 2, 3... Each remembers the last number it saw from the other and asks for what came after.

**c) What is a conflict?** Both sides changed the same thing since they last met. Then:

| Thing | Rule |
|---|---|
| Different songs added to the same playlist | no conflict: keep both |
| Playlist renamed or reordered on both | ask |
| Favorite set here, removed there | ask |
| Deleted on one side | always ask; without an answer nothing is deleted |
| No answer for 7 days | the newer change wins; the other version is kept as a copy for 30 days |

**d) Which is newer, if a clock is wrong?** When connecting, both send their time. If they differ by more than 2 minutes, NullWave does not decide and keeps asking.

**e) Play counts.** Never "the higher number wins", because that loses plays. Plays from the history have their own id, so both histories are simply joined. Plays from before the history are kept as one number per device and added up.

**f) Settings.** Only a short list (theme, language, crossfade and so on). Never keys, folders, window sizes or devices.

**g) Files** do not belong to sync; pairing step 5b sends them.

**Order inside.** 14a favorites and playlists, 14b play counts, 14c settings. Each can be shipped alone.

**Technical limits today.** Paired devices keep one lasting connection (`PeerLink`, pairing step 1, built). A message holds at most 64 KB and at most 100 go out per second, so large data is sent in parts, as lists are.

**Tests that decide whether it may ship.** Two libraries in one test, with thousands of random changes on both sides in random order: afterwards both must be equal and nothing lost. The connection cut after every message. A full disk. A clock one year off. Three devices in a ring. An older version on the other side. Then two real devices for a week.

**Before anyone sees it:** two real devices for a week. Pairing itself was never tried on two real devices either.

---

## What was checked, and what was not

**Checked on 25-Dec-2026:** the code named above; Deezer's release dates (1 artist) and lengths (2 of 3 songs); YouTube search lengths; reading 4 playlists and 1 that does not exist; reading a sound level from Windows; the Steam value without a game. The web pages were read as search results, not in full.

**Not checked:** a followed list with a deleted video; Samsung Music with a changed playlist file; Syncthing with the owner's phone; a click on a Windows notification; Discord's sound level; a running Steam game; small and Georgian artists on Deezer; what the services' terms say about these uses; whether other users want these features (few real requests were found).
