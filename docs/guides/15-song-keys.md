# Guide 15: Lasting song keys

**State:** built on 26-Dec-2026, **runs for everyone**, nothing to see.

**Open and unverified**
- Not tried: unplugging the charger while it runs, a library of thousands of songs (tried: 4 songs).
- Left as it is: a file FFmpeg cannot read is tried again at every start.

## What it does

Fills `Track.ContentHash` for every song with a file: a SHA-256 of the sound only (`ffmpeg -map 0:a:0 -c copy -f hash`). It stays the same when tags, cover, name or folder change, so library sync can recognise a song. No network.

## Where the code is

`Services/Library/SongKeys.cs`, `LibraryService.SaveSongKeys` (in `LibraryService.Maintenance.cs`), the `FilePath` setter in `Models/Library/Track.cs`; started in `ViewModels/Shell/MainViewModel.Integration.cs`. Test `SongKeysTests.cs`.

## Rules and reasons

- One file at a time with a 200 ms pause, in the background; stops on battery (rest at the next start) and when NullWave closes. 5,000 songs take about 30 to 40 minutes, once.
- A new file path, a file changed outside NullWave, or a new download clears the key (a download can reuse the path). Cleared in the setter, because many places set the path.
- A key is saved only if the song is still in the library with the same file.
- `Fingerprint`, `AcoustId`, `MbRecordingId` stay empty (lookups come after 0.8.0).
