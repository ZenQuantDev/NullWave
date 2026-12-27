# Guide 02: Follow a YouTube playlist

**State:** built on 26-Dec-2026, **hidden** (`DevMode.ShowFutureFeatures`). Design: [NEXT-FEATURES.md, part 2](../NEXT-FEATURES.md#2-follow-a-youtube-playlist).

**Open and unverified**
- Tried with two public lists (23 and 58 songs) and from the message after an import. Not tried: the message after a week without a reading.
- The title `[Deleted video]` / `[Private video]` is not checked against YouTube: about 2,790 entries of public lists had none, so YouTube seems to leave such videos out.
- When it is shown to everyone: `GUIDE.md`.

## What it does

A NullWave playlist that belongs to a YouTube playlist. It looks for new songs about once a day while NullWave runs, offers them ("Add", "Not now", or a tick "Add new songs by itself") and marks songs that are gone from YouTube. Defaults: tell first; the button is on the playlist's page, not in the sidebar menu.

## Where the code is

- `Services/Download/FollowService.cs` (one timer: first after 60 s, then every hour, `CheckDueAsync`)
- `Services/Download/PlaylistDiff.cs` (`Compare(before, now, shortDays)`, pure)
- `Services/Download/DownloadService.cs` (`ReadPlaylistAsync`, `DownloadEntriesAsync`, shared with the normal import)
- `Models/Records/FollowedListRecord.cs`, `Services/Database/DatabaseService.Follow.cs` (tables `FollowedLists`, `FollowedItems`)
- `ViewModels/Playlists/PlaylistViewModel.Follow.cs`; `LibraryService.FindExisting`
- Tests `FollowServiceTests.cs`, `PlaylistDiffTests.cs`, `DownloadServiceTests.cs`

## Rules and reasons

- YouTube playlists only. Mixes (`RD…`) change every time; private lists are not read.
- With a library that could not be read, followed lists are not forgotten at the start (every playlist would look deleted).
- This feature never deletes a song. A song the user removed must not come back.
- A reading that lost more than half of the songs, or is empty, changes nothing: YouTube may answer with half a list. After the same short list on 3 days it is believed (an empty one never), and it stays believed until YouTube was asked about all its missing songs.
- After an error, the next try is after 3 hours. Days offline count only for the message (`FailedDays`), not for believing a short list (`ShortDays`).
- The daily check needs consent and downloads switched on, and never opens a window. Only a click may ask.
- Adding pending songs never puts the whole list into the download queue, or a crash would import all of it at the next start.
- After 3 failed downloads (`Tries`) only the button tries a song again. A failed try counts only when the whole run ends.
- Video ids are case sensitive: compare links exactly.
- A song the library already has (by link, or by artist and title) goes into the playlist without a download.
- "This video is not available" means blocked in this country: not "gone". "This video is unavailable" means it does not exist.
- A song without a file here gets no "gone" icon ("you still have it" would be wrong).
- With 2 or 3 songs in a list, one or two gone at once count as "too much" and are believed after 3 days.

## Not built

SoundCloud sets, private lists, channels, "find another version" of a gone song, changing the list on YouTube.
