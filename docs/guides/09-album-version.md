# Guide 09: Album version instead of the music video

**State:** built on 26-Dec-2026, **hidden**. Lengths come from **MusicBrainz**. Design: [NEXT-FEATURES.md, part 9](../NEXT-FEATURES.md#9-album-version-instead-of-the-music-video).

**Open and unverified**
- The count over the owner's library was not made (it would send their song names to MusicBrainz). The plan was: fewer than about 10 music videos there, keep the feature out.
- Not tried: the owner's library. Tried with public songs: swap while playing, undo. Lengths were right for 7 of 9 songs, two got only "busy".
- While many songs are looked up, MusicBrainz answers "busy" and other questions can pass the 8 s limit.
- When shown: `GUIDE.md`.

## What it does

The song menu has "Find the album version" for a YouTube song with a file. It shows the hits with the album's length; "Listen", then "Use this one" swaps the file, with Undo. Plays, favorite, playlists, cover, title and artist stay. Settings > Maintenance has "Look for music videos" (counts them).

## Where the code is

- `Services/Library/VersionPicker.cs` (pure rules, `CountAsync`), `SongFileSwap.cs`, `SoundMatcher.cs` (`VideoShift`, about 90 s)
- `ViewModels/Dialogs/AlbumVersionViewModel.cs`, `Views/Dialogs/AlbumVersionDialog.axaml`, `ViewModels/Shell/MainViewModel.AlbumVersion.cs`, `Views/Menus/TrackMenu.cs`
- `TrackDetails.Duration` (contracts 1.4), from the MusicBrainz plugin
- Tests `VersionPickerTests.cs`, `SongFileSwapTests.cs`, `SoundMatcherTests.cs`, `AlbumVersionViewModelTests.cs`

## Rules and reasons

- Offered only when the file is at least 15 s longer than the album version and the names match; a hit must be within 3 s of its length. Titles that name a version (live, remix, …) are left alone.
- Sound at least 0.91 alike is "same recording". "Maybe another recording" needs listening first or a second click. The user always decides.
- The old file waits as `~old-<id><ending>.bak` (a music ending would be imported again as a new song), then goes to the recycle bin: after the undo time, when NullWave closes, or at the next start. After a crash mid-swap the next start gives the old file back; with an unreadable library this clean-up does nothing.
- A hit that belongs to another song in the library is shown but cannot be used.
- The sound is loaded once, in the normal download format, for listening and for the swap.
- The dialog stays open during a swap, so the Undo message is not lost. Lyrics timing is reset after a swap.
- Five "busy" answers in a row count as "not known"; "busy" is not reported as "length unknown".

## Not built

"Swap all", other sources than YouTube, swapping without asking.
