# v0.6.6 UI fixes requested on 2026-12-07

Status: [ ] open, [x] done (built and tested).
Design picks marked "default" were chosen by the assistant because no other answer was given; change them any time.

| # | Request | Cause found | Plan | Status |
|---|---------|-------------|------|--------|
| 1 | Plugin settings dropdowns need a styled redesign | Settings unfold as plain rows inside the card | The "dropdowns" are the provider-routing pickers (plugin settings hold only text and key fields): now selectable tiles | [x] |
| 2 | QR codes with a NullWave design | Library default black squares | Round dots, theme accent, wave badge; level-Q error correction; test reads back every module | [x] |
| 3 | Text styles differ between settings screens | No shared title/description style | `setting-title` / `setting-desc` / `setting-note` classes on 253 text blocks; 5 mixed-case headings fixed | [x] |
| 4 | Controller: cannot close windows, no hints | Not all windows close on Back; no on-screen legend | B closes non-main windows unless something inside used it; LB/RB switch tabs; legend bar for 8 s after pad input | [x] (no real pad test yet) |
| 5 | Disabled plugins still show settings; not-installed things listed | To trace per screen | Greyed with "switched off" hint and Open Plugins; not installed hidden; routing lists only enabled providers; planned store entries hidden | [x] |
| 6 | API keys tab not updated for plugins | Fixed list of five services | Plugin "Secret" settings listed per plugin; Last.fm/OpenWeather follow their plugin; dead Spotify/SoundCloud fields removed | [x] |
| 7 | VLC help window pops up; VLC/FFmpeg/Ollama not detected | `vlc --version` is run; FFmpeg needs `-version`; Ollama installed vs running not told apart | Dev tab reuses the app's own detection (file version on Windows, never runs vlc.exe) | [x] |
| 8 | Two sharing systems | Profile card and device pairing built separately | Devices panel in Profile; one paste box for profile codes and invites; "P2P track sharing (coming soon)" renamed to what it does (Track links); Settings keeps the privacy notes | [x] |

## Still pending from before
- YouTube mix song-count picker (25 / 50 / 100 / 200 / All).
- Wallpaper candidates need approval (research/10-media-keys-mix-wallpapers.md).
- Fedora run, pairing between two PCs, gamepad test with the GameSir pad.
