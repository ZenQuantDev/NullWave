# Manual tests

Cleaned up 14-Dec-2026: only what is still open is listed. Everything ticked in earlier rounds was removed
(git history keeps it). Contents:

- [How the automated tests are written](#how-the-automated-tests-are-written)
- [v0.6.6: manual tests still to run](#v066-manual-tests-still-to-run)
- [Test links](#test-links)

---

## How the automated tests are written

For logic with edges (limits, parsers, planners, state), tests are derived, not guessed:

- **Equivalence classes:** split the inputs into groups that must behave alike (valid, empty, null, malformed, out of range) and test one of each.
- **Boundary values:** for every limit b, test b-1, b and b+1 (one tick, one item, one character). Example: `TrackEditorBoundaryTests`.
- **Invariants over seeded random input:** a fixed `new Random(seed)` makes hundreds of cases that repeat exactly every run; assert what must always hold (parts touch, cover the whole track, never have length zero).
- **Pairs, not products:** for many switches, test every pair of values together in one `[Theory]` instead of the full product.
- **Mutation testing:** Stryker.NET changes the code (`>` to `>=`, strings emptied, statements removed) and reports which changes no test notices. `TrackEditor.cs` went from 52% to 93% this way; what is left are equivalent mutants (for example log text).
  Install once: `dotnet tool install dotnet-stryker --tool-path <folder>`. Run from `tests/NullWave.Tests`:
  `dotnet-stryker --project NullWave.csproj --configuration Release --mutate "**/Services/Library/TrackEditor.cs" --reporter json --concurrency 4`
  Close any running Debug `NullWave.exe` or keep `--configuration Release` (the build must overwrite files). One file at a time; about 4 minutes each.
- Keep tests deterministic: temp folders, `TimeProvider`, fixed seeds, no network.
- **ffmpeg tests:** use `[FfmpegFact]` (tests/NullWave.Tests/FfmpegFactAttribute.cs). Without ffmpeg and ffprobe on PATH they show as Skipped with the reason, so look at the Skipped count: it must be 0 in a run you trust. If ffmpeg is updated (winget replaces its folder) a stale PATH skips them: check `which ffmpeg`.

---

## v0.6.6: manual tests still to run

Use a build from the current branch. Check each screen maximized and at normal size, and once in Russian.
Playback, screens, languages and window sizes are also covered by the automated smoke run (see
[dev control channel and start up flags](GUIDE.md#dev-control-channel-and-start-up-flags)); the boxes below need hands.
Lyrics, equalizer, ReplayGain, output device and mono are shown to everyone since 23-Dec-2026 (no `--dev` needed).

### 0a. New on 19-Dec

- [ ] **Look pass (19-Dec night):** hover a button (tooltip matches the right-click menu, readable in Light and Dark); open a playlist, Files and Favorites (ring around the tile); Files page: click Name, Length, Size; Library > Artists > Library fades; Profile > Edit Profile opens over the card, frame Glow has no ring, glow also shows in the sidebar avatar.

- [ ] Setup window (Settings > Help > or a fresh data folder): all six steps in English and Russian, normal size and maximized, dark, light and True Black; the left rail is clickable; Skip works.
- [ ] Setup, System Dependencies: stop a tool (for example rename `ffmpeg`): it shows Missing with a copy button; Re-scan finds it again. Deno 2.3+ or Node 22+ counts as the JS runtime.
- [ ] Setup, Appearance: the same choices as Settings > Appearance; picking a look changes the app at once.
- [ ] Sidebar: Favorites (amber star) and Recently Added (blue clock) keep their colours in light and dark; playlist folders use the accent tile.
- [ ] Open Recently Added, Most Played and Forgotten Favorites: each shows its own icon and its own name as the page title, and the header has one icon only.
- [ ] Library > Add Track metadata lookups while MusicBrainz is busy: the log shows few warnings, and "Routing N failed tracks to bulk AI fallback" is rare.
- [ ] Settings > General: the holiday greeting switch hides the greeting on 24-26 or 31 December.
- [ ] Last.fm scrobbling is off on a fresh install.
- [ ] On Playlists or Radio, click Favorites, Recently Added or a source in the sidebar: the Library opens with that filter.
- [ ] Run a metadata backfill while MusicBrainz is busy, then restart: tracks it could not ask are asked again (no week-long wait).

### 0. New on 17-Dec

- [x] Online search works (`--dev`, Ctrl+K, Search online).
- [x] A backup with a password can be made.
- [x] Playback works.
- [ ] Paste a playlist or track link in Add Track: it behaves as before and the window does not pause.
- [ ] Tab to the seek bar: the arrow keys move the song. Click it with the mouse instead: the arrows still skip 5 s as before.
- [ ] Settings > Audio, Tab to a slider: arrows move the slider and do not seek the song.
- [ ] Light theme: the focus outline is easy to see while tabbing.
- [ ] Narrator (Ctrl+Win+Enter): settings switches, sliders and new pop-up messages are read out.
- [ ] Restore that backup: it asks for the password; a wrong one changes nothing; the right one applies after a restart.
- [ ] Command palette for everyone (without `--dev`): Ctrl+K and the button in the search box; type a song, then the last row "Search online".
- [ ] Online search at the smallest window size; the download consent question shows in front of it.
- [ ] Long crossfade: the song still counts as played. Jumping to the end does not count.
- [ ] Quit in the middle of an audiobook: it resumes there.
- [ ] Update a real 0.6.4 or 0.6.5 library to this build: tracks, playlists and covers survive.

### 1. First: work of 14-Dec (15 minutes)

- [x] **Cleaning preview:** Settings > Maintenance > Force clean. A window lists every change (old title/artist > new) before anything is applied. Check it on your real titles ("ft." guests, "A - B" names, brackets); No changes nothing, Yes applies.
- [x] **Rebuild after the id fix:** with a library that has a song named `Artist - Title [nw-xxxxxxxx].ext`, edit the file's tags to swap title and artist, then Settings > Maintenance > Rebuild: no second copy of the song appears.
- [x] **Light taskbar buttons (Windows):** switch Windows to a light taskbar (Settings > Personalization > Colors > Choose your mode / taskbar). Restart NullWave, hover its taskbar icon: the previous / play-pause / next glyphs are dark and visible. On a dark taskbar they are white.
- [x] **Track editor, waveform:** right-click a local file > Cut or split. A waveform appears. "Keep a part": left click sets the start, right click the end. "Split into parts": left click adds a cut, right click removes the nearest. Typed times and marks stay in step.
- [ ] **Track editor, chapters:** download a YouTube mix or open an `.m4b` / `.m4a` with chapters: "Use the file's chapters (N parts)" fills the cuts; Create makes one track per chapter named after it. A file without chapters shows no button. NOT yet run on a real downloaded mix.
- [ ] **Wipe everything:** Settings > Advanced > Wipe everything: Cancel changes nothing; Yes wipes, and the toast names a `NullWave-before-wipe-…` folder in Documents holding library.db and prefs.json (no keys). Copy those two files back to restore. Close and reopen NullWave: the data folder is emptied before the app loads (the old `wipe.pending` marker disappears). Use a scratch `NULLWAVE_HOME`; checked on 14-Dec.
- [x] **yt-dlp rollback:** when a newer yt-dlp exists, Settings > Updates > Update; a "Go back to <old version>" button appears; press it: the old version returns. NOT yet run against a real update. (cannot test currently sorry)
- [x] **Last.fm:** it is off by default and its texts say a Pro key is needed; MusicBrainz is the default source. Check Settings > Integrations in English and Russian.

### 1b. New on 15-Dec (10 minutes)

- [x] Logo in the Windows taskbar and in a window title bar at 100%, 125% and 150%: five fat capsules, readable, not a blob.
- [x] Logo in Settings > Appearance > App logo: switch Graphite and White; pick an accent duo and see the logo take its colours; pick the default again and see Graphite.
- [x] Hold-to-confirm: open Settings > Maintenance > Reset preferences. A click on Yes does nothing; holding Yes (mouse) for about a second shows the bar fill and confirms; releasing early cancels. Same with Space or Enter on the focused Yes. Enter on the dialog alone picks No.
- [x] Same dialog in Light theme: the red Yes button is readable.
- [x] Light theme: accent-coloured labels (selected sidebar row, Settings tab names, links) are dark enough to read; error and success messages too.
- [ ] Animation speed > Follow system: with Windows "Show animations" off (Settings > Accessibility > Visual effects), restart NullWave; panels and fades should not animate. Turn it back on, restart, animations return. (The mode is read at start.)
- [ ] Animation speed Reduced: the sidebar track count and menus/flyouts appear instantly. Normal: the count slides in on import, and the Add Track flyout fades in.
- [ ] A track with a hostile title (paste `..\\..\\x` as the title, then download or export) makes a normal file name.

### 2. Windows, hands or hardware needed

- [x] **High contrast:** Windows > Accessibility > Contrast themes on: the background hides and a note explains why; off: it returns.
- [x] **Queue drag handle:** drag a row by the handle over its cover; double-click the cover (plays); right-click it (menu).
- [ ] **Tooltip corners:** tooltips have no black corners.
- [ ] **`.m4b` drop:** drag an audiobook file into the window: it lands in Audiobooks and plays. (fixed 16-Dec, retest)
- [ ] **Removed stays removed:** remove a track whose file is in the watched folder, restart: it does not come back; Rebuild brings it back.
- [ ] **Swapped-tag duplicates:** Find duplicates lists the local "Minecraft Volume Alpha" copies next to the YouTube songs; if not, note both lengths of one pair.
- [ ] **Bulk remove** asks before removing two or more tracks.
- [ ] **Media flyout name:** play under `dotnet run -- --dev`: Windows shows "NullWave (dev)", not "Unknown app" (may need one restart).
- [ ] **Offline:** with Wi-Fi off, Add Track with a link says you are offline; turn it on, search Radio without restarting.
- [ ] **Offline scrobbling (release build):** connect scrobbling, go offline, play a song past the threshold, go online, play another: both appear on the service.
- [ ] **Playlist import with "prevent duplicates" off:** import a playlist with a song you already have: counted as skipped.
- [x] **Album-art background:** with a cover that has lettering, the track list stays readable. Not reproduced on a test cover (full width); if the right edge looks cut, keep a screenshot.
- [ ] **Taskbar progress:** start a download: the green bar fills and disappears at the end; a failed download leaves a red bar until the next one starts. (fixed 16-Dec, retest)
- [ ] **Plugin store (after the first signed list):** Refresh shows SomaFM and laut.fm with the websites they contact; install both; the radio directory names them as sources; play and add one station of each; uninstall one and install it again.
- [ ] **Install from the website (installed version, after the first signed list):** "Install in NullWave" on the Plugins page: the browser asks, NullWave opens and asks; once with NullWave closed, once with it open.
- [ ] **Plugin process limits:** with a store plugin (or the fixture) running a radio search, Task Manager shows its host process, and it ends when NullWave exits or is killed; a proxy password never reaches the plugin; on an installed build the log says "Plugins run in an AppContainer" (if "Job Object only", send the line above it); Integrations rows say "Runs inside NullWave" (folder plugins) or "Confined process" (store plugins), none for bundled.
- [ ] **Plugin API 1.2:** with a test plugin implementing `IPlaylistImportProvider`, paste a link it takes: "Reading the list" toast, new playlist, no duplicates on a second paste; YouTube and Bandcamp links still go the old way.
- [ ] **Per-site limit:** Settings > Downloads > "At most from one site": total 4, this 1, queue four tracks from one playlist: one runs at a time while a Bandcamp or SoundCloud link beside it still starts. Set back to 5.
- [ ] **Pause downloads:** Settings > Downloads > Pause waiting downloads on, paste 3 links with the limit at 1: the others stay "Queued…" until it is off. Restart: off again.
- [x] **Appearance tab opening:** the pause is about a third of a second (known, not fixed); judge if acceptable. (yeah somewhat normal)

### 3. Features from 12-Dec to 13-Dec, not yet looked at

- [x] **Duplicates review:** Settings > Maintenance > Duplicates > Review with two copies of one song: the group is listed, the suggested one ticked; pick the other and Merge: it stays, plays add up, the other leaves the library, its file stays on disk; "Leave this group alone" skips. (An earlier run was marked as having a problem: note what you see.)
- [x] **Badge toast:** after an update, no toast for badges you already have; earn a new one: one toast, not repeated after restart. (I am not 100% sure, but I think it is working)
- [x] **Scenes as data:** the gallery shows "Night sky" and "Embers" and they follow the accent; a valid `.json` dropped in the scenes folder appears after reopening, a broken one is skipped (see log).
- [x] **Slow scene motion / music reaction:** motion on: Night sky stars drift; stops on Minimal effects, with Windows animations off, and when minimized. Reaction on with a normal scene: no ffmpeg process starts. Reaction on with Night sky/Embers and a local file: they brighten with loud parts, streams do not react. Check GPU use.
- [ ] **Winter wallpapers:** Settings > Appearance: the four winter pictures and "Snowy night", in Dark and Light: text stays readable; "Next painting" walks through them.
- [ ] **Winter website:** on a phone and a PC: the snow falls smoothly, "Turn snow off" stops it and is kept after a reload.
- [ ] **Website front page:** on a phone and a PC: the download for your system comes first; the palette demo works by touch and keyboard; the lyric line lights up while scrolling; the questions open.
- [ ] **Website after publishing:** send the link in a chat (picture and text appear); the two commands in "Check your download" give the SHA-256 on the page.
- [ ] **Wallpaper names:** Settings > Appearance, English and Russian: long names use two lines, the full name shows when you point at them.
- [ ] **Playlist cover as wallpaper:** on, open a playlist with a cover: it becomes the wallpaper with a cross-fade; Library brings yours back; playlists without a cover and smart playlists keep yours; Minimal effects: no cross-fade.
- [-] **Share as a file:** right-click a playlist > "Share as a file…": an `.m3u8` with every track and no `C:\` paths. Import it on a second copy: tracks you have match, the dialog counts the ones you lack and adds none. 
- [x] **Three Appearance cards and three Downloads cards:** each page fits one screenshot maximized, every option still works.
- [ ] **Dialog redesign:** palette (no title bar, key badges, footer, row-only highlight, songs listed); Edit shortcuts (Change/Reset aligned, narrow to ~400 px then maximize); Integrations chips with counts and badges; Equalizer band values and 0 dB tick (dev); Provider routing wording and app-accent check boxes; search box with × and bookmark; What's new reads as plain notes.
- [x] **Tidier panels:** Add Track popup (field colour, one row of buttons, small heading); Radio list (no "0 plays", last station visible, genre chips, play without adding); sidebar fades empty sources; track details Save appears only after a change; Smart Features dot and model line; Updates buttons and FFmpeg build date; Downloads panel green/red statuses; pinned saved searches in the sidebar; Notifications switches (errors always show); expand arrow under the logo; Animation speed; Ctrl+K lists playlists and saved searches; Profile "Next badges"; Export all playlists (M3U).
- [x] **Saved cover art:** Settings > Downloads > Saved cover art: WebP and 640 px, add a YouTube link, the new cover in the art cache is a small `.webp`.
- [ ] **Cut non-music parts:** on, download a YouTube music video with an intro or talking: the saved file is shorter and starts at the music.
- [ ] **YouTube mix with chapters (over 20 min):** the dialog asks to split; Yes gives an album with right titles and numbers; No adds one track; try once with "Cut non-music parts" on. NOT yet run against a real video (16-Dec: try pressing Add right after pasting).
- [ ] **Tag fields in downloads:** download a YouTube song, open the file in another tag editor: `NULLWAVE_SOURCE`, `NULLWAVE_DATE`, `NULLWAVE_YTDLP` are filled (MP3, M4A, Opus).
- [x] **Library health check:** download two songs, delete one file and change the other in a tag editor, Settings > Maintenance > Check now: 1 missing, 1 changed, the toast offers "Download again". A second check reports nothing new.
- [ ] **Rebuild:** copy library.db aside, start with an empty library, Rebuild: downloaded songs return with link, album and track number; again adds nothing.
- [x] **Near-gapless albums (new-audio switch):** play a live album or mix with crossfade off: no pause at track changes; crossfade on greys the gapless switch.
- [x] **Pairing:** over Tailscale (two PCs on different networks; the invite has two addresses `h=lan,100.x.x.x`); with no invite open the guest is refused and the host log says "no pairing invite is open". LAN pairing was checked.
- [ ] **Slow artist photo source:** cut the network for one source: the biography shows at once, the photo follows. (when I am ofline the artist photo and bio is not available at all)
- [x] **Unknown tracks backfill:** restart twice with tracks no source knows: the second start does not log "Starting batch backfill" for them.

### 4. Release gates

- [ ] Clean-machine install: Setup.exe on a PC or VM with no .NET and no VLC; the app starts and plays.
  (Claude, 23-Dec: passed in Windows Sandbox, both installers; no sound device there, so not heard.)
- [ ] `release.yml` dispatch on the branch: the `verify` job, the Windows, Linux x64 and arm64 builds, the checksums.
  (Claude, 23-Dec: run 51318159762 green, Windows x64 checksums match.)
- [x] Compare the two hand-written SDL and SDL3-CS licence texts in `LICENSES/components` with upstream (identical, 17-Dec).
- [ ] Linux: tray and drag and drop on a real file manager.

### Passed, kept for the record

- Fedora agent run, 12-Dec (Wayland laptop, dev build, scratch folders): card layout at 800 px (fixed), Recent images, cover inside audio files, install from zip and Reload, built-in plugin name message, Linux without a keyring (fixed), export to the same folder, repair paths, backup over an existing file, crossfade then audiobook, short-track skip count, Russian headers, missing cover icon, link length, Reset appearance, Standard then Automatic effects tier, restart backfill. Details: [LINUX.md](LINUX.md).
- Ticked by hand earlier: Auto background, weather, accent follows the music, export/import a look, album-art background, mono with the equalizer, lyrics panel and reload, keep playing similar, playlist Next, track details and queue redesign, sleep timer, LAN pairing, gamepad, loudness leveling and preamp, streak reminder, saved searches, palette, shortcut editor, track editor cut/split/join, slideshow, focal point, scenes tab.
- Dev-channel `screenshot` leaves out the sidebar icons on Linux; the real window draws them. There is no "export to folder" menu item; it was run through the dev channel.

---

- [ ] Albums and Artists on a real library: covers, names, a card opens its tracks, Play continues with that album only.
- [ ] Albums or Artists > Review on the real library: only mislabelled tracks are listed; Cancel changes nothing.
- [ ] Light and dark: Albums notices, Radio catalog (country and genre together), Cut or split (shaded part), Review duplicates (quick picks, "Leave this group alone").
- [ ] Cut or split: "Listen to" plays the cut; closing the window clears it from the player bar. Online search (dev): listen on a result plays; closing clears it.
- [ ] Press Play on an artist, a playlist and a smart playlist, then Next a few times: only listed songs play.
- [ ] Crossfade on, with a track shorter than the fade in the queue: it plays and the next one follows.
- [ ] While a list plays (Favorites, an album), remove the next track: Next skips it. Open Cut or split, press Listen, close: Next continues the same list.
- [ ] Backup: with a password set, type a name ending in .db (and the other way round): refused with a message.
- [ ] Round Play button on a playlist or album: under the pointer the icon stays readable, dark and light.
- [ ] Find albums on a real library: the online matches look right before you accept; Cancel saves nothing.
- [ ] Playlist, album and artist headers: maximized and small window, both themes, wallpaper on, collapsed sidebar.
- [ ] With another accent in NullWave, the radio directory tags and duplicate choices follow it, not Windows.

## Test links

Real links from the maintainer (2026-12-07) for manual and dev-channel testing (`import_url`, see [dev control channel and start up flags](GUIDE.md#dev-control-channel-and-start-up-flags)).
Use a scratch `NULLWAVE_HOME` when importing, so the real library is not touched. Each entry is a real download: keep runs small.

| Site        | Kind                     | Link                                                                                                                                       | Covers                                     |
| ----------- | ------------------------ | ------------------------------------------------------------------------------------------------------------------------------------------ | ------------------------------------------ |
| YouTube     | Playlist                 | https://youtube.com/playlist?list=PL3817D41C7D841E23                                                                                       | Playlist import, enumeration via proxy     |
| YouTube     | Video inside a radio mix | https://www.youtube.com/watch?v=A7AiISHcA8A&list=RDEMCjA7Hc1Wj8mWb37dxTLPrQ&start_radio=1                                                  | Single video vs. endless "RD" mix handling |
| YouTube     | Playlist                 | https://youtube.com/playlist?list=PLKBWcWelelBAfgpJvrMU-qGGJJ-_Lqt1C                                                                       | Second playlist                            |
| SoundCloud  | Set                      | https://soundcloud.com/buzzing-playlists/sets/buzzing-mexico                                                                               | SoundCloud set import                      |
| SoundCloud  | Discover set             | https://soundcloud.com/discover/sets/trending-by-genre:electronic                                                                          | Generated/system set                       |
| Mixcloud    | Show                     | https://www.mixcloud.com/stereounderground/021226-stereo-underground-the-lightning-seeds-the-pigeon-detectives-blondie-u2-the-jam-jamie-t/ | Long mix, DJ as artist                     |
| Mixcloud    | Show                     | https://www.mixcloud.com/CosmicGate/cosmic-gate-wake-your-mind-radio-episode-660/                                                          | Radio episode                              |
| Audiomack   | Album                    | https://audiomack.com/nove-bloc/album/bh001                                                                                                | Album import                               |
| Archive.org | Audiobook (LibriVox)     | https://archive.org/details/ourlittleromancousin_2610_librivox                                                                             | Audiobook, chapters                        |
| Archive.org | Audiobook (LibriVox)     | https://archive.org/details/moby_dick_librivox                                                                                             | Large audiobook                            |

The links were given with tracking parameters (`si=`, `utm_*`); they are removed above. Pasting the original form is itself a useful test: the app should strip or ignore those parameters.
