# Linux and Fedora

> Merged from separate files on 14-Dec-2026. Contents:

- [Linux / Fedora handoff (for the Windows session)](#linux--fedora-handoff-for-the-windows-session)
- [Fedora work: the whole picture](#fedora-work-the-whole-picture)
- [Fedora debugging log (2026-12-11)](#fedora-debugging-log-2026-12-11)

---

## Linux / Fedora handoff (for the Windows session)

Written 2026-12-12 by the Claude Code session on the Fedora laptop. Read this first if you pick the work up on
Windows. It says what was done, what it changes on Windows, what to check, and what is left. The detailed
measurements are in [FEDORA-DEBUG-LOG.md](#fedora-debugging-log-2026-12-11); the original brief is FEDORA-DEBUG.md.

### 0. Newest: third pass, 2026-12-12 (read this first)

One commit after `29c69a8` ("fix: Mono start cuts, crossfade freeze, ..."), pushed. A one-page summary of all the
Fedora work is in [FEDORA-SUMMARY.md](#fedora-work-the-whole-picture).
`dotnet test tests/NullWave.Tests` 1544 of 1544 on Fedora. Details: the last section of
[FEDORA-DEBUG-LOG.md](#fedora-debugging-log-2026-12-11); results per test item: "Fedora agent run" in
[v066 manual tests still to run](TESTING.md#v066-manual-tests-still-to-run).

**Shared code, unverified on Windows. Please check:**

1. **Mono** (`Services/Audio/VlcStereoDefault.cs`): turn Mono on, play two tracks. The log must say
   `VLC stereo default for new tracks: mono (applied)`. "not available" means `libvlccore` was not found by name; Mono
   still works but the two start cuts remain.
2. **Crossfade**: let a fade finish, press Next right away; no freeze, the next track plays.
3. **Queue**: double-click a queued song; it plays and leaves "Next up".
4. **Keys**: the new "Saved keys can't be read" warning should never appear on a normal Windows profile.
5. **Settings → Appearance** at the smallest width: the Background card is one column.

### 1. Status in one minute

- Branch `dev/v0.6.6`. **Everything described here is committed and pushed.** Build 0 errors,
  `dotnet test tests/NullWave.Tests` 1544 of 1544.
- Unverified on Windows: everything in section 0, the **output device** (`PlaybackService.EnsureOutputDevice`) and the
  **clean shutdown on SIGTERM/SIGHUP/SIGINT** (`App.RegisterTerminationSignals`). See sections 3 and 4.
- Owner rules still apply: one commit per push, all tests green first, no push without being asked, never touch
  `~/NullWaveDev` or any real data, never read or print keys or `.env`.

### 2. What happened, in order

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

### 3. What each change means for Windows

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

### 4. Checklist for the Windows session

1. `git pull`, then `dotnet build` and `dotnet test tests/NullWave.Tests` (expect 2514 green on Fedora, 23-Dec).
2. Output device: see row 12 above.
3. Equalizer: toggle on and off while playing, no silence; flat equalizer is at the same level as off; Mono plus the
   equalizer; move the preamp slider (cap +8 dB).
4. `./build-release.ps1 -Rid win-x64` still produces Setup.exe, Portable.zip and the update feed.
5. Update `CHANGELOG.md` section "0.6.6 - unreleased draft" if wording needs the owner's style. The Linux entries were
   added under "Fixed".

### 5. Linux packaging facts (so nobody has to rediscover them)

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
- The app icon is the NullWave logo (Graphite squircle, capsule wave, Swell water lines, 512 px). Everything is made by
  `node tools/logo/make-logo.mjs` into `Assets/Logo/` (svg, png sizes, `.ico`, `.icns`) and `packaging/linux/`.
  The Windows exe carries `Assets/Logo/nullwave.ico`.

### 6. What was checked and found fine (no change needed)

Downloads (yt-dlp, a YouTube clip downloaded and played), ReplayGain (a -6 dB tag plays about 5 dB quieter in Track
mode), pure X11 session (renders), non-dev build (`dotnet run` without `--dev`: no dev channel, MPRIS and libvlc fine),
radio streams (local and KEXP; leaving a stream took about 30 ms in three rounds, so the "stop took 1.6 s" line from
the user's log was **not reproduced**; it runs off the UI thread anyway).

### 7. Still open

| Priority | Item |
|---|---|
| 0 | **Inbox on Linux (18-Dec):** copy a large mp3 or an album into the watched folder with the file manager and with `cp`: nothing appears until the copy is done (4 s quiet), then one track per file with the right length. Unit-tested only. |
| 0 | **MPRIS icon (18-Dec):** `DesktopEntry` is `nullwave-url` and that file is now visible and has the logo as `Icon=` (it was NoDisplay with no icon). Unverified with a real AppImage: start it, then check `~/.local/share/applications/nullwave-url.desktop`, `~/.local/share/icons/hicolor/256x256/apps/nullwave.png`, and that the GNOME or KDE media widget shows NullWave with the logo. NullWave now also appears in the app menu. |
| 1 | Run the Windows checklist in section 4: items 1 to 4 and 12 (shared audio code) have not been tried on Windows. |
| 2 | **Dropping a file onto the window: still to be tried by hand** (queue reordering by drag works). X11 harness: inconclusive. In an Ubuntu container with Xvfb and openbox, a GTK drop target received a dragged file, NullWave's window advertises XDND, but no drag event reached `MainWindow.OnGlobalDragOver` and nothing imported. Could be the virtual setup or a real gap. Try from a real file manager first. If it fails: Avalonia 12.1.4 `DataTransfer` on X11, `OnGlobalDragOver` calls `TryGetFiles()` and may need to accept by format instead of by data. |
| 3 | Live device switch: the maintainer confirmed the output device works; switching from the dropdown during a track was not measured. |
| 4 | Run the release workflow with `workflow_dispatch` to cover the arm64 runner and the real workflow; later test the update through a real tagged prerelease. |
| 5 | A live Mono switch cuts about 0.55 s twice (VLC restarts its output). Known VLC 3 limit; tracks that start with Mono already on have no cut. |
| 6 | Not tested anywhere: pairing between two real machines (LAN, then Tailscale), tray icon (the app has none), sound quality by ear, keys migrating to the Linux keyring on real keys, X11 on a real (not virtual) desktop. |

### 8. Things learned the hard way (VLC 3, PipeWire, the harness)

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

### 9. Environment of the Fedora machine

Fedora 45 Workstation, Wayland, .NET 10.0.15, system VLC 3.0.24 (libs in `/usr/lib64`), PipeWire 1.6.12 with its
PulseAudio server, Intel Iris Xe, `gh` 2.104 logged in over HTTPS. Not installed system-wide: `pwsh`, `vpk` (installed
as a user-level dotnet tool), `appimagetool`, `playerctl`. `ffmpeg`, `parec`, `secret-tool`, `lspci` and a repaired
`yt-dlp` are present.

---

## Fedora work: the whole picture

Summary of everything Claude Code did on the Fedora 45 laptop up to 12-Dec-2026, on branch `dev/v0.6.6`. Short on
purpose; the detail is in [LINUX-HANDOFF.md](#linux--fedora-handoff-for-the-windows-session) (what it means for Windows),
[FEDORA-DEBUG-LOG.md](#fedora-debugging-log-2026-12-11) (measurements) and
[v066 manual tests still to run](TESTING.md#v066-manual-tests-still-to-run) (result per test item). No version was bumped and nothing was released.

### Fixed

| Area | Problem, now fixed |
|---|---|
| Equalizer | A flat equalizer played about 12 dB quieter than off. Switching it on or off cut the sound. |
| Mono | It never produced mono. It now works, together with the equalizer. Tracks start in mono with no cut. |
| Output device | The saved device was ignored after a restart. |
| Crossfade | The window froze for up to a second when a fade finished. |
| Queue | A song played from the queue stayed queued and played again. |
| Shutdown (Linux) | Logout, reboot or Ctrl+C killed the app at once and lost the last settings. |
| Start-up (Linux) | No sound with only `vlc-libs` installed; the log said "VLC not found"; "Loaded libvlc" repeated dozens of times. |
| Keys (Linux) | The keyring was never detected. No warning when keyring-saved keys could not be read. |
| Radio | A directory timeout marked a station dead. |
| Local files | Tags were read three times per import. |
| Hardware label (Linux) | The graphics card showed as "Unknown". |
| AppImage | Placeholder icon and wrong menu category. |
| Settings → Appearance | The Background card was squeezed at the smallest window width. |

### Checked and working

- Build, unit tests (1544 of 1544), and both Linux packages (`linux-x64`, `linux-arm64`) built with verified checksums.
- The x64 AppImage starts on Fedora and on Ubuntu 24.04 (container); Velopack self-update with a throwaway version.
- Downloads, ReplayGain, radio streams, a pure X11 session, a non-dev build.
- Most of the v0.6.6 manual list: recent images, cover inside files, plugin install/reload/uninstall, export, repair
  paths, backup, audiobooks, Russian headers, missing cover, Reset appearance, effects tier, unknown-track backfill.
- By the maintainer by ear and hand: output device, equalizer and Mono while playing, queue drag and drop.

### Still open

| What | Why |
|---|---|
| Windows check of the shared audio and queue changes | Not possible here; list in LINUX-HANDOFF sections 0 and 4. |
| Drop a file from the file manager onto the window | Needs a person; an X11 test harness was inconclusive. |
| Queue drag handle, tooltip corners | Need a real pointer. |
| High contrast | Windows setting. |
| Offline scrobbling | Needs an account. (Pairing between two machines passed 23-Dec-2026: [FEDORA-BUGS.md](FEDORA-BUGS.md).) |
| Playlist import with "prevent duplicates" off, slow artist photo source | Not run. |
| arm64 build | Built, never run (no ARM machine). |
| Release workflow, update through the real GitHub feed | Not run. |

### To decide

- "Export to folder" exists but no menu item or button calls it.
- There is no Download button for a track; only the retry action on a failed download (the changelog mentions clicking
  Download twice).
- Queue drag animations could be better (maintainer's note; not changed).

### Known limits and risks

- Switching Mono while a track plays cuts about 0.55 s twice (VLC 3 restarts its output).
- The Mono start fix calls `config_PutInt` in libvlccore, which is part of VLC's plugin interface rather than libvlc.
- One unexplained 1 s stall during app start.
- The dev channel's `screenshot` leaves out what is inside a box with a shadow on a scaled screen; the real window draws it (FEDORA-BUGS 8 and 15).

---

## Fedora debugging log (2026-12-11)

Work done from `docs/archive/FEDORA-DEBUG.md` on the Fedora laptop. Branch `dev/v0.6.6`, starting at `3a96a22`.
Everything is pushed in several commits (the last, `41dad9c`, holds the output-device and shutdown-signal fixes of the final sections). Overview for the Windows session: [LINUX-HANDOFF.md](#linux--fedora-handoff-for-the-windows-session). Machine: Fedora 45, Wayland, .NET 10.0.15, system VLC 3.0.24, PipeWire 1.6.12 with its
PulseAudio server, Intel Iris Xe.

### Summary

| Item | Outcome |
|---|---|
| Build and tests at start | Passed, no Linux-only failure (1489 tests) |
| (b) Equalizer about 12 dB quieter | Reproduced, **fixed** |
| (a) Equalizer on/off drops audio | Partly reproduced (about 0.5 s gap, no stall until seek), **fixed** |
| (c) Mono toggle dropout | Reproduced, **fixed**. Mono never worked; it now does |
| Secret Service check always failing | Found, **fixed** |
| Provider timeout marks a station Dead | Found, **fixed** |
| Same file's tags read three times | Found, **fixed** |
| `gpu=Unknown` on Linux | Found, **fixed** |
| UI stalls (Profile 910 ms, Settings 981 ms) | Reproduced, **not fixed** (no cause found) |
| Slow stop leaving a radio stream | **Not reproduced** |
| Final state | Build 0 errors, 1544 of 1544 tests pass (after the later passes below) |
| Later passes (below) | libvlc lookup without symlinks, AppImage icon/category, output device, SIGTERM shutdown: all **fixed**; drag and drop **inconclusive** |

### How it was measured

- Test audio: two real tracks copied from `~/Music` (originals only read), generated tones at 100 Hz, 1 kHz and 8 kHz,
  and pink noise. A scratch data folder was used throughout. `~/NullWaveDev` was not touched and `.env` and key values
  were not read.
- Sound was recorded from the sink monitor with `parec` (48 kHz, s16le) and analysed with a small Python script:
  RMS level per window, silent windows below -80 dB, and mean |L-R| to tell stereo from mono.
- App control: first the `nullwave-dev` MCP tools, then a script on the dev pipe (the pipe allows one client, so the
  two cannot be used at once). VLC `-vv` logs were used temporarily and reverted.
- Nothing was judged by ear. Everything is from recordings and logs.

### Step 1: build and test

`dotnet build`: 0 errors, 1 warning (CS0649 in `PluginFixTests.cs:195`, not Linux-specific).
`dotnet test tests/NullWave.Tests`: 1489 of 1489 passed.

### Step 2: audio bugs

#### (b) Equalizer 12 dB quieter

- Cause (VLC 3 source, as in the brief): the equalizer module outputs preamp x (0.25 x input + bands). The 0.25 is
  -12 dB and the module's own default preamp is +12 dB, but a native equalizer starts at 0 dB.
- Measured, flat equalizer against equalizer off, same position, volume 100:

  | Signal | Before | After fix |
  |---|---|---|
  | 100 Hz tone | -12.04 dB | -0.04 dB |
  | 1 kHz tone | -12.05 dB | -0.04 dB |
  | 8 kHz tone | -12.04 dB | -0.05 dB |
  | Pink noise | -12.04 dB | -0.04 dB |
  | Music (two tracks, three positions) | n/a | -0.04 to -0.05 dB |

- Early comparisons on music read +3 dB and -6 dB, but those came from different segments or a changing baseline. The
  controlled A/B above is the result to trust.
- Preamp is exact: user +6 dB gives +6.00 dB. Flat does not clip more than equalizer off (the tracks are already hot
  masters). A +6 dB preamp clipped 84405 samples against 1952 with the equalizer off.
- Change: `AudioSettings.VlcPreamp(user) = min(20, 12 + clamp(user))`, used in `PlaybackService.ApplyEqualizerNow`.
  The preamp shown to the user is unchanged. 7 test cases.

#### (a) Equalizer on/off drops audio

- Hypothesis in the brief (silent until a seek): **not confirmed**. Playback recovers by itself.
- Measured: each on or off gave about 0.5 s of digital silence, then a second short gap about 1 s later. Rapid on/off/on
  gave about 1.25 s in total. The position kept advancing, so that music is lost.
- Log lines at the toggle: `restart requested (1)` -> `cannot move sink input: Invalid argument` -> `restarting
  output...` -> `cannot synchronize start` -> `deferring start (~1.1 s)` -> `playback way too early (-548540):
  playing silence` -> `inserting 26329 zeroes`.
- Causes ruled out: output module is `pulse` (PipeWire's Pulse server); the equalizer enabled before play has no gap
  (only the level problem); `SetOutputDevice` on every change causes no restart; preamp and band changes with the
  equalizer already installed cause no restart.
- Change: the equalizer is installed once and "off" means flat at VLC's neutral preamp; it is never unset.
  A held-back (non-dev) build installs nothing unless asked (`leaveFilters`).
- Result: no silent windows across on/off/on/off/on, and the only `restart requested` lines are the two at engine
  start. Flat is +0.01 dB against off after the change.
- Not tried: a tiny seek after the toggle. It was not needed and would add a second gap.

#### (c) Mono toggle

- Reproduced the same dropout: equalizer on, then Mono on gave two gaps (11.25 s and 12.25 s in the recording).
- Bigger finding: **Mono never worked in the app.** With `--audio-filter=mono` (at start or live) the output stayed
  stereo (mean |L-R| about 2000 to 2700). The args did reach LibVLC (checked by printing them), but VLC never looks up
  the `mono` filter inside a media player. Plain `cvlc` with the same option does load it.
- With Mono toggled live and no equalizer ever set: no dropout and no effect (matches the brief).
- Tested alternative: `SetChannel` with libvlc value 7 ("mono"; LibVLCSharp has no name for it). |L-R| fell to 0.0
  while on and returned to stereo when off.
- First attempt cached "applied" per player; it lost Mono on the next track because VLC can recreate the output.
  Final code asks the player for its actual channel on each position update, off VLC's event thread (one task at a
  time), and applies it live.
- Verified with |L-R| = 0: live toggle; Mono set before start; track change; seek; crossfade into player B. No silent
  windows after start. A live toggle still costs about 0.9 s of silence (VLC restarts the output).
- Change: `PlaybackService.SetMono`, `EnsureMono`, `ApplyMono`; the `--audio-filter=mono` start option removed from
  `AudioSettings.EngineArgs`; test updated to assert it is gone; stale comment removed in `Preferences.cs`.

#### Other results from the brief's checklist
- Which output VLC picked: `pulse`. `--aout=pulse` was not compared, since the default already is pulse.
- Whether it also happens on Windows: not testable here.

### Step 3: items from the user's Fedora log

1. **`secret-tool` check failed (exit 2).** `secret-tool` has no `--version`; it prints usage and exits 2, so
   `SecretServiceProtector.IsAvailable` was always false. The keyring works (a store/lookup/clear round trip with a
   dummy value succeeded against `oo7-daemon`). Result: keys fell back to the machine-derived key, and the log said
   `No OS secret store: this identity lasts only until NullWave closes`. The user is told through the API Keys tab
   notice and a start-up toast only when saved keys exist.
2. **`Play took 1625 ms: stop=`.** Not reproduced (the radio stream could not be started, see step 4). By code
   reading, `Stop()` runs in `Task.Run` under `_playLock` (`PlaybackService.cs`), not on the UI thread; it delays the
   next track by about the stop time.
3. **UI stalls.** Reproduced: 910 ms opening Profile, 981 ms opening Settings, 300 to 650 ms at every start. The log
   does not say where the time goes.
4. **`Classic Vinyl HD` marked Dead.** Confirmed by code. `ProviderCaller` returns the fallback (null) on a timeout, and
   `RadioStreamHealer.Classify(track, null)` returns Dead. The plugin returns null only for a real 404 and throws on
   errors, so the two cases can be told apart.
5. **Repeated `Local file tags read`.** The same files read again, not duplicate entries. Bursts of three reads in the
   same millisecond per file, from `Maintenance.cs:339` and `:403`, `Sync.cs:51`, `MetadataHelpers.cs:20`, and the
   import paths.
6. **`gpu=Unknown`.** `DetectLinuxGpuVendors` read only the vendor id. `lspci -mm` has the name.
7. **Log clean-up after the pull.** No stack-trace lines (0 found), no key-access lines at Information. The
   `Registered plugin` lines (126 in a `--dev` log) and a `Plugin ... accessed API key` line appear at DEBUG only.

### Step 3 fixes (applied after approval)

| # | Change | Files |
|---|---|---|
| 1 | Probe with `lookup application dev.nullwave.keystore purpose availability-probe`; available when exit 0, or exit 1 with empty stderr and no timeout | `Services/Security/SecretServiceProtector.cs` |
| 2 | `RadioStreamHealer.Unreachable` sentinel passed as the `ProviderCaller` fallback; `Classify` gives Skipped for it | `Services/Radio/RadioStreamHealer.cs` |
| 3 | `LocalTagCache` keyed by path, modified time and size; stores successful reads only; capped at 4096 entries; used by both tag readers | `Services/Metadata/LocalTagCache.cs` (new), `LocalMetadataFetcher.cs`, `MetadataService.cs` |
| 4 | `lspci -mm` parsed for the first VGA, 3D or Display controller, with the brand prefixed | `Services/SmartSorting/HardwareDetector.cs` |

Checks in the real app: no secret-store warnings at start and an empty problems list; a fresh import read once instead
of three times; log now reads `gpu=Intel Iris Xe Graphics`. Fix 2 is unit-tested only.

### Step 4: Linux checks

| Check | Result |
|---|---|
| Local playback | Works |
| Crossfade | Works, with Mono on and no gaps |
| MPRIS (`org.mpris.MediaPlayer2.NullWave`) | PlayPause, Next, Previous, Pause, Seek, Volume get/set, metadata with art all work (checked with `busctl`). `playerctl` is not installed. |
| Themes (Light/Dark), wallpaper scenes (aurora, dusk, bloom), File Browser, Settings > Audio | Rendered, 0 problems logged |
| yt-dlp | `~/.local/bin/yt-dlp` was a broken pip wrapper (module missing). `pip install --user yt-dlp` fixed it (2026.12.06); start-up now detects it |
| Downloads | **Not tested.** A Downloader Terms dialog (Accept/Decline) is waiting; accepting legal terms is the user's call |
| Radio | **Not tested in the app.** The Radio page lists only saved stations and Radio Browser returned 503. The Lofi stream itself answers (HTTP 302 to the edge host) and VLC opens it. A stream imported as a library item never started |
| ReplayGain, output device switch, speed, sleep timer | Not tested |
| Drag and drop, tray and close behaviour, wallpapers from files | Not tested (need a person) |
| X11 versus Wayland | Only Wayland (`wayland-0`) |
| Pairing with the Windows PC | Not tested |
| Unexplained | The app exited cleanly (`Shutting down plugin...`) at 22:20:57, the moment a 20 s `cvlc` stream test ended. No cause found; not reproduced |

#### `nullwave-dev` tools on Linux
They worked: `launch` (builds into `bin/mcp`), `ping`, `state`, `import_url`, `list_tracks`, `play`, `set_setting`,
`logs` and `exit`; the pipe worked (it is a Unix socket under `/tmp/CoreFxPipe_*`). Limits found: one client at a time,
so a script and the MCP server cannot share the pipe; `set_setting` cannot change the equalizer preset (not a simple
property); `import_url` with a stream URL adds a library entry rather than playing it.

### Files changed

Modified: `Models/Settings/Preferences.cs`, `Services/Audio/AudioSettings.cs`, `Services/Audio/PlaybackService.cs`,
`Services/Metadata/LocalMetadataFetcher.cs`, `Services/Metadata/MetadataService.cs`, `Services/Radio/RadioStreamHealer.cs`,
`Services/Security/SecretServiceProtector.cs`, `Services/SmartSorting/HardwareDetector.cs`,
`ViewModels/Shell/MainViewModel.Integration.cs`, `tests/NullWave.Tests/AudioSettingsTests.cs`,
`tests/NullWave.Tests/RadioStreamHealerTests.cs`, `tests/NullWave.Tests/SecretServiceProtectorTests.cs`.

New: `Services/Metadata/LocalTagCache.cs`, `tests/NullWave.Tests/LocalTagCacheTests.cs`,
`tests/NullWave.Tests/LspciGpuNameTests.cs`, this log.

Test count: 1489 at start, 1510 at the end (21 new cases).

Outside the repo: `pip install --user yt-dlp` (user site only). Scratch data, recordings and scripts are in the session
scratchpad and can be deleted.

### Not tested

Real radio playback and the slow stop; downloads; ReplayGain; output device switching; drag and drop; tray and close;
X11; pairing; a release (non-dev) build with the audio features held back; the keys migration from the machine-derived
key into the keyring on real keys; sound quality by ear.

### Risks

- The neutral equalizer is always in the audio path in dev mode: within 0.05 dB of off, not bit-exact.
- A positive preamp now clips hot masters more, as on any equalizer (the old -12 dB masked it).
- A live Mono toggle still drops about 0.9 s of audio. Player B may glitch briefly if it starts while Mono is on.
- The Secret Service fix creates "NullWave keystore master key" in the user's keyring on first key save, and moves keys
  stored with the machine-derived key into it on the next launch. Untested on real keys.
- `LocalTagCache` can return old tags if a file is changed in place with the same size and modified time.
- Effects label in Settings > Appearance now includes the GPU name on Linux.

### Open points and proposals

- Decide whether `Registered plugin` and key-access debug lines should be quieter in `--dev`.
- Commit plan when approved: one commit per topic (equalizer level, equalizer toggle and Mono, Secret Service, radio
  healer, tag cache, GPU name), no AI lines.

### Follow-up (same day, after the push)

- **UI stalls explained, no change.** Timed with `StepTimer` around window creation: the first Profile open took 339 ms
  (construction 155 ms, layout and show 150 ms), Settings 295 ms; the second Profile open took 105 ms. It is first-use
  XAML load and JIT in a dev build. Linux release builds are already ReadyToRun (`build-release.ps1`). The temporary
  timing code was removed.
- **Mono and the equalizer now work together** (measured, Myth at 40 s, volume 100): mono with the equalizer off has
  L-R 0; mono with a -6 dB preamp is -6.00 dB with L-R 0; mono with a flat equalizer is +0.00 dB with L-R 0; stereo with
  a flat equalizer is unchanged. So the Settings switch is no longer greyed out under Mono, the "Off while Mono audio is
  on" note and its two strings are removed, and `ApplyLiveAudioSettings` no longer turns the equalizer off for Mono.
- **Not changed, still open:** the slow stop when leaving a radio stream (not reproduced) and the clean app exit during
  the `cvlc` stream test (no cause found).

### Leftovers pass (after the Linux packaging work)

| Item | Result |
|---|---|
| Slow stop leaving a radio stream | **Not reproduced.** Local endless stream and the real KEXP stream: the next track starts about 30 ms after the command, three rounds. `StartTrack` already runs off the UI thread. No code change. |
| Unexplained clean exit | Explained in the old log: no `AppExit` line, so it was an outside stop signal (most likely my own `kill` in a test script), not an app fault. |
| Downloads | Works. A YouTube clip downloaded through yt-dlp in about 5 s with metadata and played. (The consent had been accepted in the scratch home.) |
| ReplayGain | Works. A tone tagged -6 dB plays 5.3 dB quieter in Track mode than in Off mode. |
| X11 | Works. Pure X11 (Xvfb in an Ubuntu 24.04 container, no Wayland): starts and renders the library correctly. |
| **Output device** | **Bug, fixed.** A saved device was applied at engine start, but VLC 3 forgets a device set before the first track (the player reports no device once it plays), so audio stayed on the system default after every restart. `EnsureOutputDevice` checks the device while a player plays and sets it again (at most 3 tries per playback start, so a device that is gone cannot cause a loop). Measured with a temporary virtual sink: before, the stream was on the speakers; after, on the chosen sink at the normal level, and it stays there for the next track. A missing device plays on the default with no errors. |
| **SIGTERM / close** | **Bug, fixed.** A plain SIGTERM ended the process at once (exit code 143): no plugin shutdown, no AppExit, and settings changed in the last 2 s were lost (preferences are saved on a 2 s delay and on normal exit). `App.RegisterTerminationSignals` turns SIGTERM, SIGHUP and SIGINT into a normal shutdown, with an 8 s fallback exit. Checked with `dotnet run --dev`: exit code 0, shutdown lines in the log, and a setting changed just before the signal was saved. This also explains the instance that vanished without a shutdown log. |
| Non-dev build | `dotnet run` without `--dev` starts, has no dev channel, registers MPRIS, finds libvlc, and the updater reports "not installed" (release check against GitHub). Idle for two minutes without exiting. |
| Drag and drop | **Inconclusive.** Pure X11 (Xvfb + openbox in an Ubuntu container, GTK drag source driven with xdotool): a GTK target window receives the file, so the harness works; the NullWave window advertises XDND, but no drag event reached NullWave's drag handlers (temporary logging, reverted) and nothing was imported. Could be the virtual setup or a real X11 gap; needs a manual try from the file manager on the desktop. |

Side effect to know about: switching a VLC stream to another sink makes PipeWire remember that target for VLC streams, so a test sink must be reset by playing once on the real output before it is removed. This was done; the only trace left is WirePlumber's per-sink volume line for the removed test sink.

### Third pass (2026-12-12): maintainer's results, fixes, manual list

Maintainer, on the desktop: queue drag and drop works (the animations could be better; noted, not changed), the chosen
output device works, equalizer and Mono work while music plays. One problem: a drop under 1 s at the start of a track
with Mono on. Not yet tried: dropping a file from the file manager.

| Problem | Cause | Fix | Measured |
|---|---|---|---|
| Two ~0.55 s cuts at the start of every track with Mono on | VLC 3 resets the stereo mode for each new output; setting it afterwards restarts the output. A first try with no output yet (`Channel` = 0) did not stick. | `VlcStereoDefault` sets VLC's `stereo-mode` default (`config_PutInt` in libvlccore), so outputs are created in mono; `NeedsMonoChange` waits for an output. | Next track, manual next, crossfade and first play: no cut. Switching Mono during a track still cuts ~0.55 s twice. |
| "UI thread was busy for 895 ms" at a crossfade's end | `outgoing.Stop()` ran on the UI thread (timed: 0 to 841 ms). | Stopped on a pool thread under `_standbyLock`; `AbortCrossfade` no longer takes that lock when no fade is running; `Dispose` waits for it. | No stall at promotion, nor on Next sent within ~10 ms of it (8 tries). |
| "Loaded libvlc as libvlc.so.5" dozens of times | The resolver reloaded on every P/Invoke lookup. | Handle cached per library. | One line (Debug). |

Also fixed while working through the manual list: no warning when keyring-protected keys could not be read, a song
played from the queue stayed queued, and the Background card at the smallest Settings width. Results per item are in
[v066 manual tests still to run](TESTING.md#v066-manual-tests-still-to-run) under "Fedora agent run".

Seen once and not explained: a 1 s UI stall during app start, before any playback.
