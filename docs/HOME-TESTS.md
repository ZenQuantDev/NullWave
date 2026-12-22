# Tests for the maintainer (19-Dec-2026)

Do these on Windows first, then on Fedora (see [LINUX.md](LINUX.md) sections 4 and 7). Tick when done, note failures under the item.
Use a scratch data folder for anything destructive: `NULLWAVE_HOME=<empty folder>`. Close your real NullWave first.

## Windows

- [ ] Upgrade: install 0.6.5, add a few tracks and settings, install this build over it. Library, settings, streak and profile are all still there.
- [ ] Wipe everything (scratch folder): the three boxes appear. Run once with none ticked: the folder is empty after restart, songs are in the Recycle Bin, not deleted.
- [ ] Wipe with "keep my music" ticked: the songs stay where they were. With "keep my settings" ticked: prefs, keymap, profile stay.
- [ ] Wipe with a download folder outside the data folder: those songs go to the Recycle Bin. Restore one from the Recycle Bin: the file is whole.
- [ ] After a wipe, look for leftovers: `%APPDATA%\NullWave`, the keyring entry (Credential Manager), `nullwave://` link in the registry. Write down what is left.
- [x] Streak: skip one day, listen the next: the freeze saves the streak. Skip two days: the streak ends. (Dev MCP `listening_stats` shows the numbers.)
- [x] Import a folder of files named `Song - Album`: the shared ending becomes the album.
- [x] Online search (only with `--dev`): Listen on a result, let the preview end: the button goes back to "Listen".
- [x] Hidden features: without `--dev` there is no track editor, no Cut/Split/Merge in the track menu, no mix-split or skip-non-music rows in Settings > Downloads, and `Ctrl+K` does nothing.
- [x] Keymap editor, gamepad (GameSir Tegenaria Lite), wallpaper slideshow, focal point, scenes, playlist cover: each works and nothing looks broken maximized and in a normal window.
- [ ] Devices: pair two instances (or two machines) over LAN and over Tailscale. The code matches on both screens; Deny works; a used invite fails.
- [ ] Devices with `--dev`: the picker shows Read only / Ask me every time / Full control. (No remote buttons exist yet, so only the picker and saving can be checked. Command behaviour is covered by automated tests.)
- [ ] Roadmap leftovers (Phase 27): drag files into the library; Storm Detector and Refresh weather (Settings > Integrations); page-change "dip" feels smooth; Help > Export support bundle: open the zip and check that no path, key or paired-device name is in it (the redaction is unit-tested, the zip itself is not).
- [x] Listen (start with `--dev`): near-gapless on an album recorded as one take, and Settings > Audio > Level loud tracks on two tracks of different loudness. Both are built but have never been heard.
- [ ] Screenshots: send me the changes you noticed in the README pictures (I do not know which ones yet; you wanted to discuss them later), then run the command in PLANS.md "README screenshots" on your dev data.
- [-] Share as a file (TESTING.md marks it `[-]` without a reason; the M3U writer is unit-tested, the picker flow is not): right-click a playlist > Share as a file, open the `.m3u8` (no `C:\` paths), import it on a second copy. Tell me what, if anything, fails. (no logic behind it, maybe I am doing something wrong)
- [x] Artist bio and photo offline: open a track with the network ON (so this build saves them), then switch Wi-Fi off, restart, open the same track: bio and photo still show. A new artist offline shows nothing: that is expected.
- [ ] Release rehearsal: tell Claude to dispatch `release.yml` (needs the branch pushed). Download the draft artifacts, unzip the portable build, start it on a clean data folder.

## New on 22-Dec (0.7.0 branch)

- [ ] Download a playlist, close the window: the question appears and all three answers do what they say. Text fits in English and Russian.
- [ ] Stop and close, start again: the rest of the playlist downloads and lands in the right playlist.
- [ ] Download window: failed songs show a readable reason (light and dark), and Retry works.
- [ ] Settings > General > Closing the window: turn the tray icon on. The icon looks right, its menu works, closing hides the window, the music goes on.
- [ ] File > Send to phone, copy to the S25 by USB: artists, covers and playlists show in the phone's music app.
- [ ] Settings > Maintenance > Find duplicates by sound on the real library: the groups make sense and nothing is removed until you choose.
- [ ] Settings > Maintenance > Sort downloads into artist folders, on the real library: the list makes sense; after Yes the songs play, and Repair paths and Move orphaned files (preview) report nothing wrong.
- [ ] Settings > Downloads: turn on artist folders for new downloads, download one song and a playlist: each ends up in its artist's folder.
- [ ] Settings > Updates: "Also offer test versions" is readable in English and Russian and keeps its state after a restart.
- [ ] With `--dev`: select the PASTEL GHOST songs, right-click > Remove cover borders: the black frame is gone. Reset cover brings it back.
- [ ] Cover editor with the mouse: move the crop, pull sides and corners (also past the picture's edge and back), with Square and Free.
- [ ] Cover editor with the keyboard: Tab to the picture, arrows move, Shift+arrows resize; Ctrl+Z and Ctrl+Y.
- [ ] Cover editor: straighten, turn and mirror; "Hold for original"; save as PNG and as WebP; open again and the settings are still there.
- [ ] Cover editor in Russian and on a small screen: nothing is cut off.
- [ ] Cover editor on Windows, and on a song whose file gets the cover written into it (tag writing on).

## Fedora

- [ ] Start Claude Code in the repo on Fedora and follow LINUX.md sections 4 and 7.
- [ ] Build and run; play a local mp3, flac and m4a, and an https radio stream.
- [ ] MPRIS: media keys and the desktop media widget show NullWave and respond (never run yet).
- [ ] Gamepad detected; keymap editor works; tray and window controls behave on your desktop (GNOME or KDE).
- [ ] Wipe everything on a scratch folder: songs go to the trash (not deleted), data folder empty after restart.
- [ ] Pair with the Windows machine; check the firewall (`firewall-cmd`) lets the pairing port in.
- [ ] AppImage and tar.gz from the release rehearsal both start.

## Open questions only you can answer

- Did Tailscale pairing between two real machines work? (TESTING.md ticks it, PROJECT.md says untried.)
