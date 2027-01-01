# Bug Fixes in 0.7.1: Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: superpowers:executing-plans, task by task, in this session (the owner wants no extra agents). Steps use checkbox (`- [ ]`) syntax for tracking.

**State, 01-Jan-2027: all work on the code is done.** What was taken over at the end:
- **Task 6 (queue):** from `7d61400`, without transitions, notifications and lyrics. 13 of its tests failed on the old code, all pass now.
- **Task 7 (seven small bugs): left to 0.7.2** (owner, 01-Jan-2027: 0.7.1 only gets big fixes and optimizations).
- **Task 8 (freeze during downloads):** solved on `dev/v0.7.3` (`0ca625a`) and copied from there.
- **Also:** two security gaps, faster adding, and songs removed or merged together (`7f7cd20` of 0.7.3), and removing and undoing thousands of songs at once (`48b1565` of 0.7.2).
- **Checked on Windows:** Debug and Release without warnings, 2,780 tests, 0 failed. Merged into `dev/v0.7.3` in memory, with the newer branch winning every conflict, the code is exactly that of 0.7.3.
- **For the merge:** conflicts are expected in `LibraryService.cs`, `PlaylistService.cs`, `PlayerViewModel.Playback.cs`, `MainViewModel.Integration.cs` and `PlayerShuffleTests.cs`. The newer branch wins.

**To try by hand before the release** (owner, about 20 minutes):
1. Paste a Spotify song link into "Add track": the song is found.
2. Add a YouTube playlist with 5 or more songs and click around while it downloads: the window answers.
3. Play a playlist, move a song up in the queue, take one out, press Next to the end: every song plays once.
4. Right-click a song > "Edit cover...": cut, save, and go back to the original.
5. Add a mix over 20 minutes with chapters: NullWave asks whether to split it.
6. Right-click a song > "Convert..." to MP3.
7. Select many songs, remove them, press Undo: they are back, also in their playlists.
8. Update an installed 0.7.0 to 0.7.1: songs and settings stay.

**Goal:** The bugs of the released 0.7.0 are fixed on `dev/v0.7.1`, and `dev/v0.7.2` can take that work in later without a conflict or a lost line.

**Architecture:** `dev/v0.7.2` (`dd386c4`) is `dev/v0.7.1` (`a7490c7`) plus 18 commits and already has these fixes. So a fix is never written anew: its lines are copied exactly as they are in 0.7.2, with their tests. After each task a trial merge in memory proves that the result is 0.7.2, line for line.

**Tech Stack:** .NET 10, Avalonia 12, sqlite-net, xUnit, yt-dlp, FFmpeg. No new package.

**Spec:** the owner's request of 01-Jan-2027; `docs/PLAN-0.7.2.md` and the "Fixed" list of `CHANGELOG.md` on `origin/dev/v0.7.2`; `docs/FEDORA-BUGS.md`, "Left open". The owner's decisions of that day: the fixes go here, not into a branch of their own; pairing stays hidden; no extra agents.

## What was found out (01-Jan-2027)

| Point | Result |
|---|---|
| "Listen" in the online search; length of a missing song | Fixed on `dev/v0.7.1` already |
| Linux proxy bug | Not in 0.7.1: plugins there get a short list of variables, without the proxy ones |
| Trial of Tasks 1 to 4 in a throwaway copy | Merge with 0.7.2: no conflict, and the result is **identical** to 0.7.2. 230 tests of the five test classes ran without a failure; with the old code the new tests fail |
| A merge without a conflict is not proof | In a first try Git reported no conflict but doubled 7 lines. Only the comparison with 0.7.2 showed it |
| Whole fix commits of 0.7.2 | Cannot be taken over: they are mixed with features. The queue commit collides in 3 shared files |

## Global Constraints

- No commit, push, tag or PR without the owner's yes. Compact commits, at most 10-12 a day, no AI trailer, no model names.
- Only `dev/v0.7.1` changes. `dev/v0.7.2`, `dev/v0.7.0` and `main` are only read. No force-push is needed for this plan.
- Code lines are copied from `origin/dev/v0.7.2`, not rewritten, also when they could be nicer. See what differs with `git diff -U0 origin/dev/v0.7.1 origin/dev/v0.7.2 -- <file>`. Do not use `git apply --unidiff-zero` with a part of it: it put lines in the wrong place.
- No new feature, setting, table or column (schema 13 stays).
- UTC only in code. Texts in English and Russian together. Docs dates DD-Mon-YYYY. No boxes ticked in `TESTING.md` or `HOME-TESTS.md`.
- Never open keys, `.env`, `nullwave-store.key` or the real data folder. The app runs only with a scratch `NULLWAVE_HOME`. Never stop a NullWave that was not started here.

**The merge check** (end of every task; changes nothing but adds loose objects):

```bash
git add -A; C=$(git commit-tree $(git write-tree) -p origin/dev/v0.7.1 -m trial)
W=$(git merge-tree --write-tree origin/dev/v0.7.2 $C | head -1)
git diff --stat origin/dev/v0.7.2 $W -- . ':!docs' ':!*.md'
```

Expected: the last command prints nothing, and no "CONFLICT" in code or tests. The docs do conflict (CLAUDE, ROADMAP, HANDOFF, PROJECT, PAIRING, FEDORA-BUGS): each branch describes its own state, so they are merged by hand when 0.7.2 moves.

## Review Focus

1. A song was brought back from `_orphans` by 0.7.0 before the update: the next Rebuild moves it to safety. → Task 2, `Rebuild_moves_a_library_song_out_of_the_set_aside_folder`
2. A playlist is saved while the library was read only in part: the unread songs stay. → Task 3, `Saving_a_playlist_keeps_the_songs_that_were_not_read`
3. Another program (a backup, a virus scanner) holds the database while songs are saved: the saves are written later, not lost. → Task 5, `Saves_made_while_another_program_holds_the_database_are_written_later`
4. A Spotify album link: a message that explains it. → Task 1, `An_album_link_is_named_as_such`
5. Repeat all after songs were taken out of the queue: they come back in the next round. → Task 6, `Repeat_all_brings_back_a_song_taken_out_of_the_queue_in_the_next_round`

---

# Part 1: the big ones

### Task 0: A place to work

- [x] `git worktree add ../NullWave-0.7.1 dev/v0.7.1`. The checkout of 0.7.2 stays as it is.
- [x] Whole suite in four parallel parts, each with its own `TEMP`. With Tasks 1 to 4 in (01-Jan-2027, Windows): 2741 passed, 0 failed; Debug and Release build without warnings.

Tasks 1 to 4 were done together: the tests failed with the old code (those of Task 1 did not compile), then the code of 0.7.2 was copied. "The patch" below means that copy.

### Task 1: Spotify links find their song again

**Files:** `Helpers/AppVersionInfo.cs` (`public static string UserAgent`), `Services/Integration/SpotifyBridgeService.cs`, `ViewModels/Tools/TrackInputViewModel.cs`, both `Locales`; Test `SpotifyPageParserTests.cs`

- [x] Tests `Spotify_is_asked_under_NullWaves_own_name`, `An_album_link_is_named_as_such`. Expected: do not compile (`Http`, `ReadPage`, `IsList` missing).
- [x] Code from the patch. `--filter "FullyQualifiedName~SpotifyPageParser"`: all pass. Merge check.
- [ ] Live, scratch folder: one public song link finds its YouTube match; one public album link shows "NullWave can only look up single Spotify songs."

### Task 2: Rebuild no longer puts songs at risk

**Files:** `Services/Library/LibraryService.Rebuild.cs` (`IsSetAside`, `LeaveSetAsideFolders` and their calls); Test `SourcePassportTests.cs`

- [x] Tests `Rebuild_does_not_bring_back_what_was_set_aside`, `Rebuild_moves_a_library_song_out_of_the_set_aside_folder`. Expected: both fail.
- [x] Code from the patch. `--filter "FullyQualifiedName~SourcePassport"`: all pass. Merge check.

### Task 3: A damaged library loses nothing more

**Files:** `Services/Library/LibraryService.Maintenance.cs`, `Services/Library/PlaylistService.cs`, `Services/Database/DatabaseService.Playlists.cs`; Test `OrphanSweepTests.cs`, `DatabaseSafetyTests.cs`

- [x] Tests `A_library_that_was_read_only_in_part_moves_and_relinks_nothing`, `Playlists_with_the_same_name_are_not_merged_when_the_songs_could_not_be_read`, `Saving_a_playlist_keeps_the_songs_that_were_not_read`, `Saving_a_playlist_keeps_rows_the_load_did_not_reach`. Expected: all fail.
- [x] Code from the patch. `--filter "FullyQualifiedName~OrphanSweep|FullyQualifiedName~DatabaseSafety|FullyQualifiedName~Playlist"`: all pass. Merge check.

### Task 4: "feat." keeps its dot

**Files:** `Helpers/Text/TrackNormalizer.cs`; Test `TrackNormalizerTests.cs`

- [x] Test `The_dot_of_feat_is_not_part_of_the_guest`. Expected: the cases with a dot fail.
- [x] Code from the patch. `--filter "FullyQualifiedName~TrackNormalizer"`: all pass. Merge check.

### Task 5: Saves wait when the database is busy or the disk is full

**Cause:** in 0.7.1 a queued save that finds the database locked is written to the log and then lost.

**Files:** `Services/Database/DatabaseService.cs` (the write queue: `WriteBatchNow`, `Requeue`, `WriteQueued`, `FlushWrites`, `RunInTransaction`, the last try in `Dispose`; **not** the 13 new tables, the first hunk); Test `BulkActionTests.cs`, which 0.7.1 does not have yet

- [x] New file `BulkActionTests.cs`: from 0.7.2's take the head, the helpers `Song`, constructor and `Dispose`, and `Many_queued_saves_all_arrive_and_a_deleted_song_stays_deleted` (may pass at once). The other three older tests there need code of 0.7.2 and stay out.
- [x] Tests `One_song_that_breaks_the_transaction_does_not_lose_the_other_queued_saves`, `Saves_made_while_another_program_holds_the_database_are_written_later`, `Waiting_for_the_queued_saves_gives_up_when_the_database_stays_locked`. With the old code the second one failed (the save was lost), the first passed at once and stays as a guard, the third did not compile.
- [x] Copy the hunks. In 0.7.1 the only caller of `FlushWrites` is `DatabaseService.Backup.cs:374`; it ignores the result in 0.7.2 too, so nothing changes there.
- [x] `--filter "FullyQualifiedName~Database|FullyQualifiedName~BulkAction"`, three times: all pass. Merge check; a conflict is allowed only in `BulkActionTests.cs` (both branches add it), where 0.7.2's version wins.

---

# Part 2: annoying, but nothing is lost

### Task 6: The queue plays every song once

**Files:** `Services/Audio/PlaybackNavigator.cs`, `Services/Library/LibraryService.cs`, `ViewModels/Playback/PlayerViewModel.cs`, `.Commands.cs`, `.Playback.cs`, `ViewModels/Playback/QueueViewModel.cs`, `ViewModels/Playlists/PlaylistViewModel.cs`, `ViewModels/Shell/MainViewModel.Integration.cs`; Test `PlayerShuffleTests.cs`, `PlaylistSelectionTests.cs`

- [ ] The queue tests of `7d61400`, from `The_last_song_of_a_playlist_plays_at_most_once` to `After_the_playing_playlist_was_emptied_Next_stays`, and `Deleting_the_open_playlist_says_so_and_Refresh_after_a_deletion_elsewhere_too`. Expected: most fail; list any that pass.
- [ ] Copy the queue hunks. Leave out transitions, song history, the notification sink and lyrics. Where one hunk mixes both, copy only the queue lines, in the order they have in 0.7.2.
- [ ] `--filter "FullyQualifiedName~PlayerShuffle|FullyQualifiedName~Queue|FullyQualifiedName~Playback|FullyQualifiedName~PlaylistSelection"`, three times: all pass.
- [ ] Merge check. A conflict is allowed only in the files of this task. Then write file and lines into `docs/PLAN-0.7.1-FIXES.md` with the rule "0.7.2's version wins".

### Task 7: Small known bugs

Each line: test first, then the hunk from 0.7.2, then the merge check.

| Bug | Test | Code |
|---|---|---|
| Dark theme: texts in the "Add track" panel are black | `Accent_and_red_button_text_rules_stop_at_the_button` | `Themes/ControlStyles.axaml` |
| A cover changed while its song plays stays the old one in the player | `A_cover_changed_while_the_song_plays_is_shown` | `PlayerViewModel.cs` |
| "Reset all preferences" forgets paired devices and shows the set-up again | `Reset_all_preferences_keeps_what_is_not_a_setting` | `PreferencesService.cs` |
| Joining 32-bit FLAC files gives 24 bits | `Cut_and_joined_32_bit_flac_files_stay_32_bit` | `TrackEditor.cs`, `TrackEditService.cs` |
| A picture over 100 MB is not restored from a backup | `A_picture_over_100_MB_comes_back_with_its_backup` | `SettingsSnapshot.cs` |
| Backups made before an update are never removed (the newest 5 stay) | `Only_the_newest_upgrade_backups_are_kept_and_other_copies_are_left_alone`, `An_old_upgrade_copy_that_cannot_be_deleted_does_not_make_new_ones_at_every_start` | `DatabaseService.Backup.cs`, `RecycleBin.cs` |
| SoundCloud short links and "albums" pages add one song | `A_SoundCloud_short_link_is_followed_to_see_what_it_is`, `The_albums_of_a_SoundCloud_page_are_read_as_their_songs` | `UrlGuard.cs`, `DownloadService.cs`, `TrackInputViewModel.cs`, the line for `on.soundcloud.com` in `PRIVACY.md` |

- [ ] The seven lines, in this order. A fix that needs code of a 0.7.2 feature is left out and noted, not rebuilt.

### Task 8: The window stops answering during several downloads

- [ ] Release build, scratch folder, 5 public songs at once, three runs. Note every `[UiHangDetector]` line.
- [ ] No stall over 500 ms: write that into `FEDORA-BUGS.md` and stop.
- [ ] Else find the cause (superpowers:systematic-debugging), failing test, fix. After three failed tries: write down what was found and leave it out. This is the only code 0.7.2 does not have; the merge check then shows exactly this fix.

---

### Task 9: Check, document, hand over

- [ ] Debug and Release build: 0 warnings. Whole suite in four parallel parts: 2745 plus the new tests, 0 failed.
- [ ] Read the whole difference to `origin/dev/v0.7.1` once more: no code of a 0.7.2 feature, no unused text.
- [ ] Docs on `dev/v0.7.1`: `CHANGELOG.md` ("Fixed" of 0.7.1); `HANDOFF.md` (0.7.0 is released, what is next); `FEDORA-BUGS.md`; `ROADMAP.md`. Brought up to date on 01-Jan-2027; here only what Tasks 5 to 8 change.
- [ ] A list of at most 8 checks by hand for the owner.
- [ ] Clean up, when everything is finished (owner, 01-Jan-2027; look at each before deleting, ask before deleting on GitHub). On the PC: branch and folder `dev/v0.7.0.1` (never pushed, notes taken over), `move/*`, `move2/*`, their folders. On GitHub: merged branches such as `site/google-verification`. Keep `dev/v0.7.0`.
- [ ] Ask for the yes to commit and push. Proposed commits: 1. Spotify, SoundCloud and "feat."; 2. data safety; 3. queue and player; 4. small fixes; 5. docs.

## How 0.7.2 gets it (later, with the owner's yes)

1. After 0.7.1 is released, both branches have to sit on the new `main`. The expected result is known beforehand: the merge check's tree, plus the release files.
2. Move the 18 commits of 0.7.2 once. Where Git asks, 0.7.2's version wins.
3. Compare with the expected result: the difference must be empty. Then the whole suite.
4. In 0.7.2's `CHANGELOG.md`, take the fixes out that 0.7.1 already has.

## Before 0.7.1 can be released (not part of this plan)

| What | Who |
|---|---|
| Try the new things of 0.7.1 by hand: cover editor, splitting long mixes, cutting non-music parts, converting, dragging, sidebar order, settings, plugins page. None was tried by the owner yet | owner |
| Not needed for the release: the signed plugin list. The 19 packages in `artifacts/store/` were not found on the PC on 01-Jan-2027; if so, pack and sign them again, **without Deezer** (its terms). Until then the plugins ship inside the app, as before | Claude packs, owner signs |
| 0.7.1 onto `main`: release steps in `HANDOFF.md` | Claude, after a yes |
