# Guide 13: Your own transition between two songs

**State:** built on 26-Dec-2026, **hidden**. Design: [NEXT-FEATURES.md, part 13](../NEXT-FEATURES.md#13-your-own-transition-between-two-songs).

**Open and unverified**
- **The owner:** judge it by ear (three pairs, each three times, on Windows and Linux). The start may differ by about 0.2 s; more than 0.5 s is a problem.
- Not tried: how it sounds, Linux, two songs with very different loudness.
- Left as it is: undoing a song removal does not bring its transitions back. "Listen" pressed before the waveforms are drawn stops when they appear.
- When shown: `GUIDE.md` (PC only, not the phone).

## What it does

In a playlist, the song menu has "Transition to the next song…". You set where song A ends, where B starts and the overlap, and can listen. It sounds like that whenever B follows A. A small button on the line between the two songs marks it and shows the overlap in seconds; a click opens the editor again.

## Where the code is

- `Services/Library/TransitionService.cs`, `Models/Records/TransitionRecord.cs`, `Services/Database/DatabaseService.Transitions.cs`
- `ViewModels/Playback/PlayerViewModel.Playback.cs` (`CheckCrossfade`)
- `Services/Audio/TransitionPreview.cs`, `Views/Dialogs/TransitionDialog.axaml`, `ViewModels/Playlists/PlaylistViewModel.Transitions.cs`
- Tests `TransitionTests.cs`, `TransitionPreviewTests.cs`, `PlayerShuffleTests.cs`

## Rules and reasons

- Overlap 0.4 to 12 s (the two players need a little overlap), at most half of the shorter song.
- A pair wins over crossfade, also when crossfade is off, and over "do not cut into an album". Not used with repeat-one, "stop at the end", clips, radio, audiobooks.
- Not used when either file's length changed by more than 1 s.
- Skipped seconds do not count as heard.
- Jumping past the end point changes the song at once.
- With shuffle and an empty queue the next song is unknown, so no pair.
- Removing a song deletes its pairs; a merged song's pair goes to the kept one, unless that has its own.
- The menu entry shows only in the playlist's own order, without search, with two songs that have files. The preview does not level volume; the player does.

## Not built

Matching beat, tempo or key, equalizer curves, automatic transitions, putting them into exported files.
