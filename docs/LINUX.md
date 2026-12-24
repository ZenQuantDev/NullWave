# Linux and Fedora

Facts about NullWave on Linux: packages, sound, the test tools, known limits and what is still open. Bugs and test results: [FEDORA-BUGS.md](FEDORA-BUGS.md). What to test before 0.7.0: [FEDORA-CHECKLIST-0.7.0.md](FEDORA-CHECKLIST-0.7.0.md).
The work logs of December 2026 are in git: `git show d6c77f2:docs/LINUX.md`.

## Packages

- Linux builds come from `build-release.ps1 -Rid linux-x64|linux-arm64` (PowerShell + Velopack `vpk` 1.2.161, the
  version in `Directory.Packages.props`). It publishes self-contained ReadyToRun, deletes the bundled Windows `libvlc`
  (Linux uses the system VLC), packs the AppImage with `vpk pack --channel linux|linux-arm64`, makes the portable
  `tar.gz`, copies the update feed and writes `SHA256SUMS-<rid>.txt`. **Never rename a channel.**
- Run end to end on Fedora 45 for both RIDs: exit 0, checksums verify, AppImage has the icon and category
  `AudioVideo;Audio;Player;Music`. `pwsh` is not in Fedora's repos: use the tarball from the PowerShell GitHub release.
- Self-update was proven with a throwaway copy (update source pointed at a local folder, versions 0.6.6 and 0.6.7):
  the AppImage found, downloaded and applied the update, replaced itself and relaunched. **No 0.6.7 exists in the
  repo.** The real GitHub feed is still untested.
- The x64 AppImage runs on Ubuntu 24.04 (container, only `libvlc5`) and on a Fedora with no libvlc symlinks. An
  AppImage needs FUSE 2 (`fuse-libs` on Fedora, `libfuse2` on Ubuntu 22.04+) or `--appimage-extract-and-run`.
- The arm64 build is genuine aarch64 and its checksums verify, but it was only run on GitHub's ARM64 machine (24-Dec-2026: tar.gz, all 77 smoke steps, no song played, AppImage not tried).
- The app icon is the NullWave logo (Graphite squircle, capsule wave, Swell water lines, 512 px). Everything is made by
  `node tools/logo/make-logo.mjs` into `Assets/Logo/` (svg, png sizes, `.ico`, `.icns`) and `packaging/linux/`.
  The Windows exe carries `Assets/Logo/nullwave.ico`.

## Things learned the hard way (VLC 3, PipeWire, the test tools)

- Setting or unsetting an equalizer changes `audio-filter`, which restarts VLC's PulseAudio output (about 0.5 s of
  silence). Changing preamp and bands on an installed equalizer does not. Hence "install once, never unset".
- VLC's equalizer output is `preamp x (0.25 x in + bands)`: a flat equalizer is -12 dB without the offset.
- `--audio-filter=mono` never works in a media player; `SetChannel((AudioOutputChannel)7)` does.
- A device or stereo mode set before a player has an audio output is forgotten when VLC creates that output.
  Re-apply it while the player plays (`EnsureMono`, `EnsureOutputDevice`).
- Moving a VLC stream to another sink makes PipeWire/WirePlumber remember that target for VLC streams. After a test
  with a virtual sink, play once on the real output before removing the sink, or later runs go to the wrong place.
- SIGTERM used to end the process with exit code 143 and no shutdown at all; an instance "vanishing" with a log that
  just stops is that, not a crash.
- Dev control channel: one client at a time. A second client hangs while the MCP server holds the pipe. The
  `nullwave-dev` MCP tools worked on Linux; the dev `exit` command writes an `AppExit` log line.
- Shell quoting: the repo path has a space ("Coding Projects"); pass `-p:OutDir="$PWD/..."` quoted.
- Measuring audio without ears: record the sink monitor with `parec -d <sink>.monitor --format=s16le --rate=48000
  --channels=2 --raw`, then compute RMS per 0.5 s window (dB) and, for Mono, the mean |L-R|. Silence is below -80 dB.
  The scripts lived in a temporary folder and were not added to the repo.
- Testing in a clean-Fedora layout without root: `unshare -Urm` with a tmpfs that hides `/usr/lib/libvlc*.so*`.
- A fresh scratch home shows the Welcome and What's New windows over the main window: set
  `{"HasCompletedOnboarding": true, "LastSeenVersion": "<current>"}` in its `prefs.json` first.

## Known limits

- Switching Mono while a track plays cuts about 0.55 s twice (VLC 3 restarts its output). A track that starts with Mono already on has no cut.
- That start in Mono uses `config_PutInt` in libvlccore (`VlcStereoDefault`), which belongs to VLC's plugin interface, not to libvlc. If it is missing, Mono works but the two cuts remain.
- The equalizer stays in the sound path when it is off: within 0.05 dB of off, not bit-exact.
- `LocalTagCache` can return old tags if a file is changed in place with the same size and time.
- The dev channel's `screenshot` leaves out what is inside a box with a shadow on a scaled screen; the real window draws it (FEDORA-BUGS 8 and 15).
- After a crash or `kill -9` one `yt-dlp` may stay behind.

## Still open

- **Dropping a file onto the window: still to be tried by hand** (queue reordering by drag works). X11 harness: inconclusive. In an Ubuntu container with Xvfb and openbox, a GTK drop target received a dragged file, NullWave's window advertises XDND, but no drag event reached `MainWindow.OnGlobalDragOver` and nothing imported. Could be the virtual setup or a real gap. Try from a real file manager first. If it fails: Avalonia 12.1.4 `DataTransfer` on X11, `OnGlobalDragOver` calls `TryGetFiles()` and may need to accept by format instead of by data.
- **Inbox:** copy a large mp3 or an album into the watched folder with the file manager: nothing appears until the copy is done (4 s quiet), then one track per file with the right length. Only a slow copy by command was tried.
- **Media widget:** the GNOME or KDE widget shows NullWave with its logo (AppImage). Not seen yet.
- Moving saved keys from the machine-derived key into the keyring, on real keys. X11 on a real desktop (only a virtual one was tried). Sound quality by ear. Playing a song on arm64, and the arm64 AppImage.
- The update from the real GitHub feed (possible once 0.7.0 is published).

There is no Download button for a track, only the retry action on a failed download. Decided 24-Dec-2026: it gets one (0.7.1, `ROADMAP.md`).

## The Fedora laptop

Fedora 45 Workstation, GNOME on Wayland, .NET 10, system VLC 3.0.24 (libs in `/usr/lib64`), PipeWire 1.6.12 with its PulseAudio server, Intel Iris Xe, `gh` logged in over HTTPS.
In the user account, not system-wide: `pwsh` (`~/.local/bin`), `vpk` (dotnet tool). Not installed: `appimagetool`, `playerctl` (use `busctl --user`). `ffmpeg`, `parec`, `secret-tool`, `lspci` and `yt-dlp` are there.
