# Manual tests

> Merged from separate files on 14-Dec-2026. Contents:

- [v0.6.6: manual tests still to run](#v066-manual-tests-still-to-run)
- [Test links](#test-links)

---

## v0.6.6: manual tests still to run

These were built and unit-tested, but not checked by hand in the app. Run them before the
release, then tick each one. Check every layout maximized and at normal window size, and once in
Russian.

Screens, languages, window sizes and playback are also covered by the automated smoke run
(see [dev control channel and start up flags](GUIDE.md#dev-control-channel-and-start-up-flags)). Boxes below are still ticked by hand only.

All of these are in **Settings → Appearance**, in the "Background / Wallpaper" card, except where noted.

- [ ] **Card layout:** the preview sits at the top left with no big empty bands above or below. Under ~720 px the two columns stack.
- [x] **Auto background:** click **Auto**. A card explaining it appears, and the preview label reads "Active: Auto (scene)".
  - The scene should match the time of day: 5–8 Horizon, 8–17 Aurora, 17–20 Dusk, otherwise Spotlight.
  - Changing the opacity must not make the scene flicker or switch.
  - Clicking a scene in the gallery turns Auto off.
- [x] **Follow the weather:** needs a weather integration and your location. Turn it on during the day: rain shows Seaside, a clear sky shows Bloom.
- [x] **Accent follows the music:** turn it on.
  - A colourful cover tints the accent and the scenes.
  - A grey or black-and-white cover brings back your own accent.
  - Stopping playback, or turning the switch off, also brings back your own accent.
  - Watch the change between two tracks: note whether your own accent briefly flashes.
- [x-] **Recent images:** import 2–3 images. The "Recent images" row shows previews.
  - Clicking a preview uses that image; the × removes it from the row.
  - After more than 8 imports, only 8 stay in the row.
- [ ] **High contrast:** turn on Windows Settings → Accessibility → Contrast themes. The background hides and a note explains why. Turn contrast off and the background returns.
- [x] **Album art:** choose **Album art** and play tracks that have covers. The background changes smoothly from one cover to the next.
- [x] **Export a look:** click **Export look** and save the file.
  - Open the file in Notepad: it should be readable text.
  - With a custom image over 5 MB, you should get a warning that the image was left out.
- [x] **Import a look:** change a few settings, then import the file from the previous step. The confirm window lists exactly what changes.
  - No changes nothing; Yes restores everything, including the image.
  - Importing the same file again shows "You already use this look."
  - Set `"SceneId": "volcano"` in Notepad: the confirm window says it was skipped.
  - Break the file, for example by deleting a `{`: you get the "not a look file" error.
*Lyrics and the equalizer, ReplayGain, output device and mono items need a dev-mode start (`--dev`): they are held
back until v0.7.0.*

- [ ] **Cover inside audio files** (Settings → Downloads): download one song with 300 px and one with None; check the
  picture in each file, and that the library shows the full cover.
- [ ] **Install from zip** (Settings → Integrations): a zipped plugin folder installs after the prompt.
- [ ] **No restart:** install a plugin, see it run; press **Reload**; uninstall it and see its row go.
- [ ] **Built-in plugin name:** copy a bundled plugin folder into the data folder's `plugins/`; at start a message says
  it was not loaded.
- [ ] **Linux without a keyring**, with a saved key: a warning appears at start.
- [x] **Audio** (Settings → Audio): turn on **Mono** while the equalizer is on. Both work together (since 12-Dec the equalizer is no longer switched off under Mono). Turn Mono off and the sound is stereo again.
- [x] **Lyrics panel:** a new lyrics button in the player bar sits between ⓘ and the queue icon. It opens a right-side panel like Queue and Track details, and opening one closes the others.
  - With LRCLIB off, the panel says no source is on, and **Open Integrations** goes to Settings → Integrations, where LRCLIB is listed and off on a fresh install.
  - Turn LRCLIB on, close the panel and reopen it, then play a well-known song. Synced lines appear, the current line is gold and bold, and the panel scrolls with it.
  - A rare track shows "No lyrics found". Check both window sizes and Russian.
- [x] **Lyrics reload:** on a song with lyrics or "No lyrics found", the reload button in the panel header asks LRCLIB again.
- [x] **Keep playing similar** (queue panel): turn it on while a library song plays. The queue refills with songs by the same artist or with shared tags first. Turn it off: library order returns.
  - Restart the app with it on, click a song: the queue fills by itself.
  - Click a different song: the queue is replaced with songs like that one. Press Next: the queue stays as shown, with one new song added at the end.
- [x] **Playlist Next:** play a playlist (shuffle off, then on). Every press of Next moves to a new song, the playing song is never first in the queue, and no song plays twice in a row. Repeat once with crossfade on.
- [x] **Track details (redesigned):** open it on a song by a known artist. Check cover (hover to change or reset it), the six numbers, the artist block (photo, listeners, biography with Show more, Fans also like), tags, notes, path buttons, and Save pinned at the bottom. Try compact mode and Russian after a restart.
- [x] **Queue (redesigned):** "Now playing" sits above "Next up"; the drag handle and X appear on hover or when you Tab to a row.
- [x] **Lyrics:** click a timed line to jump there. Scroll with the wheel: the panel stops following and shows "Back to current line". Try the text size button and Copy. Check both themes.
- [x] **Sleep timer menu:** the caption shows the time left, the chosen time is ticked, Cancel is red. The open panel button in the player bar has a filled circle.

### Audit fixes

- [ ] Export to the same folder three times: all three sets of files stay.
- [ ] Unplug a USB drive holding library songs, run Settings > Maintenance > Repair paths, plug it back: the songs still play.
- [ ] Back up the database over an existing backup file: the file is replaced and no .tmp file is left.
- [ ] With "prevent duplicates" off, import a playlist containing a song you already have: it is counted as skipped.
- [ ] Crossfade on, queue an audiobook after a song: it resumes where you left it.
- [ ] Release build, scrobbling connected: go offline, play a song past the threshold, go online, play another: both appear on the service.
- [ ] Add a .m4b audiobook with the Add box, the file picker and drag and drop: it lands in Audiobooks and plays.
- [ ] Let a track shorter than 15 s play to the end: its skip count does not go up.

### 10-Dec fixes

- [ ] Russian: the library column headers do not overlap.
- [ ] Queue: drag a row by the handle over its cover; double-click the cover (it plays); right-click it (menu opens).
- [ ] Tooltips have no black corners.
- [ ] A row whose cover file is missing shows an icon, not an empty square.
- [ ] Add a link with auto-play off: the finished download shows its length.
- [ ] Album-art background: cover lettering does not make the track list hard to read.
- [ ] Turn on "Accent follows the music", press Reset appearance: the switch is off and your accent is back.

### 11-Dec evening

- [x] Pairing on one LAN: the host opens Profile → Sharing, allows connections and creates an invite; the guest pastes it. Both screens show the same 6-digit code, the host presses Allow, both list each other.
- [ ] Pairing over Tailscale (two PCs on different networks): the same, with Tailscale running on both. The invite text has two addresses (`h=lan,100.x.x.x`).
- [ ] Pairing with no invite open on the host: the guest is refused and the host log says "no pairing invite is open".
- [ ] Open a track's details for an artist whose photo source is slow (turn off the network for one source): the biography shows at once, the photo follows.
- [x] Settings → Appearance: pick Standard, then Automatic: the effects tier follows the hardware again.
- [x] Click Download twice on a track that is downloading: the second click says it is still downloading.
- [ ] Restart twice with tracks no source knows: the second start does not log "Starting batch backfill" for them (they wait a week; Settings → Maintenance run ignores the wait).

### Fedora agent run (2026-12-12)

Run by Claude Code on the Fedora 45 laptop (Wayland, XWayland window), dev build, scratch data folders, driven over the
dev channel with screenshots, the database, `ffprobe` and recordings of a virtual sink. The boxes above are left as
they were: they are ticked by hand. "Partly" means something in the item was not exercised.

| Item | Result | Notes |
|---|---|---|
| Card layout | Pass after fix | At 800 px (the smallest Settings width) the options column was too narrow; the card now stacks there. Two columns at 950 px. |
| Recent images | Pass | 9 imports keep 8; a preview re-applies; × removes it and the cached file. |
| High contrast | Not run | Windows setting. |
| Cover inside audio files | Pass | 300 gives a 300×225 picture, None gives no picture, the library keeps the full cover. |
| Install from zip / No restart | Pass | Prompt, install, run, Reload, Uninstall (the folder is deleted at the next start). Tested with a plugin built from the RadioBrowser source under another id. |
| Built-in plugin name | Pass | Message at start and under Integrations. |
| Linux without a keyring | Pass after fix | Simulated with a dead D-Bus address. A saved proxy password shows the warning; keys saved through the keyring showed none (fixed). |
| Export to the same folder ×3 | Pass | 18 files after three runs. **No menu item calls "export to folder"**; it was run through the dev channel. |
| Repair paths, unplugged drive | Pass | Simulated by renaming the folder: paths kept, song played afterwards. |
| Backup over an existing file | Pass | Valid SQLite file, no `.tmp` left. |
| Playlist import, duplicates setting off | Not run | Read in the code only (`DownloadService` counts a refused add as skipped). |
| Crossfade, then audiobook | Pass | Crossfade is skipped for audiobooks; the book resumed where it was left. |
| Offline scrobbling | Not run | Needs an account and a release build. |
| `.m4b` with Add box / file picker | Partly | Both land in Audiobooks and play. **Drag and drop needs hands.** |
| Track under 15 s | Pass | Play count 1, skip count 0. |
| Russian column headers | Pass | Two window sizes, no overlap. |
| Queue row | Partly | Right-click menu and double-click work (sent as app events, not a real pointer). **Drag handle needs hands.** |
| Tooltip corners | Not run | Needs a real pointer. |
| Missing cover file | Pass | Note icon. |
| Link, then length | Pass | The length shows for a download that did not start playing. There is no auto-play-off setting for links: a finished download plays when nothing else is playing. |
| Album-art background | Partly | List readable; the cover used had no lettering. |
| Reset appearance | Pass | Switch off, accent back. |
| Pairing (three items) | Not run | Skipped by the maintainer. |
| Slow artist photo source | Not run | Needs one source cut off. |
| Effects: Standard, then Automatic | Pass | Resolved tier "Standard (Intel Iris Xe Graphics)", auto on. |
| Download twice | Partly | Playing a downloading track says "Still downloading". **No Download button was found** for a track that is downloading (only the retry action on a failed download). |
| Restart twice, unknown track | Pass | First start backfills it, the second does not. |

Seen and not changed:

- Dev-channel `screenshot` leaves out the sidebar icons on Linux; the real window draws them.
- The file-drop test on a real file manager is still the maintainer's to try.

### Release checks (from PROJECT-STATE)

- [x] Gamepad on a real pad (GameSir, XInput mode): menus, play/pause, volume. It is off by default, so turn it on first.
- [x] Pairing between two PCs: the three pairing boxes under "11-Dec evening".
- [ ] Clean-machine install: Setup.exe on a PC or VM with no .NET and no VLC; the app starts and plays.
- [ ] `release.yml` dispatch on the branch: the `verify` job, the Windows, Linux x64 and arm64 builds, the checksums.
- [ ] Compare the two hand-written SDL and SDL3-CS licence texts in `LICENSES/components` with upstream.

### Loudness leveling and preamp (dev mode, 12-Dec)

- [x] Settings > Audio > Level loud tracks: turn it on; the log says "[Loudness] Scanning N files", then "Scan finished". `loudness.json` appears in the data folder.
- [x] Play a very loud song, then a quiet one: the loud one is turned down, the quiet one is not raised. Try with crossfade on.
- [x] Turn it off: levels go back to the file's own.
- [x-] Drag the equalizer Preamp slider while a song plays: the sound follows without the rapid drop-and-return. (the audio is a little bit laggy, but we can leave it like that.)

### Reset (12-Dec) Will be tested at the end of other feature implementations

- [ ] "Wipe everything" (Advanced) now asks first; Cancel changes nothing.

### Pause downloads (12-Dec)

- [ ] Settings > Downloads > Pause waiting downloads: turn it on, paste 3 links with the limit set to 1. The first starts, the others stay "Queued..." until you turn it off, then they run. Restart: it is off again.

### Duplicates and streak reminder (12-Dec)

- [!] Settings > Maintenance > Duplicates > Review: with two copies of one song, the window lists the group; the suggested one is ticked. Pick the other, press Merge: it stays, plays add up, the other leaves the library, its file is still on disk. "Leave this group alone" skips a group. Check normal and maximized size and Russian.
- [x] Settings > General > Streak reminder (shows when the streak switch is on): turn it on with a live streak and no listening today, in the evening: one message appears, and not again the same day.

### Saved searches (12-Dec)

- [x] Type a search, press the bookmark in the search box, Save this search. Clear the box, open the bookmark, click the entry: the search returns. The x next to it removes it. Still there after restart. Check Russian.
- [ ] Badge toast: after an update, no toast for badges you already have. Earn a new one (e.g. cross a listening-hours milestone): one "Badge earned" toast, not repeated after restart.

### Command palette (12-Dec)

- [x] Ctrl+K (or Ctrl+Shift+P) opens the palette: type "lib" and Enter goes to Library; type a song name, arrows + Enter plays it; Esc or a click elsewhere closes it. Ctrl+L still focuses search. If your keymap.json is old, Ctrl+K may still mean Search: delete the file to get the new default. !Problems detected needs attention!

### Plugin process limits (12-Dec, Windows)

- [ ] With a store plugin installed (or the test fixture), open Task Manager: the plugin host process appears while a radio search runs, and ends when you exit NullWave (also when you kill NullWave from Task Manager). Radio search still works.
- [ ] Store plugin (or test fixture) over a proxy that needs a password: radio search still works and the plugin never sees the proxy password.
- [ ] Installed build (Velopack, under %LOCALAPPDATA%): with a store plugin running, the log says "Plugins run in an AppContainer"; if it says "Job Object only", send me the line above it. Check on Windows 10 too if you have one.
- [ ] Settings > Integrations: a user-folder plugin row shows "Runs inside NullWave"; a store plugin shows "Confined process" (hover for the explanation). Bundled plugins show no label. Check Russian.
- [-] Settings > Appearance: opening the tab still pauses the window for about a third of a second (measured 12-Dec: build 65 ms, the rest is layout of the wallpaper gallery, whose scene previews each hold every scene). Known, not fixed; judge if it is acceptable.
- [x] Settings > General > Edit shortcuts: Change a row, press a key already used (message names the owner, stays waiting), press a free key (row updates, key works in the main window, Help lists it), Reset restores. Check Russian and a narrow window.
- [ ] Settings > Downloads > "At most from one site": set the total to 4 and this to 1, queue four tracks from one playlist: only one runs at a time while a Bandcamp or SoundCloud link beside it still starts. Set it back to 5.
- [x] Track editor: right-click a real file track > Cut or split. Keep a part (e.g. 0:30 to 1:00): a new "(cut)" track appears, plays, and has the right length; the original still plays. Split at two times: three "(part n of 3)" tracks. Try a bad time ("abc") and a time past the end: a clear message, nothing made. Check with a long (1 h) file, an .m4a and a .flac, and in Russian.
- [x] Track editor: select 2-3 tracks of one format > Join into one track: the joined track plays through all of them in the order you selected. Mixed formats (mp3 + m4a): a warning, nothing made. Note: the order is the order of selection; if it comes out wrong tell me and I will add an order picker.
- [x] Settings > Appearance > Slideshow from a folder: choose a folder with 3+ images, "Slideshow started" toast, the background changes on the schedule (set 1 minute) with a crossfade, "Next" moves on, minimizing the window pauses it, "Stop slideshow" keeps the current image and stops changing. Picking one image with Browse ends the slideshow. Check Russian.
- [x] Settings > Appearance > preview: with a portrait photo and Fill, click and drag on the preview: the dot follows and the picture slides to keep that part visible, both in the preview and behind the app; "Centre the picture" resets; the dot is hidden for Fit and Stretch and when there is no image. Also check after a restart that the position is kept.
- [ ] Plugin API 1.2 (needs a test plugin that implements IPlaylistImportProvider): paste a link it takes into the Add box: "Reading the list" toast, a new playlist with its tracks appears, a second paste adds no duplicates to the library. Built-in YouTube and Bandcamp links must still go the old way.
- [x] Settings > Appearance: open the tab a few times and compare the pause with before; all scene tiles and the live scene background still draw, and switching scenes changes the background.
- [ ] Settings > Appearance > Playlist cover as wallpaper: turn on, open a playlist that has a cover: the cover (softened) becomes the wallpaper with a cross-fade. Open Library: your chosen wallpaper is back. A playlist without a cover and the smart playlists keep your wallpaper. Turn it off: nothing changes. Check Minimal effects (no cross-fade).

### W9 / W12 / W13 scenes as data, motion, music reaction
- [ ] Appearance > Wallpaper gallery shows "Night sky" and "Embers"; picking one draws it, and it follows the accent colour.
- [ ] Drop a valid `.json` in the scenes folder (button opens it); reopen the gallery: it appears. A broken file is skipped (see log), nothing crashes.
- [ ] "Slow scene motion" on: Night sky stars drift slowly. Stops on Minimal effects, with Windows animations off (Settings > Accessibility > Visual effects), and when minimized (GPU idle).
- [ ] Reaction on but a normal scene (Aurora) shown: no ffmpeg process starts when a track plays (Task Manager).
- [ ] "Scenes react to the music" on, play a local file with ffmpeg installed: Night sky/Embers brighten with loud parts. Streams do not react. Pause: the scene settles.
- [ ] Check GPU use with motion on, normal and maximized.

### Share a playlist as a file
- [ ] Sidebar > right-click a playlist > "Share as a file...": saves an .m3u8 with every track (none skipped), and no `C:\...` paths inside (open it in a text editor).
- [ ] On a second copy of NullWave (or after removing the playlist) Playlists > Import M3U on that file: tracks you have match by link or artist and title; the dialog counts the ones you lack. Tracks you lack are not added (no LAN sync, no downloads).

### Background / Wallpaper in three cards
- [ ] Appearance has three cards instead of one tall box: Background / Wallpaper (picture, source, opacity, softness, fit, banners), Wallpaper behaviour (accent follows music, playlist cover, motion, music reaction, scenes folder) and Rotation & looks (change automatically, slideshow, looks). Each fits one screenshot in the normal and the maximized window, and every option still works.

### Downloads: the long card split in three
- [ ] Settings > Downloads has separate cards: Files & tags (format, quality, cover, tag writing), Download queue (download on add, block duplicates, concurrent, per site, pause) and Download engine (aria2c, browser cookies). The whole page fits one screenshot in the maximized window; every setting still works.

### Dialog redesign (13-Dec)
- [ ] Ctrl+Shift+P: the palette has no title bar, groups Playback / Go to / App, shows keys as badges, and a footer with ↑↓ / Enter / Esc. The highlight covers only the row, not the group heading. Type a song name: songs appear under "Songs in your library". Esc and clicking elsewhere still close it.
- [ ] Settings > General > Edit shortcuts: every row has Change and Reset in the same place (Reset faint until a key is changed); keys show as badges under the name. Narrow the window to ~400 px, then maximize: names stay readable and the list stays centred.
- [ ] Settings > Integrations: the category chips show counts (empty ones faint); status and "Runs inside NullWave" are badges; buttons wrap in a narrow window. Light and dark theme.
- [ ] Settings > Audio > Equalizer (dev mode): each band shows its dB value above it and a 0 dB tick; with the switch off the whole block is greyed.
- [ ] Settings > General > Provider routing: a tile group says "Choose one.", a check-box group (e.g. Scrobbling) says "Choose any number…" and its checked boxes use the app accent, not the Windows accent.
- [ ] Search box: only × and the bookmark (with a divider). The bookmark popup has a full-width "Save this search" button, a "Saved searches" heading, the list, and the search syntax help at the bottom.
- [ ] Help > What's new: the 0.6.6 list reads as plain release notes (no W-numbers or doc paths), with bold feature names.

### Tidier panels (13-Dec)
- [ ] Add Track popup (dark theme): click in the link box: it keeps the field colour, only the border turns yellow. "Files... / Folder... / Radio..." sit in one row; "Download Queue" is a small heading like "Add from URL".
- [ ] Add Track > Radio...: stations with no plays show no "0 plays"; scroll to the end: the last station is not cut off. Narrow the window to ~400 px.
- [ ] Sidebar: sources with 0 tracks are faded and still clickable; Ctrl+B collapses it with the same fading.
- [ ] Track details: no Save Changes button until you change the title, artist, notes or a tag; it appears then, and goes away after saving.
- [ ] Settings > Smart Features: a dot sits next to "Stopped"; pick a model from the dropdown that has no card: a line says which model is in use.
- [ ] Settings > Updates: both main buttons top right; FFmpeg shows "build YYYY-MM-DD" for a git build.
- [ ] Downloads panel: done jobs show green status text, failed ones red.
- [ ] Add Track > Radio...: genre chips appear above the list; one click narrows the stations, a second click clears it.
- [ ] Radio directory: the play button on a station starts it in the main player without adding it to the library (try a curated and a live one).
- [ ] Search box > bookmark menu: the pin button puts a saved search in the sidebar; clicking it opens the Library with that search; pin again (or remove the saved search) and it leaves the sidebar. Restart: pinned searches are still there.
- [ ] Settings > General > Notifications: turn Success off, then add a track or finish a download: no success toast; an error still shows. Test notification always shows.
- [ ] Ctrl+B collapses the sidebar: an arrow under the logo expands it again (also with the wallpaper on).
- [ ] Settings > Downloads > Saved cover art: pick WebP and 640 px, add a YouTube link, then check the new cover file in the art cache is a small .webp.
- [ ] Settings > Audio (new-audio switch on): turn on Near-gapless albums and play a live album or mix with crossfade off. Listen at the track changes: no pause. Switch crossfade on and the gapless switch greys out.
- [ ] Settings > Appearance: Animation speed Reduced makes panels and fades instant; Relaxed makes them slower. Sidebar sections: switching off Filters or Sources hides them (also in the narrow rail).
- [ ] Ctrl+K: type part of a playlist name or a saved search: it is listed and opens it.
- [ ] Profile: "Next badges" shows up to 4 unearned badges with bars; one fills up as you play.
- [ ] File > Export all playlists (M3U)...: pick a folder; one .m3u8 per playlist, same-name playlists get (2).
- [ ] Settings > Downloads: switch on "Cut non-music parts", download a YouTube music video that has an intro or talking: the saved file is shorter and starts at the music.
- [ ] Paste a YouTube mix with chapters (over 20 min): the dialog asks to split; Yes gives an album of one track per chapter with the right titles and numbers, No adds one track. Try it once with "Cut non-music parts" on and check the chapters still start where they should. NOT yet run against a real video.
- [ ] Windows: start a download and look at the taskbar icon: the green bar fills and disappears when it ends; a failed download leaves a red bar until the next one starts.
- [ ] Download a YouTube song (tag writing on its default for downloads), then open the file in another tag editor (e.g. MP3Tag): custom fields NULLWAVE_SOURCE, NULLWAVE_DATE and NULLWAVE_YTDLP are filled in. Try an MP3, an M4A and an Opus file.
- [ ] Download two songs, delete one file from the downloads folder and change the other in a tag editor, then Settings > Maintenance > Check now: it reports 1 missing and 1 changed, and the toast offers "Download again" which brings the deleted one back. A second check reports nothing new.
- [ ] Copy library.db aside, start NullWave with a fresh empty library (or remove a few songs), then Settings > Maintenance > Rebuild: downloaded songs return with their YouTube link, album and track number; running it again adds nothing.
- [ ] Settings > Updates: when yt-dlp has a newer release, press Update; a "Go back to <old version>" button appears next to the row. Press it: the row shows the old version again and the button disappears. NOT yet run against a real update (it changes the installed yt-dlp).

---

## Test links

Real links from the maintainer (2026-12-07) for manual and dev-channel testing (`import_url`, see [dev control channel and start up flags](GUIDE.md#dev-control-channel-and-start-up-flags)).
Use a scratch `NULLWAVE_HOME` when importing, so the real library is not touched. Each entry is a real download: keep runs small.

| Site | Kind | Link | Covers |
|------|------|------|--------|
| YouTube | Playlist | https://youtube.com/playlist?list=PL3817D41C7D841E23 | Playlist import, enumeration via proxy |
| YouTube | Video inside a radio mix | https://www.youtube.com/watch?v=A7AiISHcA8A&list=RDEMCjA7Hc1Wj8mWb37dxTLPrQ&start_radio=1 | Single video vs. endless "RD" mix handling |
| YouTube | Playlist | https://youtube.com/playlist?list=PLKBWcWelelBAfgpJvrMU-qGGJJ-_Lqt1C | Second playlist |
| SoundCloud | Set | https://soundcloud.com/buzzing-playlists/sets/buzzing-mexico | SoundCloud set import |
| SoundCloud | Discover set | https://soundcloud.com/discover/sets/trending-by-genre:electronic | Generated/system set |
| Mixcloud | Show | https://www.mixcloud.com/stereounderground/021226-stereo-underground-the-lightning-seeds-the-pigeon-detectives-blondie-u2-the-jam-jamie-t/ | Long mix, DJ as artist |
| Mixcloud | Show | https://www.mixcloud.com/CosmicGate/cosmic-gate-wake-your-mind-radio-episode-660/ | Radio episode |
| Audiomack | Album | https://audiomack.com/nove-bloc/album/bh001 | Album import |
| Archive.org | Audiobook (LibriVox) | https://archive.org/details/ourlittleromancousin_2610_librivox | Audiobook, chapters |
| Archive.org | Audiobook (LibriVox) | https://archive.org/details/moby_dick_librivox | Large audiobook |

The links were given with tracking parameters (`si=`, `utm_*`); they are removed above. Pasting the original form is itself a useful test: the app should strip or ignore those parameters.
