# Next features: the 14 of 0.7.2

From the brainstorm of 25-Dec-2026, for **0.7.2** (owner, 25-Dec-2026: 0.7.1 gets bug fixes, new features go to 0.7.2). **All 14 are built** (26-Dec-2026; wallpapers as code only), on `dev/v0.7.2`, not released.
This file says what each feature does, why, and what limits it. Where the code is and what is open, per feature: [guides/](guides/README.md). State of every feature, what was tried and what waits for the owner: [PLAN-0.7.2.md](PLAN-0.7.2.md). The first designs with their build lists: `git show bebede9:docs/NEXT-FEATURES.md`. Numbers are names, not the order.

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

| Feature | Visible | Not tried | Guide |
|---|---|---|---|
| 1. Song history | everyone | holding Yes in the Clear window by hand | [01](guides/01-song-history.md) |
| 2. Follow a YouTube playlist | hidden | a list with a deleted video | [02](guides/02-follow-playlist.md) |
| 3. "A month ago" mix | hidden | needs two months of real history | [03](guides/03-month-ago-mix.md) |
| 4. Phone folder that updates itself | hidden | playlists on the phone (Samsung Music refused `.m3u8`) | [04](guides/04-phone-folder.md) |
| 5. System notifications | hidden | a real click; Linux | [05](guides/05-system-notifications.md) |
| 6. New songs from your artists | hidden | small and Georgian artists | [06](guides/06-new-songs-from-artists.md) |
| 7. Quieter while friends talk | hidden, Windows | a real Discord call | [07](guides/07-quieter-while-talking.md) |
| 8. Full-screen player | hidden | upright or second screen, a real gamepad | [08](guides/08-full-screen-player.md) |
| 9. Album version instead of the video | hidden | a count over the real library | [09](guides/09-album-version.md) |
| 10. Music that learns your game | hidden | a full round with a real game (only the detection was started once); Linux | [10](guides/10-game-music.md) |
| 11. Yearly recap | hidden until 0.8.0 | a real year | [11](guides/11-yearly-recap.md) |
| 12. Downloadable wallpapers | nowhere yet | no pictures published | [12](guides/12-wallpapers.md) |
| 13. Your own transition | hidden | listening to it (the owner judges) | [13](guides/13-own-transition.md) |
| 14. Library sync | hidden | two real devices | [14](guides/14-library-sync.md) |

## Questions for the owner

Answered on 26-Dec-2026: the proposals are used, for all of them.

| For | Decided |
|---|---|
| 1 | own table for plays; a "Clear song history" button beside the switch |
| 2 | new songs are told first; a tick per list for "add by itself" |
| 3 | its own list in the sidebar, once it has 10 songs |
| 4 | a removed song also leaves the phone folder, but NullWave asks when many would go |
| 5 | no message at song changes |
| 6 | at most 50 artists |
| 8 | design A: cover and lyrics |
| 9 | one song first, then the list |
| 10 | NullWave may start music by itself, only for games the user ticked |
| 11 | rank by number of plays |
| 12 | Claude suggests 40 pictures, the owner picks (39 chosen) |
| 14 | 7 days without an answer, then the newer change wins |

## Rules for all 14

- **Hidden until the owner shows it,** behind `DevMode.ShowFutureFeatures`, because `ShowV07Features` goes away when pairing is shown. For everyone: song history (and the song keys and settings file).

- **Hidden means off:** no request, no timer, no message for normal users.
- **Nothing is deleted without asking,** and files go to the recycle bin (`RecycleBin`).
- **Network:** nothing before the user turned the feature on. Every address goes into `Helpers/NetworkHosts.cs` and `PRIVACY.md` (`DocsTruthTests` compares them).
- **Background work:** late after the start, one job at a time, not on battery (as `StartLoudnessScan` does), and downloads only with the downloader's consent.
- **Database:** only new tables or new columns. sqlite-net's `CreateTable` adds both, so older versions still open the library. A new app version makes a backup before it opens the library (`BackupBeforeUpgrade`).
- **Texts** in English and Russian (`Locales.cs`, `Locales.ru.cs`; tests compare them). Times are saved in UTC.
- **The main window keeps its look** (owner's rule).

---

## 1. Song history

NullWave remembers which song was played when. It is the base for 3, 10, 11 and the play counts in 14, and cannot be filled in later.
- One row per counted play (the same moment as the play count, so the two never disagree): song, title and artist as they were, start time, seconds heard, day, kind.
- Previews do not count. Merging duplicates moves the rows; removing a song keeps them, or the recap would forget it.
- The day is the streak's day (starts at 04:00) and is written once.
- Switch off: nothing new is saved, old rows stay until "Clear song history".
- Limits: phone plays are missing until the phone server (0.8.0); old plays have no dates; backups contain the history (`PRIVACY.md`); about 10 MB a year at 100 songs a day (estimate).

---

## 2. Follow a YouTube playlist

A NullWave playlist that belongs to a YouTube playlist, checked once a day. New songs are offered ("add by itself" is a tick per list); songs gone from YouTube are marked and **never deleted here**.
- A reading that fails, comes back empty or loses more than half changes nothing; a short list is believed only after several days (exact rules in the guide).
- A song the user removed is not offered again.
- Not possible: YouTube Mixes (`RD...`, made fresh each time) and private lists (they need browser cookies).
- Seen 26-Dec-2026: about 2,790 entries of public lists had no deleted or private one, so YouTube seems to leave them out; the title `[Deleted video]` is not checked against YouTube.
- Why it is worth it: people use separate tools only for this ([playlist-backup](https://github.com/SCRedstone/playlist-backup), [YT-PMK](https://github.com/remixer-dec/YT-PMK), [Pinchflat](https://github.com/kieraneglin/pinchflat)).

---

## 3. "A month ago" mix

A smart playlist of songs that were played a lot and then stopped. "Forgotten Favorites" knows only the last play; this uses the history.
- Loved then: at least 3 plays on at least 2 days, between 120 and 30 days ago. Quiet now: no play in the last 30 days. Most plays first, at most 50; no radio or audiobooks; shown from 10 songs.
- Limit: the first real list comes about two months after 0.7.2 is out, and **songs heard only on the phone look forgotten** until 0.8.0.

---

## 4. Phone folder that updates itself

"Send to phone" once, then the folder follows the library by itself; Syncthing (set up by the user, beside NullWave) carries it to the phone.
- Only a file NullWave wrote itself and nobody changed is ever replaced or removed; removed copies go to the recycle bin (deleted on a drive without one). Asks before many would go. Folder not reachable or library empty: nothing happens.
- Tried 26-Dec-2026 on the owner's phone: songs arrive and play, renames and removals follow; the first copy was slow (about 1.4 MB/s); Samsung Music did not take the `.m3u8` playlist. Next: `.m3u` after a test, and a short Syncthing help page.
- A phone on a cable has no normal path in Windows, so NullWave cannot write to it (0.7.3 idea: send over USB).
- The official Syncthing Android app was [archived in Dec 2024](https://github.com/syncthing/syncthing-android); the follow-up Syncthing-Fork is [on F-Droid](https://f-droid.org/en/packages/com.github.catfriend1.syncthingfork/), and [people asked about its change of maintainer](https://forum.syncthing.net/t/does-anyone-know-why-syncthing-fork-is-no-longer-available-on-github/25661). Tell the user before they install it.

---

## 5. System notifications

A message from Windows or Linux when something finished or failed while NullWave was not in front. One switch, **off by default**.
- Only results that took a while, errors and the streak reminder; never progress or short notes; at most one message in 10 seconds; none at song changes. If the system refuses, the window shows it.
- No new package: raw calls on Windows, D-Bus on Linux. A click brings NullWave to the front (not tried with a real click). Linux is written but not tried.
- Windows needs a Start menu shortcut with the app's id ([Microsoft](https://learn.microsoft.com/en-us/windows/win32/shell/enable-desktop-toast-with-appusermodelid)).

---

## 6. New songs from your artists

A "New" list with fresh releases of artists the user follows; "Listen or add" opens the online search. **Nothing is downloaded by itself.**
- **MusicBrainz, not Deezer** (owner, 26-Dec-2026): Deezer's [terms](https://developers.deezer.com/termsofuse) allow only approved developers and no own database of its content. The Deezer plugin was removed.
- The user confirms once which artist is meant. Only releases after following and not older than 60 days; live, remix, compilation and demo releases are left out.
- At most 50 artists, one round a day; MusicBrainz is often busy, so an unanswered artist is asked again an hour later.

---

## 7. Quieter while friends talk

Someone talks in Discord, the music goes down; the game stays as loud as it is. Discord's own ["Attenuation"](https://support.discord.com/hc/en-us/articles/206342888-How-do-I-stop-Discord-from-lowering-my-volume-when-someone-else-is-talking) lowers **all** other apps; **if that is good enough for the owner, this feature can go.**
- The user picks the apps; louder for 150 ms: 30 % in 0.2 s; silent for 1.5 s: back in 0.8 s. The user's volume never changes. Off by default, Windows only.
- Only levels are read; no process is opened and nothing is recorded. No anti-cheat vendor was asked.
- Limits: voice chat inside a game cannot be told apart from the game; a friend streaming with sound keeps the music low.

---

## 8. Full-screen player

A page only for the playing song, for a TV or second screen: cover and lyrics (design A, chosen over "lyrics first" and "calm clock"). Without lyrics the cover moves to the middle.
- Opened by a button, closed with Esc (or the gamepad's back), and the window gets its old size and state; F11 keeps its meaning. No shortcut key while it is hidden.
- Controls and pointer hide after 3 s; reduced effects: no blur, no movement.

---

## 9. Album version instead of the music video

Songs from music videos often have intros and talking. NullWave finds the clean version and swaps the file; plays, playlists, favorite and cover stay.
- Offered only when the file is at least 15 s longer than the album version (lengths from **MusicBrainz**, not Deezer, see 6) and the names match; a hit within 3 s of that length; live, cover, remix and similar are dropped.
- The sound is compared (0.91 or more = same recording; below only "maybe", after listening). The user decides; the old file goes to the recycle bin, with Undo.
- Limit: the sound check shifts by at most about 90 s (`SoundMatcher.VideoShift`), so a longer intro is not recognised.

---

## 10. Music that learns your game

NullWave notices a Steam game and offers what is usually played with it (detection: [research 16](RESEARCH.md#16-music-for-the-game-you-are-playing-17-dec-2026)). Opt-in.
- Learned after at least 20 plays on 3 days in one game; the mix is the 30 most played. The user's own choice for a game always wins.
- A message is not seen behind a full-screen game, so a game can be ticked "start this music with the game". It never interrupts music that plays.
- No window over the game, nothing inside its process (anti-cheat). Game names stay on the PC, out of logs.
- Steam only; games outside Steam are not detected.

---

## 11. Yearly recap

"Your 2027": top songs and artists, minutes, busiest day, longest streak and a picture to share. Made on the PC, nothing is sent.
- Fewer than 50 music plays: a friendly line instead. It says from which day it counts and "played on this PC".
- **Not shown before 0.8.0:** the owner listens mostly on the phone, so without the phone's plays it shows a small part of the truth.

---

## 12. Downloadable wallpapers

A gallery of free paintings and space photos; one click downloads and sets one. **The code is built; the pictures are not published**, so nothing shows ([guide 12](guides/12-wallpapers.md)).
- The list lives in its own repository and **is signed** like the plugin store's (hashes alone would not stop a changed list). https only, at most 8 MB a picture, 300 MB in all.
- Only public domain or CC0; never Unsplash, Pexels or Pixabay; credits always visible. Sources and the chosen pictures: [RESEARCH.md](RESEARCH.md#wallpaper-sources).

---

## 13. Your own transition between two songs

The user sets once how song A goes into song B (where A stops, where B starts, overlap 0.4 to 12 s), with a preview. Spotify added [custom transitions](https://newsroom.spotify.com/2025-12-29/year-in-features) in 2025.
- Used only when B really follows A, known before A ends (not with shuffle and an empty queue). It wins over the general crossfade. Not used when a file's length changed.
- No beat matching; the phone never hears it.

---

## 14. Library sync

Two of the user's own devices with the same favorites, playlists, play counts and a few settings. Built 26-Dec-2026, hidden. The owner's rules: [PAIRING.md](PAIRING.md#sync-owners-rules-24-dec-2026-for-step-8); how it works, and its limits: [guide 14](guides/14-library-sync.md).
- Two things differ from the first design: a table compared with the library instead of a journal of changes, and the language is not synced.
- Music files are not sent (pairing step 5b).
- **Before anyone sees it: two real devices for a week.** Pairing itself was tried between real machines on 23-Dec-2026; remote, lists and sync were not.

---

## What was checked, and what was not

The tries of each feature are in [PLAN-0.7.2.md](PLAN-0.7.2.md). Design checks of 25-Dec-2026 that still matter: reading four YouTube playlists (a missing list ends with exit code 1 and "The playlist does not exist", so it can be told from an empty one); the Steam value without a game. The web pages were read as search results, not in full.
