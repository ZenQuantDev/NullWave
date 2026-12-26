# Guide 15: Lasting song keys

> **For agentic workers:** REQUIRED SUB-SKILL: superpowers:executing-plans, task by task. Read [the shared rules](README.md) first.

**Goal:** Fill `ContentHash` for every song with a file, on the PC, without network. The key stays the same when tags, cover, name or folder change, so sync, sharing and the phone server can recognise a song.

**Visible:** nothing to see; runs for everyone.

**Files:** Create `Services/Library/SongKeys.cs`; Modify `Models/Library/Track.cs` (`FilePath`, comment), `Services/Library/LibraryService.Maintenance.cs`, `Services/Library/LibraryService.Sync.cs` (file changed outside NullWave: also clear the key), `ViewModels/Shell/MainViewModel.Integration.cs`; Test `tests/NullWave.Tests/SongKeysTests.cs` (`[Collection("Database")]`)

**Interfaces, produced:**
- `static Task<string?> SongKeys.HashAudioAsync(string file, CancellationToken ct)`: `ffmpeg -v error -nostdin -i <file> -map 0:a:0 -c copy -f hash -hash sha256 -`; 64 lower-case hex characters, null when the file cannot be read
- `static Task<int> SongKeys.FillAsync(LibraryService library, Func<string, CancellationToken, Task<string?>> hash, CancellationToken ct)`: number of keys saved
- `int LibraryService.SaveSongKeys(IReadOnlyList<(Guid Id, string File, string Hash)> keys)`: one transaction; skips a song that is gone or has another file by now
- `Track.FilePath` setter: when an earlier, non-empty path changes, `ContentHash = null`. Loading from the database starts from null, so it keeps the key

- [ ] **Failing tests**

| Test | Checks |
|---|---|
| `Tags_and_cover_do_not_change_the_key` | MP3, M4A, FLAC, Opus made with FFmpeg: same value before and after a TagLib edit with a picture |
| `Another_sound_has_another_key` | 440 Hz and 880 Hz |
| `A_file_that_cannot_be_read_stays_empty` | a text file named `.mp3` gives null; the other songs are filled |
| `Songs_that_have_a_key_are_left_alone` | the hash function is not called for them |
| `Another_file_clears_the_key` | set a new `FilePath`: null; save and load again: the key is kept |
| `A_song_removed_meanwhile_does_not_come_back` | the hash function removes the song: `LoadAll()` does not contain it |
| `Stopping_keeps_what_was_done` | cancel after 60 of 120: at least 50 saved |

- [ ] **Implement.** Groups of 50. Started once per run where `StartLoudnessScan` starts, in `Task.Run`, one file at a time, 200 ms pause between files, not on battery (asked again before every file; on battery the rest waits for the next start), stopped when NullWave closes. FFmpeg missing: the job ends with one log line and no message. No network.
- [ ] Time (laptop, 26-Dec-2026, files already in memory): 0.16 s for a 10 MB MP3, 0.27 s for a 37 MB FLAC. With the pause, 5,000 songs take about 30 to 40 minutes, once. A slow disk takes longer.
- [ ] A new download clears the key too, because it can be written under the same path (`TrackInputViewModel`, `DownloadCompleted`).
- [ ] `Fingerprint`, `AcoustId`, `MbRecordingId` stay empty: `SoundMatcher` keeps its prints in files on purpose, lookups come after 0.8.0.
