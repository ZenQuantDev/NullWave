# Fedora bugs

Findings from the Fedora 45 laptop (Wayland, .NET 10, system VLC 3.0.24, PipeWire), dev build, scratch data folders.
One entry per finding: steps, expected, actual, fix status. Branch: `fedora/fixes`.

Items 1 to 3 were fixed in commit `cd06f13` on `dev/v0.6.6` (pushed 2026-12-18, before the branch rule for this
session). The Windows session gets them with a normal `git pull`; nothing on `fedora/fixes` repeats them.

## 1. Mono MP3 length reads about 15 % too long

- **Found on:** Fedora. The cause is shared code (TagLib), so it also affects Windows.
- **Steps:** `ffmpeg -f lavfi -i "sine=frequency=440:duration=25" -b:a 64k -metadata title=A -metadata artist=B a.mp3`
  (mono, ID3 tag, Info frame). Put it in the inbox folder or import it. Read the length in the list, the player or
  `busctl --user get-property org.mpris.MediaPlayer2.NullWave /org/mpris/MediaPlayer2 org.mpris.MediaPlayer2.Player Metadata`.
- **Expected:** 25 s (`ffprobe` says 25.0002).
- **Actual:** 28.7 s in the list, the details and `mpris:length`. A 20 s file showed 22.9 s. Seeking by seconds landed
  at 87 % of the file. Stereo files and files without an Info frame were right.
- **Cause:** the first frame is the Info frame and declares 56 kbps while the stream is 64 kbps; TagLib divides the file
  size by that. The player only replaced a stored length when it was zero.
- **Fix:** `Helpers/Audio/Mp3Header.cs` reads the Xing/Info frame count at import (accepted when within 40 % of TagLib's
  figure); `PlaybackService` passes on VLC's `LengthChanged`; `PlayerViewModel.ShouldCorrectDuration` replaces a clearly
  wrong stored length for local files. **Fixed and verified live** (25.1 s and 20 s on a fresh import, nothing played).

## 2. Inbox imports a file that is still being copied (Linux)

- **Steps:** set an inbox folder, copy a large mp3 into it slowly (a file manager, or `cp` of a 36 MB file).
- **Expected:** nothing is added until the copy is finished.
- **Actual (found by reading the code, not seen live before the fix):** `IsBeingWritten` relied on the file lock, which
  Linux does not enforce (advisory locks; `cp` and file managers take none), so a half-copied file would be imported
  with a partial length and tags.
- **Fix:** on non-Windows a file changed within the watcher's quiet period (4 s) counts as busy; manual imports do not
  wait. **Fixed.** Verified with a slow copy: no import during the copy, one 4 s after it ended.
  *Not tried:* a real file manager copy.

## 3. MPRIS `DesktopEntry` pointed at a hidden entry without an icon

- **Steps:** run the AppImage; open the GNOME or KDE media widget.
- **Expected:** the widget names NullWave and shows its logo.
- **Actual:** `DesktopEntry` is `nullwave-url`, whose file had `NoDisplay=true` and no `Icon=`; shells skip such entries.
- **Fix:** the file is visible, has `Categories` and the logo as `Icon=` (copied to
  `~/.local/share/icons/hicolor/256x256/apps/nullwave.png`). **Fixed in code.** Verified with a fake `APPIMAGE` and the
  XDG folders in scratch: the file is valid (`desktop-file-validate`), the icon is a 256 px PNG, `xdg-mime` registered it.
  *Not verified:* a real AppImage in the GNOME media widget. Side effect: NullWave now shows in the app menu.

## 4. Open: one UI stall at start

- **Steps:** start the dev build on an empty scratch folder; read the log.
- **Expected:** no hang line.
- **Actual:** `[UiHangDetector] UI thread was busy for 307 ms` right after start (a 1 s stall was seen on an earlier
  run). Cause not found.
- **Status:** **open**, minor.

## 5. Open: Orca does not read Avalonia apps

- Upstream: AvaloniaUI/Avalonia issue 22697 (reported on 12.1.5, Fedora 45, GNOME 51). The project is on 12.1.4.
- **Status:** **open**, not NullWave's code. Retest after an Avalonia upgrade.

## 6. Tooling note (not a bug in the app)

The dev channel's `screenshot` leaves out the sidebar icons on Linux; the real window draws them.

## Passed on Fedora, 2026-12-18 (for the record)

`dotnet build` 0 warnings; `dotnet test` 2068 of 2068; smoke test 77 of 77; mp3, flac and m4a play at the same level;
MPRIS play, pause, next, previous, seek, set position and volume over D-Bus; Mono switches (about 0.5 to 2 s disturbance
when toggled during a track, none when a track starts with Mono on); equalizer toggle without a dropout; crossfade then
immediate Next without a freeze; Albums page, Rebuild, Ctrl+K.

## Not tested (needs a person or hardware)

Drag and drop from the file manager, listening by ear, output device switch (one sink here), keyring on real keys,
password backup and restore (file picker), Wipe everything (hold to confirm), pairing, the real AppImage, tar.gz, arm64
and the release workflow.
