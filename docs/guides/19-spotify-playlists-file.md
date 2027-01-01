# Guide 19: Playlists from Spotify's data file

**State:** tasks 1 to 3 built on 26-Dec-2026, **hidden**. Task 4: a real file was read on 01-Jan-2027 without changes to the code: 4 playlists with 188 songs and 23 liked songs, none skipped. Left: the owner tries the import in the app and decides whether everybody gets it. It replaces the [Spotify plugin](17-spotify-plugin.md).

## What it does

"Playlists from Spotify" (menu and sidebar): open the ZIP or JSON of Spotify's "Account data", tick playlists, see how many songs you have, and optionally let NullWave look for the missing ones on YouTube and add them as links. One report at the end, with "copy the missing ones". Nothing is downloaded.

## Where the code is

`Services/Library/SpotifyExport.cs` (reader), `SongFinder.cs` (picks a YouTube hit), `M3uImporter` (matching the library), `ViewModels/Dialogs/SpotifyImportViewModel.cs`, `Views/Dialogs/SpotifyImportDialog.axaml`, `PlaylistViewModel.AddLists`. Tests `SpotifyExportTests.cs`, `SongFinderTests.cs`, `SpotifyImportTests.cs`.

## The file, as far as known (26-Dec-2026)

- Spotify gives [a copy of the account data](https://support.spotify.com/us/article/understanding-your-data/), also to free accounts.
- From a blog sample: `Playlist1.json` = `{"playlists":[{"name","items":[{"track":{"trackName","artistName","albumName"},"episode":null,"localTrack":null}]}]}`. No song length.
- `YourLibrary.json` (liked songs) is **only from memory**: `{"tracks":[{"artist","album","track","uri"}]}`.
- The ZIP also holds payments, address, messages and searches.

## Rules and reasons

- Only `Playlist*.json` and `YourLibrary.json` are opened. Nothing is unpacked to disk, kept or logged (the log has only numbers).
- At most 50 MB for all playlist files together, counted while reading (the ZIP's size field is not trusted).
- No network before the box is ticked, Import pressed and the downloader's consent given. No new address.
- A YouTube hit is taken only if it is 45 s to 15 min, names a version (live, remix, …) only when the song does, and no unknown word is left in the title. A wrong song is worse than a missing one.
- Three searches at once (gentle to YouTube; 500 songs take about 15 minutes); five failures in a row stop the search. The same song in several lists is searched and added once.
- Links are added only after the search ended; Stop imports what was found, closing imports nothing, and the window cannot close while adding.
- Liked songs come after the playlists; an unnamed playlist is called "Spotify"; an empty list is not ticked.
- Measured with 30 public songs: 27 found, none wrong (one hit is the ten-minute video of a six-minute song), 3 not found.

### Task 4: The real file

- [x] The owner orders "Account data" at Spotify and gives Claude the ZIP (01-Jan-2027). Only the field names of the two files are looked at; nothing else is opened.
- [ ] Compare with the reader, above all liked songs and local files, and correct the reader and its test samples.
- [ ] Then ask the owner whether everybody gets it. If yes: `CHANGELOG.md`, `GUIDE.md`, `README.md`, a line in `PRIVACY.md` that the file is only read here.

**Not checked:** the import of the real file in the app, searching hundreds of songs in one go. While the search runs, the main window is blocked by this one; music keeps playing.

## Not in it

Updating a playlist from a newer file, albums, podcasts, local files, choosing between several YouTube results.
