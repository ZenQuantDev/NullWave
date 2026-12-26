# Guide 04: Phone folder that updates itself

> **For agentic workers:** REQUIRED SUB-SKILL: superpowers:subagent-driven-development or superpowers:executing-plans, task by task. Read [the shared rules](README.md) first; they are part of every task.

**Corrections of 26-Dec-2026** (they win over the text below; why: [PLAN-0.7.2.md](../PLAN-0.7.2.md)):

- Ask not only above 10 songs, but also when **all** copies or **more than half** of them would go. Tests: 8 of 8, 5 of 8, 4 of 8 (not asked).
- The song is in the library, but its file cannot be reached (network drive off): leave the copy as it is, and do not count it as failed.

**Tried with the owner's phone on 26-Dec-2026:** songs arrive and play, renames and removals follow. The first copy was slow (about 1.4 MB/s) and Samsung Music refused the `.m3u8` playlist. What comes next: [PLAN-0.7.2.md](../PLAN-0.7.2.md), "Phone: what comes next".

**Built on 26-Dec-2026, hidden. What differs from the text below:**

- Built without the first step (a day with the real phone). A first try followed (above); **playlists on the phone are still open.**
- Songs of an older export are never touched; the window says to use a new folder.
- A chosen playlist or artist that is gone: NullWave asks, nothing is removed by itself. A playlist deleted in NullWave also leaves the folder, unless you changed its file.
- The folder of "keep up to date" is its own setting. Taking the tick away counts at once; setting it counts only with "Copy songs".
- The album saved in NullWave wins over the one in the file. Changing "album folders" copies everything again.
- A copy that the library itself plays (linked by "Import folder") is never replaced, moved or removed.
- Folders inside the inbox or the download folder are refused.
- Removed copies go to the recycle bin; on a drive without one they are deleted.

**Goal:** After one "Send to phone", the folder follows the library by itself; Syncthing carries it to the phone.

**Architecture:** `PhoneFolderPlan` (pure) compares what should be in the folder with what is there. `ExportService` carries the plan out with the code it has. `PhoneFolderSync` starts it after a quiet time.

**Tech Stack:** what `ExportService.Phone.cs` uses (TagLib, `M3uWriter`). No new package, no network.

**Spec:** [NEXT-FEATURES.md, part 4](../NEXT-FEATURES.md#4-phone-folder-that-updates-itself). **Default until the owner answers:** a removed song also leaves the folder, but more than 10 at once are asked about.

## Constraints of this feature

- NullWave deletes only a file that it wrote itself and that nobody changed since.
- The folder cannot be reached, or the library is empty: do nothing at all.
- The library's own files are never changed.
- `.nullwave-export.json` keeps its form (id to path), so older versions still read it. The new facts go into a **second** file, `.nullwave-export-state.json`. A folder without it is an old export: its songs count as unknown and are never deleted, only checked for changes after the first run.

## Review Focus

1. The stick is pulled out in the middle of a run: no half file with a real name, and no song marked as removed. (Task 2)
2. The library is opened empty or from another data folder: the phone must not be emptied. (Task 1)
3. The user edited or replaced a file in the folder: it is neither overwritten nor deleted. (Task 1)
4. Two songs swap titles, or a title is only changed in case (`stan` to `Stan`) on Windows. (Task 2)
5. A song is tagged in the library while a background run writes ID3v2.3: the library's file must not become v2.3. (Task 3)

## First step: a day with the real phone

- [ ] By hand, no code: export 20 songs and one playlist. Install Syncthing on the PC and Syncthing-Fork on the phone (tell the owner about the change of its maintainer first, see the design). PC folder type **Send Only**. Then:

| Try | Write down |
|---|---|
| Change a title and export again | Does Samsung Music show the new title, without a restart? |
| Add a song to the `.m3u` | Does the imported playlist follow, or must it be imported again? |
| Delete a song in the folder | Does it leave the phone and the player's list? |
| Phone off for an hour, then on | Does it catch up by itself? |

If playlists do not follow, the dialog and the guide must say so. If Syncthing does not run reliably on the phone, stop and tell the owner: then waiting for 0.8.0 is better.

---

### Task 1: The plan

**Files:** Create `Services/Library/PhoneFolderPlan.cs`; Test `tests/NullWave.Tests/PhoneFolderPlanTests.cs`

**Interfaces, produced:**

```csharp
/// <summary>What was true when the copy was made.</summary>
public sealed record PhoneCopy(long SourceBytes, long SourceWriteUtcMs, string Tags, long CopyBytes, long CopyWriteUtcMs);
public sealed record PhoneFolderPlan(IReadOnlyList<Track> Copy, IReadOnlyList<Track> Refresh, IReadOnlyList<string> Remove, bool AskBeforeRemoving)
{
    public const int AskAbove = 10;
    /// <param name="paths">.nullwave-export.json: song id to path.</param>
    /// <param name="probe">Size and time of a file, null when it is not there.</param>
    public static PhoneFolderPlan Make(IReadOnlyList<Track> wanted, IReadOnlyDictionary<string, string> paths,
        IReadOnlyDictionary<string, PhoneCopy> copies, Func<string, (long Bytes, long WriteUtcMs)?> probe);
    /// <summary>Title, artist, main artist and album in one text; a change means the copy needs new tags.</summary>
    public static string TagText(Track t);
}
```

- [ ] **Step 1: Failing tests** (`probe` reads from a dictionary in the test)

| Test | Checks |
|---|---|
| `A_new_song_is_copied_and_an_unchanged_one_is_left` | `Copy` has only the new one, the rest is empty |
| `A_changed_title_or_source_file_refreshes_the_copy` | once by `TagText`, once by size, once by time |
| `A_copy_the_user_changed_is_neither_refreshed_nor_removed` | size of the copy differs from `CopyBytes` |
| `A_copy_that_disappeared_is_made_again` | `probe` null for the copy |
| `A_song_no_longer_wanted_is_removed` | 10 songs: `AskBeforeRemoving` false; 11 songs: true |
| `An_empty_library_removes_nothing` | `wanted` empty: all lists empty |
| `A_copy_without_saved_facts_is_never_removed` | old export folder |

- [ ] **Step 2:** `--filter "FullyQualifiedName~PhoneFolderPlanTests"`. Expected: build error.
- [ ] **Step 3: Implement.** No disk access here except through `probe`. Allow 2 s difference in times: FAT and exFAT round them. Paths starting with `playlist:` are not songs.
- [ ] **Step 4:** Expected: 7 passed.

---

### Task 2: Carrying it out

**Files:** Modify `Services/Library/ExportService.Phone.cs`; Test `tests/NullWave.Tests/PhoneExportTests.cs`

**Interfaces, produced:** `Task<PhoneSyncResult> SyncPhoneFolderAsync(IReadOnlyList<Track> wanted, IReadOnlyList<(string Name, IReadOnlyList<Track> Tracks)> playlists, string dir, bool albumFolders, bool mayRemoveMany, CancellationToken ct)`; `record PhoneSyncResult(int Copied, int Refreshed, int Removed, int Failed, int WaitingToRemove, bool FolderMissing)`

- [ ] **Step 1: Failing tests**

```csharp
[Fact] public async Task A_new_title_reaches_the_copy_and_a_removed_song_leaves()
{
    var (a, b) = (Song("A", "One"), Song("A", "Two"));
    await Sync([a, b]);
    a.Title = "One (new)";
    var r = await Sync([a]);
    Assert.Equal((0, 1, 1), (r.Copied, r.Refreshed, r.Removed));
    Assert.Equal(["A/One (new).m4a"], Files());
}

[Fact] public async Task Eleven_removed_songs_wait_for_a_yes()
{
    var songs = Enumerable.Range(0, 12).Select(i => Song("A", $"S{i:00}")).ToArray();
    await Sync(songs);
    Assert.Equal(11, (await Sync([songs[0]])).WaitingToRemove);
    Assert.Equal(12, Files().Length);
    Assert.Equal(11, (await Sync([songs[0]], mayRemoveMany: true)).Removed);
}

[Fact] public async Task A_folder_that_is_gone_is_not_made_again()
{
    await Sync([Song("A", "One")]);
    Directory.Delete(Out, true);
    Assert.True((await Sync([Song("A", "Two")])).FolderMissing);
    Assert.False(Directory.Exists(Out));
}
```

Also: `A_title_changed_only_in_case_keeps_one_file`, and `Two_songs_that_swap_titles_both_survive` (contents compared).

- [ ] **Step 2: Implement.** `FolderMissing` when `.nullwave-export.json` is not there: an empty mount point must not look like an empty folder. Take the copying of one song out of `ExportForPhoneAsync` into a private method both use. A refreshed song is written to its `~{id}` temporary file and moved over the old copy; if the title changed, the name changes too and the old copy goes away only after the new one is complete. Removing uses `RecycleBin`; a drive without one (USB) deletes directly, and that is allowed only for files that match their saved facts. Empty artist folders are removed.
- [ ] **Step 3:** `--filter "FullyQualifiedName~PhoneExport"`. Expected: all pass, the old tests unchanged.

---

### Task 3: ID3v2.3 without the global setting

**Files:** Modify `ExportService.Phone.cs` (`TagForPhone`, `Id3v23Scope`); Test `PhoneExportTests.cs`

Today `Id3v23Scope` changes a setting for the whole program during the whole export. In the background that would also hit songs tagged at the same moment.

- [ ] **Step 1: Failing test** `Copies_are_v23_and_the_programs_setting_stays`: make a small MP3 with FFmpeg as other tests do; during the export `TagLib.Id3v2.Tag.ForceDefaultVersion` is false (read it from the `progress` callback), and the fourth byte of the copy (`ID3` then version) is 3.
- [ ] **Step 2: Implement:** set the version on the file's own tag: `((TagLib.Id3v2.Tag)file.GetTag(TagLib.TagTypes.Id3v2)).Version = 3`, and delete `Id3v23Scope`. **(memory: that TagLib honours it; the test decides.)** If it does not, keep the scope but hold it only around `file.Save()`, with a `shortcut:` comment.
- [ ] **Step 3:** Expected: pass.

---

### Task 4: By itself

**Files:** Create `Services/Library/PhoneFolderSync.cs`; Modify `Models/Settings/Preferences.cs`, `ViewModels/Tools/PhoneExportViewModel.cs` and its dialog, `MainViewModel.Integration.cs`, both `Locales`; Test `tests/NullWave.Tests/PhoneFolderSyncTests.cs`

**Interfaces, produced:**

- `Preferences`: `bool PhoneFolderAuto` (false), `string PhoneFolderMode` (`all`, `artists`, `playlists`), `List<string> PhoneFolderChosen` (artist keys or playlist ids), `bool PhoneFolderAlbums`
- `PhoneFolderSync(LibraryService, PlaylistService, ExportService, PreferencesService, Action<PhoneSyncResult> done, TimeSpan? quiet = null) : IDisposable` with `void Kick()` and `Task RunNowAsync(bool mayRemoveMany)`

- [ ] **Step 1: Failing tests:** many changes within the quiet time give one run; two runs never overlap; switched off or hidden: no run and no timer; a chosen playlist that was deleted ends the run with nothing removed.
- [ ] **Step 2: Implement** with the pattern of `InboxWatcher`; quiet time 2 minutes. `LibraryChanged` also comes with every counted play, so compare a short text (number of songs, ids, `TagText`, paths, playlists) with the last run and stop when it is equal. Not on battery.
- [ ] **Step 3: The dialog** gets the tick "Keep this folder up to date". When songs wait to be removed, a toast with "Show" opens the list; nothing is removed without a press on "Remove".

| Key | English | Russian |
|---|---|---|
| `Phone_Auto` | Keep this folder up to date | Обновлять эту папку автоматически |
| `Phone_Auto_Desc` | New and corrected songs are copied by themselves. Songs you remove from NullWave are removed here too. | Новые и исправленные песни копируются сами. Песни, удалённые из NullWave, удаляются и здесь. |
| `Phone_Waiting` | {0} songs are no longer in your library. Remove them from the phone folder? | Песен, которых больше нет в библиотеке: {0}. Удалить их из папки телефона? |
| `Phone_FolderMissing` | The phone folder cannot be reached. Nothing was changed. | Папка телефона недоступна. Ничего не изменено. |

---

### Task 5: Documents and the full check

- [ ] `GUIDE.md`: "Songs on your phone, always up to date": NullWave's tick, Syncthing on both sides, **Send Only** on the PC (otherwise a song deleted on the phone is deleted here and copied again), what happens with playlists (from the first step), the space it needs.
- [ ] [The checks at the end](README.md#checks-at-the-end-of-every-feature), plus one evening on the owner's phone. Proposed commit: `feat: a phone folder that keeps itself up to date`

## Not in this plan

Writing to a phone on a cable (no normal path in Windows), smaller files for the phone, starting or setting up Syncthing, plays coming back from the phone (0.8.0).
