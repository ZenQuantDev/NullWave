# Tests for the maintainer (22-Dec-2026)

Only what is still open. What passed is listed in [HANDOFF.md](HANDOFF.md), "Already checked".

Do these on Windows first, then on Fedora ([FEDORA-CHECKLIST-0.7.0.md](FEDORA-CHECKLIST-0.7.0.md)). Tick when done, note failures under the item.
You confirmed the upgrade and Wipe everything on 23-Dec-2026; those boxes are still open here because only you tick them.
Use a scratch data folder for anything destructive: `NULLWAVE_HOME=<empty folder>`. Close your real NullWave first.

## Windows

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

## New on 22-Dec (0.7.0 branch)

- [ ] Smart features on the laptop: "Smaller model on battery" is shown and switches when you unplug it.

## Fedora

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
