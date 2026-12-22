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
- [ ] Tray menu, right click: a normal Windows menu with the song on top, Play or Pause, Next, Previous, Favorite with a check mark; during a playlist download a line with the count. It follows the dark mode of Windows.
- [ ] Settings > Smart features > Location for the weather: search your city (Enter or Search), pick it, then make a mood mix. Remove clears it.
- [ ] File > Send to phone, copy to the S25 by USB: artists, covers and playlists show in the phone's music app.
- [ ] Settings > Maintenance > Find duplicates by sound on the real library: the groups make sense and nothing is removed until you choose.
- [ ] Settings > Maintenance > Sort downloads into artist folders, on the real library: the list makes sense; after Yes the songs play, and Repair paths and Move orphaned files (preview) report nothing wrong.
- [ ] Settings > Downloads: turn on artist folders for new downloads, download one song and a playlist: each ends up in its artist's folder.
- [ ] Albums and Artists: cards line up, the sort menu and arrow work, in Compact and Relaxed, light and dark.
- [ ] Queue: save it with the button and with Ctrl+S; the playlist has the same order. Radio is left out.
- [ ] With `--dev`: a real song with lyrics in its file shows them (timed ones follow the music). Settings > Audio: turn the switch off, online lyrics come first.
- [ ] Settings > Smart features: pick a model, make a mood mix, and `ollama ps` shows that model. Download one from the list: it is used afterwards.
- [ ] Type `ai: rainy evening drive` in the search with your real library: the playlist fits the request.
- [ ] Make a mood mix twice: both fit the weather and they are not the same songs.
- [ ] Smart features on the laptop: "Smaller model on battery" is shown and switches when you unplug it.
- [ ] With `--dev`: Settings > Help > Run setup again, choose colors (the small preview follows), press Skip. If something is still open, the card is on top of Library; closing it keeps it closed after a restart.
- [ ] Settings > Updates: "Also offer test versions" is readable in English and Russian and keeps its state after a restart.
- [ ] With `--dev`: select the PASTEL GHOST songs, right-click > Remove cover borders: the black frame is gone. Reset cover brings it back.
- [ ] Cover editor with the mouse: move the crop, pull sides and corners (also past the picture's edge and back), with Square and Free.
- [ ] Cover editor with the keyboard: Tab to the picture, arrows move, Shift+arrows resize; Ctrl+Z and Ctrl+Y.
- [ ] Cover editor: straighten, turn and mirror; "Hold for original"; save as PNG and as WebP; open again and the settings are still there.
- [ ] Cover editor in Russian and on a small screen: nothing is cut off.
- [ ] Cover editor on Windows, and on a song whose file gets the cover written into it (tag writing on).
- [ ] Settings > Audio > "Keep the PC awake while playing": with a short sleep time (and PowerToys Awake off) the PC stays awake during a song and sleeps after a pause. Same on Fedora.
- [ ] The same switch in Russian and in the dark theme: the text fits and is readable.
- [ ] Import an M3U file with a missing song, and a YouTube playlist: the message has the right numbers, "Copy missing list" copies the names. Also in Russian: the button fits.
- [ ] With `--dev`, crossfade on, then gapless on: songs with silence at the end or start follow each other without a hole, no first note is cut, and songs of one album keep their pauses.
- [ ] Listen to the last second of a few songs without crossfade: nothing is cut off. Same on Fedora.
- [ ] Gapless on, a live or mixed album: songs follow each other without a hole or a repeated piece.
- [ ] Play from a slow or network drive for a few minutes: no dropouts (the buffer is smaller now: 200 ms instead of 1000 ms).
- [ ] Press Alt: the menu bar appears (it never did before). Try File, Library, Settings and Help, in light and dark and in Russian; Alt hides it again. The "+" menu in the sidebar has Import M3U too.
- [ ] First start of this build with the real library: the backups folder has a new `before-...-schema13-...db`; all songs, playlists and play counts are there.
- [ ] Settings > Downloads: turn "Download on Add" off and add a YouTube link: the song is listed without a download and is fetched when you play it. Turn it on again.
- [ ] Settings > Audio: turn "Auto-play next track" off. Playback stops after the song, Play starts it again, Next still works, a song queued by hand still follows. Try it with crossfade on and off, then turn it on again.
- [ ] Remove several songs that are in playlists, then Undo: they are back in the same playlists.
- [ ] Import a folder with an audiobook (.m4b): it is under Audiobooks, not in the music list.

## Fedora

- [ ] Start Claude Code in the repo on Fedora and follow LINUX.md sections 4 and 7.
- [ ] Build and run; play a local mp3, flac and m4a, and an https radio stream.
- [ ] MPRIS: media keys and the desktop media widget show NullWave and respond (never run yet).
- [ ] Gamepad detected; keymap editor works; tray (menu shows the song and the check mark) and window controls behave on your desktop (GNOME or KDE).
- [ ] Wipe everything on a scratch folder: songs go to the trash (not deleted), data folder empty after restart.
- [ ] Pair with the Windows machine; check the firewall (`firewall-cmd`) lets the pairing port in.
- [ ] AppImage and tar.gz from the release rehearsal both start.

## Open questions only you can answer

- Did Tailscale pairing between two real machines work? (TESTING.md ticks it, PROJECT.md says untried.)
