# What goes into v0.6.6 and what waits for v0.7.0

> Decided, kept as a record. Since 23-Dec-2026 everything marked **hidden** is shown to everyone in 0.7.0, except row 20 (split long mixes, cut non-music parts).

Everything built since v0.6.5, from the changelog. The number is my suggestion; change it where you disagree.
**Hidden** means only dev mode shows it today. Bug, security and offline fixes are not listed: they all ship in v0.6.6.

| # | Feature | Suggested | Your choice |
| - | ------- | --------- | ----------- |
| **Look and feel** | | | |
| 1 | New logo and app icons, Graphite or White | 0.6.6 | |
| 2 | One typeface (Inter), readable accent colours | 0.6.6 | |
| 3 | Animation speed setting, "Follow system", small motion polish | 0.6.6 | |
| 4 | Redesigned dialogs, Queue and Track details panels, tidier Settings | 0.6.6 | |
| 5 | Empty state on the Library page, hold-to-confirm for deletions | 0.6.6 | |
| **Playback and audio** | | | |
| 6 | Equal-power crossfade | 0.6.6 | |
| 7 | Media keys and Windows/Linux media controls | 0.6.6 | |
| 8 | "Keep playing similar" | 0.6.6 | |
| 9 | Equalizer (**hidden**) | your ear decides | |
| 10 | ReplayGain and "Level loud tracks" (**hidden**) | 0.7.0 | |
| 11 | Output device picker (**hidden**) | your ear decides | |
| 12 | Mono (**hidden**) | your ear decides | |
| 13 | Near-gapless albums (**hidden**, heard 19-Dec) | 0.7.0 | |
| 14 | Lyrics panel and LRCLIB plugin (**hidden**) | 0.7.0 | |
| **Library and downloads** | | | |
| 15 | Rebuild library from files, downloaded-file check, source tags in files | 0.6.6 | |
| 16 | Duplicate review window | 0.6.6 | |
| 17 | Saved searches and pinning them | 0.6.6 | |
| 18 | Export playlists (all, to folder) and "Share as a file" | 0.6.6 | |
| 19 | Downloads: pause, per-site limit, cover format and size, taskbar progress | 0.6.6 | |
| 20 | Split long YouTube mixes, cut non-music parts | 0.7.0 | |
| 21 | Track editor: cut, split, join, waveform, chapters | 0.7.0 | |
| 22 | yt-dlp "Go back to previous version" | 0.6.6 | |
| **Keyboard and controller** | | | |
| 23 | Editable keymap, new shortcuts, visible focus ring | 0.6.6 | |
| 24 | Shortcut editor window | 0.7.0 | 0.6.6 (18-Dec) |
| 25 | Command palette (Ctrl+K) | 0.7.0 | |
| 26 | Gamepad support (off by default, untested hardware) | 0.7.0 | 0.6.6 (18-Dec) |
| **Wallpaper** | | | |
| 27 | Album-art background, accent from music, rotation, recent images | 0.6.6 | |
| 28 | Folder slideshow, focal point, scenes, playlist cover | 0.7.0 | 0.6.6 (18-Dec) |
| **Profile and sharing** | | | |
| 29 | Listening streaks, badge toasts and progress | 0.6.6 | |
| 30 | Device pairing and profile cards (next steps: [PAIRING.md](PAIRING.md)) | 0.7.0 | 0.6.6, partial (18-Dec; which part: to be confirmed) |
| **Plugins and network** | | | |
| 31 | Bundled provider plugins, install/reload/remove without restart | 0.6.6 | |
| 32 | Confined process for store plugins, plugin template and test kit | 0.7.0 | |
| 33 | Plugin store | 0.7.0 | |
| 34 | One proxy setting with a test button | 0.6.6 | |
| **Added on 17-Dec** | | | |
| 35 | Safer library: damaged-file recovery, fuller backups, checked restore | 0.6.6 | 0.6.6 |
| 36 | Password-protected backups (visible now) | 0.6.6 | |
| 37 | Online search and import (in the command palette) | 0.7.0 | |
| 38 | Accessibility fixes: names, slider keys, focus outline, announced messages | 0.6.6 | 0.6.6 |
| 39 | Song recognition (not built) | 0.7.0 or later | |
| 40 | Music for the running game (not built) | 0.7.0 or later | |
| 41 | Voice search (not built) | 0.7.0 or later | |
| 42 | Several audio outputs at once (not built) | 0.7.0 or later | |
| 43 | Albums and Artists pages (built; chosen for this release on 18-Dec) | 0.6.6 | 0.6.6 |

The track editor and mix splitting (20, 21) also got bug fixes; they ship with whichever version those features do.

Note: hiding a feature that is visible today needs a small switch in code and a check that nothing else breaks.

## Changelog lines held back until v0.7.0

Moved out of the v0.6.6 notes on 18-Dec so the release notes only describe what users can see. The lines for lyrics, the track editor, audio and the plugin store went into `CHANGELOG.md` on 23-Dec-2026, when the owner unlocked them. The rest is still hidden; put a line back when its feature is shown.

- Pasting a long YouTube video (over 20 minutes, at least 3 chapters) asks whether to split it into one album, one track per chapter. Switch the question off in Settings > Downloads.
- Settings > Downloads: "Cut non-music parts of YouTube videos" (SponsorBlock, needs FFmpeg), for new downloads.
- Ctrl+K also finds playlists and saved searches.
- Command palette (`Ctrl+K` or `Ctrl+Shift+P`): type to run an action (play, navigate, settings...) or find and play a song. The last row searches YouTube and SoundCloud for the typed words. `Ctrl+L` and `Ctrl+F` still focus the search box.

