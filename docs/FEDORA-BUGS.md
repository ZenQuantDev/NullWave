# Fedora bugs

Findings from the Fedora 45 laptop (Wayland, .NET 10, system VLC 3.0.24, PipeWire), dev build, scratch data folders.
One entry per finding: steps, expected, actual, fix status. Branch: `fedora/fixes`.

Items 1 to 3 were fixed in commit `cd06f13` on `dev/v0.6.6` (pushed 2026-12-18, before the branch rule for this
session). Item 4 is fixed on this branch. The Windows session gets them with a normal `git pull`; nothing on `fedora/fixes` repeats them.

## 1. Mono MP3 length reads about 15 % too long

- **Found on:** Fedora. The cause is shared code (TagLib), so it also affects Windows.
- **Steps:** `ffmpeg -f lavfi -i "sine=frequency=440:duration=25" -b:a 64k -metadata title=A -metadata artist=B a.mp3`
  (mono, ID3 tag, Info frame). Put it in the inbox folder or import it. Read the length in the list, the player or
  `busctl --user get-property org.mpris.MediaPlayer2.NullWave /org/mpris/MediaPlayer2 org.mpris.MediaPlayer2.Player Metadata`.
- **Expected:** 25 s (`ffprobe` says 25.0002).
- **Actual:** 28.7 s in the list, the details and `mpris:length`. A 20 s file showed 22.9 s. Seeking by seconds landed
  at 87 % of the file. Stereo files and files without an Info frame were right.
- **Cause:** the first frame is the Info frame and declares 56 kbps while the stream is 64 kbps; TagLib divides the file
  size by that. The player only replaced a stored length when it was zero.
- **Fix:** `Helpers/Audio/Mp3Header.cs` reads the Xing/Info frame count at import (accepted when within 40 % of TagLib's
  figure); `PlaybackService` passes on VLC's `LengthChanged`; `PlayerViewModel.ShouldCorrectDuration` replaces a clearly
  wrong stored length for local files. **Fixed and verified live** (25.1 s and 20 s on a fresh import, nothing played).

## 2. Inbox imports a file that is still being copied (Linux)

- **Steps:** set an inbox folder, copy a large mp3 into it slowly (a file manager, or `cp` of a 36 MB file).
- **Expected:** nothing is added until the copy is finished.
- **Actual (found by reading the code, not seen live before the fix):** `IsBeingWritten` relied on the file lock, which
  Linux does not enforce (advisory locks; `cp` and file managers take none), so a half-copied file would be imported
  with a partial length and tags.
- **Fix:** on non-Windows a file changed within the watcher's quiet period (4 s) counts as busy; manual imports do not
  wait. **Fixed.** Verified with a slow copy: no import during the copy, one 4 s after it ended.
  *Not tried:* a real file manager copy.

## 3. MPRIS `DesktopEntry` pointed at a hidden entry without an icon

- **Steps:** run the AppImage; open the GNOME or KDE media widget.
- **Expected:** the widget names NullWave and shows its logo.
- **Actual:** `DesktopEntry` is `nullwave-url`, whose file had `NoDisplay=true` and no `Icon=`; shells skip such entries.
- **Fix:** the file is visible, has `Categories` and the logo as `Icon=` (copied to
  `~/.local/share/icons/hicolor/256x256/apps/nullwave.png`). **Fixed in code.** Verified with a fake `APPIMAGE` and the
  XDG folders in scratch: the file is valid (`desktop-file-validate`), the icon is a 256 px PNG, `xdg-mime` registered it.
  *Not verified:* a real AppImage in the GNOME media widget. Side effect: NullWave now shows in the app menu.

## 4. Stream volume does not follow the slider (PipeWire)

- **Found on:** Fedora (PipeWire 1.6, WirePlumber). Linux only.
- **Steps:** play a track in NullWave and set the volume to 10 %; leave NullWave. Start it again (it does not save its
  volume; the slider starts at 80 %), set the slider to 60 %, play a track. Look at
  `pactl list sink-inputs | grep Volume:` and the app's volume.
- **Expected:** the stream volume equals the slider (60 %).
- **Actual:** the slider said 60 %, the stream was at 10 % (-60 dB, near silence) for the whole session until the
  slider was moved. Measured: the same tone at -84 dB instead of about -35 dB.
- **Cause:** WirePlumber remembers one volume per application, under the key `application.id:org.VideoLAN.VLC`, which
  NullWave shares with a standalone VLC and with its own earlier sessions, and puts it back when a stream is created.
  LibVLC ignores a volume set to the value it already holds and never sends its own at stream creation.
- **Tried and dropped:** `PULSE_PROP=state.restore-props=false` (works, WirePlumber stops restoring) but the stream then
  starts at 100 % until the first push: measured a 250 ms burst at -21 dB instead of -63 dB at a 20 % slider.
- **Fix:** at the Playing event the volume is pushed with a one-step nudge (`PushVolume`), and again at 40, 80, 120, 160,
  200, 300, 400, 600 and 800 ms while the stream appears. Measured with a 10 % remembered value against a 20 % slider:
  the wrong level lasts about 100 ms, then the stream sits at the slider's value. **Fixed and verified.**
- **Still true:** the first 100 ms can play at the remembered volume. Saving NullWave's own volume between sessions
  (a setting, not Linux-only) would remove most mismatches; not done here.

## 5. Open: one UI stall at start

- **Steps:** start the dev build on an empty scratch folder; read the log.
- **Expected:** no hang line.
- **Actual:** `[UiHangDetector] UI thread was busy for 307 ms` right after start, before the first frame (a 1 s stall was
  seen on an earlier run). It happens while the main window is built (XAML load and JIT in a dev build); `PROJECT.md`
  records the same for the first Profile and Settings opens. Not reproduced in playback or later.
- **Status:** **open**, minor; probably not a bug (release builds are ReadyToRun).
  Packed build checked 23-Dec-2026: the line is still there, but shorter (253 ms; the dev build 491 ms the same day).

## 6. Open: Orca does not read Avalonia apps

- Upstream: AvaloniaUI/Avalonia issue 22697 (reported on 12.1.5, Fedora 45, GNOME 51). The project is on 12.1.4.
- **Status:** **open**, not NullWave's code. Retest after an Avalonia upgrade.

## 7. Russian and Light theme: untranslated and clipped texts

Found on the Fedora laptop with Light theme and Language set to Russian. Not Linux-only; the code is shared, so the
Windows session owns the fix. Screens checked: Library, Albums, player bar, Settings > Audio, Settings > Maintenance,
Ctrl+K palette. All of those were otherwise fine (nothing clipped, plurals right: "2 трека", "5 треков").

**7a. Sidebar label cut off.**
- **Steps:** language Russian, default sidebar width (Normal), look at the Filters block.
- **Expected:** "Недавно добавленные" fits.
- **Actual:** the last letter is cut off at the sidebar's right edge. Every time.
- **Status:** fits on Windows since the sidebar work (seen 22-Dec-2026). Still cut off on Fedora (23-Dec-2026, about half a letter):
  Fedora has no Inter or Segoe UI, so the text is drawn in Noto Sans, which is wider. **Fixed 23-Dec-2026** with a shorter text,
  "Недавно добавлено"; seen on Fedora.

**7b. Dates and the "Local" chip stay English.**
- **Steps:** language Russian, open the library list.
- **Expected:** the Added column in Russian ("18 дек. 2026") and a Russian source name.
- **Actual:** "18 Dec 2026" and "Local". Cause: `TrackViewModel.cs:18` and `TrackDetailViewModel.cs:234`, `235`, `255` format
  dates with `"dd MMM yyyy"` and no culture, so the app's language is not used. `RelativeTimeConverter.cs:29` does pass a culture.
- **Status:** dates fixed 22-Dec-2026 (month names follow the app language); the source name and "Unknown" fixed 23-Dec-2026 (`LibraryTextConverter`), seen on Windows.

**7c. Slider units.**
- **Steps:** language Russian, Settings > Audio.
- **Expected:** "300 мс", "5 с".
- **Actual:** "300 ms", "5 s".
- **Status:** fixed in the code 22-Dec-2026; seen on Fedora 23-Dec-2026 ("мс", "с").

**7d. Switching language while the app runs leaves the sort box stale.**
- **Steps:** with the app open, change the language (Russian to English or back), look at the sort box above the list.
- **Expected:** it changes with everything else.
- **Actual:** it keeps the old language ("Date Added" after switching to Russian, "Дата добавления" after switching back)
  until the next start. Everything else updates.
- **Status:** fixed 22-Dec-2026 (sort names follow the language); seen on Fedora 23-Dec-2026.

## 8. Tooling note (not a bug in the app)

The dev channel's `screenshot` leaves out the sidebar icons on Linux; the real window draws them. It can also catch a
page half switched (new header, old body): wait a second and take it again. It also draws boxes with a shadow empty on a scaled screen (the avatar,
the pass QR; the cause is in item 15): `"scale": 1` draws them. To see the real window, capture its pixels: `import -window <id>`. In the first frame after start the player bar
shows an empty box where the volume and buttons go; it fills in when the app has loaded.

## 9. A FLAC made by the track editor states the length of the original

- **Found on:** Fedora, 23-Dec-2026, FFmpeg 9.0.3. The code is shared; not tried on Windows.
- **Steps:** right-click a 60 s FLAC > "Cut or split..." > from 0:10 to 0:25 > Run. Then `ffprobe -show_entries format=duration` on the new file.
- **Expected:** 15 s.
- **Actual:** the file holds 15 s of sound, but its header says 60 s and it starts at 9.98 s. NullWave shows 15 s (it writes the length itself);
  other players, and NullWave after the file is read again, see 60 s. MP3 parts are right. "Join into one track" uses the same copy.
- **Cause:** `TrackEditor.CutArgs` and `MergeArgs` use `-c copy`. FFmpeg then keeps the FLAC header (number of samples) and the frame numbers of the source.
- **Fix:** FLAC is written anew with FFmpeg's FLAC encoder, which is lossless (80 cuts at random points compared: identical sound, 16 and 24 bit).
  A fixed block size is needed: without it the encoder refuses some start points. Other formats are still copied. Test added.
- **Also found, 23-Dec-2026: joining FLAC files could lose a whole song.** Join two FLAC files where the second has larger blocks than the
  first (for example 6 s + 2 s). **Expected:** 8 s. **Actual:** 6 s, no error, and the library still says 8 s. The originals are not touched.
  **Cause:** FFmpeg's concat list keeps the first file's header, and every later block larger than it states is thrown away. Not Fedora-only by
  its cause; not tried on Windows. **Fix:** FLAC files are joined through FFmpeg's `concat` filter (`MergeFlacArgs`). Test added.
  Files that differ in sample rate, bit depth or channels are joined in the format of the first one, so that case is not lossless.
- **Status:** **fixed**. The cut was also tried in the running app; the join only by the test (real service, real FFmpeg).

## 10. Month names keep the old language after a language switch

- **Steps:** open the app in English, switch to Russian in Settings, look at the Added column and at Profile.
- **Expected:** "23 дек. 2026" and "Участник с декабря 2026".
- **Actual:** "23 Dec 2026" and "Участник с December 2026" until the next start (the same the other way round). After a restart both are right.
- **Cause:** `LocalizationService.UseMonthNamesOf` sets only `DefaultThreadCurrentCulture`. Avalonia gives the UI thread a culture of its own
  as soon as it runs, and then the default no longer counts. Profile also was not told that `MemberSince` changed. Not Linux-only by the code; seen on Fedora.
- **Fix:** the culture of the calling (UI) thread is set too, and Profile announces the month again. Test added.
- **Status:** **fixed**, seen on Fedora for Profile. Rows already on screen: see 12a.

## 11. Wipe or "Delete API keys" in one data folder breaks the saved keys of every other one (Linux)

- **Found by reading the code**, 23-Dec-2026. Not run on purpose: it would delete the real master key.
- **Steps:** save an API key in the normal NullWave. Start NullWave with another folder (`--home /tmp/x`), use "Delete API keys" or "Wipe everything" there.
- **Expected:** only the folder `/tmp/x` is touched.
- **Actual (by the code):** the master key in the keyring is deleted. It is the same for all data folders, so the `keys.enc` of the
  normal folder can no longer be opened, and the keys have to be typed in again. A normal user with one folder is not affected.
- **Cause:** `SecretServiceProtector` stores the key as `application=dev.nullwave.keystore, purpose=keystore-master`, without the folder;
  `KeyStoreService` clears it when keys are deleted.
- **Status:** **fixed 23-Dec-2026.** The normal folder keeps its key. Every other folder gets one of its own; the key's id is part of the encrypted file, so a moved folder
  still opens. A folder written with the shared key gets its own at the next start. Seen on Ubuntu with the real GNOME keyring: keys deleted in one folder, the normal one still
  opened; a moved folder too. Limits: a copied folder shares the key with its original, and 0.6.6 cannot read the keys of a folder that is not the normal one any more.

## 12. Added column: months of rows on screen, and the column is cut beside a side panel

- **Steps:** switch the language and look at songs that are on screen. Open the queue or lyrics at the normal window size.
- **Actual:** (a) after item 10's fix, rows already on screen still show the old month name until they are drawn anew (restart).
  (b) with the panel open the date is cut ("23 Dec 2("), in Russian the heading "Добавлено" too. Noto Sans is wider than the Windows font.
- **Status:** **fixed 23-Dec-2026**: rows follow the language at once, and all columns fit beside the queue at 1280 x 780 (seen on Windows, in Russian).
  Seen on Fedora with Noto Sans too, 23-Dec-2026: nothing is cut beside the queue or the lyrics.

## 13. Tests: language tests fail when only part of the suite is run

- **Steps:** `dotnet test tests/NullWave.Tests --filter "FullyQualifiedName~View|FullyQualifiedName~Dialog|FullyQualifiedName~Window|FullyQualifiedName~Settings|FullyQualifiedName~Language"`
- **Expected:** all pass, as in the full run and when `LanguageSwitch` runs alone.
- **Actual:** 8 or 9 fail with "The calling thread cannot access this object because a different thread owns it". Commit `bf234f3` does the same.
- **Cause (from the stack, not proven further):** controls left from earlier UI tests still follow the language, and these tests switch it from a test thread.
- **Status:** **fixed 23-Dec-2026**: these tests now switch the language on the UI thread. The run above passes (163 of 163).

## 14. A fresh pairing invite counts as expired when the joining computer's clock is fast

- **Found:** 23-Dec-2026, pairing with the Windows PC. The PC's clock was more than 3 minutes ahead of the laptop's (the laptop is synced); it still worked.
- **Steps:** set the guest's clock 5 minutes or more ahead, make an invite on the host, join at once.
- **Expected:** it pairs. **Actual (from the code, not tried):** "The invite has expired. Create a new one on the other device.", for every new invite too.
- **Cause:** `PeerNode.JoinAsync` compared the invite's end time, made with the host's clock, with the guest's clock.
  The host checks the time itself (`TryConsumeToken`), so the guest's check added no safety.
- **Status:** **fixed 23-Dec-2026** in `59d258a` (by the Windows session, with a test for a guest 10 minutes ahead): only the host decides whether an
  invite is still valid. Not repeated between the two machines. The PC's clock was 229 seconds fast.

## 15. "Save as image" cuts the QR code of the NullWave pass, and the exported profile card has no avatar

- **Found:** 23-Dec-2026. The code is shared; not tried on Windows.
- **Steps:** Profile > Sharing > "Save as image". Profile > "Export profile card" (without an avatar picture of your own).
- **Expected:** the picture looks like the window.
- **Actual:** the pass picture shows only the upper left part of the QR code, twice as large, so it cannot be scanned. On the card the avatar circle is empty.
  After saving, the pass also jumped to the top left in the window and covered its title.
  Also: a JPG of the pass had black corners (JPG has no transparency), and the card showed its "..." menu button. Both fixed later that day, seen on Windows.
- **Cause:** `ProfileWindow.ExportProfileCard` draws at scale 2 with `RenderTargetBitmap` (192 dpi). The contents of a box with a `BoxShadow` are then
  scaled twice. The same window drawn at 1 is right, at 1.5 the QR is moved and enlarged, at 2 it is out of the picture (Avalonia 12.2.2).
- **Fix:** the picture is painted with a `VisualBrush` at normal DPI, and the parent lays the element out again afterwards.
- **Status:** **fixed**, seen on Fedora as PNG and JPG; the saved QR is the same as in the window (similarity 0.999996). It was not scanned with a phone,
  and there is no automatic test (the headless tests do not draw).

## 16. A radio stream address without a known ending is added as a song

- **Steps:** add `https://kexp.streamguys1.com/kexp160.aac` (done through the dev channel's `import_url`, not typed by hand).
- **Expected:** a radio station. **Actual:** a song titled "kexp.streamguys1.com/kexp160.aac" by the artist "https:", which did not play. As `.pls` or `.m3u` it works.
- **Cause:** `TrackInputViewModel.DetectMediaType` knows a stream only by `.m3u8`, `.m3u`, `.pls`, "icecast", "/stream" or a host with "radio" in it.
- **Status:** **fixed 23-Dec-2026**: for a direct link of an unknown site NullWave asks the server for its headers. "icy-" headers, or sound without a length, mean radio. Seen with the KEXP address (added as radio; not listened to).

## 17. File sizes on the Files page stay English in Russian

- **Steps:** language Russian, open Files. **Expected:** "5,1 МБ". **Actual:** "MB".
- **Cause:** `FileSizeConverter` (`FileSystemConverters.cs:32`) has fixed units; some texts in `Locales.cs` with a unit were not checked.
- **Status:** **fixed 23-Dec-2026** (tested, not seen on the Files page). The decimal sign follows the system, as everywhere in the app.

## 18. Linux: an expired invite says "refused" instead of "expired" (one test fails)

- **Found:** 23-Dec-2026, commit `59d258a`. Every time on Fedora, and in the Ubuntu check on GitHub.
- **Steps:** `dotnet test tests/NullWave.Tests --filter "FullyQualifiedName~A_guest_whose_clock"`, or join with an invite older than 5 minutes.
- **Expected:** "The invite has expired. Create a new one on the other device." **Actual:** "The other device refused the request." Pairing itself works.
- **Cause:** the host hangs up. The new code in `PeerNode.JoinAsync` expects an `IOException` then. On Linux the read ends normally instead (an empty answer),
  and `PeerSession.RequestAsync` turns that into "refused".
- **Fix:** treat an empty answer (`reply == null`) in `RequestAsync` like a dropped connection (`EndOfStreamException` is an `IOException`).
- **Status:** **fixed 23-Dec-2026** in `6a8b6b7` (by the Windows session, as proposed); the test passes on Fedora and Arch.

## 19. The computer's clock jumps: buttons stop working, checks and backups stay away

- **Found:** 23-Dec-2026. The laptop woke from sleep with its clock 4 hours ahead and was set right later. Read in the code, then shown by tests.
- **Steps:** play a song, set the clock back by 4 hours, press Play/Pause, Next or Previous.
- **Expected:** the buttons work. **Actual:** if they were used shortly before in the same run, they do nothing until the clock has caught up (4 hours).
- **Also:** a service that is paused after errors stayed paused as much longer; dates saved while the clock was ahead put off the daily backup, the update check, the
  weekly file check, the store hint and the Last.fm retry until that date; a skip dated in the future raised the skip count instead of lowering it (10 days ahead: 8 became 8192).
- **Cause:** waits were measured with the time of day.
- **Fix:** waits use a timer that does not follow the clock (`Environment.TickCount64`, `TimeProvider.GetTimestamp`); a saved date in the future no longer counts as "recent"
  (`UtcTime.IsRecent`); one shared skip count that never grows (`PlaybackNavigator.EffectiveSkips`).
- **Left as it is, on purpose:** the month of cover protection after a restore (a future date keeps the protection, the safe side), the artist info cache (only lives longer),
  waiting scrobbles, start and performance logs, the caches in the store plugins. Listening time was already safe.
- **Still open:** pairing (`PeerNode`): a clock set back while an invite is open makes the invite valid for longer, and the limit on wrong attempts lasts longer. Low risk: the
  invite works once and the person must press Allow. For 0.7.1. Also: old backups are deleted by the date in their name, so one dated in the future is kept longest; with
  "keep 1 backup" the new one is then deleted at once.
- **Status:** fixed in the code on 23-Dec-2026, except the open points; 15 new tests. The jump itself was only tested with a made-up clock, not by changing the clock of a running app.
  Seen in the running app on Fedora: Next, Previous, pause and resume, one skip counted per song, and a song file dated 4 hours ahead is imported from the inbox at once.

## 20. NullWave opens about 10 seconds late while the keyring is closed or was never set up

- **Seen on** a fresh Arch with KDE Plasma, 23-Dec-2026 (0.6.6 and 0.7.1): window after 12 s instead of 2 s, at every start until a wallet exists. The same on Ubuntu with automatic login.
- **Steps:** new user account, never open KWallet, start NullWave. KDE asks to set up a wallet; NullWave shows nothing meanwhile.
- **Cause:** `IdentityService` made the identity key during start and waited up to 10 s for `secret-tool` on the UI thread.
- **Status:** **fixed 23-Dec-2026**: the key is made when Profile or pairing first needs it, saved in the background, and reading keys no longer waits for a write.
  Seen on Arch and Ubuntu with Profile opened at start: window after about 2 s while the keyring did not answer. If it never answers, the key lasts until NullWave closes, as before.

## 21. GNOME shows a gear instead of the NullWave logo in the dock

- **Seen on** Ubuntu 26.04 (GNOME 50), 23-Dec-2026. KDE shows the logo.
- **Cause:** GNOME finds the menu entry of a running window only by `StartupWMClass`, and ours had none.
- **Status:** **fixed 23-Dec-2026** in the entry the AppImage writes and in the AUR package; tried with a hand-made entry of the same content, not with a new AppImage.
  Without a menu entry (`tar.gz`, `dotnet run`) GNOME still shows the gear.

## 22. "Member since" always shows the current month

- **Found** in the code, 23-Dec-2026, all systems. The date of the first start was no longer stored since 0.6, so the month moved on and the Veteran badge could not be earned.
- **Status:** **fixed 23-Dec-2026**. A profile without a date gets the age of its data folder (on Linux see 23).

## 23. Linux: "Member since" of an existing profile becomes the current month

- **Found:** 23-Dec-2026 on Fedora, commit `6a4c3eb`.
- **Steps:** take a profile without `CreatedAt` in `profile.json` (as 0.6 leaves it) in a folder from an earlier month, start NullWave, open Profile.
- **Expected:** the month of the first start. **Actual:** the month in which something in the folder last changed, so nearly always the current one. It is then saved.
- **Cause:** `Directory.GetCreationTimeUtc` in `UserProfileViewModel` gives the last change on Linux, not the creation. Compared here on btrfs and tmpfs with `stat -c %w`:
  a folder made on 07-Dec-2026 reads as 23-Dec-2026.
- **Fine before too:** a new profile gets today's date, and a saved date stays ("March 2025").
- **Status:** **fixed 23-Dec-2026**: the date of the first song added counts when it is older than the folder seems. Seen in the app: first song from March, "March 2026".
  Limit: without songs, or when the first ones were removed, Linux still shows a later month. A date saved by a test build of `6a4c3eb` stays.

## 24. Linux: a full test run leaves 7 keys in the real keyring

- **Found:** 23-Dec-2026 on Fedora, commit `6a4c3eb`. One entry before `dotnet test`, 8 after it; every run adds 7.
- **Cause:** tests make a real `KeyStoreService` for a temporary folder (plugin and settings tests). Since item 11 every folder gets a key of its own, and nobody removes it.
  Users: a scratch folder that is deleted by hand also leaves its key behind (harmless, a few bytes).
- **Status:** **fixed 23-Dec-2026**: on Linux the tests run without a D-Bus session, as on GitHub, so they cannot reach the keyring; a test guards this. One entry before and after a
  full run. The plugin tests also shared `/tmp/test-keys.enc` between runs; they use the folder of the run now. The real key was not touched. The entries of 23-Dec-2026 were removed from the laptop.

## 25. Tests: `A_slow_keyring_does_not_hold_up_a_new_identity` can fail on Windows

- **Found:** 23-Dec-2026, CI run 51385831998 for `6a4c3eb`, only on Windows. 2510 of 2510 pass on Fedora and on the Windows PC.
- **Actual:** `IOException`: `keys.enc.tmp` is being used by another process, when the test deletes its folder.
- **Cause:** the key is still being written in the background at that moment. The app is not affected.
- **Status:** **fixed 23-Dec-2026**: the test waits for the background write (`IdentityService.Saving`) before it deletes the folder.

## Seen on 23-Dec-2026, but not NullWave bugs

- **The laptop's clock is 4 hours ahead after sleep.** Windows is on the same laptop and keeps the hardware clock in local time; Fedora read it as UTC. Lasting fix: hardware clock
  in UTC for both. Fedora: `sudo timedatectl set-local-rtc 0`. Windows (as administrator):
  `reg add "HKLM\SYSTEM\CurrentControlSet\Control\TimeZoneInformation" /v RealTimeIsUniversal /t REG_DWORD /d 1 /f`.
  After `set-local-rtc 0`, run `sudo hwclock --systohc --utc && systemctl reboot`: until the restart Fedora kept writing local time to the hardware clock.
  Checked 23-Dec-2026: right after the restart and 15 minutes later. The Windows half is not done yet.
- **After such a jump `dotnet build` and `dotnet test` can use old files without saying so:** the built files are dated in the future and count as newer than your changes. Delete `bin` and `obj`, or `touch` them.
- Playback pauses when the chosen output device disappears: WirePlumber's own setting `linking.pause-playback`. Play and Next then work on the normal output.
- Switching Mono during a song cuts the sound for about 0.9 s (known VLC 3 limit). A radio stream took about 6 s to start on a slow network.
- One toast was empty in a Settings screenshot: probably the screenshot fault from item 8, not checked.

## Tested on Fedora, 23-Dec-2026 (0.7.0)

Fedora 45 Workstation, GNOME on Wayland, .NET SDK 10.0.115, VLC 3.0.24, PipeWire 1.6.12, WirePlumber 0.5.19, FFmpeg 9.0.3, yt-dlp 2026.12.12,
node as JS runtime (no deno). Source: `bf234f3` plus the fixes above (all but item 14). Packages: CI run 51318159762, built from `c3b47c3`, so **not** the
newest commit. Every run used an empty scratch folder. The letters are those of [FEDORA-CHECKLIST-0.7.0.md](FEDORA-CHECKLIST-0.7.0.md).

| Part | Tested | Result |
|---|---|---|
| A1 | Debug and Release build | 0 warnings, 0 errors |
| A1 | `dotnet test`, whole suite | 2480 of 2480 before the changes, 2482 of 2482 after them, none skipped. Only part of it: item 13 |
| A1 | Smoke walk, 54 pictures looked through in English and Russian | 77 steps, 0 failed; items 7, 12 |
| A2 | Checksums; tar.gz and AppImage start, play mp3, flac, m4a, exit | passed, exit code 0, no problems logged |
| A2 | Smoke walk on the packed program | 77 steps, 0 failed |
| A2 | Start-up hang line | still there: 253 ms packed, 491 ms Debug (item 5) |
| A3 | 0.6.6 AppImage with 50 songs, then 0.7.0 AppImage on the same folder | 50 songs, language, theme and crossfade kept, backup made, schema 13, integrity ok, no `.tmp-shm` or `.tmp-wal` |
| A4 | Radio: https stream, `.pls`, `.m3u` | plays; item 16 for a plain `.aac` address |
| A4 | Stream volume after a restart | follows the slider |
| A4 | Equalizer on/off and preamp, ReplayGain switch, "Level loud tracks", near-gapless, crossfade then Next at once | no gap, freeze or error (measured, not heard). An equalizer preset was not measured |
| A4 | Output device: switch, and remove the one in use | switch works; removing it pauses (see above) |
| A5 | MPRIS over D-Bus: metadata, play/pause, seek, position, volume | passed. Next only inside the app: no queue was loaded for the MPRIS call |
| A5 | Second start | ends with "already running", code 0. That the first window comes to the front was not proven |
| A5 | Exit during a download; `kill -TERM` | asks first; ends with 0, no yt-dlp left |
| A5 | Keep-awake | on while playing, off on pause |
| A5 | Russian: 7a, 7c, 7d | seen right (7a after the fix) |
| A6 | Synced lyrics scroll, Reload | passed (LRCLIB) |
| A6 | Ctrl+K: songs, commands, online search | passed, 15 + 15 online results |
| A6 | Track editor: cut and split MP3, cut FLAC | originals unchanged (same checksums); items found and fixed: 9. FLAC join only by a test |
| A6 | Four winter pictures and Snowy night, Dark and Light | drawn, text readable |
| A6 | Downloads: one video, Stop on a playlist, restart with waiting ones | passed, no `.part` files left |
| A6 | Plugin store Refresh | clear message (list not signed), no crash |
| A7 | Rights | data folder 700, `keys.enc` 600 |
| B | Pairing over Wi-Fi: laptop 0.7.0 as host, Windows 0.7.1 (in development) as guest | same code (796 578) on both, paired, "Read only", no log errors, no firewall change needed. Windows reports it reached the laptop again after its own restart |
| B | Pairing of two copies on the laptop (loopback) | same code on both, paired |
| - | Profile: "Save as image", "Export profile card" | wrong, fixed: item 15 |
| 11 | Own key per folder, real keyring (oo7), commit `6a4c3eb` | passed: keys deleted in one folder, the other two still opened; a folder from the version before got its own key at the first start; the shared key and the real files were not touched |
| 20 | First start of a new folder with Profile open, keyring open | passed: window after 2.2 s, Profile at once, no warnings. A closed keyring was not tried |
| 22 | "Member since": new, saved date, no date | right; the third only after the fix of item 23 |
| 7b, 12 | Russian song list beside queue and lyrics, 1280 x 780; language switched with songs on screen | passed |
| 17 | File sizes on the Files page in Russian | passed (Б, КБ, МБ). Small: "1016.3 КБ" has a point, Russian uses a comma |
| 21 | Dock icon | not tested, no AppImage of this commit |

**Not tested:** wipe (on purpose, item 11); the environment of a plugin process (no plugin could be installed); pairing with Windows as host, Deny, a used
invite; the rest of section B (listening by ear, media keys and widget, tray, drag and drop, gamepad, battery, real keys in the keyring,
`nullwave://` from the browser); section C; the fixes on Windows; packages of the newest commit.

## Passed on Fedora, 2026-12-18 (for the record)

`dotnet build` 0 warnings; `dotnet test` 2068 of 2068; smoke test 77 of 77; mp3, flac and m4a play at the same level;
MPRIS play, pause, next, previous, seek, set position and volume over D-Bus; ReplayGain (a -6 dB tag plays exactly 6.0 dB
quieter); audiobook speed 1.5x and resume at the saved position after a restart; the Files page on Linux paths; Mono switches (about 0.5 to 2 s disturbance
when toggled during a track, none when a track starts with Mono on); equalizer toggle without a dropout; crossfade then
immediate Next without a freeze; Albums page, Rebuild, Ctrl+K.

On `dev/v0.6.6` at `c43bdde`: `dotnet test` 2097 of 2097; smoke test 77 of 77; album, artist and crossfade playback stay inside
their list (a 1.5 s track with a 5 s fade plays and the next follows); a removed file stays out of the library after a restart
and comes back with Rebuild (when the folder is a download folder; Rebuild does not scan the inbox folder); Light theme in Russian
for the pages listed in item 7.

## Not tested (needs a person or hardware)

As of 18-Dec-2026; the section for 23-Dec-2026 above covers some of these since.

Drag and drop from the file manager, listening by ear, output device switch (one sink here), keyring on real keys,
password backup and restore (file picker; the dev channel refuses password fields), Wipe everything (hold to confirm), pairing, the real AppImage, tar.gz, arm64
and the release workflow.
