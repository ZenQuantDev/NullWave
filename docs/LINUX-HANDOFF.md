# Linux / Fedora handoff (for the Windows session)

Written 2026-12-12 by the Claude Code session on the Fedora laptop. Read this first if you pick the work up on
Windows. It says what was done, what it changes on Windows, what to check, and what is left. The detailed
measurements are in [FEDORA-DEBUG-LOG.md](FEDORA-DEBUG-LOG.md); the original brief is [FEDORA-DEBUG.md](archive/FEDORA-DEBUG.md).

## 0. Newest: third pass, 2026-12-12 (read this first)

One commit after `29c69a8` ("fix: Mono start cuts, crossfade freeze, ..."), pushed. A one-page summary of all the
Fedora work is in [FEDORA-SUMMARY.md](FEDORA-SUMMARY.md).
`dotnet test tests/NullWave.Tests` 1544 of 1544 on Fedora. Details: the last section of
[FEDORA-DEBUG-LOG.md](FEDORA-DEBUG-LOG.md); results per test item: "Fedora agent run" in
[V0.6.6-MANUAL-TESTS.md](V0.6.6-MANUAL-TESTS.md).

**Shared code, unverified on Windows. Please check:**

1. **Mono** (`Services/Audio/VlcStereoDefault.cs`): turn Mono on, play two tracks. The log must say
   `VLC stereo default for new tracks: mono (applied)`. "not available" means `libvlccore` was not found by name; Mono
   still works but the two start cuts remain.
2. **Crossfade**: let a fade finish, press Next right away; no freeze, the next track plays.
3. **Queue**: double-click a queued song; it plays and leaves "Next up".
4. **Keys**: the new "Saved keys can't be read" warning should never appear on a normal Windows profile.
5. **Settings → Appearance** at the smallest width: the Background card is one column.

## 1. Status in one minute

- Branch `dev/v0.6.6`. **Everything described here is committed and pushed.** Build 0 errors,
  `dotnet test tests/NullWave.Tests` 1544 of 1544.
- Unverified on Windows: everything in section 0, the **output device** (`PlaybackService.EnsureOutputDevice`) and the
  **clean shutdown on SIGTERM/SIGHUP/SIGINT** (`App.RegisterTerminationSignals`). See sections 3 and 4.
- Owner rules still apply: one commit per push, all tests green first, no push without being asked, never touch
  `~/NullWaveDev` or any real data, never read or print keys or `.env`.

## 2. What happened, in order

| # | Work | Where | State |
|---|---|---|---|
| 1 | Equalizer was about 12 dB too quiet; fixed with a 12 dB VLC preamp offset | `Services/Audio/AudioSettings.cs` (`VlcPreampOffsetDb`, `VlcPreamp`) | pushed |
| 2 | Equalizer on/off dropped the sound: the equalizer is now installed once and never unset (flat when off) | `PlaybackService.ApplyEqualizerNow` | pushed |
| 3 | Mono never worked (`--audio-filter=mono` is ignored by VLC media players) and dropped audio; now uses the player stereo mode | `PlaybackService` (`MonoChannel`, `SetMono`, `EnsureMono`, `ApplyMono`) | pushed |
| 4 | Mono and the equalizer work together (the UI no longer disables one for the other) | `SettingsViewModel.Audio.cs`, `AudioTab.axaml`, locales | pushed |
| 5 | Secret Service check always said "unavailable" (probe was `secret-tool --version`, exit 2) | `Services/Security/SecretServiceProtector.cs` | pushed |
| 6 | A provider timeout marked a radio station Dead | `Services/Radio/RadioStreamHealer.cs` (`Unreachable`) | pushed |
| 7 | The same file's tags were read three times on import | new `Services/Metadata/LocalTagCache.cs` | pushed |
| 8 | `gpu=Unknown` on Linux | `Services/SmartSorting/HardwareDetector.cs` (`lspci -mm`) | pushed |
| 9 | Audio did not start on a Fedora with only `vlc-libs` (LibVLCSharp wants `libvlc.so`, only the dev package ships it) | new `Services/Audio/LinuxLibVlcResolver.cs`, called from `CreateNativeEngine` | pushed |
| 10 | AppImage had Velopack's placeholder icon and the Utility category | `build-release.ps1` (Linux pack step), new `packaging/linux/nullwave.{svg,png}` | pushed |
| 11 | Start-up log said `VLC → not found` on Linux | `StartupDiagnosticsService.GetVlcVersionAsync`, `LinuxLibVlcResolver.LibraryVersion` | pushed |
| 12 | **Saved audio output device ignored after a restart** | `PlaybackService.EnsureOutputDevice` | pushed (`41dad9c`) |
| 13 | **App died instantly on SIGTERM (logout, reboot, `systemctl stop`), losing settings from the last 2 s** | `App.axaml.cs` `RegisterTerminationSignals` | pushed (`41dad9c`) |
| 14 | Mono: two cuts at the start of every track | new `Services/Audio/VlcStereoDefault.cs`, `PlaybackService.NeedsMonoChange` | pushed |
| 15 | Window froze when a crossfade finished | `PlaybackService.CrossfadeToAsync`, `AbortCrossfade`, `Dispose` | pushed |
| 16 | "Loaded libvlc" repeated in the log | `LinuxLibVlcResolver.Load` | pushed |
| 17 | No warning when keyring-saved keys could not be read | `KeyStoreService.IsProtectorMissing`, locales | pushed |
| 18 | A song played from the queue stayed queued | `QueueViewModel.PlayNowCommand`, `QueueView.axaml.cs` | pushed |
| 19 | Background card squeezed at the smallest Settings width | `AppearanceWallpaperView.axaml(.cs)` | pushed |

A Windows-side commit landed in between (`1366b1c`, "preamp slider stops at +8 dB, equalizer works with Mono").
It builds on item 4; nothing conflicts.

## 3. What each change means for Windows

Most code is shared, so Windows is affected by the audio items. Please treat the audio items as **not yet verified
on Windows**.

| Item | Windows impact |
|---|---|
| 1, 2, 3, 4 (equalizer, Mono) | **Shared code.** VLC's equalizer module behaves the same on Windows, so the 12 dB offset applies there too. Mono through `SetChannel` is untested on Windows. Check both by ear and with the equalizer slider (the +8 dB cap in `1366b1c` is yours). |
| 5, 8, 9, 11 (Secret Service, GPU name, libvlc resolver, version line) | Linux only. Each is behind `OperatingSystem.IsLinux()` or a Linux branch. No Windows effect. |
| 6 (radio Dead on timeout) | Shared, platform-neutral. A timeout now gives `Skipped`, never `Dead`. |
| 7 (tag cache) | Shared. Cache key is path + modified time + size, successful reads only, 4096 entries. |
| 10 (AppImage icon) | Linux branch of `build-release.ps1` only. The Windows path is untouched, but run `./build-release.ps1 -Rid win-x64` once to confirm. |
| **12 (output device)** | **Shared code, runs on every platform.** `EnsureOutputDevice` runs on VLC's event threads (through `Task.Run`), compares `player.OutputDevice` with the saved id and calls `SetOutputDevice` again if it differs, at most 3 tries per playback start. On Windows the device ids and the audio output module differ from Linux's PulseAudio ids. **Test:** pick a non-default device in Settings, restart, play, and confirm the sound is on that device with no repeated glitches. If `OutputDevice` never equals the saved id on Windows, the 3-try cap stops it, but you would hear up to three output restarts at the start of each track. If that happens, compare ids with `ListAudioOutputs()` before changing anything. |
| 13 (signals) | Not registered on Windows (`OperatingSystem.IsWindows()` returns early). No Windows effect. |

## 4. Checklist for the Windows session

1. `git pull`, then `dotnet build` and `dotnet test tests/NullWave.Tests` (expect 1544 green).
2. Output device: see row 12 above.
3. Equalizer: toggle on and off while playing, no silence; flat equalizer is at the same level as off; Mono plus the
   equalizer; move the preamp slider (cap +8 dB).
4. `./build-release.ps1 -Rid win-x64` still produces Setup.exe, Portable.zip and the update feed.
5. Update `CHANGELOG.md` section "0.6.6 - unreleased draft" if wording needs the owner's style. The Linux entries were
   added under "Fixed".

## 5. Linux packaging facts (so nobody has to rediscover them)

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
- The arm64 build is genuine aarch64 and its checksums verify, but it was **never run** (no ARM machine, no qemu).
- The app icon is the in-app logo (Material "Waveform" glyph on the default accent gradient, 512 px), generated from
  the vector in `packaging/linux/nullwave.svg`. There is still no `.ico` for Windows (open point since before).

## 6. What was checked and found fine (no change needed)

Downloads (yt-dlp, a YouTube clip downloaded and played), ReplayGain (a -6 dB tag plays about 5 dB quieter in Track
mode), pure X11 session (renders), non-dev build (`dotnet run` without `--dev`: no dev channel, MPRIS and libvlc fine),
radio streams (local and KEXP; leaving a stream took about 30 ms in three rounds, so the "stop took 1.6 s" line from
the user's log was **not reproduced**; it runs off the UI thread anyway).

## 7. Still open

| Priority | Item |
|---|---|
| 1 | Run the Windows checklist in section 4: items 1 to 4 and 12 (shared audio code) have not been tried on Windows. |
| 2 | **Dropping a file onto the window: still to be tried by hand** (queue reordering by drag works). X11 harness: inconclusive. In an Ubuntu container with Xvfb and openbox, a GTK drop target received a dragged file, NullWave's window advertises XDND, but no drag event reached `MainWindow.OnGlobalDragOver` and nothing imported. Could be the virtual setup or a real gap. Try from a real file manager first. If it fails: Avalonia 12.1.4 `DataTransfer` on X11, `OnGlobalDragOver` calls `TryGetFiles()` and may need to accept by format instead of by data. |
| 3 | Live device switch: the maintainer confirmed the output device works; switching from the dropdown during a track was not measured. |
| 4 | Run the release workflow with `workflow_dispatch` to cover the arm64 runner and the real workflow; later test the update through a real tagged prerelease. |
| 5 | A live Mono switch cuts about 0.55 s twice (VLC restarts its output). Known VLC 3 limit; tracks that start with Mono already on have no cut. |
| 6 | Not tested anywhere: pairing between two real machines (LAN, then Tailscale), tray icon (the app has none), sound quality by ear, keys migrating to the Linux keyring on real keys, X11 on a real (not virtual) desktop. |

## 8. Things learned the hard way (VLC 3, PipeWire, the harness)

- Setting or unsetting an equalizer changes `audio-filter`, which restarts VLC's PulseAudio output (about 0.5 s of
  silence). Changing preamp and bands on an installed equalizer does not. Hence "install once, never unset".
- VLC's equalizer output is `preamp x (0.25 x in + bands)`: a flat equalizer is -12 dB without the offset.
- `--audio-filter=mono` never works in a media player; `SetChannel((AudioOutputChannel)7)` does.
- A device or stereo mode set before a player has an audio output is forgotten when VLC creates that output.
  Re-apply it while the player plays (this is items 3 and 12).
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

## 9. Environment of the Fedora machine

Fedora 45 Workstation, Wayland, .NET 10.0.15, system VLC 3.0.24 (libs in `/usr/lib64`), PipeWire 1.6.12 with its
PulseAudio server, Intel Iris Xe, `gh` 2.104 logged in over HTTPS. Not installed system-wide: `pwsh`, `vpk` (installed
as a user-level dotnet tool), `appimagetool`, `playerctl`. `ffmpeg`, `parec`, `secret-tool`, `lspci` and a repaired
`yt-dlp` are present.
