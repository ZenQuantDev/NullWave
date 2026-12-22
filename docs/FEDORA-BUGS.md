# Fedora bugs

Findings from the Fedora 45 laptop (Wayland, .NET 10, system VLC 3.0.24, PipeWire), dev build, scratch data folders.
One entry per finding: steps, expected, actual, fix status. Branch: `fedora/fixes`.

Items 1 to 3 were fixed in commit `cd06f13` on `dev/v0.6.6` (pushed 2026-12-18, before the branch rule for this
session). Item 4 is fixed on this branch. The Windows session gets them with a normal `git pull`; nothing on `fedora/fixes` repeats them.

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

## 4. Stream volume does not follow the slider (PipeWire)

- **Found on:** Fedora (PipeWire 1.6, WirePlumber). Linux only.
- **Steps:** play a track in NullWave and set the volume to 10 %; leave NullWave. Start it again (it does not save its
  volume; the slider starts at 80 %), set the slider to 60 %, play a track. Look at
  `pactl list sink-inputs | grep Volume:` and the app's volume.
- **Expected:** the stream volume equals the slider (60 %).
- **Actual:** the slider said 60 %, the stream was at 10 % (-60 dB, near silence) for the whole session until the
  slider was moved. Measured: the same tone at -84 dB instead of about -35 dB.
- **Cause:** WirePlumber remembers one volume per application, under the key `application.id:org.VideoLAN.VLC`, which
  NullWave shares with a standalone VLC and with its own earlier sessions, and puts it back when a stream is created.
  LibVLC ignores a volume set to the value it already holds and never sends its own at stream creation.
- **Tried and dropped:** `PULSE_PROP=state.restore-props=false` (works, WirePlumber stops restoring) but the stream then
  starts at 100 % until the first push: measured a 250 ms burst at -21 dB instead of -63 dB at a 20 % slider.
- **Fix:** at the Playing event the volume is pushed with a one-step nudge (`PushVolume`), and again at 40, 80, 120, 160,
  200, 300, 400, 600 and 800 ms while the stream appears. Measured with a 10 % remembered value against a 20 % slider:
  the wrong level lasts about 100 ms, then the stream sits at the slider's value. **Fixed and verified.**
- **Still true:** the first 100 ms can play at the remembered volume. Saving NullWave's own volume between sessions
  (a setting, not Linux-only) would remove most mismatches; not done here.

## 5. Open: one UI stall at start

- **Steps:** start the dev build on an empty scratch folder; read the log.
- **Expected:** no hang line.
- **Actual:** `[UiHangDetector] UI thread was busy for 307 ms` right after start, before the first frame (a 1 s stall was
  seen on an earlier run). It happens while the main window is built (XAML load and JIT in a dev build); `PROJECT.md`
  records the same for the first Profile and Settings opens. Not reproduced in playback or later.
- **Status:** **open**, minor; probably not a bug (release builds are ReadyToRun). Check a release build.

## 6. Open: Orca does not read Avalonia apps

- Upstream: AvaloniaUI/Avalonia issue 22697 (reported on 12.1.5, Fedora 45, GNOME 51). The project is on 12.1.4.
- **Status:** **open**, not NullWave's code. Retest after an Avalonia upgrade.

## 7. Russian and Light theme: untranslated and clipped texts

Found on the Fedora laptop with Light theme and Language set to Russian. Not Linux-only; the code is shared, so the
Windows session owns the fix. Screens checked: Library, Albums, player bar, Settings > Audio, Settings > Maintenance,
Ctrl+K palette. All of those were otherwise fine (nothing clipped, plurals right: "2 трека", "5 треков").

**7a. Sidebar label cut off.**
- **Steps:** language Russian, default sidebar width (Normal), look at the Filters block.
- **Expected:** "Недавно добавленные" fits.
- **Actual:** the last letter is cut off at the sidebar's right edge. Every time.
- **Status:** fits on Windows since the sidebar work (seen 22-Dec-2026). Look once more on Fedora.

**7b. Dates and the "Local" chip stay English.**
- **Steps:** language Russian, open the library list.
- **Expected:** the Added column in Russian ("18 дек. 2026") and a Russian source name.
- **Actual:** "18 Dec 2026" and "Local". Cause: `TrackViewModel.cs:18` and `TrackDetailViewModel.cs:234`, `235`, `255` format
  dates with `"dd MMM yyyy"` and no culture, so the app's language is not used. `RelativeTimeConverter.cs:29` does pass a culture.
- **Status:** dates fixed 22-Dec-2026 (month names follow the app language); the "Local" chip is still open.

**7c. Slider units.**
- **Steps:** language Russian, Settings > Audio.
- **Expected:** "300 мс", "5 с".
- **Actual:** "300 ms", "5 s".
- **Status:** fixed in the code 22-Dec-2026, not yet seen on screen.

**7d. Switching language while the app runs leaves the sort box stale.**
- **Steps:** with the app open, change the language (Russian to English or back), look at the sort box above the list.
- **Expected:** it changes with everything else.
- **Actual:** it keeps the old language ("Date Added" after switching to Russian, "Дата добавления" after switching back)
  until the next start. Everything else updates.
- **Status:** fixed 22-Dec-2026 (sort names follow the language).

## 8. Tooling note (not a bug in the app)

The dev channel's `screenshot` leaves out the sidebar icons on Linux; the real window draws them. It can also catch a
page half switched (new header, old body): wait a second and take it again. In the first frame after start the player bar
shows an empty box where the volume and buttons go; it fills in when the app has loaded.

## Passed on Fedora, 2026-12-18 (for the record)

`dotnet build` 0 warnings; `dotnet test` 2068 of 2068; smoke test 77 of 77; mp3, flac and m4a play at the same level;
MPRIS play, pause, next, previous, seek, set position and volume over D-Bus; ReplayGain (a -6 dB tag plays exactly 6.0 dB
quieter); audiobook speed 1.5x and resume at the saved position after a restart; the Files page on Linux paths; Mono switches (about 0.5 to 2 s disturbance
when toggled during a track, none when a track starts with Mono on); equalizer toggle without a dropout; crossfade then
immediate Next without a freeze; Albums page, Rebuild, Ctrl+K.

On `dev/v0.6.6` at `c43bdde`: `dotnet test` 2097 of 2097; smoke test 77 of 77; album, artist and crossfade playback stay inside
their list (a 1.5 s track with a 5 s fade plays and the next follows); a removed file stays out of the library after a restart
and comes back with Rebuild (when the folder is a download folder; Rebuild does not scan the inbox folder); Light theme in Russian
for the pages listed in item 7.

## Not tested (needs a person or hardware)

Drag and drop from the file manager, listening by ear, output device switch (one sink here), keyring on real keys,
password backup and restore (file picker; the dev channel refuses password fields), Wipe everything (hold to confirm), pairing, the real AppImage, tar.gz, arm64
and the release workflow.
