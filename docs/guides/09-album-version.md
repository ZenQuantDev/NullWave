# Guide 09: Album version instead of the music video

> **For agentic workers:** REQUIRED SUB-SKILL: superpowers:subagent-driven-development or superpowers:executing-plans, task by task. Read [the shared rules](README.md) first; they are part of every task.

**Corrections of 26-Dec-2026** (they win over the text below; why: [PLAN-0.7.2.md](../PLAN-0.7.2.md)):

- The old file waits as `~old-{id}{ext}.bak`. With a music ending "Rebuild from files" would import it as a new song.
- The new link can already belong to another song in the library: do not swap, offer that song.

**Built on 26-Dec-2026, hidden. What differs from the text below:**

- **The lengths come from MusicBrainz**, not Deezer (owner, 26-Dec-2026): read "MusicBrainz plugin 1.1.0" wherever the text below says Deezer. The plugin asks once a second and again when MusicBrainz is busy, so the count takes about a minute for 18 songs. Five "busy" answers in a row count as "not known".
- The count over the real library was not made: it would send the owner's song names to MusicBrainz.
- The sound is loaded once, in the format and quality of a normal download; the same file is for listening and for the swap.
- After a crash in the middle of a swap the next start gives the song its old file back.
- The old file waits as `~old-<id><ending>.bak` for about a minute (Undo), then goes to the recycle bin; also when NullWave closes, or at the next start.
- A result that belongs to another song of the library is shown but cannot be used.
- "Maybe another recording" can be used only after listening or with a second click.

**Goal:** Find songs whose file is the longer music video, and swap the file for the clean version. Everything else about the song stays.

**Architecture:** The Deezer plugin also returns the length of a song. `VersionPicker` (pure) decides whether a file is a video version and which search hit fits. The sound is compared before anything is swapped. `SongFileSwap` changes the file and can undo it.

**Tech Stack:** `OnlineSearch`, `SoundMatcher`, yt-dlp, FFmpeg. No new package, no new address.

**Spec:** [NEXT-FEATURES.md, part 9](../NEXT-FEATURES.md#9-album-version-instead-of-the-music-video). **Default until the owner answers:** one song at a time first, the list later.

## Constraints of this feature

- Offered only when the file is at least 15 s longer than the album version and the names match.
- A hit must be within 3 s of the album's length.
- Sound at least 0.91 alike (`SoundMatcher.SameRecording`): "same recording". Below: only "maybe", the user decides after listening.
- The user always decides. The old file goes to the recycle bin.
- At most 2 requests a second to Deezer.

## Review Focus

1. Deezer answers with another song of a similar name: nothing may be offered. (Task 2)
2. The song plays while its file is swapped. (Task 4)
3. The download fails, or the disk is full, in the middle of a swap: the old file stays. (Task 4)
4. Song and cover, genre and own tags must survive the swap. (Task 4)
5. A remix or live version that the user wanted exactly like that. (Task 2: never offered when the user's title says so)

---

### Task 1: The length from Deezer

**Files:** Modify `plugins/NullWave.Plugins.Contracts/TrackModels.cs` (`TrackDetails`), `ContractsInfo.cs`, `plugins/NullWave.Plugins.Deezer/DeezerPlugin.cs` (`ParseTrack`) and `plugin.json`; Test `tests/NullWave.Tests/ProviderPluginsTests.cs`

**Interfaces, produced:** `TrackDetails.Duration` (`TimeSpan?`, init). Contracts 1.4 and Deezer 1.1.0 are shared with [guide 06](06-new-songs-from-artists.md): whichever is built first makes them. Do not touch the signed 1.0.0 package in `artifacts/store/`.

- [ ] **Step 1: Failing test:** a saved answer with `"duration": 213` gives 213 s; without the field, 0 or a text gives null.
- [ ] **Step 2:** Implement, run `--filter "FullyQualifiedName~ProviderPluginsTests"`. The value also passes through a store plugin's process: add it to a case in `StoreProviderKindsTests`.

---

### Task 2: The decisions

**Files:** Create `Services/Library/VersionPicker.cs`; Test `tests/NullWave.Tests/VersionPickerTests.cs`

**Interfaces, produced:**

```csharp
public static class VersionPicker
{
    public static readonly TimeSpan MinExtra = TimeSpan.FromSeconds(15), LengthGap = TimeSpan.FromSeconds(3);
    /// <summary>The album version's length when this song's file is a longer version of it, else null.</summary>
    public static TimeSpan? AlbumLength(Track song, TrackDetails? found);
    /// <summary>Hits that can be the album version, best first.</summary>
    public static IReadOnlyList<SearchHit> Candidates(Track song, TimeSpan albumLength, IEnumerable<SearchHit> hits);
}
```

- [ ] **Step 1: Failing tests**

| Test | Data | Expected |
|---|---|---|
| `Only_much_longer_files_count` | album 213 s; file 214, 227, 228 s | null, null, 213 s |
| `Another_song_is_ignored` | found title or artist differs after `NormalizeForCompare` | null |
| `Titles_that_name_a_version_are_left_alone` | "Song (Live)", "Song (Remix)", "Song - Sped Up" | null |
| `Official_video_in_the_title_does_not_matter` | "Song (Official Music Video)" | 213 s |
| `Hits_outside_three_seconds_are_out` | 209, 210, 216, 217 s | 210 and 216 |
| `Live_karaoke_and_covers_are_out` | titles from the saved real search | none of them |
| `Topic_channels_come_first` | "Artist - Topic" 216 s, "Someone" 213 s | Topic first |
| `The_same_link_is_not_offered` | hit with the song's own link | out |

Use the real search answer of 25-Dec-2026 as data: 8 hits, right ones 213-214 s, live and karaoke 234-307 s.

- [ ] **Step 2: Implement.** The word list is in one place; if guide 06 is built, share it with `ReleaseFilter`. Order: Topic channel, then the artist's own channel, then "official audio" in the title, then the smallest difference in length. A channel named after another version ("… Acoustic") is out.
- [ ] **Step 3:** `--filter "FullyQualifiedName~VersionPickerTests"`. Expected: all pass.

---

### Task 3: Count first (the gate)

**Files:** Modify `ViewModels/Shell/MainViewModel.Maintenance.cs`, the library health view, both `Locales`

- [ ] A button in Settings > Maintenance > Library health: "Look for music videos". It asks Deezer for each YouTube song with a file, 2 a second, with progress and Cancel, and says before the start: "This asks Deezer about {0} songs and takes about {1} minutes." The answer: how many songs are longer than their album version, and how many Deezer did not know.
- [ ] **The owner runs it.** Fewer than about 10 songs: stop here, keep Tasks 1 and 2 out of the release, tell the owner. More: go on.

---

### Task 4: Swapping the file

**Files:** Create `Services/Library/SongFileSwap.cs`; Modify `Services/Library/SoundMatcher.cs`; Test `tests/NullWave.Tests/SongFileSwapTests.cs`, `SoundMatcherTests.cs`

**Interfaces, produced:**

- `SoundMatcher.Similarity(uint[] a, uint[] b, int maxShift)`; the existing one calls it with `MaxShift`. For videos: 90 s, that is `maxShift` 730.
- `SongFileSwap(LibraryService library)`: `Task<SwapUndo?> SwapAsync(Track song, string newFile, string newUrl, CancellationToken ct)`, `Task<bool> UndoAsync(SwapUndo undo)`; `record SwapUndo(Guid SongId, string OldFile, string NewFile, string? OldUrl, TimeSpan OldDuration)`

- [ ] **Step 1: Failing tests**

| Test | Checks |
|---|---|
| `A_long_intro_is_still_the_same_recording` | print `b` = 300 random values + `a`: old call under 0.91, new call 1.0 |
| `A_swap_keeps_the_song` | id, plays, favourite, playlists, cover, title, artist stay; file, link, length change; `ContentHash`, `Fingerprint` and `SourceHash` are null |
| `Tags_and_cover_are_written_into_the_new_file` | read back with TagLib |
| `A_failure_keeps_the_old_file` | new file is not music: null, old file and song unchanged |
| `Undo_brings_the_old_file_back` | song as before |

- [ ] **Step 2: Implement** like `TrackConverter.ConvertOneAsync` (`TrackEditor.FreePath`; its `CopyTags` is private, make it internal). Order: new file complete in the library's folder, song updated, **then** the old file goes away. So that undo is sure, the old file is first renamed to `~old-{id}{ext}` beside it and goes to the recycle bin when the undo toast ends or at the next start. If the song is playing: stop, swap, play from the start.
- [ ] **Step 3:** Expected: all pass.

---

### Task 5: "Find the album version"

**Files:** Modify `Views/Menus/TrackMenu.cs`; Create a small dialog `Views/Dialogs/AlbumVersionDialog.axaml(.cs)` with its view model; both `Locales`

- [ ] Menu entry for one YouTube song with a file. The dialog: length now, length of the album version, up to 3 hits, each with "Listen", and after loading the line "Same recording" or "Maybe another recording". "Use this one" swaps and shows a toast with Undo.
- [ ] Steps inside: Deezer, search, choose, download to a temporary file (`OnlineSearch.FetchForListeningAsync` gives one for listening; for the swap use the normal download format), fingerprints of both, swap. Cancel deletes the temporary files. Playing works as in `CutAsync`.

| Key | English | Russian |
|---|---|---|
| `Version_Menu` | Find the album version | Найти альбомную версию |
| `Version_Now` | Your file: {0}. Album version: {1}. | Ваш файл: {0}. Альбомная версия: {1}. |
| `Version_Same` | Same recording | Та же запись |
| `Version_Maybe` | Maybe another recording. Listen first. | Возможно, другая запись. Сначала послушайте. |
| `Version_Use` | Use this one | Использовать эту |
| `Version_None` | No clean version found. | Чистая версия не найдена. |
| `Version_Already` | This is already the album version. | Это уже альбомная версия. |
| `Version_Done` | File replaced. Plays and playlists stay. | Файл заменён. Счётчики и плейлисты сохранены. |

---

### Task 6: Documents and the full check

- [ ] `PRIVACY.md`, at Deezer: artist and title are also sent when the user looks for album versions. `GUIDE.md`.
- [ ] By hand: 5 songs from the count, one of them with a long intro; lyrics fit after the swap.
- [ ] [The checks at the end](README.md#checks-at-the-end-of-every-feature). Proposed commit: `feat: swap a music video's sound for the album version`

## Not in this plan

A list of all found songs with "swap all" (after the single way has proved itself), other sources than YouTube, swapping without asking.
