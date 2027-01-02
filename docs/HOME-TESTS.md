# What to test now, and how (01-Jan-2027)

For the maintainer. Tick what works; write what fails under its line.

**How**
1. Close your usual NullWave.
2. Open the folder `Desktop\NullWave-tests` and double-click a start file. These copies have their own empty library beside them; your real one is not touched.
3. Add about 5 songs first.

To start over, delete the folder `data 0.7.1` or `data 0.7.2` there. All tests in more detail: [TESTING.md](TESTING.md).

## 1. 0.7.1, before 10-Jan-2027 (about 20 minutes)

`Start 0.7.1.cmd`

- [ ] 1. "Add track": paste a Spotify link of one song. The right song is found, not a long mix.
- [ ] 2. Add a YouTube playlist with 5 or more songs, click around while it downloads. The window answers.
- [ ] 3. Play a playlist, move a song up in the queue, take one out, press Next to the end. Every song plays once.
- [ ] 4. Right-click a song > "Edit cover...": cut, save, then go back to the original.
- [ ] 5. Add a YouTube mix over 20 minutes with chapters. NullWave asks whether to split it.
- [ ] 6. Right-click a song > "Convert..." to MP3. The new file plays.
- [ ] 7. Select many songs, remove them, press Undo. They are back, also in their playlists.

## 2. 0.7.2, before 31-Jan-2027 (about 20 minutes)

`Start 0.7.2.cmd`

- [ ] Repeat 1 and 7 from above.
- [ ] Settings > General: play two songs for a minute, then "Clear song history", hold Yes. It says that the history is cleared.
- [ ] Settings > Maintenance: save the settings to a file, change the theme, load the file. The old theme is back.
- [ ] Open the page of an artist you like. There is a photo with its credit.
- [ ] Lyrics come early or late: point at them, press "Sooner" or "Later", play another song, come back. The timing is kept.
- [ ] Look through the pages once in English and once in Russian. No text is cut off.
- [ ] Sidebar: press the pencil, drag a playlist into a folder, restart. It is still there.

## 3. Hidden features, before 12-Feb-2027

`Start 0.7.2 with hidden features.cmd`. What works is shown to everyone in 0.7.3.

- [ ] Full-screen player (button in the mini player): cover and lyrics change with the song; Esc brings the window back.
- [ ] Yearly recap: open it, save the picture. It looks right with real covers.
- [ ] Spotify import ("+" in the sidebar): your own file. Are they the right songs? Write down which are wrong.
- [ ] "A month ago" mix: only shows with songs played a month ago, so look for it in your usual library after the update.

## 4. New in 0.7.3

In the project folder: `dotnet run --project NullWave.csproj -- --dev` (data in `~\NullWaveDev`).

- [ ] A song that is only a link has a download button in the Status column. It downloads.
- [ ] Settings > Audio > Lyrics: switch on the `.lrc` file, play a downloaded song with timed lyrics. A `.lrc` file lies beside the song.
- [ ] Your own transition between two songs: the mark between them shows its length, a click opens it. Listen to it once.
- [ ] Arrow keys in the song list: you see which song is in focus.
- [ ] Play "Flashing Lights" with the lyrics open: the words come on time. Click a line in the middle: song and words still fit.
- [ ] "Sooner" and "Later" are below the lyrics.
- [ ] Select a song, close its details, download another song: the details stay closed.
- [ ] "+ Add track" > File: choose the ZIP from Spotify. Its window opens with your playlists.
- [ ] Start in Russian, begin a playlist download, switch to English: the message at the end is in English.
- [ ] Add a song with a Spotify link: it has the picture of its video.
- [ ] Settings > Taskbar and desktop: switch on the player and play a song. It is sharp and covers no icon.
- [ ] The same with TranslucentTB running: no flicker, no box behind the player, the text can be read on your wallpaper, TranslucentTB still works.
- [ ] Drag it to the middle and to the right, restart NullWave: it is where you left it. Open many programs: it makes room or hides, and comes back.
- [ ] Type in another program, press pause in the taskbar, go on typing: no click is needed.
- [ ] Click on the names: the larger player opens; move inside the song. Esc closes it.
- [ ] Drag on the line at the lower edge of the player: the song moves there, the player stays.
- [ ] Skip a song, pause, play, move the mouse over the buttons: the movements look smooth, nothing flashes.
- [ ] Try each choice in the settings card (cover, buttons, line, background, animations, width) and a scale of 100% or 150% (Windows settings > Display).
- [ ] "Small window when the song changes" on, type in another program, let the song change: the window comes, your typing goes on, it leaves after 5 seconds.
- [ ] The same while NullWave is in front, and in a full-screen game or video: no window.
- [ ] Let the screen switch off while a song plays, then wake it: the player is there, the wave moves, and it covers no icon.
- [ ] Turn the mouse wheel over the player: the line and the second row show the volume, then the song again.
- [ ] "Buttons only under the mouse" on: the names have the room, the buttons come with the mouse and can be pressed.
- [ ] "Sung line in place of the artist" on, a lyrics source on, a song with timed lyrics: the words fit what you hear.
- [ ] The same with a long line: it comes in parts, nothing moves, and you can read it, in the taskbar and on the card.
- [ ] "Color of the line": each of the four choices; "Windows" changes when you change the accent in Windows.
- [ ] Cover "None" and, on the card, Background "None": both are gone, and the words can be read on your wallpaper.
- [ ] Drag the card onto a desktop icon: it goes beside it.
- [ ] A new NullWave (empty data folder) starts in the colours of Christmas Rose.
- [ ] With a second screen: Screen > "Second screen". Unplug it: the player comes back to the main one.
- [ ] "Song on the desktop" on: drag the card, press Win+D twice, restart NullWave. It is still where you left it, behind your windows, and covers no icon you need.
- [ ] The card while you type in another program: press pause on it, your typing goes on.
- [ ] Open Settings right after the start and click Integrations at once: the window does not freeze. Also on the Fedora laptop.
- [ ] Settings > Audio, switch the language: the closed choice boxes change at once.
- [ ] Leave NullWave playing for some hours, open and close Settings now and then: the memory in the Task Manager does not keep growing.

## 5. Phone

- [ ] Copy a playlist folder made with "Send to phone". Does Samsung Music open the `.m3u` file?
- [ ] Pano Scrobbler: play about 10 songs, export the file, give it to Claude.
- [ ] Website on the phone, "Desktop site" off: reload once; the front page has colours, the menu works.

## 6. Fedora laptop

- [ ] Five downloads at once: the window answers.
- [ ] `tar.gz` of the newest build: the dock shows the logo, not a gear.

## Older, no hurry (written for 0.7.0, 22-Dec-2026)

What passed is in [HANDOFF.md](HANDOFF.md), "Already checked". Use a scratch data folder for anything destructive: `NULLWAVE_HOME=<empty folder>`.
You confirmed the upgrade and Wipe everything on 23-Dec-2026; those boxes are still open because only you tick them.

### Windows

- [ ] Upgrade: install 0.6.5, add a few tracks and settings, install this build over it. Library, settings, streak and profile are all still there.
  (Claude, 23-Dec: 0.6.6 to 0.7.0 passed in Windows Sandbox: songs, settings, language. Streak and profile not looked at.)
- [ ] Wipe everything (scratch folder): the three boxes appear. Run once with none ticked: the folder is empty after restart, songs are in the Recycle Bin, not deleted.
- [ ] Wipe with "keep my music" ticked: the songs stay where they were. With "keep my settings" ticked: prefs, keymap, profile stay.
- [ ] Wipe with a download folder outside the data folder: those songs go to the Recycle Bin. Restore one from the Recycle Bin: the file is whole.
- [ ] After a wipe, look for leftovers: `%APPDATA%\NullWave`, the keyring entry (Credential Manager), `nullwave://` link in the registry. Write down what is left.
- [ ] Devices: pair two instances (or two machines) over LAN and over Tailscale. The code matches on both screens; Deny works; a used invite fails.
  (Claude, 23-Dec: passed between this PC and Windows Sandbox over the network. Tailscale not repeated.)
  (Claude, 23-Dec: also between the Fedora laptop as host and this PC as guest, over Wi-Fi: same code. Deny and a used invite not tried there.)
- [ ] Devices with `--dev`: the picker shows Read only / Ask me every time / Full control. (No remote buttons exist yet, so only the picker and saving can be checked. Command behaviour is covered by automated tests.)
- [ ] Roadmap leftovers (Phase 27): drag files into the library; Storm Detector and Refresh weather (Settings > Integrations); page-change "dip" feels smooth; Help > Export support bundle: open the zip and check that no path, key or paired-device name is in it (the redaction is unit-tested, the zip itself is not).
- [ ] Screenshots: send me the changes you noticed in the README pictures (I do not know which ones yet; you wanted to discuss them later), then run the command in PLANS.md "README screenshots" on your dev data.
- [-] Share as a file (TESTING.md marks it `[-]` without a reason; the M3U writer is unit-tested, the picker flow is not): right-click a playlist > Share as a file, open the `.m3u8` (no `C:\` paths), import it on a second copy. Tell me what, if anything, fails. (no logic behind it, maybe I am doing something wrong)
- [ ] Release rehearsal: tell Claude to dispatch `release.yml` (needs the branch pushed). Download the draft artifacts, unzip the portable build, start it on a clean data folder.
  (Claude, 23-Dec: done, run 51318159762; portable build, installer and update passed.)

- [ ] USB stick (exFAT is fine; use a scratch data folder and copies of songs): add songs from the stick and play one. Pull the stick out while it plays: a message, no crash, the songs stay in the library.
  Put it back: they play again. Then unzip the Portable version on the stick and start it from there.

### New on 22-Dec (0.7.0 branch)

- [ ] Smart features on the laptop: "Smaller model on battery" is shown and switches when you unplug it.

### Fedora

The full list, split into what Claude can do and what needs you: [FEDORA-CHECKLIST-0.7.0.md](FEDORA-CHECKLIST-0.7.0.md).

- [ ] Build and run; play a local mp3, flac and m4a, and an https radio stream.
  (Claude, 23-Dec: passed, measured, not judged by ear.)
- [ ] MPRIS: media keys and the desktop media widget show NullWave and respond.
  (Claude, 23-Dec: play, pause, seek, position and volume work over D-Bus. The keys and the widget were not tried.)
- [ ] Gamepad detected; keymap editor works; tray (menu shows the song and the check mark) and window controls behave on your desktop (GNOME or KDE).
- [ ] Wipe everything on a scratch folder: songs go to the trash (not deleted), data folder empty after restart.
  Only with a build from 23-Dec-2026 or later (`6a4c3eb`): older ones also delete the key of your real folder ([FEDORA-BUGS.md](FEDORA-BUGS.md) 11).
- [ ] Pair with the Windows machine; check the firewall (`firewall-cmd`) lets the pairing port in.
  (Claude, 23-Dec: passed with the laptop as host; Fedora Workstation lets the port in without a change. The other direction is open.)
- [ ] AppImage and tar.gz from the release rehearsal both start.
  (Claude, 23-Dec: both start, play and close cleanly. Built before the fixes of that day.)
