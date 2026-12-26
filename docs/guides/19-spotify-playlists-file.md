# Guide 19: Playlists from Spotify's data file

> **For agentic workers:** REQUIRED SUB-SKILL: superpowers:executing-plans, task by task. Read [the shared rules](README.md) first.

**State:** Tasks 1 to 3 are built (26-Dec-2026). Task 4 waits for a real file from Spotify. Where the text and "Decided while building" differ, the table at the end wins. It replaces the [Spotify plugin](17-spotify-plugin.md).

**Goal:** The user opens the file Spotify gives everybody and gets their playlists in NullWave, with the songs they have and, if they want, links for the missing ones.

**Architecture:** One reader turns the file into the entries the M3U import already uses, and `M3uImporter.Match` finds the songs of the library. A small finder picks YouTube results for the missing ones through the existing `OnlineSearch`. One window shows it. No plugin, no key, no account link.

**Tech stack:** .NET 10 (`System.IO.Compression`, `System.Text.Json`), Avalonia 12, xUnit. No new package.

**Visible:** hidden, `DevMode.ShowFutureFeatures`, until it was tried with a real file.

## What was checked (26-Dec-2026)

- Spotify gives [a copy of the account data](https://support.spotify.com/us/article/understanding-your-data/), also to free accounts. Its page says the playlist file has the playlist's name and the names of songs, artists and albums, and "Your Library" has the saved songs.
- A real sample from a blog: `Playlist1.json` = `{"playlists":[{"name","items":[{"track":{"trackName","artistName","albumName"},"episode":null,"localTrack":null}]}]}`. **There is no length.**
- `YourLibrary.json` for the liked songs: only from memory, `{"tracks":[{"artist","album","track","uri"}]}`. No sample found.
- The ZIP also has payments, address, messages and searches.
- Finding a missing song on YouTube, 28 public songs, the rule of Task 2 tuned on their saved results: **24 found, no wrong song, 4 not found**. A looser rule took "Numb / Encore" for "Numb", and a "sped up" and a "Doomer Wave" version. Some hits are the music video, 20 to 40 s longer or shorter. About 1.6 s per song with four searches at once, so 500 songs take about 15 minutes.
- Spotify writes versions after a dash ("Bohemian Rhapsody - Remastered 2011"). `M3uImporter` only ignores brackets, so such a song would not be found in the library without the cleaning in Task 1.

## Global constraints

- Only branch `dev/v0.7.2`. No commit.
- From the ZIP only `Playlist*.json` and `YourLibrary.json` are opened. Nothing is unpacked to the disk, kept or logged; the log has only numbers.
- Reading and matching use no network. Searching starts only after the user ticked the box and pressed Import, with the downloader's consent.
- Found songs are added as links. Nothing is downloaded.
- No new network address. Spotify's page opens in the browser.

## Review focus

1. A huge or manipulated ZIP. → Task 1, `A_file_that_is_too_large_is_refused`
2. Podcasts, audiobooks, local files and broken entries between the songs. → Task 1, `Entries_that_are_not_songs_are_skipped_and_counted`
3. YouTube refuses after some searches. → Task 2, `Five_failures_in_a_row_stop_the_search`
4. Stop in the middle of 500 songs. → Task 3, `Stopping_keeps_what_was_found`
5. The same missing song in three playlists. → Task 3, `A_song_in_three_playlists_is_searched_and_added_once`

---

### Task 1: Read the file

**Files:** Create `Services/Library/SpotifyExport.cs`; Modify `Services/Library/M3uParser.cs` (`M3uEntry` gets `string? Album { get; init; }`). Test: `tests/NullWave.Tests/SpotifyExportTests.cs`

**Interfaces, produced:**
- `sealed record SpotifyList(string Name, IReadOnlyList<M3uEntry> Songs, int Skipped, bool IsLiked = false)`; the name of the liked songs is empty here, the window names them
- `static IReadOnlyList<SpotifyList> SpotifyExport.Read(string path)`: a `.zip` or one `.json`; `InvalidDataException` when it holds no playlists
- `internal static string SpotifyExport.PlainTitle(string title)`
- `const long MaxFileBytes = 50 * 1024 * 1024` for each JSON file, `const int MaxFiles = 50`

**Rules**
- A ZIP entry counts by its file name, in any folder, upper or lower case. Files in the order of their number: `Playlist2` before `Playlist10`.
- Bytes are counted while reading; the size written in the ZIP is not trusted.
- `Target` is empty, `IsUrl` false, `DurationSeconds` null.
- `PlainTitle` removes ` - Remastered 2011`, ` - 2011 Remaster`, ` - Radio Edit`, ` - Single Version`, ` - Album Version`, ` - From "…"`, `(feat. …)`, `(with …)`. It keeps ` - Live`, ` - Acoustic`, ` - … Remix`.

- [x] **Failing tests**

| Test | Checks |
|---|---|
| `Playlists_come_with_their_songs_in_order` | the sample above in a ZIP folder: names, songs, albums |
| `The_json_file_alone_works_too` | the same list |
| `Playlist10_comes_after_Playlist2` | order |
| `Liked_songs_are_a_list` | `YourLibrary.json`: `IsLiked`; `tracks` missing or another shape: no such list, no error |
| `Entries_that_are_not_songs_are_skipped_and_counted` | an episode, `localTrack`, `null`, a number, an empty name: `Skipped` = 5 |
| `Only_the_playlist_files_are_opened` | `Payments.json` in the ZIP is broken JSON: no error |
| `A_file_that_is_too_large_is_refused` | zeros larger than `MaxFileBytes`, packed small: `InvalidDataException` |
| `Another_file_is_refused` | the "extended streaming history" ZIP, `{}`, a picture named `.zip` |
| `A_remaster_is_the_same_song` | `PlainTitle` for every example above |
| `A_remastered_song_is_found_in_the_library` | through `M3uImporter.Match` |

- [x] **Implement**, all tests pass.

### Task 2: Find a missing song

**Files:** Create `Services/Library/SongFinder.cs`; Modify `Services/Library/VersionPicker.cs` (what is needed becomes `internal`). Test: `tests/NullWave.Tests/SongFinderTests.cs`

**Interfaces**
- Consumes: `SearchHit`, `SearchOutcome`, `VersionPicker.NamesVersion`, `TrackNormalizer.NormalizeForCompare`, `ArtistOfChannel`
- Produces: `internal static SearchHit? SongFinder.Best(string title, string artist, IEnumerable<SearchHit> hits)`
- Produces: `static Task<SongFinds> SongFinder.FindAsync(IReadOnlyList<M3uEntry> songs, Func<string, CancellationToken, Task<SearchOutcome>> search, IProgress<int>? progress, CancellationToken ct)` and `sealed record SongFinds(IReadOnlyDictionary<string, SearchHit> Found, bool Blocked)`; the key is `internal static string SongFinder.Key(M3uEntry song)`: artist and title through `NormalizeForCompare`, without the album. Songs with the same key are searched once

**A hit is taken when all of this is true**
1. 45 seconds to 15 minutes long.
2. It names a version (live, remix, sped up, cover, …) only if the song does, and then the same word. Fancy letters are made plain first (`NormalizationForm.FormKC`).
3. The title without guests and without words that say nothing about the sound (official, video, audio, lyrics, HD, 4K, remastered, a year in brackets, клип, …) is exactly: the song's title, when the channel is the artist's; or artist and title, in either order.

Any other word left over means: not taken. **Best first:** a "- Topic" channel, the artist's own channel, "audio" in the title, then YouTube's order.

- [x] **Failing tests** for `Best`

| Test | Checks |
|---|---|
| `The_official_upload_is_taken` | `Radiohead - Creep`, channel Radiohead |
| `The_topic_channel_comes_first` | even when it is third |
| `A_mashup_is_not_the_song` | `Numb / Encore (Official Audio) - Linkin Park / Jay-Z`: null |
| `A_changed_version_is_not_taken` | `𝙨𝙥𝙚𝙚𝙙 𝙪𝙥` in fancy letters, `(Doomer Wave)`, `(Live)`, karaoke: null |
| `The_wanted_version_is_taken` | song `Creep - Acoustic`: `Creep (Acoustic)`, not `Creep` |
| `A_title_that_is_a_year_works` | `1979 - Remastered 2012`: `The Smashing Pumpkins - 1979 (Official Music Video)` |
| `The_same_title_by_someone_else_is_not_taken` | `Hurt`: Johnny Cash does not get Nine Inch Nails |
| `Other_letters_work` | `Земфира — Искала (Official Video)`, `夜に駆ける` |

- [x] **Failing tests** for `FindAsync`, with a made-up search: `Three_searches_at_most_at_once`; `Five_failures_in_a_row_stop_the_search` (`Blocked`, the found ones stay); `Cancelling_returns_what_was_found` (no exception).
- [x] **Implement**, all tests pass.
- [x] **Measure once** with 30 public songs that are **not** the 28 above, because the rule was tuned on those. At least 20 found and none wrong, else the rule becomes stricter. **Result (26-Dec-2026): 27 of 30 found, no wrong song, 3 not found**, 1.8 s per song with three searches at once. One of the 27 is the ten-minute video of a six-minute song.

### Task 3: The window

**Files:** Create `ViewModels/Dialogs/SpotifyImportViewModel.cs`, `Views/Dialogs/SpotifyImportDialog.axaml` and `.cs`; Modify `ViewModels/Shell/MainViewModel.cs` and `MainViewModel.Commands.cs` (`ImportSpotifyCommand`, next to `ImportM3uCommand`), `ViewModels/Playlists/PlaylistViewModel.cs`, `ViewModels/Tools/TrackInputViewModel.cs`, `Views/Controls/MenuBarView.axaml`, `Views/Controls/SidebarView.axaml` (each one entry under "Import M3U"), both `Locales`. Test: `tests/NullWave.Tests/SpotifyImportTests.cs` (`[Collection("Database")]`)

**Interfaces, produced:**
- `SpotifyImportViewModel(LibraryService library, Func<string, CancellationToken, Task<SearchOutcome>> search, Func<Task<bool>> consent, bool downloadsEnabled)`
- `Task OpenAsync(string path)`, `Task ImportAsync()`, `void Stop()`
- `Rows` of `SpotifyListRow(string Name, M3uImportPreview Preview)` with `IsChecked` (at the start on, off for a list with nothing to import)
- `bool AddMissing` (off at the start), `int Missing` (different missing songs in the ticked lists), `bool IsSearching`, `int Searched`
- `SpotifyImportResult? DialogResult`: `sealed record SpotifyImportResult(IReadOnlyList<(string Name, IReadOnlyList<Track> Songs)> Lists, int Added, int Had, IReadOnlyList<string> Missing)`
- `void PlaylistViewModel.AddLists(IReadOnlyList<(string Name, IReadOnlyList<Track> Songs)> lists)`: `FreeName` and `CreateFrom` for each, `PlaylistsChanged` once, no selection

**What the user sees**
1. A short explanation, "Open Spotify's page" (`https://www.spotify.com/account/privacy/`) and "Choose the file…".
2. The playlists with a tick and "12 of 40 songs are here". Below: "Also look for the 28 missing songs on YouTube and add them as links", with the time in minutes. Without the downloader this line is not there.
3. Import. While searching: a bar, "12 of 28", and Stop. Stop imports what was found so far; closing the window imports nothing.
4. One message at the end through `ImportTally.Show`, with "copy the missing ones".

**Rules**
- Reading and matching run in `Task.Run`.
- Links are added only after the search has ended, just before the playlists: title, artist and album from Spotify's file, address, length and picture from the hit. If `LibraryService.Add` refuses one, `FindExisting` gives the song for the playlist.
- A list without any song is not made; its songs are among the missing.
- `AfterSearchAdd` is not called: it refreshes the library and loads a cover for every single song at once. Instead `TrackInputViewModel.CacheCoverAsync` (becomes `internal`) runs for one song after the other once the playlists are there, as `FetchCoversAsync` does for shared lists. Tags are not looked up.

| Key | English | Russian |
|---|---|---|
| `SpotifyFile_Title` | Playlists from Spotify | Плейлисты из Spotify |
| `SpotifyFile_Menu_Desc` | From the file with your Spotify data | Из файла с вашими данными Spotify |
| `SpotifyFile_How` | Ask Spotify for a copy of your "Account data". It is free and arrives by e-mail after some days. Then open the ZIP file here. NullWave reads only the playlists and liked songs in it. | Запросите у Spotify копию «Данных аккаунта». Это бесплатно, письмо придёт через несколько дней. Затем откройте ZIP-файл здесь. NullWave читает в нём только плейлисты и любимые песни. |
| `SpotifyFile_Page` / `SpotifyFile_Choose` | Open Spotify's page / Choose the file… | Открыть страницу Spotify / Выбрать файл… |
| `SpotifyFile_Liked` | Liked songs from Spotify | Любимые песни из Spotify |
| `SpotifyFile_Here` | {0} of {1} songs are here | Есть песен: {0} из {1} |
| `SpotifyFile_Find` | Also look for the {0} missing songs on YouTube and add them as links (about {1} min) | Найти недостающие песни ({0}) на YouTube и добавить ссылками (около {1} мин) |
| `SpotifyFile_Searching` / `SpotifyFile_Stop` | {0} of {1} / Stop and import | {0} из {1} / Остановить и импортировать |
| `SpotifyFile_Blocked` | YouTube does not answer any more. What was found is imported. | YouTube больше не отвечает. Найденное импортировано. |
| `SpotifyFile_Wrong` | There are no playlists in this file. Choose "Account data" at Spotify, not the streaming history. | В этом файле нет плейлистов. Выберите в Spotify «Данные аккаунта», а не историю прослушиваний. |
| `SpotifyFile_Lists` | Playlists: {0} | Плейлистов: {0} |

- [x] **Failing tests**

| Test | Checks |
|---|---|
| `Ticked_lists_become_playlists_in_their_order` | two of three lists; songs in the file's order |
| `Without_the_tick_nothing_is_searched` | the search function is not called |
| `Without_consent_nothing_is_searched_or_added` | consent says no: the library is unchanged, the window stays |
| `A_song_in_three_playlists_is_searched_and_added_once` | one search, one new song, in all three, also when the file names another album each time |
| `Found_songs_take_their_place_in_the_list` | a missing song between two present ones |
| `Stopping_keeps_what_was_found` | stop after 2 of 5: 2 links, the others are missing |
| `Closing_the_window_changes_nothing` | no song, no playlist |
| `A_song_the_library_refuses_uses_the_one_that_is_there` | the found link already belongs to a library song: that song is in the playlist |
| `A_playlist_with_a_taken_name_gets_a_free_one` | `FreeName` |
| `Hidden_means_no_entry` | no menu entry without `ShowFutureFeatures` |

- [x] **Implement**, all tests pass, then the checks of [the shared rules](README.md).
- [x] **Try it** in a scratch folder with a made-up ZIP of public songs: a large one (30 lists, 3,000 songs, without searching) and a small one with the search and Stop; dark, light, Russian, `--release-view`.

### Task 4: The real file

- [ ] The owner orders "Account data" at Spotify and gives the ZIP when it arrives. Only the field names of the two files are looked at, nothing else is opened.
- [ ] Compare with Task 1, above all the liked songs and local files, and correct the reader and its samples.
- [ ] Then ask the owner whether everybody gets it. If yes: `CHANGELOG.md`, `GUIDE.md`, `README.md`, a line in `PRIVACY.md` that the file is only read here.

## Not in it

Updating a playlist from a newer file, albums, podcasts, local files, and a window to choose between several YouTube results.

## Decided while building

| Decision | Why | If it is wrong |
|---|---|---|
| 50 MB for all playlist files together, no limit on their number | one limit is simpler and stricter | somebody with more than about 200,000 songs in playlists is refused |
| Liked songs come after the playlists; a playlist without a name is called "Spotify" | they need some place and name | only the look |
| A channel name with a version word ("Karaoke Land") is not taken | such channels rarely say it in the title | a few songs fewer are found |
| Three searches at once, not four | gentler to YouTube, about the same time | 500 songs take about 15 minutes |
| A list where nothing is here yet is ticked too; only an empty one is not | its songs can be searched | one more click |
| The result has the new songs, not only their number | their covers are loaded afterwards | none |
| The message says "Playlists: 3. New: 6 · …" | "Imported "Playlists: 3"" reads badly | none |
| The window cannot be closed while songs are being added (a moment) | else there would be links without playlists | none |

## Not checked

A real file of today, the liked songs' format, and searching for hundreds of songs in one go. While the search runs, the main window is blocked by this one; music keeps playing.
