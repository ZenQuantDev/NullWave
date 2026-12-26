# Guide 13: Your own transition between two songs

> **For agentic workers:** REQUIRED SUB-SKILL: superpowers:subagent-driven-development or superpowers:executing-plans, task by task. Read [the shared rules](README.md) first; they are part of every task.

**Corrections of 26-Dec-2026** (they win over the text below; why: [PLAN-0.7.2.md](../PLAN-0.7.2.md)):

- Step 6 in Task 2 is dropped: the next song is read and drawn in the same call, so it cannot be another one.
- `peek` is asked before `fadeSeconds <= 0` only when the playing song has a pair.
- There are no silent files in the existing tests; make two short ones with FFmpeg, as `EdgeSilenceTests` does.
- One more test: `A_pair_whose_next_song_cannot_be_opened_plays_the_first_to_its_end`.

**Built on 26-Dec-2026, hidden. What differs from the text below:**

- The overlap is also at most half of the shorter song, or the player would refuse the change.
- The mark is a small icon in the "Status" column of the first song, not a sign between two rows.
- The menu entry shows only where it can work: the playlist's own order, no search, two songs with a file.
- The overlap has a slider (arrow keys move it by 0.1 s), the two moments have boxes. A click in a picture sets the moment; nothing is dragged.
- The preview does not level the volume of the two songs, the player does.
- Player tests use empty files, which is enough there; only the preview test makes real ones with FFmpeg.
- **Open for the owner:** Task 4, by ear. When it is shown to everyone, add it to `GUIDE.md`: only on the PC, not on the phone.

**Goal:** The user sets once how song A goes into song B; it sounds like that whenever B follows A.

**Architecture:** A saved pair is only three numbers. `CheckCrossfade` already works with exactly these three (length of the fade, what is skipped at the end of A, where B starts), so a pair replaces the values and the rest of the path stays.

**Tech Stack:** the existing crossfade, `WaveformPicker`, FFmpeg for the preview. No new package, no network.

**Spec:** [NEXT-FEATURES.md, part 13](../NEXT-FEATURES.md#13-your-own-transition-between-two-songs).

## Constraints of this feature

- Overlap 0.4 to 12 s (0.4 is `AudioSettings.GaplessSeconds`; the two players need a little overlap).
- A pair wins over the general crossfade, also when crossfade is off, and over "do not cut into an album".
- Not used when the length of either file changed by more than 1 s since it was saved.
- Repeat-one, "stop at the end", clips, radio and audiobooks: as today, no pair.

## How the numbers fit

| In the pair | In `CheckCrossfade` |
|---|---|
| `FromEndMs`: the moment in A where A is silent | `tail = duration - FromEnd` |
| `FadeMs`: the overlap before that moment | `fadeSeconds` |
| `ToStartMs`: where B starts | `lead` |

**With shuffle it works too, as long as the queue is filled:** `QueueAutoFillSize` is 20 by default, so the next songs are already drawn and `peek` knows B. Only with an empty queue and shuffle on is B unknown before the change; then no pair is used.

## Review Focus

1. A stops one minute before its end: `CheckCrossfade` returns early while `remaining` is large, and "heard seconds" would count the minute that was never played. (Task 2)
2. The user jumps past the point where A should end. (Task 2: change at once, no jump back)
3. The queue changes in the last seconds, so another song follows. (Task 2)
4. Files were cut or converted after saving the pair. (Task 1)
5. Duplicates are merged: the pair moves to the kept song; it must not become a pair of a song with itself. (Task 1)

---

### Task 1: Saving pairs

**Files:** Create `Models/Records/TransitionRecord.cs`, `Services/Database/DatabaseService.Transitions.cs`, `Services/Library/TransitionService.cs`; Modify `DatabaseService.cs`, `LibraryService.Maintenance.cs` (merge) and removal through `TrackRemovedFromLibrary` / `TrackMerged`; Test `tests/NullWave.Tests/TransitionTests.cs`

**Interfaces, produced:**

```csharp
public sealed record Transition(TimeSpan FromEnd, TimeSpan ToStart, TimeSpan Fade);
public sealed class TransitionService(DatabaseService db, LibraryService library)
{
    /// <summary>Null when there is no pair, it is out of date, or the feature is hidden. From memory: called ten times a second.</summary>
    public Transition? Find(Track from, Track to);
    public void Save(Track from, Track to, Transition t);
    public void Remove(Track from, Track to);
}
```

Table `Transitions`: `Key` (`FromId + ">" + ToId`), `FromId`, `ToId` (both indexed), `FromEndMs`, `ToStartMs`, `FadeMs`, `FromLengthMs`, `ToLengthMs`

- [ ] **Step 1: Failing tests:** saved and found; B to A finds nothing; length changed by 0.9 s found, by 1.1 s not; values are limited (fade 0.4 to 12 s, `FromEnd` at least fade and at most the length, `ToStart` at most length of B minus twice the fade); removing a song removes its pairs; merging moves them; merging A into B removes the pair A to B.
- [ ] **Step 2: Implement.** All pairs are read once into a dictionary. **Step 3:** Expected: all pass.

---

### Task 2: The player uses them

**Files:** Modify `ViewModels/Playback/PlayerViewModel.Playback.cs` (`CheckCrossfade`), `PlayerViewModel.cs` (gets the service); Test `tests/NullWave.Tests/PlayerShuffleTests.cs`

- [ ] **Step 1: Failing tests** with `WithPlayer` (crossfade 3 s in its setup). `CheckCrossfade(float pos)` is private: call it by reflection. The files must exist (`CanOpenLocal`), so make short silent files as the existing crossfade tests do.

| Test | Checks |
|---|---|
| `A_pair_changes_the_song_early` | A 100 s, `FromEnd` 60 s, fade 2 s: at 57.9 s still A, at 58.1 s B |
| `A_pair_works_with_crossfade_off` | crossfade and gapless off: B at 58.1 s |
| `A_pair_wins_over_the_album_rule` | B is the next song of the same album |
| `Heard_seconds_do_not_count_what_was_cut` | after the change A has 60 s, not 100 s |
| `Jumping_past_the_point_changes_at_once` | position 80 s: B |
| `Another_next_song_uses_no_pair` | queue head is C: normal rules |

- [ ] **Step 2: Implement**, in this order inside the method:
  1. The returns that do not depend on the fade stay on top (clip, radio, audiobook, already fading, repeat current, `StopsAtEnd`).
  2. `peek` moves up, before `fadeSeconds <= 0`. It has no side effects; measure that it is cheap, because it now also runs with crossfade off. If not, ask it only when `TransitionService` has any pair for the current song.
  3. `var own = peek == null ? null : _transitions.Find(_currentTrack, peek);` With a pair: `fadeSeconds = own.Fade`, `tail = duration - own.FromEnd`, `lead = own.ToStart`, `trim = false`, and the album rule is skipped.
  4. The early return for a large `remaining` uses `fadeSeconds + tail + …` instead of `EdgeSilence.MaxSeconds`.
  5. `_heardSeconds += remaining` becomes `+= Math.Min(remaining, fadeSeconds)` for a pair.
  6. After the real next song is drawn: if it is not `peek`, go back to the general rules (`own = null`).
- [ ] **Step 3:** `--filter "FullyQualifiedName~PlayerShuffleTests|FullyQualifiedName~Crossfade"`. Expected: all pass, old ones unchanged.

---

### Task 3: The editor

**Files:** Create `Views/Dialogs/TransitionDialog.axaml(.cs)` with its view model, `Services/Audio/TransitionPreview.cs`; Modify the song menu on the playlist page, both `Locales`; Test `tests/NullWave.Tests/TransitionPreviewTests.cs`

**Interfaces, produced:** `static Task<string?> TransitionPreview.MakeAsync(string fromFile, string toFile, Transition t, CancellationToken ct)`: a temporary file with the last 8 s of A, the overlap and 8 s of B

- [ ] **Step 1: Failing test:** two sine files made with FFmpeg, fade 2 s: the result is 18 s long (± 0.2).
- [ ] **Step 2: Implement** with `ProcessRunner`: `-ss`/`-t` for both inputs and `acrossfade=d=<fade>:c1=qsin:c2=qsin` (equal power, as `FadeCurve` does). Numbers written with `CultureInfo.InvariantCulture`. The file is deleted when the dialog closes.
- [ ] **Step 3: The dialog.** Two `WaveformPicker`s, A above B, showing the last 60 s of A and the first 60 s of B; "whole song" shows all. Click in A = where it ends, click in B = where it starts, one slider for the overlap. "Listen" plays the preview with `PlayPreview`. Also with the keyboard: number boxes for all three values.

| Key | English | Russian |
|---|---|---|
| `Transition_Menu` | Transition to the next song… | Переход к следующей песне… |
| `Transition_End` | {0} ends at | {0} заканчивается на |
| `Transition_Start` | {0} starts at | {0} начинается с |
| `Transition_Fade` | Overlap | Наложение |
| `Transition_Listen` | Listen | Прослушать |
| `Transition_Reset` | Use the normal transition | Обычный переход |
| `Transition_Old` | One of the files changed. Look at the transition again. | Один из файлов изменился. Проверьте переход ещё раз. |

- [ ] **Step 4:** On the playlist page a small mark between two songs that have a pair. Sorting the playlist hides the marks; it does not delete pairs.

---

### Task 4: By ear, documents, full check

- [ ] Windows and Linux: three pairs, each heard three times; the start may differ by about 0.2 s. More than 0.5 s: tell the owner before going on.
- [ ] `GUIDE.md`: works only on the PC, not on the phone. `NEXT-FEATURES.md`.
- [ ] [The checks at the end](README.md#checks-at-the-end-of-every-feature). Proposed commit: `feat: your own transition between two songs`

## Not in this plan

Matching the beat, tempo or key, equalizer curves, transitions made by themselves, putting them into exported files.
