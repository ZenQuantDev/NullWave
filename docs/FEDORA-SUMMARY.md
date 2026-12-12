# Fedora work: the whole picture

Summary of everything Claude Code did on the Fedora 45 laptop up to 12-Dec-2026, on branch `dev/v0.6.6`. Short on
purpose; the detail is in [LINUX-HANDOFF.md](LINUX-HANDOFF.md) (what it means for Windows),
[FEDORA-DEBUG-LOG.md](FEDORA-DEBUG-LOG.md) (measurements) and
[V0.6.6-MANUAL-TESTS.md](V0.6.6-MANUAL-TESTS.md) (result per test item). No version was bumped and nothing was released.

## Fixed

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

## Checked and working

- Build, unit tests (1544 of 1544), and both Linux packages (`linux-x64`, `linux-arm64`) built with verified checksums.
- The x64 AppImage starts on Fedora and on Ubuntu 24.04 (container); Velopack self-update with a throwaway version.
- Downloads, ReplayGain, radio streams, a pure X11 session, a non-dev build.
- Most of the v0.6.6 manual list: recent images, cover inside files, plugin install/reload/uninstall, export, repair
  paths, backup, audiobooks, Russian headers, missing cover, Reset appearance, effects tier, unknown-track backfill.
- By the maintainer by ear and hand: output device, equalizer and Mono while playing, queue drag and drop.

## Still open

| What | Why |
|---|---|
| Windows check of the shared audio and queue changes | Not possible here; list in LINUX-HANDOFF sections 0 and 4. |
| Drop a file from the file manager onto the window | Needs a person; an X11 test harness was inconclusive. |
| Queue drag handle, tooltip corners | Need a real pointer. |
| High contrast | Windows setting. |
| Pairing between two machines, offline scrobbling | Need a second machine or an account. |
| Playlist import with "prevent duplicates" off, slow artist photo source | Not run. |
| arm64 build | Built, never run (no ARM machine). |
| Release workflow, update through the real GitHub feed | Not run. |

## To decide

- "Export to folder" exists but no menu item or button calls it.
- There is no Download button for a track; only the retry action on a failed download (the changelog mentions clicking
  Download twice).
- Queue drag animations could be better (maintainer's note; not changed).

## Known limits and risks

- Switching Mono while a track plays cuts about 0.55 s twice (VLC 3 restarts its output).
- The Mono start fix calls `config_PutInt` in libvlccore, which is part of VLC's plugin interface rather than libvlc.
- One unexplained 1 s stall during app start.
- The dev channel's `screenshot` can miss icons on Linux; the real window draws them.
