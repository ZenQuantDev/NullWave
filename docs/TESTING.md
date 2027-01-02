# Manual tests

**What to test now, short and in order: [HOME-TESTS.md](HOME-TESTS.md).** This file is the long list behind it.

Only what is still open. Ticked items were removed on 23-Dec-2026 (last full list: `git show d6c77f2:docs/TESTING.md`). Contents:

- [How the automated tests are written](#how-the-automated-tests-are-written)
- [Manual tests still to run](#manual-tests-still-to-run)
- [Test links](#test-links)

---

## How the automated tests are written

GitHub runs them after every push on Windows, Ubuntu, Fedora and Arch (`.github/workflows/ci.yml`). By hand on Linux there is only what a container cannot show: sound, tray, media keys, keyring and the look.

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

## Manual tests still to run

Use a build from the current branch. Check each screen maximized and at normal size, and once in Russian.
Playback, screens, languages and window sizes are also covered by the automated smoke run (see
[dev control channel and start up flags](GUIDE.md#dev-control-channel-and-start-up-flags)); the boxes below need hands.
Lyrics, equalizer, ReplayGain, output device and mono are shown to everyone since 23-Dec-2026 (no `--dev` needed).

### 1. Setup, sidebar and metadata (19-Dec)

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

### 2. Keyboard, backup and search (17-Dec)

- [ ] Paste a playlist or track link in Add Track: it behaves as before and the window does not pause.
- [ ] Tab to the seek bar: the arrow keys move the song. Click it with the mouse instead: the arrows still skip 5 s as before.
- [ ] While a song plays, press on the seek bar, hold the mouse still for two seconds, let go: the bar stays there and the song jumps there.
- [ ] Settings > Updates: choose "Once a day", then change the language twice: it still says "Once a day" (in that language).
- [ ] Files: sort by Length, then click "Name": the list is sorted by name.
- [ ] Profile: type a new name and quit at once; after a restart the name is there. The QR code on the pass gives the new name.
- [ ] Track details: empty the title and save: the old title comes back.
- [ ] Settings > Appearance: start a slideshow, then pick a painting: the folder and its Stop button are gone.
- [ ] A small screen (1366 x 768, or Full HD at 150 %): the main window, Settings, Profile and the radio directory show their title bar and their lower edge.
- [ ] Settings > Audio, Tab to a slider: arrows move the slider and do not seek the song.
- [ ] Light theme: the focus outline is easy to see while tabbing.
- [ ] Narrator (Ctrl+Win+Enter): settings switches, sliders and new pop-up messages are read out.
- [ ] Restore that backup: it asks for the password; a wrong one changes nothing; the right one applies after a restart.
- [ ] Command palette for everyone (without `--dev`): Ctrl+K and the button in the search box; type a song, then the last row "Search online".
- [ ] Online search at the smallest window size; the download consent question shows in front of it.
- [ ] Long crossfade: the song still counts as played. Jumping to the end does not count.
- [ ] Quit in the middle of an audiobook: it resumes there.
- [ ] Update a real 0.6.4 or 0.6.5 library to this build: tracks, playlists and covers survive.

### 3. Track editor and wipe (14-Dec)

- [ ] **Track editor, chapters:** download a YouTube mix or open an `.m4b` / `.m4a` with chapters: "Use the file's chapters (N parts)" fills the cuts; Create makes one track per chapter named after it. A file without chapters shows no button. NOT yet run on a real downloaded mix.
- [ ] **Wipe everything:** Settings > Maintenance > Wipe everything: Cancel changes nothing; Yes wipes, and the toast names a `NullWave-before-wipe-…` folder in Documents holding library.db and prefs.json (no keys). Copy those two files back to restore. Close and reopen NullWave: the data folder is emptied before the app loads (the old `wipe.pending` marker disappears). Use a scratch `NULLWAVE_HOME`; checked on 14-Dec.

### 4. Animation speed and file names (15-Dec)

- [ ] Animation speed > Follow system: with Windows "Show animations" off (Settings > Accessibility > Visual effects), restart NullWave; panels and fades should not animate. Turn it back on, restart, animations return. (The mode is read at start.)
- [ ] Animation speed Reduced: the sidebar track count and menus/flyouts appear instantly. Normal: the count slides in on import, and the Add Track flyout fades in.
- [ ] A track with a hostile title (paste `..\\..\\x` as the title, then download or export) makes a normal file name.

### 5. Windows, hands or hardware needed

- [ ] **Tooltip corners:** tooltips have no black corners.
- [ ] **`.m4b` drop:** drag an audiobook file into the window: it lands in Audiobooks and plays. (fixed 16-Dec, retest)
- [ ] **Removed stays removed:** remove a track whose file is in the watched folder, restart: it does not come back; Rebuild brings it back.
- [ ] **Swapped-tag duplicates:** Find duplicates lists the local "Minecraft Volume Alpha" copies next to the YouTube songs; if not, note both lengths of one pair.
- [ ] **Bulk remove** asks before removing two or more tracks.
- [ ] **Media flyout name:** play under `dotnet run -- --dev`: Windows shows "NullWave (dev)", not "Unknown app" (may need one restart).
- [ ] **Offline:** with Wi-Fi off, Add Track with a link says you are offline; turn it on, search Radio without restarting.
- [ ] **Offline scrobbling (release build):** connect scrobbling, go offline, play a song past the threshold, go online, play another: both appear on the service.
- [ ] **Playlist import with "prevent duplicates" off:** import a playlist with a song you already have: counted as skipped.
- [ ] **Taskbar progress:** start a download: the green bar fills and disappears at the end; a failed download leaves a red bar until the next one starts. (fixed 16-Dec, retest)
- [ ] **Plugin store (after the first signed list):** Refresh shows SomaFM and laut.fm with the websites they contact; install both; the radio directory names them as sources; play and add one station of each; uninstall one and install it again.
- [ ] **Install from the website (installed version, after the first signed list):** "Install in NullWave" on the Plugins page: the browser asks, NullWave opens and asks; once with NullWave closed, once with it open.
- [ ] **Plugin process limits:** with a store plugin (or the fixture) running a radio search, Task Manager shows its host process, and it ends when NullWave exits or is killed; a proxy password never reaches the plugin; on an installed build the log says "Plugins run in an AppContainer" (if "Job Object only", send the line above it); Integrations rows say "Runs inside NullWave" (folder plugins) or "Confined process" (store plugins), none for bundled.
- [ ] **Plugin API 1.2:** with a test plugin implementing `IPlaylistImportProvider`, paste a link it takes: "Reading the list" toast, new playlist, no duplicates on a second paste; YouTube and Bandcamp links still go the old way.
- [ ] **Per-site limit:** Settings > Downloads > "At most from one site": total 4, this 1, queue four tracks from one playlist: one runs at a time while a Bandcamp or SoundCloud link beside it still starts. Set back to 5.
- [ ] **Pause downloads:** Settings > Downloads > Pause waiting downloads on, paste 3 links with the limit at 1: the others stay "Queued…" until it is off. Restart: off again.

### 6. Features from 12-Dec to 13-Dec, and the website

- [ ] **Winter wallpapers:** Settings > Appearance: the four winter pictures and "Snowy night", in Dark and Light: text stays readable; "Next painting" walks through them.
- [ ] **Winter website:** on a phone and a PC: the snow falls smoothly, "Turn snow off" stops it and is kept after a reload.
- [ ] **Website front page:** on a phone and a PC: the download for your system comes first; the palette demo works by touch and keyboard; the lyric line lights up while scrolling; the questions open.
- [ ] **Website after publishing:** send the link in a chat (picture and text appear); the two commands in "Check your download" give the SHA-256 on the page.
- [ ] **Wallpaper names:** Settings > Appearance, English and Russian: long names use two lines, the full name shows when you point at them.
- [ ] **Playlist cover as wallpaper:** on, open a playlist with a cover: it becomes the wallpaper with a cross-fade; Library brings yours back; playlists without a cover and smart playlists keep yours; Minimal effects: no cross-fade.
- [-] **Share as a file:** right-click a playlist > "Share as a file…": an `.m3u8` with every track and no `C:\` paths. Import it on a second copy: tracks you have match, the dialog counts the ones you lack and adds none. 
- [ ] **Dialog redesign:** palette (no title bar, key badges, footer, row-only highlight, songs listed); Edit shortcuts (Change/Reset aligned, narrow to ~400 px then maximize); Integrations chips with counts and badges; Equalizer band values and 0 dB tick (dev); Provider routing wording and app-accent check boxes; search box with × and bookmark; What's new reads as plain notes.
- [ ] **Cut non-music parts:** on, download a YouTube music video with an intro or talking: the saved file is shorter and starts at the music.
- [ ] **YouTube mix with chapters (over 20 min):** the dialog asks to split; Yes gives an album with right titles and numbers; No adds one track; try once with "Cut non-music parts" on. NOT yet run against a real video (16-Dec: try pressing Add right after pasting).
- [ ] **Tag fields in downloads:** download a YouTube song, open the file in another tag editor: `NULLWAVE_SOURCE`, `NULLWAVE_DATE`, `NULLWAVE_YTDLP` are filled (MP3, M4A, Opus).
- [ ] **Rebuild:** copy library.db aside, start with an empty library, Rebuild: downloaded songs return with link, album and track number; again adds nothing.
- [ ] **Slow artist photo source:** cut the network for one source: the biography shows at once, the photo follows. (when I am ofline the artist photo and bio is not available at all)

### 7. Release gates

- [ ] Clean-machine install: Setup.exe on a PC or VM with no .NET and no VLC; the app starts and plays.
  (Claude, 23-Dec: passed in Windows Sandbox, both installers; no sound device there, so not heard.)
- [ ] `release.yml` dispatch on the branch: the `verify` job, the Windows, Linux x64 and arm64 builds, the checksums.
  (Claude, 23-Dec: run 51318159762 green, Windows x64 checksums match.)
- [ ] Linux: tray and drag and drop on a real file manager.

**Ticked, but without a real run:** yt-dlp "Go back to <old version>" (needs a newer yt-dlp to exist); the badge message after an update (the owner was not sure).

### 8. Albums, artists and playing lists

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

### 9. New features of 0.7.2 (26 and 27-Dec-2026)

For everyone: song history, settings as a file, artist photos and similar artists without a key, lyrics timing, tips, the speed work and the one font. The others need `--dev`. State and what Claude tried: [PLAN-0.7.2.md](PLAN-0.7.2.md).

**Check these first** (the newest fixes). Start in the project folder: `dotnet run --project NullWave.csproj -- --dev` (this Debug build keeps its data in `~\NullWaveDev`).

- [ ] Remove many songs: in the library click one song, Shift+click about a hundred below, right-click, "Remove 100 tracks", confirm. Press **Undo** within 6 seconds. The window never freezes, the songs are back, and in their playlists they sit where they sat.
- [ ] Settings > Maintenance > "Sort downloads into artist folders" > "Preview & sort": the list comes almost at once. Cancel moves nothing.
- [ ] Add track (File menu) on the dark theme: every text in the panel can be read.
- [ ] Lyrics timing you set before 26-Dec-2026 is forgotten: set it once more, restart, it is still there.
- [ ] Settings > API keys: save, close NullWave, open again: every saved key has a check mark, ListenBrainz too.
- [ ] Full-screen player (mini player button): pick another accent in Settings > Appearance, its buttons follow. Cover, names and lyrics fade from song to song; shuffle, 10 s skips and repeat work.
- [ ] Tips (start with an empty folder: add `--home "$env:TEMP\nw-tips"`): after the first download and at the first timed lyrics one tip appears, once. "Open Help" opens Help.

**The rest:**

- [ ] Settings > General: "Clear song history", hold Yes: the message says it is cleared. In Russian and dark once.
- [ ] Settings > Maintenance: save the settings to a file, change the theme, load the file, then Undo.
- [ ] Follow a YouTube playlist of your own: new songs show the next day; "Add" gets them.
- [ ] Full-screen player: 30 minutes on a TV or second screen, with a gamepad; closing it brings the window back as it was.
- [ ] System notification: click one while NullWave is minimised. On Fedora: one message arrives at all.
- [ ] Your own transition: set one between two songs you know well and listen to it.
- [ ] Yearly recap: open it and save the picture; look at a song with a cover.
- [ ] Phone folder: "Send to phone" into a **new** folder with "Keep this folder up to date", Syncthing to the phone. Add, correct and remove a song: the phone follows. Do the playlists work? (Samsung Music refused the `.m3u8` list on 26-Dec-2026; 0.7.3 writes `.m3u` too.)
- [ ] Phone folder on a USB stick (FAT32 or exFAT): the second run copies nothing when nothing changed.
- [ ] Album version: on a song from a music video, look for the album version, listen, swap, then Undo. Plays, playlists and cover stay.
- [ ] New songs: follow 5 to 10 artists, small and Georgian ones too, and look at the Artists page after a few days.
- [ ] Music for games: start a Steam game: the offer comes once; play music in it, and the next start offers that music. A full-screen game and Linux (Proton) once.
- [ ] Quieter while friends talk: in a real Discord call the music goes down and comes back; the game stays as loud as it is. Compare with Discord's own Attenuation.
- [ ] Library sync **two real devices, after a backup of both libraries:** pair them, mark each as "My device", press Sync on both, tick the same things, read the preview, start. Then a normal week with "by itself": favorites, a playlist changed on both, one deleted, plays. Nothing is missing at the end.
- [ ] Artist photos: open the profile of a few artists you like (photo with its credit, "Fans also like") and click the credit.
- [ ] Tags: Settings, Maintenance, "Re-sync metadata"; look at some songs that had none.
- [ ] Playlists from Spotify (`--dev`, "+" in the sidebar): with your own file. First without the search, then one list with it. Are the songs the right ones?
- [ ] Sidebar with many playlists (for everyone): drag one far down and into a folder, use the arrows behind the pencil, scroll, and walk through it with Tab. Song lists: scroll fast with covers on; select, drag and right-click songs. On Fedora once.
- [ ] One font (Inter): look through the app once, also in Russian and with the large text size. Is anything cut off? On Fedora once.
- [ ] Lyrics that come late or early: point at them, press "Sooner" or "Later", play another song and come back: the timing is still there.
- [ ] Covers (for everyone): look through the library for dark lines or frames beside square pictures; real wide pictures must stay wide.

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
