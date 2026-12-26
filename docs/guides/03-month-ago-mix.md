# Guide 03: "A month ago" mix

> **For agentic workers:** REQUIRED SUB-SKILL: superpowers:subagent-driven-development or superpowers:executing-plans, task by task. Read [the shared rules](README.md) first; they are part of every task.

**Corrections of 26-Dec-2026** (they win over the text below; why: [PLAN-0.7.2.md](../PLAN-0.7.2.md)):

- Also `t.LastPlayed is null || t.LastPlayed < now - 30 days`: with the history switched off for a month every favourite would look forgotten. Test `Played_while_the_history_was_off_is_not_forgotten`.
- With folders but none called "AI Playlists" the sidebar shows no smart playlists. That is how it works today and stays.

**Goal:** A smart playlist of songs the user played a lot between four months and one month ago and not since.

**Architecture:** One SQL question to the song history gives plays and days per song. One more `SmartPlaylistDefinition` uses the numbers. Sidebar and playlist page show it like the other three.

**Tech Stack:** sqlite-net, xUnit with `FakeTimeProvider`. No new package.

**Spec:** [NEXT-FEATURES.md, part 3](../NEXT-FEATURES.md#3-a-month-ago-mix). **Needs:** [guide 01](01-song-history.md) built, and about two months of saved plays. **Default until the owner answers:** in the sidebar once it has 10 songs.

## Constraints of this feature

- Loved then: at least 3 plays on at least 2 different days, from 120 days ago (included) to 30 days ago (not included). Quiet now: no play in the last 30 days.
- Most plays first, then title. At most 50 songs. Shown with 10 or more. No radio, no audiobooks.
- "Forgotten Favorites" stays as it is.

## Review Focus

1. A song played exactly 30 or 120 days ago lands on the right side. (Task 1)
2. All plays on one evening do not make a favourite. (Task 1)
3. A song removed from the library must not leave an empty row. (Task 2)
4. The history was cleared or switched off: the list disappears, no error. (Task 2)
5. The sidebar is rebuilt at every counted play: the question must not make it slow. (Task 1)

---

### Task 1: Plays and days per song

**Files:** Modify `Services/Database/DatabaseService.History.cs`; Test `tests/NullWave.Tests/PlayHistoryTests.cs`

**Interfaces.** Consumes: table `Plays`, `Row(track, startUtc)` of guide 01. Produces: `Dictionary<Guid, (int Plays, int Days)> CountPlays(DateTime fromUtc, DateTime toUtc)` (start included, end not)

- [ ] **Step 1: Failing test**

```csharp
[Fact] public void Plays_and_days_are_counted_between_two_moments()
{
    var song = Guid.NewGuid();
    foreach (var (hours, day) in new[] { (0, "2026-06-08"), (1, "2026-06-08"), (24, "2026-06-09"), (48, "2026-06-10") })
    { var row = Row(song, Noon.AddHours(hours)); row.DayKey = day; _db.SavePlay(row); }
    Assert.Equal((3, 2), _db.CountPlays(Noon, Noon.AddHours(48))[song]);   // the last one is outside
}
```

- [ ] **Step 2:** `--filter "FullyQualifiedName~PlayHistoryTests"`. Expected: build error.
- [ ] **Step 3: Implement** with one `SELECT TrackId, COUNT(*), COUNT(DISTINCT DayKey) … GROUP BY TrackId`, only `Kind = 'Music'`. An id that is not a Guid is skipped.
- [ ] **Step 4: Measure** once with 100,000 rows in a scratch database. Measured (26-Dec-2026, laptop, 100,000 plays over five years): 20 to 34 ms for both questions together, so no cache.

---

### Task 2: The definition

**Files:** Modify `Services/Library/SmartPlaylistService.cs`, `SmartPlaylistIds.cs`, `ViewModels/Playlists/PlaylistViewModel.cs` (`SmartPlaylistTitle`), `ViewModels/Shell/NavigationViewModel.cs` (`InjectSmartPlaylistsIntoFolder`, and the place that makes the service), both `Locales`; Test `tests/NullWave.Tests/SmartPlaylistServiceTests.cs`

**Interfaces, produced:**

- `SmartPlaylistService(LibraryService library, TimeProvider clock, Func<DateTime, DateTime, IReadOnlyDictionary<Guid, (int Plays, int Days)>>? plays = null)`; without `plays` the list does not exist
- `SmartPlaylistDefinition` gets a last optional parameter `int MinimumSongs = 0`
- `SmartPlaylistDefinition MonthAgo` with id `smart.month-ago`, Guid `00000000-0000-0000-0000-000000000004`, icon `MaterialIconKind.CalendarHeart` (check that it exists, else `CalendarStar`), text `Playlist_Smart_MonthAgo`: "A month ago" / "Месяц назад"
- `All` contains it only when `plays != null && DevMode.ShowFutureFeatures`

- [ ] **Step 1: Failing tests**

```csharp
// days ago of every play; day keys come from the time
[Theory]
[InlineData(new[] { 60, 61, 62 }, true)]
[InlineData(new[] { 60, 61 }, false)]             // too few plays
[InlineData(new[] { 60, 60, 60 }, false)]         // one day only
[InlineData(new[] { 60, 61, 62, 29 }, false)]     // played again
[InlineData(new[] { 60, 61, 31 }, true)]
[InlineData(new[] { 60, 61, 30 }, false)]         // exactly 30 days ago is "now"
[InlineData(new[] { 60, 61, 120 }, true)]         // exactly 120 days ago still counts
[InlineData(new[] { 60, 61, 121 }, false)]
public void Songs_loved_then_and_quiet_now(int[] daysAgo, bool expected)
{
    var song = new Track { Title = "S", Artist = "A" };
    var clock = new FakeTimeProvider(new DateTimeOffset(2027, 4, 1, 12, 0, 0, TimeSpan.Zero));
    var service = new SmartPlaylistService(null!, clock, CountsOf(song, daysAgo, clock));
    Assert.Equal(expected, service.ResolveInternal(service.MonthAgo, [song]).Count == 1);
}

[Fact] public void Without_a_history_the_list_does_not_exist() =>
    Assert.DoesNotContain(new SmartPlaylistService(null!, new FakeTimeProvider()).All, d => d.Id == "smart.month-ago");
```

`CountsOf` answers like `CountPlays`: it counts the given days between the two moments.

- [ ] **Step 2:** `--filter "FullyQualifiedName~SmartPlaylistServiceTests"`. Expected: build error.
- [ ] **Step 3: Implement.** The filter asks twice: `[now-120 d, now-30 d)` and `[now-30 d, now+1 d)`. It keeps the first answer in a local dictionary that `PrimarySort` reads, so the property builds a new definition each time, as `ForgottenFavorites` does. In `InjectSmartPlaylistsIntoFolder`: resolve first, skip when `Count < def.MinimumSongs`.
- [ ] **Step 4:** Expected: all pass, also `NavigationViewModel` tests.

---

### Task 3: Look at it, documents, full check

- [ ] Fill a scratch library: 12 songs with invented rows 40 to 90 days old. The list is in "AI Playlists" with its icon, plays, and disappears after "Clear song history".
- [ ] `GUIDE.md` (smart playlists), `NEXT-FEATURES.md` (state), a note that songs heard only on the phone look forgotten until 0.8.0.
- [ ] [The checks at the end](README.md#checks-at-the-end-of-every-feature). Proposed commit: `feat: "A month ago" smart playlist from the song history`

## Not in this plan

Settings for the numbers, "a year ago", plays from the phone.
