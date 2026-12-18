# NullWave 0.6.6: release notes (draft, 19-Dec-2026)

Short, reader-friendly text for the top of the GitHub release. The full list is the 0.6.6 section of
[CHANGELOG.md](../CHANGELOG.md) (the release workflow fills the draft from it). Check the wording and date on release day.

## Highlights

- **Your keys, your way.** Settings > General > Keymap > Edit shortcuts: press Change, press the new keys. Clashes are refused, Reset
  puts the default back.
- **Gamepad support** (off by default): play, skip, move around and close windows from a controller, with a button legend on screen.
- **Wallpapers that do more.** Slideshow from a folder, a focal point for cropped pictures, new animated scenes (drift or react to the
  music, off by default), and the open playlist's cover as the background.
- **A new setup window:** six steps with a clickable rail, the same look pickers as Settings, a clear list of what is installed and what is missing, and which online sources need a key.
- **Albums and Artists pages**, with a Review button that fixes "Song - Album" file names.
- **Media keys and OS controls:** headset and keyboard keys, the Windows media flyout and Linux MPRIS.
- **Pair two devices** on your network or over Tailscale: TLS 1.3, pinned keys, a code on both screens that the host must allow.
  Pairing shares your profile card only; nothing controls your player.
- **Safer Wipe everything:** songs go to the Recycle Bin (never deleted for good), a copy of your library and settings is saved
  first, and you can keep your music or settings.
- **Listening streaks, simpler:** one free freeze a week and a saved shield after every 30 days in a row.
- **Backups with a password,** one proxy setting for the whole app, "Rebuild library from files", a weekly check of downloaded files.
- Many fixes: playback, downloads, plugin start-up, focus rings, translations (English and Russian).

## Not in this release

The track editor (cut, split, join), mix splitting, skipping non-music parts, the command palette (Ctrl+K), the plugin store, remote
control of a paired device, lyrics, equalizer and ReplayGain stay hidden until v0.7.0.

## Install

Windows (installer or portable zip) and Linux (AppImage or portable tar.gz), x64 and ARM64. Builds are not signed yet: Windows
SmartScreen will warn; choose "More info" > "Run anyway". Check the download against `SHA256SUMS`.
