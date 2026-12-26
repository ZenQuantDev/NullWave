# Guide 11: Yearly recap

> **For agentic workers:** REQUIRED SUB-SKILL: superpowers:subagent-driven-development or superpowers:executing-plans, task by task. Read [the shared rules](README.md) first; they are part of every task.

**Corrections of 26-Dec-2026** (they win over the text below; why: [PLAN-0.7.2.md](../PLAN-0.7.2.md)):

- `CountsFrom` is the later of 1 January and the first play ever saved.
- Minutes, days and busiest day come from the saved plays, not from `ListeningSegments` (empty with the streak off, and with radio). The segments only give the longest streak.
- The 50 plays are music only.

**Interface that differs:** `Recap? Build(int year, IReadOnlyList<PlayRecord> plays, IReadOnlyDictionary<DateOnly, double> streakDays, Func<Guid, Track?> find)`. `Seconds`, `Days` and `BusiestDay` come from the music plays of the year; `streakDays` (`LibraryService.GetListeningDays`) only gives `LongestStreak`, 0 when empty (the card is then left out).

**Built on 26-Dec-2026, hidden. What differs from the text below:**

- `TopSongs` holds up to 50 songs, for the playlist; the page and the picture show the first five.
- "Minutes" and "Days with music" are two headings with a number below, not one sentence: that needs no plural forms.
- The picture is part of the page, shown small, so the user sees what is saved. When long names do not fit, both lists get a little smaller.
- The logo is drawn with `LogoMark`; the picture files in `Assets/Logo` are not packed into the app.
- "Make a playlist" is missing when none of the songs is in the library any more.
- 50,000 plays: 130 to 290 ms.
- `The_page_loads` is new: a fault in the recap page keeps the whole profile window from opening, for everyone.

**Goal:** "Your 2027": top songs and artists, minutes, busiest day, and a picture to share. Made on the PC, sent nowhere.

**Architecture:** `RecapBuilder` (pure) turns saved rows and a year into one record. One page shows it. The picture export of the profile window becomes a shared helper.

**Tech Stack:** what exists: `ListeningSegments`, the history, `RenderTargetBitmap`, SkiaSharp. No new package, no network.

**Spec:** [NEXT-FEATURES.md, part 11](../NEXT-FEATURES.md#11-yearly-recap). **Needs:** [guide 01](01-song-history.md) in a released version as early as possible. **Not shown to users before 0.8.0**, because the phone's plays are missing until then. **Default until the owner answers:** ranked by plays, seconds decide a tie.

## Constraints of this feature

- The year of a play is the year of its saved `DayKey`, not of its UTC time.
- Fewer than 50 plays: no recap, one friendly line with the reason.
- Shown by itself from 1 December to 31 January; "So far this year" any time.
- It always says from which day it counts, and "played on this PC" while the phone is missing.
- The picture contains only what the page shows: no profile id, no file paths.

## Review Focus

1. New Year's night: 1 January 02:00 belongs to 31 December. (Task 1)
2. A song was removed, or merged: its plays still count once, under its name. (Task 1)
3. "A, B", "A feat. B" and "A" are one artist. (Task 1)
4. Titles in Russian, Georgian or Japanese, and very long ones, in the picture. (Task 3)
5. The first year starts in the middle of January: "since 18 January", and no comparison with a year before. (Task 1)

---

### Task 1: The numbers

**Files:** Create `Services/Library/RecapBuilder.cs`; Test `tests/NullWave.Tests/RecapBuilderTests.cs`

**Interfaces.** Consumes: `PlayRecord` (guide 01), `ListeningStreaks.Compute`, `TrackCollections.MainArtist`. Produces:

```csharp
public sealed record RecapSong(string Title, string Artist, Guid? TrackId, int Plays, double Seconds);
public sealed record RecapArtist(string Name, int Plays, double Seconds, int Songs);
public sealed record Recap(int Year, DateOnly CountsFrom, double Seconds, int Days, IReadOnlyList<RecapSong> TopSongs, IReadOnlyList<RecapArtist> TopArtists,
    IReadOnlyDictionary<int, RecapSong> SongOfMonth, (DateOnly Day, double Seconds)? BusiestDay, int LongestStreak, RecapSong? Discovery, RecapSong? Comeback);
public static class RecapBuilder
{
    public const int MinPlays = 50;
    /// <summary>Null when there are too few plays.</summary>
    public static Recap? Build(int year, IReadOnlyList<PlayRecord> plays, IReadOnlyDictionary<DateOnly, double> secondsByDay, Func<Guid, Track?> find);
}
```

`plays` holds **all** saved plays, also of the year before: the comeback needs them.

- [ ] **Step 1: Failing tests** (`P(title, artist, day, seconds = 180, id = null)` makes a row)

| Test | Checks |
|---|---|
| `Forty_nine_plays_are_too_few` | null; 50 give a recap |
| `The_saved_day_decides_the_year` | a row with `DayKey` 2027-12-31 and a UTC time in 2028 is in 2027 |
| `Plays_rank_and_seconds_decide_a_tie` | order of three songs |
| `A_removed_song_is_found_by_its_name` | two rows with an unknown id, same title and artist in other case: one entry with 2 plays |
| `A_song_and_its_removed_twin_are_one` | known id and old id with the same name: added up |
| `Guests_count_for_the_main_artist` | "A, B" and "A feat. B" and "A": one artist with 3 plays |
| `The_song_of_a_month_needs_three_plays` | month with 2 plays each: missing in `SongOfMonth` |
| `Discovery_was_added_this_year` | most played song with `DateAdded` in the year |
| `Comeback_was_quiet_for_90_days` | gap of 89 days: null, 90: the song; the most plays after the gap wins |
| `A_year_that_starts_late_says_so` | `CountsFrom` is the first saved day |
| `Radio_and_audiobooks_are_not_songs` | `Kind` other than Music is left out of songs and artists |

- [ ] **Step 2:** `--filter "FullyQualifiedName~RecapBuilderTests"`. Expected: build error.
- [ ] **Step 3: Implement.** Group by `TrackId` when the song exists, else by `TrackNormalizer.IdentityKey(title, artist)`; then join groups with the same identity key. Top 5 songs, top 5 artists.
- [ ] **Step 4: Measure** once with 50,000 rows: under 500 ms, in `Task.Run`.

---

### Task 2: The picture export is shared

**Files:** Create `Helpers/Imaging/ControlPicture.cs`; Modify `Views/Windows/ProfileWindow.axaml.cs` (`ExportProfileCard`)

**Interfaces, produced:** `static byte[] ControlPicture.Png(Control target, double scale)`, `static Task SaveWithPicker(Window owner, Control target, string titleKey, string fileName, double scale = 2)`

- [ ] Move rendering and saving out of `ExportProfileCard` unchanged; hiding `CardMenuButton` stays in the profile window. Save the profile card and the pass as PNG and JPEG before and after: the files must be the same picture.

---

### Task 3: The page and the picture

**Files:** Create `ViewModels/Profile/RecapViewModel.cs`, `Views/Controls/RecapView.axaml(.cs)`, `Views/Controls/RecapPicture.axaml(.cs)`; Modify the profile window (one card that opens it), both `Locales`

- [ ] **Page:** cards from the design's table, in this order: minutes and days, top songs, top artists, song of each month, busiest day and streak, discovery, comeback. A card without data is left out. "Make a playlist" from the top 50 songs (`PlaylistService.CreateFrom`, name through `FreeName`).
- [ ] **Picture:** its own control with a fixed size, not a photo of the page: 1080 x 1920 and 1080 x 1350, minutes, top 5 songs, top 5 artists, first song's cover, logo, "made with NullWave". Colours from the current theme; text at least 4.5:1. Long titles get "…" after two lines. Rendered off screen at scale 1.
- [ ] **Texts**

| Key | English | Russian |
|---|---|---|
| `Recap_Title` | Your {0} | Ваш {0} |
| `Recap_SoFar` | So far this year | С начала года |
| `Recap_Since` | Counted since {0}, played on this PC. | Считается с {0}, только на этом ПК. |
| `Recap_TooFew` | Not enough plays yet. It needs 50, you have {0}. | Пока мало прослушиваний. Нужно 50, у вас {0}. |
| `Recap_Minutes` | {0} minutes on {1} days | {0} мин. за {1} дн. |
| `Recap_TopSongs` / `Recap_TopArtists` | Top songs / Top artists | Любимые песни / Любимые исполнители |
| `Recap_Month` | Song of each month | Песня каждого месяца |
| `Recap_Busiest` | Busiest day | Самый музыкальный день |
| `Recap_Discovery` | Discovery of the year | Открытие года |
| `Recap_Comeback` | Comeback | Возвращение |
| `Recap_Save` | Save as picture | Сохранить картинкой |
| `Recap_Playlist` | Make a playlist | Создать плейлист |

- [ ] **By eye:** all themes, English and Russian, 1366 x 768, a library with Georgian and Japanese titles, no covers.

---

### Task 4: Documents and the full check

- [ ] `PRIVACY.md`: "The yearly recap is worked out on your PC. The picture is only saved where you choose." `NEXT-FEATURES.md`: state "built, hidden until 0.8.0".
- [ ] [The checks at the end](README.md#checks-at-the-end-of-every-feature). Proposed commit: `feat: yearly recap with a picture to share (hidden)`

**When 0.8.0 writes the phone's plays into the same table:** remove "on this PC", test with rows from both, then show it.

## Not in this plan

Comparing with friends, video, a recap per month, sharing by link, old plays from before 0.7.2 (they were never saved).
