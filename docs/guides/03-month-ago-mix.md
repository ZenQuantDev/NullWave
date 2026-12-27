# Guide 03: "A month ago" mix

**State:** built on 26-Dec-2026, **hidden**. Design: [NEXT-FEATURES.md, part 3](../NEXT-FEATURES.md#3-a-month-ago-mix). Needs the [song history](01-song-history.md) and about two months of saved plays.

**Open and unverified**
- Tried with made-up plays. Not tried by hand: the list going away right after Clear (a test covers the list).
- The question took 20 to 34 ms with 100,000 plays, 75 to 90 ms per change with 50,000 in a later measurement. Look again before it is shown.
- When shown: `GUIDE.md`; say that songs heard only on the phone look forgotten until 0.8.0.

## What it does

A smart playlist in "AI Playlists" of songs loved then and quiet now:
- at least 3 plays on at least 2 different days, from 120 days ago (included) to 30 days ago (not included);
- no play in the last 30 days, and `LastPlayed` empty or older than 30 days (with the history switched off, every favourite would otherwise look forgotten);
- music only, most plays first, at most 50, shown only with 10 or more.

"Forgotten Favorites" is unchanged. With sidebar folders but none called "AI Playlists", no smart playlists show (old behaviour).

## Where the code is

`Services/Library/SmartPlaylistService.cs` (`MonthAgo`, `MinimumSongs`), `SmartPlaylistIds.cs` (`smart.month-ago`), `Services/Database/DatabaseService.History.cs` (`CountPlays`), `ViewModels/Shell/NavigationViewModel.cs`; tests `SmartPlaylistServiceTests.cs`, `PlayHistoryTests.cs`.

## Not built

Settings for the numbers, "a year ago", plays from the phone.
