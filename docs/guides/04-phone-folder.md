# Guide 04: Phone folder that updates itself

**State:** built on 26-Dec-2026, **hidden**. **Implemented, not properly verified** (owner). Design: [NEXT-FEATURES.md, part 4](../NEXT-FEATURES.md#4-phone-folder-that-updates-itself).

**Open and unverified**
- One try with the owner's phone and Syncthing: songs arrived and played, renames and removals followed. The first copy was slow (about 1.4 MB/s). **Playlists did not work:** Samsung Music refused the `.m3u8`.
- Since 01-Jan-2027 (0.7.3) every playlist is written as `.m3u` too, and Help has "Music on your phone". Not tried on the phone: does Samsung Music take the `.m3u`, and does another player show each playlist twice? Later idea (0.7.3, not looked into): send straight to a phone over USB.
- Not tried: a longer run with the phone, Russian, dark, the one-hour time gap on a real FAT stick.
- When shown: `GUIDE.md` (Syncthing on both sides, **Send Only** on the PC, or a song deleted on the phone is deleted here and copied again).

## What it does

After "Send to phone" with "Keep this folder up to date", the folder follows the library by itself (after 2 quiet minutes, not on battery). Syncthing carries it to the phone.

## Where the code is

- `Services/Library/PhoneFolderPlan.cs` (pure: what to copy, refresh, remove)
- `Services/Library/ExportService.PhoneSync.cs` (carries it out), `ExportService.Phone.cs` (copying; ID3v2.3 is set per file, so library files stay as they are)
- `Services/Library/PhoneFolderSync.cs` (by itself), `ViewModels/Dialogs/PhoneExportViewModel.cs`, `Views/Dialogs/PhoneExportDialog.axaml`
- Preferences `PhoneFolderAuto`, `PhoneFolderPath`, `PhoneFolderMode`
- Tests `PhoneFolderPlanTests.cs`, `PhoneExportTests.cs`, `PhoneFolderSyncTests.cs`, `PhoneExportViewModelTests.cs`

## Rules and reasons

- NullWave removes only a file it wrote and nobody changed since. Removed copies go to the recycle bin; on a drive without one they are deleted.
- Removing asks first above 10 songs, or when all or more than half of the copies would go (small libraries). Otherwise up to 10 songs leave without a question.
- Folder not reachable (the export file is missing) or library empty: nothing happens, so an empty mount point cannot empty the phone.
- Library read only in part: no run by itself, a run by hand removes nothing, playlist files are left alone.
- A song whose file cannot be reached (network drive off) keeps its copy.
- A copy that the library itself plays is never replaced, moved or removed. Folders inside the inbox or download folder are refused.
- The library's own files are never changed.
- `.nullwave-export.json` keeps its old form so older versions still read it; the extra facts are in `.nullwave-export-state.json`.
- A file time exactly one hour off counts as the same (FAT after a clock change). The song length is compared too, so a swapped recording is copied again.

## Built differently from the plan

- Built without the planned first step (a day with the real phone).
- Songs of an older export are never touched; the window says to use a new folder.
- A chosen playlist or artist that is gone: NullWave asks. A playlist deleted in NullWave also leaves the folder, unless its file was changed there.
- The folder of "keep up to date" is its own setting. Removing the tick counts at once; setting it counts with "Copy songs".
- The album saved in NullWave wins over the file's. Changing "album folders" copies everything again.

## Not built

Writing to a phone on a cable, smaller files for the phone, setting up Syncthing, plays coming back from the phone (0.8.0).
