# Guide 14: Library sync

**State:** built on 26-Dec-2026, **hidden** (`DevMode.ShowFutureFeatures`). The owner approved the rules below. **Implemented, not properly verified** (owner): never run with two real devices. What is [still open](#still-open).

**What it does:** Two or more of the user's own devices with the same favorites, playlists, play counts and a few settings, without losing anything.

**Spec:** this file, [NEXT-FEATURES.md, part 14](../NEXT-FEATURES.md#14-library-sync), the owner's rules in [PAIRING.md](../PAIRING.md#sync-owners-rules-24-dec-2026-for-step-8).

## Rules (approved by the owner, 26-Dec-2026)

1. Own devices only (`PairedDevice.IsMine`). All are equal.
2. The user chooses what is synced, and whether it runs by itself. A kind is synced when it is ticked on **both** devices.
3. Both changed the same thing: NullWave asks. No answer for 7 days: the newer change wins, the other one is kept for 30 days and can be taken back.
4. Clocks more than 2 minutes apart: it never decides by itself, it keeps asking.
5. A song or a playlist was deleted on one device: always a question, never decided by time.
6. Play counts of all devices are added together.
7. A preview and a backup before the first sync with a device.
8. Songs that are not surely the same are shown, never guessed.

Decided by itself, without a question, because nothing is lost:

- The same song was moved to two places in the same playlist: the newer place.
- A song was moved in a playlist here and taken out of it there: it stays.
- A song was taken out of a playlist, or a favorite was removed, on **one** device only: a normal change, it is made on the other one too.

## How it works

**A table instead of a journal.** The first design logged every change. A place in the code that forgets to log would lose the change without a sign. Instead every device keeps one table, `SyncItems`, with a row for every synced thing, and compares it with the library (`SyncBook.Scan`) before it is used. What differs was changed here. This is how Syncthing works with files.

| Key | Value |
|---|---|
| `fav:<song>` | `1` or `0` |
| `list:<playlist>` | name and description, or nothing = deleted |
| `in:<playlist>:<song>` | its place as a number, or nothing = taken out |
| `song:<song>` | `gone` = deleted from the library, `kept` = the user wants to keep it. Only for songs that another device has too |
| `set:<group>` | `look`, `transitions`, `equalizer`, `loudness`: the settings of `SettingsFile` that belong together |

**Who knows what (`SyncVersions`).** Every row carries a counter per device, `a1:4,b7:9`. A change here raises the own counter. When two devices compare a row, one knows all the other knows (take the newer state), or both have something the other does not (both changed it). No clock is needed for that. The time is saved too, but only for "the newer one wins".

**Every sync sends the whole table**, packed, in parts of 40 KB. A cut connection or a sync that runs twice therefore does no harm: nothing depends on "what was sent last time". Each device asks the other for its table and changes only itself.

**Songs have another id on every device.** `SongLinks` finds the pairs: same id, same sound (`ContentHash`), same MusicBrainz recording, AcoustID, link, last artist and title with at most 10 s difference. A pair must be the only one on both sides. The pairs are saved in `SyncLinks` and sent along, so both devices use the same ones. A song that the other device does not have is left out there and counted in the preview.

**Order in a playlist.** Every song has a number as its place. A new song gets the last number + 1024, a moved one a number between its neighbours. So two devices can both add and move songs without a conflict.

**Play counts.** One number per song and device (`SyncPlays`). Each device raises only its own; the shown count is the sum. Syncing twice cannot count twice. When copies of a song are joined, the join is noted (`SyncJoined`), so two devices that join the same copies do not add those plays again.

**A restored backup.** The library then holds old rows that the others have seen already. A small file beside the library (`sync-counter`) holds the last own counter. If the library is behind it, or belongs to another device key, this device starts as a new one: empty table, new id, and the preview is asked again. Nothing that was restored is taken away by the others.

**Writing.** Merge first, on a copy in memory. Then one transaction: rows, playlists, favorites, counts. Only after that the lists on the screen change. An error leaves everything as it was.

**Messages** (`PeerNode.Sync.cs`): `sync1` in `Can`; `sync_get` asks for a part; `sync_go` says "something changed here". An older NullWave is never asked. Protocol version stays 2.

**Never sent:** file paths, folders, keys, passwords, notes, the song history, the list of devices.

## Limits, on purpose

- Music files are not sent (pairing step 5b).
- The song history (which song when) stays on its device; only the counts are added.
- Folders of playlists, covers of playlists and pins stay on their device.
- Language is not synced: two devices with different languages are usually meant that way.

## Files

| File | What |
|---|---|
| `Services/Library/Sync/SyncVersions.cs` | counters: compare, merge, raise |
| `Services/Library/Sync/SongLinks.cs` | which song is which |
| `Services/Library/Sync/SyncBook.cs`, `SyncBook.Merge.cs` | the table, the scan, the merge, questions. No database, no network |
| `Services/Library/Sync/SyncSnapshot.cs` | what is sent, and cleaning what arrives |
| `Services/Library/Sync/SyncService.cs` | the real library, backup, one transaction, running by itself |
| `Services/Library/Sync/SyncSettings.cs` | the four groups of synced settings |
| `Services/Database/DatabaseService.Sync.cs`, `Models/Records/SyncRecords.cs` | six small tables |
| `Services/P2P/PeerNode.Sync.cs` | the two messages |
| `ViewModels/Settings/DevicesViewModel.Sync.cs`, `SyncViewModel.cs`, `Views/Dialogs/SyncWindow.axaml` | what the user sees |

## Tests

| File | Checks |
|---|---|
| `SyncBookTests` | the case table, and the random test: two and three libraries, random changes and meetings, 400 random histories; at the end all are equal and nothing is lost without a yes |
| `SongLinksTests` | which song is which, 5,000 songs in under a second |
| `SyncServiceTests` | the real database: preview, backup, one transaction, restored backup, play counts |
| `SyncSafetyTests` | an imported file outside the download folder is never renamed or retagged |
| `P2PTests` | parts, a cut connection, a friend's device, an older version |

| Ours since we last met | Theirs | Result |
|---|---|---|
| nothing | anything but a deletion | taken over |
| song X added to a list | song Y added to it | both |
| list renamed | same list renamed | question |
| list sorted | song added to it | both, the song at the end |
| favorite set | same favorite removed | question |
| nothing | song or list deleted | question |
| song added to a list | the list deleted | question |
| the same change | the same change | nothing |
| question open for 7 days, clocks within 2 minutes | - | newer wins, the other is kept 30 days |
| question open for 7 days, clocks further apart | - | stays a question |
| deletion open for 7 days | - | stays a question |

## Decided while building

- "Delete here too" puts NullWave's own downloads into the recycle bin; your own files stay. There is "Keep all as they are here", but no opposite button, because it could delete a lot at once.
- Songs without a known length are asked about, one by one. A change made here is noticed after at most a minute.
- A library that was read only in part is not treated as if songs or playlists were deleted.
- After the yes to the first sync, one more sync runs by itself, to get what changed while the preview was open. Song lengths from the other device are checked.
- Known cost: joining many duplicates while sync is on saves the sync table once per song (estimate about 10 s for 500 pairs and 20,000 songs). Left so, because saving once at the end could look like deletions if NullWave closed in between.
- `before-sync-*` backups are never cleared away (one per first sync).

## Still open

- Two real devices, one week, with real libraries and a backup of both before. Only then shown to anyone. Tried so far: two copies on one PC (26-Dec-2026): pairing, preview, first sync both ways, a settings conflict, a deleted playlist, one offline, Russian, black theme.
- Linux.
