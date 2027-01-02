# Fedora checklist for 0.7.0 (23-Dec-2026)

> 0.7.0 is released (01-Jan-2027). What to test on Fedora now: [HOME-TESTS.md](HOME-TESTS.md), part 6. Part A still helps after a change of code; GitHub now does its step 1 on Fedora after every push.

Goal then: find what is broken on Linux before the release. Background: [LINUX.md](LINUX.md).

**Part A (what Claude can do alone) was run on 23-Dec-2026.** Results, and what was not tried: [FEDORA-BUGS.md](FEDORA-BUGS.md), "Tested on Fedora, 23-Dec-2026".
Left: part B, for the owner. The single steps of part A are in git: `git show d6c77f2:docs/FEDORA-CHECKLIST-0.7.0.md`.

## Rules

- Read `CLAUDE.md` first. Do not commit or push unless the owner says so. Do not tick boxes here or in other files: the owner does.
- Never use the real data (`~/NullWaveDev`, the default data folder, `~/.nullwave`), real keys or `.env`. Every run gets its own folder: `--home /tmp/nw-<name>`.
- Never stop a NullWave you did not start. Delete your `/tmp/nw-*` folders at the end.
- Write each problem into `docs/FEDORA-BUGS.md` (steps, expected, actual, cause, status). Say what was not tested.

## A. Repeat after a change of code

1. `dotnet build NullWave.csproj` and `-c Release` (0 warnings), `dotnet test tests/NullWave.Tests` (all pass), `dotnet run --project tools/NullWave.DevMcp -- --smoke --scratch` (77 steps, 0 failed; look through the pictures).
2. The packages: `gh run download <run id> -n linux-x64 -D /tmp/nw-rel`, then `sha256sum --ignore-missing -c SHA256SUMS-linux-x64.txt`. The `tar.gz` and the AppImage start with `--dev --home /tmp/nw-<name>`, play an mp3, a flac and an m4a, and close.
3. Upgrade: the 0.6.6 AppImage with `--dev --home /tmp/nw-up --seed 50`, change language, theme and crossfade, exit; open the same folder with the new AppImage: songs and settings kept, a backup in `backups/`, `PRAGMA integrity_check` ok.

The AppImage writes `~/.local/share/applications/nullwave-url.desktop` and an icon. Note whether they were there before; remove them at the end only if they were not.

## B. Needs the owner

- [ ] By ear: clicks or drop-outs at track change, equalizer, crossfade.
- [ ] Media keys on the keyboard, and the desktop's media widget shows name, cover and the NullWave logo (AppImage).
- [ ] Tray icon and menu (GNOME needs the AppIndicator extension; without it there is no icon, that is known).
- [ ] Drag songs from the file manager into the window; copy an album into the inbox folder with the file manager: one track per file, only after the copy ends.
- [ ] Gamepad.
- [ ] Laptop battery: Settings > Smart features > "Smaller model on battery" switches when you unplug.
- [ ] Saved keys: the keyring asks once and keys are still there after a restart.
- [ ] Pair with the Windows PC, both directions. Fedora Workstation lets the port in by itself; elsewhere `sudo firewall-cmd --add-port=53318/tcp` (until the next restart). Same code on both screens; Deny refuses; a used invite fails.
- [ ] Backup with a password (Settings, scratch folder), then restore it: a wrong password changes nothing. The dev channel refuses password boxes, so only a person can do it.
- [ ] Start NullWave a second time: the first window comes to the front.
- [ ] `nullwave://` link: click a pairing link in the browser, NullWave opens (AppImage).

## C. Cannot be tested there

- arm64 packages (no ARM Linux machine). The self-update from GitHub (possible only after 0.7.0 is published). Screen reader: Orca does not read Avalonia apps yet (FEDORA-BUGS 6).

## Report to the owner

One short list: what passed, what failed (with the number in `FEDORA-BUGS.md`), what was not tested, and whether anything should stop the release.
