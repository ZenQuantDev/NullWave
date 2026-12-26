# Guide 14: Library sync

> **For agentic workers:** REQUIRED SUB-SKILL: superpowers:subagent-driven-development or superpowers:executing-plans, task by task. Read [the shared rules](README.md) first; they are part of every task.

**Not built (26-Dec-2026):** it needs a spec the owner approves and two real devices, and a mistake here loses data.

**Goal:** Two of the user's own devices with the same favorites, playlists and play counts, without losing anything.

**Architecture:** Every device numbers its own changes in a journal. When two meet, each asks for what came after the last number it saw. `SyncMerge` (pure, no database, no network) decides; a preview shows it; one transaction writes it.

**Tech Stack:** the pairing code (`PeerNode`, `PeerLink`, `PeerProtocol`), sqlite-net. No new package, no new address.

**Spec:** [NEXT-FEATURES.md, part 14](../NEXT-FEATURES.md#14-library-sync), the owner's rules in [PAIRING.md](../PAIRING.md#sync-owners-rules-24-dec-2026-for-step-8). **Default until the owner answers:** no answer for 7 days, then the newer change wins.

## This guide is a frame, not yet a build order

A mistake here loses data, and parts it stands on do not exist. **Before Task 1:**

- [ ] Pairing steps 1, 2 and 4 tried between two real devices for a week without a bug that loses anything.
- [ ] Step 5b (send files) and 7 (compare libraries) built. Step 7 already has to answer "which song here is which song there"; Task 2 takes that over instead of making a second answer.
- [ ] Lasting song keys (0.7.2).
- [ ] A written spec that the owner approved, with the case table below. After that, check every name in this guide again.

## Constraints of this feature

- Own devices only (`PairedDevice.IsMine`). Friends never.
- The user chooses what is synced and whether it runs by itself. All devices are equal.
- Preview and a backup before the first run with each device.
- Deleting always asks. Without an answer nothing is deleted.
- Never over the network: keys, passwords, folders, paths, window sizes, the list of devices.
- An older NullWave on the other side: it simply has no sync. `PeerProtocol` version stays 2; the feature is named `sync1` in `Can`.
- Messages at most 64 KB, at most 100 a second: parts of 40 KB with `Pace`, as `PeerNode.Features.cs` does for lists.

## Review Focus

1. The connection ends after any message: the next run goes on, nothing is applied twice. (Task 4, 5)
2. A device's clock is one year ahead: its changes must not win everything. (Task 3)
3. A device is restored from an old backup: its journal starts again with numbers the others have already seen. (Task 1)
4. Three devices in a ring: a change must not travel for ever, and a deletion must not come back. (Task 3)
5. The disk is full in the middle of writing. (Task 5)

---

### Task 1: The journal

**Files:** Create `Models/Records/SyncChangeRecord.cs`, `Services/Database/DatabaseService.Sync.cs`; Modify the places that change favorites and playlists (`LibraryService`, `PlaylistService`); Test `tests/NullWave.Tests/SyncJournalTests.cs`

**Interfaces, produced:**

- `SyncChange(string Device, long Seq, string Kind, string Item, string? Value, long AtUtcMs, string? Before)`; kinds `fav`, `list`, `list-song`, `list-order`, `song-removed`
- Table `SyncChanges` (key `Device + Seq`), table `SyncState` (per device: highest `Seq` seen, time of the last run), table `SyncDevice` (this device's own id: random, made new when a backup is restored)
- `long NextSeq()`, `void Log(SyncChange change)` in the same transaction as the change itself

- [ ] **Step 1: Failing tests:** every change makes exactly one entry; a change that does not change anything makes none; a crash between change and entry leaves neither (one transaction); after a restore the device id is a new one; changes that came **from** another device keep its id and number and are not logged as own ones.
- [ ] **Step 2: Implement.** The journal is written only after the user turned sync on; turning it on first writes the present state as the start. Old entries that all known devices have seen are packed after 90 days; a device that was away longer gets a full comparison instead.

---

### Task 2: Which song is which

**Files:** Create `Services/Library/SongLinks.cs`, table `SongLinks` (`Device`, `TheirId`, `OurId`, `How`); Test `tests/NullWave.Tests/SongLinksTests.cs`

**Interfaces, produced:** `static IReadOnlyList<SongLink> SongLinks.Match(IReadOnlyList<SongCard> ours, IReadOnlyList<SongCard> theirs)`; `record SongCard(Guid Id, string Title, string Artist, double Seconds, string? Hash, string? RecordingId, string? AcoustId, string? Url, string? Key)`; `SongLink(Guid Ours, Guid Theirs, string How, bool Sure)`

- [ ] **Step 1: Failing tests:** the order of the design (content, recording id, lasting key, link, then names with at most 10 s difference); two songs with the same name on one side = not sure; remix and original are never joined; each song is used once; 5,000 songs on both sides in under 1 s.
- [ ] **Step 2: Implement.** Not sure = shown in the preview, never joined by itself.

---

### Task 3: The merge

**Files:** Create `Services/Library/SyncMerge.cs`; Test `tests/NullWave.Tests/SyncMergeTests.cs`

**Interfaces, produced:**

```csharp
public sealed record SyncQuestion(string Kind, string Item, SyncChange Ours, SyncChange Theirs, long AskedUtcMs);
public sealed record SyncPlan(IReadOnlyList<SyncChange> Apply, IReadOnlyList<SyncQuestion> Questions, IReadOnlyList<SyncChange> KeepCopies);
public static class SyncMerge
{
    /// <param name="clockGap">The other clock minus ours, measured when connecting.</param>
    public static SyncPlan Plan(SyncSnapshot ours, IReadOnlyList<SyncChange> theirs, IReadOnlyList<SyncQuestion> open, TimeSpan clockGap, DateTime nowUtc);
}
```

- [ ] **Step 1: The case table as tests.** One test per line:

| Ours since we last met | Theirs | Result |
|---|---|---|
| nothing | anything but a deletion | apply |
| song X added to a list | song Y added to it | both, ours first |
| list renamed | same list renamed | question |
| list sorted | song added to it | apply, the song at the end |
| favourite set | same favourite removed | question |
| nothing | song or list deleted | question, never applied by itself |
| song added to a list | the list deleted | question |
| the same change | the same change | nothing |
| question open for 7 days, clocks within 2 minutes | - | newer wins, the other one into `KeepCopies` |
| question open for 7 days, clocks further apart | - | stays a question |
| deletion open for 7 days | - | stays a question |

- [ ] **Step 2: The test that decides.** Two and three made-up libraries, 2,000 random changes in random order, random meetings, random order of messages, 200 seeds. After the last meetings, with all questions answered the same way: all libraries are equal, no song or list is lost without a deletion that was answered with yes, a second round changes nothing. A failing seed is printed and becomes its own test.
- [ ] **Step 3: Implement** until both pass.

---

### Task 4: Talking to the other device

**Files:** Create `Services/P2P/PeerNode.Sync.cs`; Modify `PeerProtocol.cs` (`Can` gets `sync1`, new optional fields); Test `tests/NullWave.Tests/P2PTests.cs`

**Interfaces, produced on `PeerNode`:** `Task<SyncHello?> SyncHelloAsync(string keyHash)` (device id, clock, highest numbers seen, what is synced), `Task<IReadOnlyList<SyncChange>> FetchChangesAsync(string keyHash, string device, long after, CancellationToken ct)`, `Func<…>` hooks for the answering side as `NowPlaying` has

- [ ] **Step 1: Failing tests** over the test connection of `P2PTests`: 5,000 changes in parts; the connection cut after every single message, then again: complete, nothing twice; a friend's device asking for changes is refused; a change with a broken or too long field is dropped with the whole part; an older version without `sync1` is never asked.
- [ ] **Step 2: Implement** like the list transfer. Both sides ask; nobody pushes. Everything received is cleaned like `SharedList.Decode` does and has limits: 64 KB a value, 100,000 changes a run.

---

### Task 5: Preview, backup, writing

**Files:** Create `Services/Library/SyncRunner.cs`; Test `tests/NullWave.Tests/SyncRunnerTests.cs` (`[Collection("Database")]`)

- [ ] **Step 1: Failing tests:** no preview accepted yet = nothing is written; the first run with a device makes a backup, and without a backup it stops; all changes of one run are one transaction: an error in the middle leaves the library as it was; a playlist that is playing does not lose its place; a run while another one runs waits.
- [ ] **Step 2: Implement.** By itself only after the first run by hand, when the user ticked it: at connecting and 5 minutes after the last change. Free space is checked before (the database's size twice).

---

### Task 6: What the user sees

- [ ] On the Sharing page, for each own device: "Sync" with ticks (favorites, playlists, play counts, settings), "Sync now", last run, "by itself".
- [ ] **Preview** before the first run: "12 playlists will be added here, 3 there. 540 songs match, 7 are not sure. Nothing is deleted." Unsure songs can be joined or left.
- [ ] **Questions** wait as a number on the page and can be answered one by one or all at once: "Keep this one", "Keep the other", for lists also "Keep both".
- [ ] "Undo the last sync" restores the backup of that run.
- [ ] Texts in both languages are written with the spec, because the owner approves the words of the questions.

### Task 7: Order, documents, full check

- [ ] **14a** favorites and playlists: Tasks 1 to 6. Ship only this first.
- [ ] **14b** play counts: plays of the history have their own `Id`, so both histories are joined by it (`INSERT OR IGNORE`); the songs' numbers are plays from before the history per device plus the joined rows. Test: 3 plays here, 2 there, synced twice = 5.
- [ ] **14c** settings: a fixed list of names in the code (theme, language, crossfade, equalizer). A test fails when a name that contains key, token, password, folder or path gets onto it.
- [ ] `PRIVACY.md` and the text on the Sharing page in the same commit. `PAIRING.md`: step 8.
- [ ] Two real devices, one week, with the owner's real libraries and a backup of both before. Only then shown to anyone.
- [ ] [The checks at the end](README.md#checks-at-the-end-of-every-feature).

## Not in this plan

Music files (step 5b), friends, sync over a server, the phone (0.8.0 has its own way), a "main" device.
