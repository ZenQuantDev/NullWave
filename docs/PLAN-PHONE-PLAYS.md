# Plays from the phone (design, 02-Jan-2027)

**State: waits for the owner's yes. Nothing is built.** Point 3.11 of [PLAN-0.7.3.md](PLAN-0.7.3.md).

**Why:** the owner listens mostly on the phone (Samsung Music). NullWave does not know about it, so the recap, Most Played and "A month ago" show only half of the listening.

**Goal:** choose the file that [Pano Scrobbler](https://github.com/kawaiiDango/pano-scrobbler) writes on the phone, and its plays count as if they were played here. Each play counts once, also when the same file is read again.

**Not:** no phone app, no account, nothing sent to the internet, no change of files on the phone.

## What the file has

One line for each play (JSONL): start (UTC, in ms), artist, title, album, length. **Missing:** how long the song was really heard. Seen in the owner's file of 02-Jan-2027: 29 plays.

## Ways to do it

| | How | Good | Bad |
|---|---|---|---|
| **A. Choose the file (recommended)** | a button opens the file, a window shows what was found, "Add" saves it | small, clear, nothing runs by itself | done by hand, once a week for example |
| B. Watch a folder | NullWave reads a new file by itself from a folder that Syncthing or a cable fills | no work after the setup | needs A first; Syncthing must run on the phone; mistakes go unseen |
| C. Ask an account (ListenBrainz, Last.fm) | the phone sends its plays there, NullWave gets them | fully by itself | needs an account and sends the listening out: the owner decided against it |

**Recommended: A now, B later on top of it** if choosing the file becomes annoying. B uses the same reader, so nothing of A is thrown away.

## What the user sees

(The numbers are an example.) Settings > General > Song history gets the button **"Add plays from the phone..."**. "+ Add track" > File takes the file too, as it takes the ZIP of Spotify.

```
Plays from the phone
29 plays, 28-Dec-2026 to 02-Jan-2027

  24  are songs in your library
   5  are not in your library (they count in the recap only)
   0  were added before

                                   [Cancel]  [Add 29 plays]
```

Then a message: "29 plays added." A file without a readable play says so and changes nothing. Single broken lines are left out and counted.

## Rules

| Question | Answer |
|---|---|
| Counted once | each play gets a fixed id from its start time (`pano:1767312345678`). An id that is there already is left out |
| Which song is it | by artist and title, with the code that playlists and the Spotify file use (`M3uImporter.MatchAll`). Live, remix and the like stay different songs |
| Song not in the library | saved by name. The recap counts it; nothing is added to the library |
| Number of plays, Most Played | goes up for songs of the library, only for plays that are new |
| Last played | the later of the two times, never earlier than now known |
| Streak and badges | do not change: they need the real time of listening |
| Last.fm, ListenBrainz | nothing is sent: Pano does that itself if the user wants |
| Song history is off | the button is off too, with the reason beside it |
| "Clear song history" | NullWave remembers when it was cleared and leaves out older plays. Otherwise the same file would count everything a second time |
| Safety | a backup of the library first; all plays are saved in one step, so a crash never leaves half of them |
| Limits | 50 MB, like the file of Spotify; a start in the future or before 2000 is left out |
| Who sees it | hidden (`--dev`) until the owner has tried it with the real file |

## Questions for the owner

1. **Time heard is unknown. Count the full length of the song?** Recommended: yes. The recap then shows a little too much time; with "no" it would show no time at all for the phone.
2. **Shall the number of plays of a song go up too?** Recommended: yes. Otherwise only the recap knows about the phone.
3. **A now, and B later?** Recommended: yes.

## Known limits

- **Two PCs with library sync:** the file must be read on one of them only, else the numbers of plays double. Library sync is hidden today.
- **A second export has to have the same start times.** Not checked: it needs a second file from the owner's phone that overlaps with the first. If they differ, "same song within a few seconds" has to be the rule in place of the exact time.
- CSV is not read: one format is enough.
- No "undo" in the first version; the backup is the way back.

## Where the code goes

| Part | File |
|---|---|
| Read the file, no library needed | new `Services/Library/PanoPlays.cs`, tests first |
| Save plays and raise numbers in one step | `DatabaseService.History.cs` (`INSERT OR IGNORE`), `LibraryService.Listening.cs`. Not `RecordPlay`: it stamps "now", adds the running game and refreshes the lists for every play |
| Window | like `SpotifyImportDialog` and its view model |
| Time of the last clearing | `Preferences`, and its name in the lists of `SettingsFile` |
| Texts, privacy | `Locales.cs`, `Locales.ru.cs`, `PRIVACY.md` (song history), a guide in `docs/guides/` |

No new table, no new column, no new package. Size: M.

**Tests:** the same file twice adds nothing; two files that overlap; a broken line; a song with another spelling; a play older than the last clearing; numbers of plays and last played; history off; 10,000 plays at once.
