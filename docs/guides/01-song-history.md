# Guide 01: Song history

> **For agentic workers:** REQUIRED SUB-SKILL: superpowers:subagent-driven-development or superpowers:executing-plans, task by task. Read [the shared rules](README.md) first; they are part of every task.

**Corrections of 26-Dec-2026** (they win over the text below; why: [PLAN-0.7.2.md](../PLAN-0.7.2.md)):

- Design **A** is chosen (owner), with the Clear button.
- `CHANGELOG.md`: the section is `## [Unreleased]`, because a test compares the newest version there with the project.
- One more test, `A_repeated_song_gives_one_row_per_play`.

**Goal:** Save one row for every counted play, for everyone, with a switch to turn it off and a button to clear it.

**Architecture:** `LibraryService.RecordPlay` is the one place where a play is counted, so it also writes the row. The player keeps the row's id and corrects the seconds when the song ends. Nothing is shown yet; later features read the rows.

**Tech Stack:** .NET 10, sqlite-net, Avalonia 12, xUnit. No new package.

**Spec:** [NEXT-FEATURES.md, part 1](../NEXT-FEATURES.md#1-song-history). Decided by the owner: for everyone, with a switch; in 0.7.2 (25-Dec-2026). Design A (owner, 26-Dec-2026).

## Two designs, one to choose (A is chosen)

Both were written on 24 and 25-Dec-2026 by two sessions that did not know of each other. **Build only one.** This guide is for A.

| | A: own table `Plays` (this guide) | B: three columns in `ListeningSegments` ([FUTURE-DESIGN 27d](../FUTURE-DESIGN.md)) |
|---|---|---|
| One row is | one counted play, the same as the play count | one stretch of listening; a pause, midnight or another kind of media makes a new one |
| Answers | how often and how long | how long |
| With the listening streak switched off | works | saves nothing |
| Clearing | deletes the rows | empties the columns, the streak keeps its days |
| Song merged with its duplicate | rows move to the kept song | grouped by name when the song is gone |
| Work | a bit more: new table, player keeps the open row | less: columns and the recorder |

**Recommendation: A.** The guides 03, 10, 11 and 14 count plays, and B cannot. B is enough if only a recap by minutes is wanted; then those four guides change.

## Global Constraints

- Branch: the one for 0.7.2, which the owner opens. **No commit per task:** one commit at the end, and only when the owner asks. No AI trailer, no model names.
- The history stays on this PC: no request, no log line with song names, not in profile sharing.
- A failed write is logged and never stops the music (as `SaveListeningSegment`).
- UTC only (`DateTime.Now` is banned by RS0030). Day key `yyyy-MM-dd`, a new day starts at 04:00 (`ListeningStreaks.DayKey`).
- A new table only. `CurrentSchemaVersion` stays 13: `ListeningSegments` was added the same way, and older versions ignore the table.
- Texts in English and Russian. Never kill a running `NullWave.exe`: build and test in a copy.

## Review Focus

1. History cleared while a song plays: its row must not come back when the song ends. (Task 1)
2. The playing song is merged into its duplicate: the row stays with the song that was kept. (Task 2)
3. NullWave is closed in the middle of a song: the seconds heard so far are saved. (Task 3)
4. The switch is turned off in the middle of a song: no new rows, and the play count still works. (Task 2)
5. A song is removed from the library: its rows stay readable, with title and artist. (Task 2)

---

### Task 1: The table

**Files:**
- Create: `Models/Records/PlayRecord.cs`, `Services/Database/DatabaseService.History.cs`
- Modify: `Services/Database/DatabaseService.cs` (`Open`, after `CreateTable<ListeningSegmentRecord>()`)
- Test: `tests/NullWave.Tests/PlayHistoryTests.cs` (`[Collection("Database")]`, set up and cleaned like `LibraryDataSafetyTests`, plus `ClearPlays()` before each test)

**Interfaces:**
- Produces: `PlayRecord` in table `Plays`: `string Id` (primary key), `string TrackId` (indexed), `string Title`, `string Artist`, `long StartUtcMs` (indexed), `double Seconds`, `string DayKey`, `string Kind`
- Produces on `DatabaseService`: `void SavePlay(PlayRecord play)`, `void UpdatePlaySeconds(string playId, double seconds)`, `void MovePlays(Guid from, Guid to)`, `List<PlayRecord> GetPlays(DateTime fromUtc, DateTime toUtc)` (start included, end not, oldest first), `void ClearPlays()`

- [ ] **Step 1: Write the failing tests**

```csharp
private static PlayRecord Row(Guid track, DateTime startUtc) => new()
{
    Id = Guid.NewGuid().ToString(), TrackId = track.ToString(), Title = "T", Artist = "A", Seconds = 30,
    StartUtcMs = new DateTimeOffset(startUtc).ToUnixTimeMilliseconds(), DayKey = "2026-06-08", Kind = "Music"
};
private static readonly DateTime Noon = new(2026, 6, 8, 12, 0, 0, DateTimeKind.Utc);

[Fact] public void Plays_are_read_by_time_oldest_first()
{
    var song = Guid.NewGuid();
    _db.SavePlay(Row(song, Noon.AddHours(1))); _db.SavePlay(Row(song, Noon)); _db.SavePlay(Row(song, Noon.AddHours(2)));
    var plays = _db.GetPlays(Noon, Noon.AddHours(2));   // the end is not included
    Assert.Equal(2, plays.Count);
    Assert.True(plays[0].StartUtcMs < plays[1].StartUtcMs);
}

[Fact] public void A_row_cleared_while_its_song_plays_does_not_come_back()
{
    var row = Row(Guid.NewGuid(), Noon);
    _db.SavePlay(row);
    _db.UpdatePlaySeconds(row.Id, 200);
    Assert.Equal(200, Assert.Single(_db.GetPlays(Noon, Noon.AddDays(1))).Seconds);
    _db.ClearPlays();
    _db.UpdatePlaySeconds(row.Id, 210);
    Assert.Empty(_db.GetPlays(Noon, Noon.AddDays(1)));
}
```

- [ ] **Step 2: Run them, they must fail**

Run: `dotnet test tests/NullWave.Tests --filter "FullyQualifiedName~PlayHistoryTests"`
Expected: build error, `PlayRecord` not found

- [ ] **Step 3: Write the record, `CreateTable<PlayRecord>()` and the five methods**

`UpdatePlaySeconds` and `MovePlays` are SQL `UPDATE`s, never `InsertOrReplace`: that would bring a cleared row back or undo a merge. Every method holds `_dbLock` and logs a failure as `SaveListeningSegment` does; `GetPlays` then returns an empty list.

- [ ] **Step 4: Run the tests again.** Expected: 2 passed

---

### Task 2: Counting a play writes the row

**Files:**
- Modify: `Services/Library/LibraryService.cs` (`RecordPlay`), `Services/Library/LibraryService.Listening.cs`, `Services/Library/LibraryService.Maintenance.cs` (`MergeDuplicates`), `Models/Settings/Preferences.cs`
- Test: `tests/NullWave.Tests/PlayHistoryTests.cs`

**Interfaces:**
- Consumes: Task 1
- Produces: `Preferences.SongHistoryEnabled` (`bool`, default `true`, next to `ListeningStreakEnabled`)
- Produces on `LibraryService`: `string? RecordPlay(Guid id, DateTime? startedUtc = null, double seconds = 0)` (the row's id; null when nothing was saved), `void UpdatePlaySeconds(string playId, double seconds)`, `void ClearPlays()`

- [ ] **Step 1: Write the failing tests**

`Song(title)` adds a track and returns it; `Plays()` is `_db.GetPlays(DateTime.UnixEpoch, DateTime.UtcNow.AddDays(1))`.

```csharp
[Fact] public void A_counted_play_is_saved_with_the_song_as_it_was()
{
    var song = Song("First name");
    var start = DateTime.UtcNow.AddMinutes(-2);
    Assert.NotNull(_library.RecordPlay(song.Id, start, 31));
    song.Title = "Second name"; _library.Update(song);

    var row = Assert.Single(Plays());
    Assert.Equal((song.Id.ToString(), "First name", 31d, "Music"), (row.TrackId, row.Title, row.Seconds, row.Kind));
    Assert.Equal(new DateTimeOffset(start).ToUnixTimeMilliseconds(), row.StartUtcMs);
    Assert.Equal(ListeningStreaks.DayKey(start, TimeZoneInfo.Local).ToString("yyyy-MM-dd"), row.DayKey);
    Assert.Equal(1, song.PlayCount);
}

[Fact] public void Switched_off_counts_the_play_but_saves_no_row()
{
    using var prefs = new PreferencesService(Path.Combine(_dir, "prefs.json"));
    prefs.Update(p => p.SongHistoryEnabled = false);
    using var library = new LibraryService(_db, null, prefs, startBackgroundWork: false);
    var song = new Track { Title = "Quiet", Artist = "A" };
    library.Add(song);
    Assert.Null(library.RecordPlay(song.Id));
    Assert.Empty(Plays());
    Assert.Equal(1, song.PlayCount);
}

[Fact] public void Merging_moves_the_plays_and_removing_keeps_them()
{
    var (keep, dup) = (Song("Keep"), Song("Double"));
    var open = _library.RecordPlay(dup.Id)!;
    _library.MergeDuplicates(keep, [dup]);
    _library.UpdatePlaySeconds(open, 180);              // it was still playing
    var row = Assert.Single(Plays());
    Assert.Equal((keep.Id.ToString(), 180d), (row.TrackId, row.Seconds));

    _library.Remove(keep.Id);
    Assert.Equal("Double", Assert.Single(Plays()).Title);
}
```

- [ ] **Step 2: Run them, they must fail.** Same command. Expected: build error, `RecordPlay` returns `void`

- [ ] **Step 3: Implement**

`RecordPlay` counts first, exactly as today, then writes the row unless `_prefs?.Current.SongHistoryEnabled == false`. Without `startedUtc` the start is `DateTime.UtcNow` minus `seconds`. `Kind` is `track.MediaType.ToString()`. The day key is written with `CultureInfo.InvariantCulture`. `MergeDuplicates` calls `_db.MovePlays(dup.Id, keeper.Id)` before `Remove(dup.Id)`.

- [ ] **Step 4: Run the tests again.** Expected: 5 passed

---

### Task 3: The player corrects the seconds

**Files:**
- Modify: `ViewModels/Playback/PlayerViewModel.Playback.cs` (`CheckPlayRecorded`, `FinishCurrentTrack`, `ResetHeard`), `ViewModels/Playback/PlayerViewModel.Listening.cs` (`StopListeningTracking`)
- Test: `tests/NullWave.Tests/PlayerShuffleTests.cs` (it has `WithPlayer`, `Set` and `Get`)

**Interfaces:**
- Consumes: `LibraryService.RecordPlay(...)`, `LibraryService.UpdatePlaySeconds(...)`
- Produces: private field `string? _openPlay` and private method `void ClosePlay(double seconds)`: updates the open row if there is one, then forgets it

- [ ] **Step 1: Write the failing tests**

`Call(player, name)` invokes a private method without arguments by reflection. `Rows()` opens `NullWavePaths.DatabasePath` with its own `SQLiteConnection` and returns `Table<PlayRecord>().ToList()`; delete all rows at the start of both tests.

```csharp
[Fact] public Task A_play_is_saved_once_and_gets_its_final_seconds() => WithPlayer(_ => { }, (player, library, playing, _) =>
{
    library.Add(playing);
    try
    {
        Set(player, "_heardSeconds", 31d);
        Call(player, "CheckPlayRecorded"); Call(player, "CheckPlayRecorded");
        Assert.Equal(31, Assert.Single(Rows()).Seconds);
        Set(player, "_heardSeconds", 95d);
        Call(player, "ResetHeard");                      // the next song starts, also at a crossfade
        Assert.Equal(95, Assert.Single(Rows()).Seconds);
        Assert.Null(Get<string?>(player, "_openPlay"));
    }
    finally { library.Remove(playing.Id); }
});

[Fact] public Task Closing_NullWave_saves_the_seconds_of_the_running_song() => WithPlayer(_ => { }, (player, library, playing, _) =>
{
    library.Add(playing);
    try
    {
        Set(player, "_heardSeconds", 31d);
        Call(player, "CheckPlayRecorded");
        Set(player, "_heardSeconds", 60d);
        Call(player, "StopListeningTracking");
        Assert.Equal(60, Assert.Single(Rows()).Seconds);
    }
    finally { library.Remove(playing.Id); }
});
```

- [ ] **Step 2: Run them, they must fail**

Run: `dotnet test tests/NullWave.Tests --filter "FullyQualifiedName~PlayerShuffleTests"`
Expected: 2 failed (`_openPlay` not found, or no rows)

- [ ] **Step 3: Implement**

| Where | Change |
|---|---|
| `CheckPlayRecorded` | `_openPlay = _library.RecordPlay(_currentTrack.Id, start, HeardSeconds())` |
| `FinishCurrentTrack` | the same with `HeardSeconds(playedToEnd: true)` where a short song is counted at its end; then `ClosePlay(HeardSeconds(playedToEnd: true))` in every case, before `_trackStartTime` is reset |
| `ResetHeard` | `ClosePlay(_heardSeconds)` as its first line, before the seconds are set to 0 |
| `StopListeningTracking` | `ClosePlay(HeardSeconds())` |

`start` is `_trackStartTime`, or null when that is `DateTime.MinValue`. `ResetHeard` runs after `CurrentTrack` has changed. That is fine: `_openPlay` still belongs to the old song, and so do the seconds.

- [ ] **Step 4: Run the tests again.** Expected: all `PlayerShuffleTests`, `HeardTimeTests` and `PlayHistoryTests` pass

---

### Task 4: The switch and the button

**Files:**
- Modify: `ViewModels/Settings/SettingsViewModel.Preferences.cs`, `ViewModels/Shell/MainViewModel.Integration.cs`, `Views/Settings/GeneralTab.axaml` (section "LISTENING", after the streak card), `Helpers/Localization/Locales.cs`, `Helpers/Localization/Locales.ru.cs`

**Interfaces:**
- Consumes: `Preferences.SongHistoryEnabled`, `LibraryService.ClearPlays()`
- Produces on `SettingsViewModel`: `bool SongHistoryEnabled`, `ClearSongHistoryCommand`, `event Action? ClearSongHistoryRequested`

- [ ] **Step 1: Add the texts**

| Key | English | Russian |
|---|---|---|
| `Settings_General_History_Title` | Song history | История прослушивания |
| `Settings_General_History_Desc` | Remembers which songs you played and when. Stored only on this device. Lists and a yearly recap will use it later. | Запоминает, какие песни и когда вы слушали. Хранится только на этом устройстве. Позже это пригодится для списков и итогов года. |
| `Settings_General_History_Clear` | Clear song history | Очистить историю |
| `Settings_General_History_ClearConfirm` | All saved plays are deleted. Your songs and play counts stay. Older backups still contain them. | Все записи о прослушивании будут удалены. Песни и счётчики останутся. В старых резервных копиях записи сохранятся. |
| `Toast_History_Cleared` | Song history cleared | История очищена |

- [ ] **Step 2: Add the property, the command and the card**

`SongHistoryEnabled` is written like `ListeningStreakEnabled`. `ClearSongHistory` asks with `ConfirmDialog(title, text, holdToConfirm: true)` as `ResetPreferences` does, raises the event, then shows the toast. `MainViewModel` answers the event with `_library.ClearPlays()`. The card is a copy of the streak card with the button below its text; the button stays usable when the switch is off.

- [ ] **Step 3: Run the language tests**

Run: `dotnet test tests/NullWave.Tests --filter "FullyQualifiedName~Localization"`
Expected: all pass

- [ ] **Step 4: Look at it.** Start a copy with a scratch folder (`NULLWAVE_HOME`), Settings > General: normal and maximized window, light and dark, English and Russian. Play a song for 30 s and check that one row exists; press Clear and check that it is gone.

---

### Task 5: Documents and the full check

**Files:**
- Modify: `PRIVACY.md` (after the listening streak), `CHANGELOG.md` ([Unreleased], Added), `docs/NEXT-FEATURES.md` (state of part 1), `ROADMAP.md`

- [ ] **Step 1: `PRIVACY.md`**

> The song history (Settings > General, on by default, can be switched off) keeps a local list of the songs you played: title, artist, when, and for how long. It is stored in the library database on your device and is never sent anywhere or included in profile sharing. Songs you remove from the library stay in the list. Switching it off stops the recording; "Clear song history" deletes the list. Backups of the library contain it.

- [ ] **Step 2: `CHANGELOG.md`**

> - **Song history**: NullWave remembers which songs you played and when, for lists and a yearly recap in a later version. It stays on your device. Settings > General switches it off or clears it.

- [ ] **Step 3: Everything once, in copies outside the repository, at the same time**

Debug build, Release build (0 warnings), and the test suite split into about four parts by class name.
Expected: 0 warnings, 0 failed

- [ ] **Step 4: Show the owner the result and ask for the commit.** Proposed text: `feat: song history, saved on this device, with a switch and a clear button`

## Not in this plan

Showing the history anywhere, plays from the phone (0.8.0), the game that was running, and filling in old plays, which is impossible.
