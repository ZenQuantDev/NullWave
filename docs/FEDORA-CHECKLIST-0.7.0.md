# Fedora checklist for 0.7.0 (23-Dec-2026)

For the Claude session on the Fedora laptop. Goal: find what is broken on Linux before the release on 02-Jan-2027.
Background: [LINUX.md](LINUX.md) (sections 5, 7, 8, 9) and [FEDORA-BUGS.md](FEDORA-BUGS.md). Skip what passed there on 18-Dec unless it is listed here.

**Run on 23-Dec-2026.** Results of part A, the pairing test and what was not tested: [FEDORA-BUGS.md](FEDORA-BUGS.md), "Tested on Fedora, 23-Dec-2026".
The boxes stay open for the owner. Do not run the wipe in A7 on a laptop with saved keys (FEDORA-BUGS 11).

## Rules

- Read `CLAUDE.md` first. Do not commit or push unless the owner says so. Do not tick boxes here or in other files: the owner does.
- Never use the real data (`~/NullWaveDev`, the default data folder, `~/.nullwave`), real keys or `.env`. Every run gets its own folder: `--home /tmp/nw-<name>`.
- Never stop a NullWave you did not start. Delete your `/tmp/nw-*` folders at the end.
- 0.7.0 is in feature freeze: report bugs, fix only small and safe ones, and show the fix before it is committed.
- Write each problem into `docs/FEDORA-BUGS.md` (steps, expected, actual, cause, status). Say what was not tested.

## 0. Prepare

```bash
git switch dev/v0.7.0 && git pull
dotnet --version                      # 10.0.x
rpm -q vlc-libs ffmpeg fuse-libs; which yt-dlp deno; echo $XDG_SESSION_TYPE $XDG_CURRENT_DESKTOP
```

- [ ] The newest commit is the one on GitHub. Write down Fedora, desktop, Wayland or X11, VLC version.

## A. Claude can do alone

### A1. Build and tests
- [ ] `dotnet build NullWave.csproj` and `-c Release`: 0 warnings.
- [ ] `dotnet test tests/NullWave.Tests`: all pass (2479 on Windows; a few may be skipped on Linux, name them).
- [ ] `dotnet run --project tools/NullWave.DevMcp -- --smoke --scratch`: 77 steps, 0 failed. Look through the pictures (cut texts, empty boxes), English and Russian.

### A2. The real packages (most important, never run on 0.7.0)
```bash
mkdir -p /tmp/nw-rel && gh run download 51318159762 -n linux-x64 -D /tmp/nw-rel
```
- [ ] `SHA256SUMS-linux-x64.txt` matches (`sha256sum --ignore-missing -c`).
- [ ] The `tar.gz` starts with `--dev --home /tmp/nw-tar` and plays an mp3, a flac and an m4a. The log says which VLC was found.
- [ ] The AppImage starts the same way (`chmod +x` first) and plays.
- [ ] Smoke walk on the packed program from the `tar.gz`: `NULLWAVE_EXE=<path to NullWave> dotnet run --project tools/NullWave.DevMcp -- --smoke --scratch`.
- [ ] Start-up hang (FEDORA-BUGS 5): is there still a `[UiHangDetector]` line with a packed build? Note the time.

Running the AppImage writes `~/.local/share/applications/nullwave-url.desktop` and an icon. Note whether they were there before; remove them at the end only if they were not.

### A3. Upgrade from 0.6.6
- [ ] `gh release download v0.6.6 -p '*linux-x64.AppImage' -D /tmp/nw-old`. Start it with `--dev --home /tmp/nw-up --seed 50`, change language, theme and crossfade, exit.
- [ ] Open the same folder with the 0.7.0 AppImage: 50 songs, the settings are kept, `backups/before-0.7.0-schema13-*.db` exists, `PRAGMA user_version` is 13, `integrity_check` is ok.
- [ ] No `*.tmp-shm` or `*.tmp-wal` in `backups/` after a run with the current code (fixed 23-Dec).

### A4. Sound (measured, not by ear)
- [ ] An https radio stream plays; a `.pls` and a `.m3u` station play.
- [ ] Volume after a restart follows the slider (FEDORA-BUGS 4): `pactl list sink-inputs | grep Volume:`.
- [ ] Equalizer on and off, mono, ReplayGain, "Level loud tracks", crossfade then Next at once, near-gapless: no freeze, no error in the log.
- [ ] Output device: make a second sink (`pactl load-module module-null-sink sink_name=nwtest`), pick it in Settings > Audio, check the stream moved; remove it while playing: sound goes on. Unload it after.

### A5. Desktop
- [ ] MPRIS: `playerctl -p NullWave metadata`, `play-pause`, `next`, `position`, `volume`.
- [ ] Starting NullWave a second time brings the first window back.
- [ ] Exit during a download asks first; `kill -TERM` closes cleanly and no `yt-dlp` is left (after `kill -9` one may stay: known).
- [ ] Unplugged / idle: playing music keeps the PC awake (`systemd-inhibit --list` or the desktop's own list), stopping lets go.
- [ ] Russian: "Недавно добавлено" fits in the sidebar (7a), slider units are "мс" and "с" (7c), the sort box follows a language change (7d).

### A6. New in 0.7.0
- [ ] Lyrics: a synced song scrolls; "Reload" works. (Asks LRCLIB online.)
- [ ] Command palette (`Ctrl+K`): finds songs and commands; online search gives results.
- [ ] Track editor: cut and split a copy of a song; the original file is unchanged.
- [ ] Winter wallpapers and "Snowy night" are drawn; text is readable in Dark and Light.
- [ ] Downloads (one short free video): progress, Stop on a playlist, no `.part` files left, waiting ones continue after a restart.
- [ ] Plugin store: the list is not signed yet, so only check that Refresh gives a clear message and nothing crashes. If it is signed by then: install SomaFM, play a station, uninstall.
- [ ] `/proc/<pid>/environ` of the plugin's own process holds no key or password (only if a plugin could be installed).

### A7. Safety
- [ ] The data folder has mode 700, the key file 600.
- [ ] Wipe everything on `/tmp/nw-wipe` with two **copied** songs: they land in the trash, not deleted; the folder is empty after the restart. Again with "keep my music". The button must be held; if the dev channel cannot do it, leave it to the owner.
- [ ] Password backup and restore are covered by unit tests; the dev channel refuses password boxes, so the window itself is for the owner.

## B. Needs the owner

- [ ] By ear: clicks or drop-outs at track change, equalizer, crossfade.
- [ ] Media keys on the keyboard, and the desktop's media widget shows name, cover and the NullWave logo (AppImage).
- [ ] Tray icon and menu (GNOME needs the AppIndicator extension; without it there is no icon, that is known).
- [ ] Drag songs from the file manager into the window; copy an album into the inbox folder with the file manager: one track per file, only after the copy ends.
- [ ] Gamepad.
- [ ] Laptop battery: Settings > Smart features > "Smaller model on battery" switches when you unplug.
- [ ] Saved keys: the keyring asks once and keys are still there after a restart.
- [ ] Pair with the Windows PC, both directions. Fedora Workstation lets the port in by itself; elsewhere `sudo firewall-cmd --add-port=53318/tcp` (until the next restart). Same code on both screens; Deny refuses; a used invite fails.
- [ ] `nullwave://` link: click a pairing link in the browser, NullWave opens (AppImage).

## C. Cannot be tested there

- arm64 packages (no ARM Linux machine). The self-update from GitHub (possible only after 0.7.0 is published). Screen reader: Orca does not read Avalonia apps yet (FEDORA-BUGS 6).

## Report to the owner

One short list: what passed, what failed (with the number in `FEDORA-BUGS.md`), what was not tested, and whether anything should stop the release.
