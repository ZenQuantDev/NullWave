# Guide 02: Follow a YouTube playlist

> **For agentic workers:** REQUIRED SUB-SKILL: superpowers:subagent-driven-development or superpowers:executing-plans, task by task. Read [the shared rules](README.md) first; they are part of every task.

**Corrections of 26-Dec-2026** (they win over the text below; why: [PLAN-0.7.2.md](../PLAN-0.7.2.md)):

- Compared with the code: an import only adds songs to the library, it makes no playlist.
- `FailedDays` is only for the message; `ShortDays` decides when a short list is believed.
- The daily check needs `HasConsent() && DownloadsEnabled` and never opens a window.
- `AddPendingAsync` never calls `_queue.AddPlaylist`: after a crash the whole list would be imported.
- After 3 failed downloads (`Tries`) only the button tries a song again.

**Built on 26-Dec-2026, hidden.** What real lists showed: about 2,790 entries of public lists had no deleted or private one, so YouTube seems to leave them out, and the title `[Deleted video]` is not checked against YouTube. A video blocked in this country stays in the list and answers "This video is not available": that is not "gone". A video that does not exist answers "This video is unavailable". Not in the menu of the sidebar: the button is on the playlist's page.

**Interfaces that differ from the guide:**
- `PlaylistDiff.Compare(IReadOnlyList<FollowedEntry> before, IReadOnlyList<PlaylistEntry> now, int shortDays)`
- `FollowedLists` also has `int ShortDays`, `long LastTriedUtcMs`, `long LastFailedDayUtcMs`; `FollowedItems` also has `int Tries`
- `Track? LibraryService.FindExisting(Track probe)`: through `GetIdentityKeys` and `_identityIndex`, in place of `FindByUrl`; `IsDuplicate` becomes `FindExisting(newTrack) != null`
- `void FollowService.Start()`: one timer, first after 60 s, then every hour, calls `CheckDueAsync`. Hidden: no timer

**Rules, exact:**

| Reading | Effect |
|---|---|
| good | `ShortDays = FailedDays = 0`, `LastCheckedUtcMs = now` |
| too short | nothing marked, `ShortDays + 1`, `LastCheckedUtcMs = now`; believed when `ShortDays` was already 3; an empty list never |
| error | nothing marked, `ShortDays` stays, next try after 3 hours, `FailedDays + 1` at most once in 24 hours |
| a time in the future (clock was set back) | counts as due |

`Gone` = title `[Deleted video]` or `[Private video]` **and** no channel. Entries that YouTube leaves out go through `Missing` and `IsAvailable`.

| Test | Checks |
|---|---|
| `Three_days_without_internet_do_not_make_a_short_list_true` | 3 errors, then a third of the list: rejected |
| `A_failed_reading_is_tried_again_after_three_hours` | error; 2 h 59 min: no reading; 3 h: a reading; `FailedDays` still 1 |
| `A_song_the_library_has_under_another_link_joins_the_playlist` | same artist and title: in the playlist, `Pending` false, nothing downloaded |
| `An_interrupted_add_does_not_import_the_whole_list_later` | cancel in the middle: the queue store has no playlist, the rest is still pending |
| `A_song_that_fails_three_times_is_not_tried_by_itself` | `AutoAdd`: 3 attempts, the 4th check makes none, the button does |
| `Without_consent_the_daily_check_does_nothing` | no request, no window |

**Goal:** A NullWave playlist that belongs to a YouTube playlist, looks for new songs once a day, and says which songs are gone.

**Architecture:** The reading part of the playlist import becomes its own method. A pure comparison (`PlaylistDiff`) turns "saved" and "read now" into changes. `FollowService` saves, checks once a day and downloads through the existing import code.

**Tech Stack:** yt-dlp through `ProcessRunner`, sqlite-net, Avalonia, xUnit with `tests/FakeYtDlp`. No new package.

**Spec:** [NEXT-FEATURES.md, part 2](../NEXT-FEATURES.md#2-follow-a-youtube-playlist). **Defaults until the owner answers:** tell first, a tick per list for "add by itself".

## Constraints of this feature

- YouTube playlists only (`YouTubeListLink`); Mixes (`RD…`) cannot be followed. No private lists.
- At most one check in 24 hours per list, not before 60 s after the start.
- Video ids are case sensitive: compare links with `StringComparer.Ordinal`. (`LibraryService`'s `url:` index is lower case; that is fine for finding a song, not for the comparison.)
- A song is never deleted by this feature.

## Review Focus

1. YouTube answers with an empty or half list: nothing may be marked as gone. (Task 2)
2. The user really emptied most of the playlist on YouTube: after 3 days the short list is believed, or it would stay "could not check" forever. (Task 2)
3. A song the user removed in NullWave must not come back, also with "add by itself". (Task 4)
4. The NullWave playlist was deleted or merged with one of the same name: the check must not crash or fill a wrong list. (Task 3)
5. A new song was found, the user did nothing for a week: it must still be offered. (Task 4)

## First step: a list with a deleted video

- [ ] Find a public list that contains a deleted and a private video (old lists have them) and run:

`yt-dlp --flat-playlist --dump-json --ignore-errors --no-download -- <list>`

Write down for both: `title`, `availability`, `duration`, `channel`. Expected (from memory): title `[Deleted video]` or `[Private video]`, no channel. Put the two real lines, with the ids changed, into the tests below. **If such entries are left out of the output**, "gone" comes only from Task 4's question about a missing entry; the rest stays as it is.

---

### Task 1: Reading a list is its own method

**Files:** Modify `Services/Download/DownloadService.cs` (`DownloadPlaylistCoreAsync`), `tests/FakeYtDlp/Program.cs`; Test `tests/NullWave.Tests/DownloadServiceTests.cs`

**Interfaces, produced:**

```csharp
/// <param name="Named">False when the site listed only a link.</param>
/// <param name="Gone">YouTube lists it, but it is private or deleted.</param>
public sealed record PlaylistEntry(string Title, string Artist, string Url, TrackSource Source, string? Thumbnail, bool Named, bool Gone = false);
/// <param name="Error">Why the list could not be read; null when it was.</param>
public sealed record PlaylistReading(IReadOnlyList<PlaylistEntry> Entries, string? Error, bool Canceled = false);

internal Task<PlaylistReading> ReadPlaylistAsync(string playlistUrl, int mixLimit, CancellationToken ct);
private Task<string?> DownloadEntriesAsync(PlaylistImport import, IReadOnlyList<PlaylistEntry> entries, …the callbacks of today…);
```

- [ ] **Step 1: Fake downloader.** New modes: `playlist_gone` (line 1 a normal entry `aaaaaaaaaaa`, line 2 the real "deleted" line with id `bbbbbbbbbbb`) and `playlist_missing` (stderr `ERROR: [youtube:tab] PLx: YouTube said: The playlist does not exist.`, exit code 1).

- [ ] **Step 2: Failing tests**

```csharp
[Fact] public async Task A_list_is_read_with_its_gone_videos()
{
    var read = await Read("playlist_gone");                    // sets FAKE_YTDLP_MODE, calls ReadPlaylistAsync
    Assert.Null(read.Error);
    Assert.Equal([false, true], read.Entries.Select(e => e.Gone));
    Assert.EndsWith("aaaaaaaaaaa", read.Entries[0].Url);
}

[Fact] public async Task A_missing_list_is_an_error_and_not_an_empty_list()
{
    var read = await Read("playlist_missing");
    Assert.Contains("does not exist", read.Error);
    Assert.Empty(read.Entries);
}
```

Run: `dotnet test tests/NullWave.Tests --filter "FullyQualifiedName~DownloadServiceTests"`. Expected: build error, `ReadPlaylistAsync` not found.

- [ ] **Step 3: Move the code.** From `metaArgs` to the end of the `foreach (var line in lines)` goes into `ReadPlaylistAsync`, unchanged, with the retry without browser cookies. `DownloadPlaylistCoreAsync` keeps the Mix toast, the failure toast and the events; it calls the reader, then `DownloadEntriesAsync` with **all** entries, so an import behaves as before.

- [ ] **Step 4:** Same command, plus `DownloadQueueTests` and `AuditFixTests`. Expected: all pass, none changed.

---

### Task 2: The comparison

**Files:** Create `Services/Download/PlaylistDiff.cs`; Test `tests/NullWave.Tests/PlaylistDiffTests.cs`

**Interfaces, produced:**

```csharp
public enum FollowedState { There, NotInList, Gone }
public sealed record FollowedEntry(string Url, string Title, string Channel, FollowedState State);
/// <param name="Missing">Was there, is not listed now: ask YouTube about each one before saying anything.</param>
public sealed record PlaylistChanges(IReadOnlyList<PlaylistEntry> New, IReadOnlyList<string> Gone, IReadOnlyList<string> Missing, IReadOnlyList<string> Back, bool Rejected);
public static class PlaylistDiff { public static PlaylistChanges Compare(IReadOnlyList<FollowedEntry> before, IReadOnlyList<PlaylistEntry> now, int failedDays); }
```

- [ ] **Step 1: Failing tests** (`Saved(n)` makes n entries "there", `Now(n)` the first n as read)

```csharp
[Fact] public void New_gone_missing_and_back_are_told_apart()
{
    FollowedEntry[] before = [new("u/a", "A", "c", FollowedState.There), new("u/b", "B", "c", FollowedState.There),
                              new("u/c", "C", "c", FollowedState.There), new("u/d", "D", "c", FollowedState.NotInList)];
    PlaylistEntry[] now = [E("u/a"), E("u/b", gone: true), E("u/d"), E("u/new")];
    var c = PlaylistDiff.Compare(before, now, 0);
    Assert.False(c.Rejected);
    Assert.Equal(["u/new"], c.New.Select(e => e.Url));
    Assert.Equal(["u/b"], c.Gone);
    Assert.Equal(["u/c"], c.Missing);
    Assert.Equal(["u/d"], c.Back);
}

[Theory]
[InlineData(100, 0, 0, true)]     // empty
[InlineData(100, 49, 0, true)]    // more than half lost
[InlineData(100, 50, 0, false)]
[InlineData(100, 49, 3, false)]   // the same for 3 days: believed
[InlineData(100, 0, 30, true)]    // empty is never believed
[InlineData(0, 0, 0, false)]      // it was empty before
public void A_reading_that_lost_too_much_changes_nothing(int before, int now, int failedDays, bool rejected) =>
    Assert.Equal(rejected, PlaylistDiff.Compare(Saved(before), Now(now), failedDays).Rejected);

[Fact] public void Links_that_differ_only_in_case_are_two_songs() =>
    Assert.Single(PlaylistDiff.Compare([new("u/aB", "A", "c", FollowedState.There)], [E("u/aB"), E("u/Ab")], 0).New);
```

- [ ] **Step 2:** Run with `--filter "FullyQualifiedName~PlaylistDiffTests"`. Expected: build error.
- [ ] **Step 3: Implement.** Only entries in state `There` count for "more than half". A new entry that is already gone is not reported as new. A link twice in the list counts once.
- [ ] **Step 4:** Expected: all pass.

---

### Task 3: Saving a followed list

**Files:** Create `Models/Records/FollowedListRecord.cs` (both records), `Services/Database/DatabaseService.Follow.cs`, `Services/Download/FollowService.cs`; Modify `DatabaseService.cs` (`Open`), `Services/Library/LibraryService.cs`; Test `tests/NullWave.Tests/FollowServiceTests.cs` (`[Collection("Database")]`)

**Interfaces, produced:**

- Table `FollowedLists`: `string Id` (key), `Url`, `ListId` (unique), `PlaylistId`, `bool AutoAdd`, `long LastCheckedUtcMs`, `int LastGoodCount`, `int FailedDays`
- Table `FollowedItems`: `string Key` (`FollowId + "|" + Url`, key), `FollowId` (indexed), `Url`, `Title`, `Channel`, `long FirstSeenUtcMs`, `long LastSeenUtcMs`, `int State`, `bool Pending` (found, not yet added or dismissed)
- `DatabaseService`: `List<FollowedListRecord> GetFollowedLists()`, `List<FollowedItemRecord> GetFollowedItems(string followId)`, `void SaveFollow(FollowedListRecord list, IEnumerable<FollowedItemRecord> items)` (one transaction), `void DeleteFollow(string followId)`
- `LibraryService`: `Track? FindByUrl(string url)` (through `_identityIndex`, key `url:`)
- `FollowService(DownloadService, LibraryService, PlaylistService, DatabaseService, PreferencesService, TimeProvider)`: `Task<string?> FollowAsync(string url, Guid? playlistId, CancellationToken ct)` (null = followed, otherwise the reason as text), `void Unfollow(Guid playlistId)`, `FollowedListRecord? For(Guid playlistId)`

- [ ] **Step 1: Failing tests** (fake downloader, mode `playlist`)

| Test | Checks |
|---|---|
| `Following_fills_the_playlist_with_songs_the_library_already_had` | the song is in the library by link; after `FollowAsync` the new playlist contains it, nothing was downloaded, its item is `Pending == false` |
| `Songs_not_in_the_library_are_pending` | empty library: 1 item, `Pending == true` |
| `A_mix_and_a_wrong_link_are_refused` | `list=RDabc` and a plain video link return a reason, no row is written |
| `The_same_list_is_followed_once` | second call with another `playlistId` returns a reason |
| `A_list_whose_playlist_is_gone_is_forgotten_at_the_next_start` | delete the playlist, call `Start()`: no rows left |
| `Two_lists_with_the_same_name_stay_two_playlists` | `PlaylistService.FreeName` was used: after `Deduplicate()` both exist |

- [ ] **Step 2:** Run with `--filter "FullyQualifiedName~FollowServiceTests"`. Expected: build error.
- [ ] **Step 3: Implement.** The playlist gets the songs in the order of the list. Name: the list's title (`playlist_title` of the first line), else "YouTube playlist". `Start()` deletes rows whose playlist no longer exists; during a session they stay, so undo of a deleted playlist works.
- [ ] **Step 4:** Expected: 6 passed.

---

### Task 4: The daily check

**Files:** Modify `Services/Download/FollowService.cs`, `ViewModels/Shell/MainViewModel.Integration.cs` (`StartPluginDependentWork`); Test `FollowServiceTests.cs`

**Interfaces, produced:** `Task CheckDueAsync(CancellationToken ct)`, `Task AddPendingAsync(Guid playlistId, CancellationToken ct)`, `void DismissPending(Guid playlistId)`, `event Action<Guid>? Changed`, `internal Func<string, CancellationToken, Task<bool?>> IsAvailable` (true, false, or null = could not ask; default: yt-dlp `--no-download --print id`, `DownloadFailureKind.Unavailable` = false)

- [ ] **Step 1: Failing tests** (`FakeTimeProvider`)

| Test | Checks |
|---|---|
| `Checked_at_most_once_in_24_hours` | second call after 23 h reads nothing, after 24 h it does |
| `A_found_song_stays_pending_until_it_is_added_or_dismissed` | still pending after 7 more checks |
| `A_song_removed_from_the_library_is_not_offered_again` | also with `AutoAdd` |
| `A_missing_song_is_asked_about_once` | `IsAvailable` false: `Gone`; true: `NotInList`; null: stays `There`, asked again next day |
| `A_failed_check_changes_nothing_and_counts_the_day` | items unchanged, `FailedDays` 1; a good check sets it to 0 |
| `Hidden_means_no_request` | `DevMode.ShowFutureFeatures` false: the fake downloader's args file is never written |

- [ ] **Step 2: Implement.** One list after the other. At most 20 questions with `IsAvailable` per check. `AddPendingAsync` calls `EnsureConsentAsync`, then `DownloadEntriesAsync` with only the pending entries; `onTrackReady` adds the song to the playlist and clears `Pending`. With `AutoAdd` the check calls it itself. After 7 failed days one message, not one per day.
- [ ] **Step 3:** Expected: all `FollowServiceTests` pass.

---

### Task 5: What the user sees

**Files:** Modify `ViewModels/Playlists/PlaylistViewModel.cs`, the playlist page view, `MainViewModel.Integration.cs` (`ImportPlaylistAsync`), `Locales.cs`, `Locales.ru.cs`

- [ ] **Step 1: Texts**

| Key | English | Russian |
|---|---|---|
| `Follow_Menu` | Follow a YouTube playlist… | Следить за плейлистом YouTube… |
| `Follow_AfterImport` | Follow this playlist | Следить за этим плейлистом |
| `Follow_Stop` | Stop following | Больше не следить |
| `Follow_New` | New songs: {0} | Новые песни: {0} |
| `Follow_Add` | Add | Добавить |
| `Follow_Dismiss` | Not now | Не сейчас |
| `Follow_Auto` | Add new songs by itself | Добавлять новые песни автоматически |
| `Follow_Gone` | Gone from YouTube, you still have it | Удалено с YouTube, у вас осталось |
| `Follow_Failed` | Could not check today | Сегодня проверить не удалось |
| `Follow_NotMix` | YouTube makes a Mix anew each time, so it cannot be followed. | YouTube каждый раз составляет микс заново, поэтому следить за ним нельзя. |
| `Follow_Already` | You already follow this playlist. | Вы уже следите за этим плейлистом. |

- [ ] **Step 2: The page.** Under the playlist's header one line, only for a followed list: "New songs: 3", Add, Not now, and the tick in its menu. A gone song gets a small icon with the text as tooltip and for screen readers. "Follow this playlist" is the action button of the toast after an import.
- [ ] **Step 3:** `--filter "FullyQualifiedName~Localization"` passes. Try it with a real public list of about 10 songs, then remove one song from NullWave and set `LastCheckedUtcMs` back to force a check.

---

### Task 6: Documents and the full check

- [ ] `PRIVACY.md`, at YouTube: "A playlist you follow is read from youtube.com about once a day while NullWave runs. Only the playlist's address is sent." `NetworkHosts` has only `img.youtube.com`; add `youtube.com` with this purpose, or the app reads an address its own list does not name.
- [ ] `GUIDE.md`: a short part "Follow a playlist". `NEXT-FEATURES.md`: state of part 2.
- [ ] [The checks at the end of every feature](README.md#checks-at-the-end-of-every-feature). Proposed commit: `feat: follow a YouTube playlist, with new and vanished songs`

## Not in this plan

SoundCloud sets, private lists, channels, "Find another version" for a gone song without a file (the online search can be opened by hand), changing the list on YouTube.
