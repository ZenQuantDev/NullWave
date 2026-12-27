# Guide 01: Song history

**State:** built on 26-Dec-2026 for 0.7.2, not released. **Visible to everyone**, with a switch. Design and decisions: [NEXT-FEATURES.md, part 1](../NEXT-FEATURES.md#1-song-history).

**Open and unverified**
- Not tried by hand: holding Yes in the Clear window (tests cover the clearing), the card in Russian and dark.
- Left as it is: the row is written on the UI thread and can wait for the database during a backup.

## What it does

One row is saved for every counted play: song id, title, artist, start (UTC), seconds heard, day key (a new day starts at 04:00) and media kind. Settings > General, "LISTENING", has the switch `SongHistoryEnabled` (on by default) and "Clear song history" (hold to confirm). Nothing shows the list itself; the "A month ago" mix, the yearly recap and game music read it.

## Where the code is

- `Models/Records/PlayRecord.cs`, table `Plays` in `Services/Database/DatabaseService.History.cs`
- `Services/Library/LibraryService.Listening.cs` (`RecordPlay` writes the row and returns its id)
- `ViewModels/Playback/PlayerViewModel.Playback.cs` (`_openPlay`, `ClosePlay` correct the seconds)
- `Views/Settings/GeneralTab.axaml`; tests `tests/NullWave.Tests/PlayHistoryTests.cs`, `PlayerShuffleTests.cs`

## Rules that still apply

- The history stays on this PC: no request, no song names in the log, not in profile sharing. Backups contain it.
- Switched off: the play count still works, no row is written.
- A cleared history must not come back when the playing song ends, so seconds are changed with `UPDATE`, never "insert or replace" (that could also undo a merge of duplicates).
- A removed song keeps its rows (with title and artist).
- A failed write is logged and never stops the music.
- When Clear fails, the message says so instead of "cleared".

## Two designs, one to choose (A is chosen)

The owner chose A on 26-Dec-2026. B is kept here because [FUTURE-DESIGN](../FUTURE-DESIGN.md) refers to the comparison. Do not build B.

| | A: own table `Plays` (built) | B: three columns in `ListeningSegments` |
|---|---|---|
| One row is | one counted play, the same as the play count | one stretch of listening; a pause, midnight or another kind of media makes a new one |
| Answers | how often and how long | how long |
| With the listening streak switched off | works | saves nothing |
| Clearing | deletes the rows | empties the columns, the streak keeps its days |
| Song merged with its duplicate | rows move to the kept song | grouped by name when the song is gone |

## Not built

Showing the history, plays from the phone (0.8.0). Plays from before 0.7.2 were never saved.
