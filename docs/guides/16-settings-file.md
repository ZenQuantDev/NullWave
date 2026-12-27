# Guide 16: Settings as a file

**State:** built on 26-Dec-2026, **visible to everyone**: Settings > Maintenance, "Data & folders".

**Open and unverified:** tried with Undo; not checked in Russian and dark.

## What it does

Saves settings to a `.nwsettings` file and loads them on another PC: look, sound, playback, queue, sidebar and which messages show. Loading asks first, keeps a copy in `backups` and offers Undo; some settings need a restart.

## Where the code is

`Services/System/SettingsFile.cs` (`Allowed`, `LeftOut`), `ViewModels/Settings/SettingsViewModel.SettingsFile.cs`, `Views/Settings/MaintenanceTab.axaml`. Test `SettingsFileTests.cs`.

## Rules and reasons

- A **list of what is allowed**, not of what to leave out, because a new personal setting would slip through. Every setting in `Preferences` must be in `Allowed` or `LeftOut` (a test fails otherwise).
- Left out: anything that names a place, person, device or song; switches on network, plugins, recording or sharing; writes to music files; or is a marker of the app.
- Numbers outside their range are limited, wrong words or types skipped (normal loading has no limits).
- Your own wallpaper is left out instead of written as "none", which would remove the loader's picture.
- Stricter than FUTURE-DESIGN 14 (no folders), so a shared file cannot move downloads.
