# Changelog

All notable changes to NullWave will be documented in this file.
Format follows [Keep a Changelog](https://keepachangelog.com/en/1.0.0/).

## [Unreleased]

### Fixed

- NullWave no longer stops reacting for seconds while several songs download at once.
- Removing thousands of songs no longer freezes the window for a second or two, also while a long list plays.
- A song that is twice in a playlist no longer stays there once after it was merged with a duplicate.

### Security

- A small picture file that claims a huge size (over 120 megapixels) is no longer opened; it could fill the memory.
- Windows: started from another folder, NullWave no longer runs a yt-dlp or ffmpeg that lies in that folder.

### Changed

- A song added from a YouTube link shows in the library in about 4 seconds instead of 7.

## [0.7.2] - not released yet

### Added

- **Song history**: NullWave remembers which songs you played and when, for lists and a yearly recap in a later version. It stays on your device.
  Settings > General switches it off or clears it.
- **Settings as a file** (Settings > Maintenance): save look, sound, playback and sidebar to a file and load them on another PC or give them to a friend.
  Keys, folders, devices, songs and everything that goes online are never in it. Your current settings are saved before a file is loaded.
- **Artist photos and similar artists without a key**: photos come from Wikipedia, with their author and licence under them (a click opens the page of the photo);
  "Fans also like" and missing genre tags come from ListenBrainz.

- **Lyrics timing**: words early or late? point at the lyrics and "Sooner" or "Later" move them by half a second; NullWave remembers it for that song.
- **Tips**: a few short tips show once, and Help has a new "Good to know" part.

### Changed

- **MusicBrainz finds the album version of a song** instead of a concert recording, tells its album, and is asked again when it is busy.
- **Faster**: on Windows NullWave starts in about half the time. With many playlists, making, renaming, moving or deleting one no longer freezes the window for up to a second.
  Long song lists scroll about three times as fast, the library and the pages of artists and albums open sooner, and adding many songs at once no longer makes the window stutter.
- **Many songs at once**: removing them, undoing that and the preview of "Sort into artist folders" are five to ten times faster, and Undo no longer freezes the window for seconds.
- **One font everywhere**: Inter, on Windows and Linux alike, also for codes, paths and logs. Before, Windows showed Segoe UI. Digits have one width, so running times no longer jump.

### Removed

- **The Deezer plugin**: Deezer allows its service only to developers it approved. Photos of artists now come from Wikipedia; photos seen before stay.

### Fixed

- Rebuilding the library brought files back from the "_orphans" folder and left them there, so emptying that folder deleted songs.
  It no longer adds from there, and library songs found there are moved back.
- Covers with a few dark lines beside them are cut square, the saved ones too. Wide pictures stay as they are.
- Saved covers that are a square picture inside a wide video frame lose the frame.
- Dark theme: texts in the "Add track" panel ("Use the copied link", the link box) were black.
- A saved plugin key (ListenBrainz) shows the same check mark as the other keys.
- A YouTube API key that YouTube refuses is now said so when you save it.
- A cover you changed while its song was playing stayed the old one in the player until the next song.
- Synced lyrics light up a moment earlier; before, a line could change after it was already sung.
- Lyrics start at the top again after a song change or a jump back to the intro. They could stay scrolled where the last line was.
- **Spotify links work again**: Spotify gave NullWave an empty page, so every link was "not found on YouTube". A link to an album or playlist now says that only single songs can be looked up.
- Texts about Last.fm: a key you already have still sends your plays for free; only its tags, photos and biographies need Last.fm Pro.
- The guest in "Artist feat. Guest" was called ". Guest" in the song details and in the tags written into music files.
- A folded "AI Playlists" folder in the sidebar opened by itself whenever a playlist changed.
- After a change of the language, some texts on the settings pages were cut off until the page was opened again.
- When a damaged library can be read only in part, "Sweep orphaned files", "Repair paths" and the clean-up of playlists with the same name leave everything alone. Before, they could take the songs that were not read for gone.
- Changing a playlist with such a library no longer drops the songs that were not read.
- The queue: a song queued by hand, moved or taken out no longer plays a second time in its own place, and an order made by hand stays when the playlist changes.
- A song added to a playlist reaches the queue also while a sorted page of it plays.
- SoundCloud short links and "albums" pages add the songs of their sets.
- After the open playlist is deleted, the page goes to the library.
- The lyrics line being sung is larger again, and buttons react to a press again.
- "Reset all preferences" keeps paired devices and does not show the set-up again.
- Joining 32-bit FLAC files keeps 32 bits; a large picture comes back from a backup.
- When the database is busy or the disk is full, saves wait and are tried again.
- Only the five newest backups made before an update are kept.

## [0.7.1] - 18-Jan-2027

### Added

- **Cover editor**: right-click a song > "Edit cover..." crops, turns, mirrors and straightens the picture, removes borders, and sets size, format
  and quality. The original picture is kept, so you can go back at any time. "Remove cover borders" works on several songs at once.
- **Long mixes become albums**: adding a YouTube video over 20 minutes with at least 3 chapters asks whether to save each chapter as its own
  track. Switch the question off in Settings > Downloads.
- **Cut non-music parts of YouTube videos** (Settings > Downloads, off by default): leaves out intros, outros and talking that SponsorBlock users
  marked. Needs FFmpeg.
- **Convert songs and covers**: right-click one or more songs > "Convert..." writes them as MP3, M4A, OGG, Opus or FLAC, or saves their covers as JPEG, PNG
  or WebP. The original songs stay, and tags, cover and lyrics are copied. The library keeps the old files unless you tick "Play the new files from now on". Songs need FFmpeg.
- **Genre and year**: a song added from your disk keeps the genre and year in its file as tags. For songs that are in the library already: Settings > Maintenance >
  Library health > Check > "Read genres from the files". Nothing is looked up online, and tags you have stay.
- **Copied links**: the "Add track" box offers the link you copied, and Profile offers to compare with a copied profile code. Nothing happens until you press the button.
  Settings > General > "Offer copied links" turns it off.
- **A link is no longer lost when you close NullWave right after adding it**: while it is still being looked up, NullWave now asks like it does for running downloads.
- **Other model** (Settings > Smart features): type the name of any Ollama model that is not in the list to download and use it.
- **"Finish setting up"** at the top of the library after setup: what is still missing, with one button for each point.
- **More plugins in the store**: besides radio, the store can now carry plugins for lyrics, music info, weather, scrobbling, local AI,
  playlist import and suggestions. The plugins that come with NullWave can get newer versions there without a new NullWave. The new version is
  used after the next start; uninstalling it goes back to the one that came with NullWave, and your keys and settings stay.
- **Dragging songs in a playlist** looks like the queue: the song fades, a line shows where it will land, and several selected songs move together.
- **Your own order in the sidebar**: the pencil lets you drag entries inside every box (library, filters, sources, folders, playlists). An entry never leaves its box.
- **"Choose your plugins"**: a NullWave without plugins shows this window at the start. Pick what you want; it comes from the signed store, and nothing is fetched before you press the button.

### Changed

- Settings > Integrations: plugins you can install look like the ones you have, sorted by what they do, with the store in its own tab.
- Settings: boxes that belong together are now one box, on every page.
- Settings > API keys shows a key field only while the plugin that uses it is installed.
- Local AI: only one AI app is used at a time. Ollama is the default, LM Studio the second recommendation. Models that cannot answer are no longer offered, answers of very small models are understood, and Jan says when it needs a key.
- The command palette runs an entry with one click.
- One spelling per tag: "Hip Hop", "hip-hop" and "HipHop" are now the same tag when tags come from a file or an online source. "Keep playing similar" compares tags in any case.
- An empty Radio, Audiobooks or Favorites page and a search without results now say what to do on that page.
- Local AI plugins (Ollama, LM Studio, llama.cpp, Jan, KoboldCpp) reach the address you typed through NullWave, like every other plugin.
- **Faster with many songs**: removing thousands of songs takes a fraction of a second instead of several, and Undo no longer freezes the window for seconds.
- **Faster adding**: a song added from a YouTube link shows in the library in about 4 seconds instead of 7.

### Fixed

- Listening to a YouTube result in the online search failed, and the player called it radio.
- The profile shows photos of your top artists instead of a person icon (from Deezer or Last.fm, if that plugin and automatic lookups are on). Photos seen once stay available offline.
- A search in a playlist that finds nothing no longer says that the playlist is empty.
- A song whose file is gone, or that is still downloading, shows its own length in the player instead of the length of the song before it.
- **Spotify links work again**: Spotify gave NullWave an empty page, so every link was "not found on YouTube". A link to an album or playlist now says that only single songs can be looked up. NullWave also compares the length, so it no longer offers a long mix in place of the song.
- Rebuilding the library brought files back from the "_orphans" folder and left them there, so emptying that folder deleted songs.
  It no longer adds from there, and library songs found there are moved back.
- When a damaged library can be read only in part, "Sweep orphaned files", "Repair paths" and the clean-up of playlists with the same name leave everything alone, and changing a playlist no longer drops the songs that were not read.
- When the database is busy or the disk is full, saves wait and are tried again.
- The guest in "Artist feat. Guest" was called ". Guest" in the song details and in the tags written into music files.
- NullWave no longer stops reacting for seconds while several songs download at once.
- **The queue plays every song once**: a song queued by hand, moved or taken out no longer plays a second time in its own place, and an order made by hand stays when the playlist changes.
- A song added to a playlist reaches the queue also while a sorted page of it plays, and after the playing playlist was emptied, Next no longer goes on in the library.
- After the open playlist is deleted, the page goes to the library instead of staying empty.
- A song that is twice in a playlist no longer stays there once after it was merged with a duplicate.

### Security

- A small picture file that claims a huge size (over 120 megapixels) is no longer opened; it could fill the memory.
- Windows: started from another folder, NullWave no longer runs a yt-dlp or ffmpeg that lies in that folder.
- The separate process of a store plugin gets only a short list of harmless environment variables. Before, it got everything except NullWave's own.

## [0.7.0] - 01-Jan-2027

"Christmas Rose".

### Added

- **Command palette** (Ctrl+K, or the button in the search box): one box to run commands, change page, play a song, open a playlist or a saved search.
- **Online search**: type in the palette and choose "Search online" to search YouTube and SoundCloud. Listen first, then add the song or
  download it. "Find another version" in the failed downloads list uses the same search.
- **Lyrics panel**: synced lyrics that follow the song, from the song file or from LRCLIB (free, no key; switch it on in
  Settings > Integrations).
- **Track editor**: right-click a song > "Cut or split..." keeps a part or splits it at the times you choose on a waveform, or
  at the chapters in the file. Select several songs of one format > "Join into one track". New files are saved next to
  the original without losing quality; the original is never changed. Needs FFmpeg.
- **Sound** (Settings > Audio): equalizer with presets, ReplayGain, "Level loud tracks", mono, choice of output device, and
  albums without gaps.
- **Plugin store** (Settings > Integrations): signed plugins, checked before every install, and store plugins run in a
  separate process. Nothing is fetched until you press Refresh or open an install link. "Install in NullWave" on the website opens the
  app, which asks before it installs (installed versions; the portable one does not take links). Each plugin shows the websites it contacts before you press Install. The radio directory now lists the stations of every radio plugin
  that is on, and says which one each station comes from.
- **Stop button for playlist downloads** in the "Add track" window. Songs already downloaded stay; the rest is dropped and does
  not continue at the next start.
- **Unfinished downloads continue**: songs still waiting or half done when NullWave closes (or the PC turns off) are
  kept and go on at the next start, together with the playlist they belong to.
- **Closing while songs download** asks first: keep NullWave open, stop and close (they continue next time), or finish
  in the background, where the window hides and NullWave closes by itself after the last song.
- **Failed downloads list** in the download window: every song that did not download, with the reason and a retry
  button. It is kept after a restart.
- **Tray icon** (off by default): Settings > General > Closing the window. Closing then hides NullWave and the music goes on.
  Its menu shows the song and the downloads, with play or pause, next, previous and favorite. On Windows it is the normal Windows menu, light or dark.
- **City search for the weather**: Settings > Smart features finds your city by name instead of asking for coordinates.
  The name goes to Open-Meteo only when you press Search, and the location is kept to about 1 km.
- **Send to phone** (File menu): copies your songs into one folder per artist, with tags, covers and playlists, ready
  to copy to a phone by USB. The next export only copies what is new.
- **Find duplicates by sound** (Settings > Maintenance): finds the same recording under another name or in another
  format. Runs on your PC with FFmpeg; nothing is removed until you choose.
- Density (Compact, Comfortable, Relaxed, and a super-compact switch) now reaches every window, menu and dialog.
- **Artist folders for downloads**: Settings > Maintenance sorts the songs in the download folder into one folder per
  artist, with a list to confirm first. Settings > Downloads can do the same for new songs (off by default). Only files
  NullWave downloaded move; their names stay the same and nothing is overwritten.
- **Cover editor** (with `--dev` until tested): "Edit cover..." in the song menu and the detail panel. Remove borders,
  crop (free, square, original shape), turn, mirror, straighten, largest size, JPEG/PNG/WebP and quality, undo/redo,
  reset, and hold to see the original. The untouched picture is kept, so editing again loses nothing. "Remove cover
  borders" in the menu does it for several songs at once.
- **Winter wallpapers** (Settings > Appearance): Hiroshige's Evening Snow at Kambara, Winter Night in a Dutch Town by Jacob Cats, A Winter Sky by
  George Inness, a winter photograph by William B. Post (all CC0, Cleveland Museum of Art), and the drawn scene "Snowy night", which does not move.
- Christmas Rose theme, sidebar sections you can move and hide (at most 6 pinned searches), and a few hidden badges.
- **Run setup again** in Settings > Help: the setup window from the first start, with your current choices.
- Sidebar sections and folders slide open and closed.
- Sidebar sections also move with Alt+Up and Alt+Down in Settings > Appearance.
- **Save queue as playlist**: button in the queue, its right-click menu, or Ctrl+S. Keeps the order; radio is left out.
- **Lyrics from the song file**: plain or timed lyrics in MP3, FLAC, OGG and M4A files are shown
  first, without asking online. Settings > Audio > "Prefer lyrics in the song file".
- **Keep the PC awake while playing** (Settings > Audio, off by default): no sleep during a song; the screen can still
  turn off on Windows.
- **Import M3U** is now also in the File menu and in the sidebar's "+" menu, and opens the new playlist when it is done.
- **Import summary**: after a playlist import the message says how many songs are new, already in the library and
  missing. With missing songs, "Copy missing list" copies their names.
- **Silence between songs is skipped** while crossfade or gapless is on: up to 10 seconds at
  the end of a song and the start of the next. Not inside an album. Needs FFmpeg.
- **Sort menu for Albums and Artists**: by name or number of songs, in both directions.
- **Finish setting up** (with `--dev` until tested): a card on top of Library lists what is still open after setup: no songs,
  missing tools, or no AI app. It goes away when everything is solved.
- The Appearance step of setup shows a small preview of NullWave in the chosen theme and colors.
- **Also offer test versions** in Settings > Updates: get betas on a stable version, or go back to stable versions only.

### Changed

- **Settings > Integrations** is tidier: buttons and switches on the right, a search box as wide as the list, cards of equal size, and
  installing from a folder or zip in the "More" menu.
- **ReplayGain is on** (per track) for songs that carry ReplayGain tags, so some may play quieter or louder than before. Settings > Audio
  turns it off.
- **Smart features** page: one list of AI models that says how each runs on this PC, with one button to use or download it.
  Mood mix and tagging with a chatbot stay usable while AI is off. The separate "Plugged in" model is gone.
- **Newer AI models**: Qwen 3.5 (2B, 4B, 9B) and Gemma 4 replace the old list, chosen by measuring them with NullWave's own
  requests. New installs start with Qwen 3.5 4B; a model you already picked stays.
- **AI search understands the request**: `ai: rainy evening drive` also finds songs without those words in the title or tags.
  AI playlists have up to 25 songs.
- Import reads each file's tags once instead of three times.
- **Mood mix varies more**: the AI also sees rarely played songs, and songs without tags when few songs match.
- Color names are translated.
- Starting NullWave a second time shows the window that is already open instead of doing nothing.
- In the song details, "Fans also like" comes after all of the artists.

### Fixed

- When the computer's clock was set back, Play/Pause, Next and Previous could do nothing for hours. Dates saved while the clock was wrong no longer stop backups,
  update checks and file checks, and no longer raise skip counts.
- Settings > Appearance: long wallpaper names were cut off, and "Night sky" and "Embers" had no description and no Russian name.
- Settings > Integrations: the coloured dot next to "Needs setup" was missing, and plugin descriptions were English in the Russian app.
- Radio stations with a playlist address (.pls or .m3u) did not play and gave no message. They play now.
- Stations added from a radio plugin other than Radio Browser were labelled as Radio Browser stations, so "repair radio streams" could mark a working station as dead.
- On a small screen the window opened too big: on Windows the title bar with the close button was above the screen, on Linux the player bar was cut off. The window now fits the screen.
- Dragging the seek bar: when you held the mouse still before letting go, the song did not jump. It does now.
- "Add to playlist": a playlist made while a search was typed was not chosen, so the songs were not added.
- Changing the language could switch automatic update checks to "Never". If you changed the language in an older version, look at Settings > Updates once.
- Track details: saving with an empty title no longer leaves a song without a name.
- Profile: a name typed just before quitting is kept, and the QR code follows a new name.
- Files: a click on "Name" works again after sorting by length, and "Length" is in the sort list.
- A playlist file can no longer be imported without a name.
- MP3 files made by a new FFmpeg showed double their length until they were played, and half their bitrate on the Files page.
- Linux: two files whose names differ only in capital letters are both imported, and a playlist file finds the right one.
- Dropping songs or folders from the file manager on the window did nothing since 0.6.5, on Windows and Linux. It imports them again, anywhere on the window, and says so when a single song is already in your library.
- Playing a song whose file is gone (for example on a USB stick that was pulled out) stopped without a word. Now a message says that the file is no longer there.
- Artist info: songs saved from a channel such as "Crystal Castles official" get the biography, photo and fans of the artist.
- Artist info: the biography appears at once instead of waiting up to 8 seconds for a slow source (MusicBrainz is often busy).
- "Roxy Music" and other artists whose name ends in the word "Music" keep their full name. Songs saved before as "Roxy" stay as they are until you edit them.
- Settings > Appearance: a slideshow folder is no longer listed while a scene or painting is shown.
- Settings: the wallpaper page no longer shows the "Auto" options after you pick a scene, "System default" in the audio outputs follows the language, and the plugin list is not empty after you remove the last plugin of a category.
- The menu bar (Alt or F10) never appeared: it was there, but 0 pixels high. File, Library, Settings and Help can be used again.
- Windows: about the last second of every local song was cut off. Now at most a quarter of a second is lost.
- Gapless never started; songs followed each other with the normal pause.
- With shuffle on and an empty queue, a song could be passed over when it was too short to fade in or not on the PC.
- Typing an `ai:` request with a pause in it could make two playlists. Only the last request makes one.
- Searching for text with a colon, like "Re:Zero", listed the whole library. `Artist:` with a capital letter now filters too.
- Continuing several downloads at start could fail one of them or upset the download list. When two playlists download
  at once, each keeps its own message.
- A song from a playlist that had arrived was removed from the library when its cover or tags could not be finished.
- Covers for songs from files are searched with the artist too; before only the title was used, which gave wrong covers or none.
- "Relink file" could save the wrong song when the details panel changed while the cover was loading.
- Adding a file that is already in the library now says so. Song lengths read again by Maintenance are right for MP3 files.
- Linux: USB drives and CDs show in the file browser.
- Messages about adding songs to a playlist, moving a playlist and checking radio stations are translated.
- Importing songs into a large library is faster, and NullWave loads fewer covers into memory at start.
- A song that finished downloading could fail to play because its tags were still being written.
- "Download on Add" had no effect: songs were downloaded even when it was off. Now a song added by link or from Spotify is
  only listed, and is fetched when you play it. Playlist imports always download.
- "Auto-play next track" had no effect: the next song always started. When it is off, playback now stops after the song;
  songs you queued yourself and the chapters of an audiobook still follow.
- Adding a link from a site whose name only ends like a known radio site no longer offers the channels of that radio.
- Shortcuts with the + or / key show that key in the command palette and the shortcut list.
- Mood Mix at start could fail when another message appeared or closed at the same moment.
- Russian: slider units (мс, с) and the "Live" and "Audiobook" labels in the song details.
- Importing a folder saved audiobooks (.m4b, or an audiobook genre) as music.
- Removing many songs, or undoing it, no longer saves the same playlist again for every song.
- Radio catalog: a slow first answer could replace the results of a search. Two messages there are now translated.
- Relink: a link typed after choosing a file was ignored.
- Double-clicking a button in a song row, or the empty part of a list, no longer starts a song.
- After a cancelled drag in a playlist, dropping text from another app could move a song.
- First start: What's New no longer opens together with the setup window.
- Saving the profile card says so when it fails, and its window texts are translated.
- Songs on a USB stick or network drive were deleted for good instead of going to the Recycle Bin, which such drives do
  not have. They now go to a hidden `.trash` folder beside the song.
- Songs and audiobooks of an hour or more showed a wrong length ("15:00" instead of "1:15:00").
- Progress messages could disappear while the work was still going on.
- Skipping silence and wallpapers that react to music did nothing when FFmpeg was installed but not in the PATH.
- Ollama in Docker or WSL is found when its address is entered in Settings.
- After changing the location, mood mix used the weather of the old place for up to an hour.
- A profile picture or banner that cannot be used says so. Last.fm connection messages are translated.
- Dates use the language of the app, and times such as "last played" are shown in local time instead of UTC.
- Settings survive a power cut during saving, and changes made just before "Restart to update" are kept.
- If an update cannot be installed, NullWave says so. The same for a proxy password that could not be saved.
- "Stop slideshow" disappears after choosing one image; "Reset appearance" also resets the rotation.
- A cancelled download no longer turns the taskbar icon red.
- When a playlist download broke off because of an error, its progress message stayed until NullWave was closed.
- Importing a long M3U file saved the playlist again for every song. It is now saved once.
- A Spotify link without a match on YouTube, a declined download and a song already in the library showed no message. Now they do.
- After a failed mood mix, Settings kept saying "Generating...". The weather message asked for an OpenWeather key that is not needed.
- "Export to folder" stayed at 0 until the end; it now counts.
- API keys: after "delete all keys" new keys can be saved again even if the old key file was damaged, and a failed save shows a clear message.
- Pairing devices: timeouts and refusals are explained in plain words, also when an invite was already used.
- Pairing devices: a computer whose clock is 5 minutes fast or more could not use any invite ("expired").
- A plugin whose files cannot be read is listed with the reason.
- A wallpaper slideshow goes on when the image on screen was deleted. The True Black warning also covers paintings, album art and Auto.
- Track editor: a part cut from a FLAC file showed the length of the whole song in other players, and joining FLAC files could leave out a song without a message.
- Profile: "Save as image" cut off the QR code of the NullWave pass, so it could not be scanned, and the exported profile card had no picture in the avatar circle.
- Month names (Added column, "Member since") kept the old language after a language change until the next start.
- Russian: "Recently added" in the sidebar was cut off on Linux.
- A stopped playlist download named an internal code such as "BotCheck"; it now says what to do.
- Russian: messages for AI search, mood mix, playlist downloads, export, import and errors, and the tool states in setup, are translated.
- The match column in the M3U import window was cut off; it now shows a tick or a cross.
- Russian: titles of messages and the "Custom" sort order were in English, "4 треков" is now "4 трека", and the plays column in
  playlists is no longer cut off.
- The AI model you picked was replaced by the "Plugged in" model at every start, even with switching turned off.
- The page said an AI model was ready when it was not downloaded. It now names the model that is really used.
- Albums and Artists: cards line up with the page edge and fill the width in every density; the empty page says what to
  do, like the other pages; texts follow a language change.
- The selected page Files, Favorites, Recently added and the source filters had no coloured row in the sidebar.
- The sort arrow in the toolbar did not turn when you sorted by a column header.
- Covers read from audio files kept the black frame of a video thumbnail. Pictures that are not square are now trimmed;
  covers already saved stay as they are.
- Trimming could leave a thin dark line beside a removed frame.
- A playlist download could trim a cover you had picked by hand.
- Cut or split songs share one cover: changing or resetting one no longer deletes the other's.
- A picked phone photo could come out sideways, and see-through pictures got a black background. The same for downloaded covers saved as JPEG.
- A missing optional program (for example Deno) was logged as a warning at every check.
- "Move orphaned files" also looks in folders one level below the download folder, for files NullWave named.
- A song could be added twice after another one was removed.
- Shuffle stopped when it reached a song that had been deleted.
- Generating a mood mix deleted your own playlists whose names start with "Mood:".
- Mood mix missed songs tagged "rock", "acoustic" and similar, because it looked for "Rock/Metal" and "Ambient/Chill".
- Newer AI models gave no usable answer in Ollama, llama.cpp and KoboldCpp, because they used up the answer length by thinking first.
- Small AI models lost most songs when tagging several at once.
- An AI answer that could not be read made an AI search end with no songs.
- The change notes in About were cut in the middle of a sentence.
- The sort menu kept its old language after a language change.
- yt-dlp could keep running after NullWave was closed or crashed (Windows).
- Stopped downloads no longer leave part files behind.
- A language chosen in Settings was lost on restart while the setup window was still open.
- Some maintenance tasks left a "running" message on screen after they had finished.
- Closing NullWave right after a download could lose the details found for that song.
- "Daily" and "Weekly" update checks ran at every start in copies that cannot update themselves.
- Each automatic backup left a small useless file (`.tmp-shm`) in the backups folder.
- "Member since" in Profile always showed the current month, and the Veteran badge could not be earned.
- A radio address without a known ending (such as `.../kexp160.aac`) was added as a song.
- Song rows: the source "Local", an unknown artist and the month now follow the app's language at once, and file sizes too.
- The columns of the song list fit beside the queue and lyrics panels.
- Linux: deleting the API keys in a second data folder made the keys of the normal folder unreadable.
- Linux: the window opened about 10 seconds late while the keyring was closed or not set up.
- Linux: GNOME showed a gear instead of the NullWave logo (AppImage and AUR package).
- A shuffled playlist plays every song once before one comes again, "Previous" goes back to the song heard before, and the
  queue follows the song you clicked. "Add to queue" also works for a song that was already lined up.
- "Re-sync metadata" removed the tags you had typed. It now only adds tags, and automatic tagging leaves songs that have tags alone.
- Undo after removing songs puts them back at their old place in every playlist, also when their drive is unplugged.
- "Wipe everything" went on when the safety copy could not be saved. Now nothing is wiped then.
- Backups contain playlist covers and wallpapers. After a time with a wrong clock, backups with a date in the future no longer
  push out the real ones or win a recovery.
- Importing a playlist with a name that is already used mixed the two playlists at the next start.
- Downloads as WAV, songs with very long Japanese, Chinese or Korean titles (Linux) and SoundCloud sets work.
- A new song at the path of an old one no longer shows the old cover, and an error page is no longer saved as a cover.
- Muting while a song fades in or out stays muted.
- Searching for "Artist - Title" finds the song. The Radio Browser catalog comes back after a start without internet.
- Importing a folder says how many files failed, and a full disk leaves no half-copied song.
- "Restart to update" asks about running downloads first, like closing the window.
- An API key you empty and save is really removed.
- Linux: when the keyring is locked, NullWave says that saved keys can't be read, and does not pair devices with a temporary identity.
- Adding, moving or removing songs in the playlist that plays changes what comes next, without losing songs, also with shuffle.
- Starting a playlist whose first song is still downloading no longer ends the one that plays.
- The volume no longer jumps when you move the slider or pause while songs fade into each other.
- Undo also works when a song and its playlist were both removed, and says so when a song cannot be brought back.
- Songs from a SoundCloud set get their real names, and pages with a person's likes, tracks or reposts import all songs.
- Track editor: joining WAV, M4A, OGG or WMA files that do not fit together made noise. Now NullWave says that they cannot be joined.
- Track editor: joining FLAC files with different sample rates, bit depths or channels uses the best of them; before, the first file decided.

### Removed

- Smart features: "Refresh interval" and "Smart Shuffle confidence". Neither ever did anything.

## [0.6.6] - 20-Dec-2026

### Added

- **New setup window** (six steps, wider, scrolls only when it must): language and eight feature switches first, then Appearance (the same
  pickers as Settings > Appearance), System Dependencies (what is needed and what is optional, with a copy-install-command button), Services and
  API keys (which sources need a key and which need none), Vault and Playback and Safety. The left rail is clickable and shrinks on narrow windows.
- System Dependencies now also detect the JavaScript runtime (Deno 2.3+ or Node 22+), Ollama and the AI model in use, ffmpeg and aria2.
- Settings > General: a switch for the one-time holiday greeting.
- Smart playlists have their own icons: a clock for Recently Added, a rising arrow for Most Played, a broken heart for Forgotten Favorites.
- Holiday touches: two profile badges (listen on Christmas Day, listen on New Year's Day; the day is your own local day and needs 10 minutes of listening) and a one-time greeting toast on 24-26 December and 31 December - 2 January.
- **Albums and Artists** pages in the sidebar: cards for every album and artist in your library (round for artists).
  A card opens its tracks in the usual track list; an album is listed in track order, and guests stay on the first
  artist's card.
- **Review** button on Albums and Artists when files named "Song - Album" were read as artist and title: every change is
  previewed, you type the artist, and each album can be left alone. Importing a folder and title cleanup no longer read
  such names that way.
- Radio catalog: station tiles and a country filter. Duplicates: keep the local, most played or oldest copy in every group at once. Albums notices share one card, and the sidebar count says "N of M" while a page lists only part of your music.
- Play and Next stay inside the artist, album, playlist, favorites, recent or source page you started from; Play on a smart
  playlist works. The details panel closes when its track is removed.
- **Find albums**: fills in missing albums from your files' tags first, then from your music info sources, which get
  the song and artist names. Online matches are shown before they are saved; your files are not changed.
- Playlists, albums and artists share a new header: large cover, big title, track count and length, round Play button.
- Backups can be password-protected: type a password next to Backup database and the file is encrypted. Restoring it asks for the password.
- Small motion polish: the sidebar track count slides in when it changes, and menus, flyouts and dropdowns open with a short fade and grow. Both follow the Animation speed setting.
- Keyboard focus: the focus ring is now drawn completely on every control (it was cut off, showing only its top-left corner). Round on player buttons, dark on the filled play button.
- Dev tool: `screenshot` can capture the open flyout or menu (`window: Popup`), and `state` reports how many popups are open.
- Toast buttons and messages for failed downloads, AI playlists ("Retry", "Play now") are translated.
- Settings > Appearance > Animation speed has a new "Follow system" choice, the default for new installs: animations switch off when Windows "Show animations" is off. Your saved choice is kept.
- The Library page shows a short empty state (instead of a blank list) when there is nothing to show, with a hint to add tracks or clear the search.
- One typeface for the whole app: Inter for text everywhere (Windows, Linux and macOS now look the same), and one monospace for ids, paths and code. Both are named tokens in `Themes/Typography.axaml`.
- Hold-to-confirm: deleting a file to the Recycle Bin, Wipe everything, Reset preferences, the orphan sweep and deleting a sidebar folder need Yes to be held for 0.8 s (mouse, or Space/Enter). No is the default button.
- A smaller logo for tiny sizes (taskbar, title bars): five bold capsules instead of eleven thin ones.
- New logo: a squircle tile with a row of joined capsules as the sound wave and water lines behind it. It replaces the placeholder in the sidebar, the rail, Settings, About and Onboarding, and is the window and exe icon (Windows `.ico`, macOS `.icns`, Linux PNG/SVG). It is Graphite by default, White can be picked in Settings > Appearance > App logo, and any accent duo dresses it in its own colours.
- Settings > Updates: after a yt-dlp update, a "Go back to <version>" button undoes it if downloads break (uses yt-dlp's own --update-to).
- Settings > Maintenance > Rebuild library from files: puts back songs found in the download folders that the library lost, using the source link and tags stored in the files. It also re-links entries whose file went missing. Nothing is deleted.
- Settings > Maintenance > Check downloaded files: finds downloads that went missing or changed since NullWave saved them, and offers to download the missing ones again. Runs by itself once a week a minute after start (switchable) and only speaks up when something is wrong.
- Downloaded files now carry a source passport in their own tags (source link, download date, yt-dlp version), so you can tell where a file came from even if the library database is lost. Written only where tag writing is allowed; the file hash is kept in the database and refreshed after every tag write.
- Windows: the taskbar icon shows download progress (a red bar if the last download failed).
- Settings > Downloads: choose the format (original, JPEG, WebP) and largest size (original, 640 or 1280 px) of cover art saved from now on.
- Settings > Appearance: animation speed (Reduced, Normal, Relaxed) and show/hide for the sidebar Filters and Sources sections.
- The profile lists the nearest badges still to earn, with progress bars.
- File > Export all playlists (M3U): one M3U file per playlist into a folder you pick.
- Saved searches can be pinned to the sidebar from the search-box menu; a click runs the search in the Library.
- Settings > General > Notifications: switch information, success and warning toasts off (errors always show) and send a test toast.
- `dotnet new nullwave-plugin` template (`templates/nullwave-plugin`): a plugin project with manifest, a sample lyrics provider and tests on the fake host. Install with `dotnet new install templates/nullwave-plugin`.
- `NullWave.Plugins.Testing`: a fake plugin host (in-memory settings, recorded logs and toasts, scripted HTTP, hand-raised playback events) so plugin authors can unit-test without the app.
- **Clearer dialogs:** Edit shortcuts lines up every row and always shows Reset; plugin filters show how many plugins each has; the equalizer shows each band's value and a 0 dB mark and greys out when off; saved searches have their own heading.
- Downloads: the long Engine & behaviour card is split into three cards (Files & tags, Download queue, Download engine).
- Appearance: the tall Background / Wallpaper box is split into three cards (wallpaper, behaviour, rotation and looks).
- **Share a playlist as a file:** right-click a playlist > "Share as a file…". The file leaves out folders from your computer; the other person opens it with Import M3U.
- **New wallpaper scenes**, and you can add your own from the scenes folder. Scenes can drift slowly or react to the music; both are off by default and stop on Minimal effects or when Windows animations are off.
- **Playlist cover as wallpaper** (Settings > Appearance, off by default): while a playlist is open, its cover softly becomes the background.
- Settings > Appearance does less work when it opens.
- Artist biography falls back to Wikipedia (no key) when no metadata source has one; a track by several artists lists the other credits (up to 5) under the main artist.
- Plugin API 1.2: `IPlaylistImportProvider` (a plugin takes a link type pasted into the Add box and its list becomes a new playlist, max 1000 tracks, http/https entries only) and `IDiscoveryProvider` (suggestions from recent plays; the host service exists, no screen uses it yet).
- **Wallpaper slideshow from a folder:** Settings > Appearance > "Slideshow from a folder" uses the png, jpg and webp images of a folder as the background in name order, on the existing automatic-change schedule (15 minutes unless you set another), with the same crossfade. Choosing a single image ends it.
- **Wallpaper focal point:** with Fill, click or drag on the preview to choose which part of a cropped picture stays visible; "Centre the picture" resets it.
- Settings > Maintenance > Wipe everything first saves a copy of your library and settings (not your keys) in a new folder under Documents, and tells you where it is. Files the app still holds open are removed the next time it starts.
- Cleaning removes YouTube's translated "- Topic" channel suffix too (Тема, Thema, Tema, Tópico, Temat, Argomento, Thème, トピック, 주제), in titles and in downloads.
- Settings > Downloads: "At most from one site" caps how many downloads run at once from the same site (YouTube, Bandcamp and so on), on top of the total cap. 5 keeps the old behaviour.
- Edit shortcuts refuses a bare typing key for an action that also works while you type (it would fire in every text box).
- Settings > General > Keymap: "Edit shortcuts" opens an editor. Press Change, then the new keys; keys another action uses are refused; Reset puts the default back. Changes are saved to keymap.json and apply at once.
- Settings > Integrations: a plugin row says where the plugin runs and how far it is held back (confined process, separate process, or inside NullWave). Plugins that ship with NullWave show nothing.
- Store plugins on Windows now run in an AppContainer: no network of their own, no access to your keys, library or other files. If the system cannot do that, they run in the Job Object only and the log says so.
- Store plugins no longer make network requests themselves: NullWave makes them for the plugin (allowed domains, proxy and request pauses apply), which is the groundwork for confining the plugin process.
- Store plugins now run in a Windows Job Object: they cannot start other processes, are capped at 1 GiB and end when NullWave exits. This is not a full sandbox yet.
- A toast when you earn a new profile badge (the first start only records badges you already have).
- Saved searches: a bookmark button in the search box saves the current search and brings it back later (up to 20).
- Duplicate review window (Settings > Maintenance > Duplicates > Review): pick which version of a song stays in each group; plays, favourites and playlist places move to it, music files are never deleted.
- Pause waiting downloads switch (Settings > Downloads); downloads already running finish. Resets at restart.
- Streak reminder (Settings > General, off by default): one in-app message on an evening when a streak is about to end.
- File menu: Export as playlist (M3U) and Export to folder.
- Effects tier: Automatic / Standard / Minimal choice (before, Standard could not be undone).
- Track details: artist first, with photo and facts gathered from every enabled source; a differently named artist is ignored.
- Quieter log: one warning when a service starts failing, longer pause, routine start-up lines moved to Debug.
- Provider plugins: 12 bundled providers (weather, metadata, scrobbling, local AI) and a plugin host API (settings, HTTP rules, playback events).
- Keyboard: editable `keymap.json`, more shortcuts (seek, volume, sections, queue reorder, F1), switch for single-letter shortcuts, Help tab generated from the keymap with "← Left" style labels.
- One proxy setting (Off / System / Custom) for all app traffic and yt-dlp, with a Test connection button.
- Device pairing on the local network or over Tailscale and other VPNs (TLS 1.3, pinned keys, QR invite) and signed profile cards. An invite carries the LAN address and the VPN address; the app tries them in turn and never sends the invite code to a device with another key.
- Listening streaks (04:00 day, 10 minutes of real listening), shown in the Profile and as a hover fire icon by the avatar.
- Wallpaper rotation (1/5/15/60 minutes or on track change) with attribution for the bundled paintings.
- Gamepad support (off by default), with a button legend that shows while a controller is used; B closes Settings, Profile and dialogs; LB/RB switch tabs.
- OS media controls: keyboard and headset media keys, the Windows media flyout (SMTC) and Linux MPRIS.
- YouTube Mix import asks how many tracks to take (25, 50, 100, 200 or All; was always 50).
- Pairing asks the host to Allow and shows the same 6-digit code on both screens.
- Developer tools: control channel, start-up flags and an MCP server (dev builds only), with a one-command smoke test of every screen.
- Audio: equal-power crossfade.
- Wallpapers: album art as background, accent colour from the music, recent images, auto mode, readability guard, high-contrast support, shareable looks.
- "Keep playing similar" in the queue.
- Plugins that did not load are listed with the reason, and an unapproved one can be reviewed there; install from a zip.
- Installing, approving and removing a plugin takes effect at once; a Reload button on your own plugins.
- "Cover inside audio files" setting: original, 1200, 600, 300 px or none.
- Redesigned Queue and Track details panels.
- aria2c status with the install command; an "Open plugins folder" button; screen-reader names for icon-only buttons.

### Changed
- Wipe everything: your downloaded songs (also in a download folder outside NullWave's own folder) go to the Recycle Bin instead of being deleted for good, and the question says how many. Three choices sit next to the button: save a copy first (on), keep my songs, keep my settings and profile. A wipe of a custom data folder now also removes the list of removed files.
- Listening streak: one automatic freeze per week, plus one shield saved after every 30 days in a row (one at most). The repair window and the 14-day shield are gone.
- The collapsed sidebar rail shows an expand arrow under the logo.
- Tidier panels: the Add Track popup keeps its link box the normal colour when focused and lists Files / Folder / Radio in one row; the radio directory hides "0 plays" and no longer cuts off the last station; empty sources in the sidebar are faded; Save Changes in track details shows only after you edit something; the AI status dot is visible; the model list says when the model in use is not one of the size cards; FFmpeg's git build reads as "build 2026-09-30"; "Check all dependencies" sits top right like "Check for updates"; download status text is green/red; the radio directory has genre chips.
- Last.fm is off on a fresh install, and its description says that a Last.fm API key from a Pro account is needed (Last.fm rule from 1 Dec 2026).
- A new accent colour fades in; the low-effects tier changes it at once.
- Plugins start at the same time, so start-up waits for the slowest one instead of all of them in turn.
- A plugin you installed yourself now has its own API keys; a key it saved before this change must be entered again.
- Licence is now plain MIT; name/logo note and acceptable-use request moved to DISCLAIMER.md.
- Space always plays/pauses in the main window, except while typing.
- The "Downloading" bar next to the player is gone; downloads are shown in the download list and by toasts.
- Settings regrouped (metadata and scrobbling card, downloads, maintenance).
- One sharing place: device pairing moved into Profile next to the profile code; one box takes a friend's code or a device invite. Settings keeps the privacy notes.
- QR codes in NullWave style (round dots, theme accent, wave badge).
- Provider routing uses selectable tiles instead of dropdowns.
- Settings of a switched-off plugin are greyed with a way to Plugins; not-installed plugins and "coming soon" store entries are no longer listed.
- API keys page lists the keys of installed plugins; the unused Spotify and SoundCloud fields are gone.
- One text style for setting titles, descriptions and notes across all Settings pages; every section heading in capitals.

### Fixed

- **Tooltips** use the same card as the right-click menus and drop-downs, with the theme's text colour in every theme.
- **Sidebar rings:** the open playlist's cover, Files, Favorites, Recently Added and the source filters get the same selection ring as the other pages (the cover no longer hides it).
- **One yellow for favorites:** the sidebar star and the Profile window stars, flames and counts use the same bright yellow as the player star, also in the light theme.
- **Files page:** click Name, Length or Size to sort; click again to flip the direction.
- **Icons keep the bright accent in the light theme** (Files, Profile, Settings, dialogs, Downloads): only text uses the darker accent shade, so a yellow accent no longer turns brown.
- **Track rows are rounder** in the Library, playlists, albums and artists, and over a wallpaper in the light theme the rows, header and search box are more opaque, so text stays readable. Playlist, album and artist headers let more of the wallpaper through.
- **Quieter copy and spacing:** no exclamation marks in messages, no warning glyph in the link check, section labels are less widely spaced, and a few odd paddings sit on the 4 px grid.
- **Calmer type:** headings and labels use at most semibold, section labels and column headers are in sentence case instead of all caps, the playlist and album header is a flat surface instead of an accent gradient, and the app text uses US spelling throughout.
- **Less decoration in Settings:** no faint watermark icon in the page header, model-fit bars are one flat color, plugin rows show a status badge only when it says more than the toggle, and buttons and labels use sentence case ("Force clean", "Save API keys").
- **Settings details:** the "Runs inside NullWave" pill shows only on third-party plugins, the amber dots in the Settings menu say "Needs setup" on hover, "Experimental" is a plain label, smart playlist and sort names use sentence case, and corner radii use theme tokens.
- **Albums and Artists** build only the cards on screen, so opening them no longer freezes the window for a moment and the page fade shows.
- **Profile editor** opens over the profile instead of squeezing it, with clear titles and a hint for each option. The Glow frame no longer has a ring on top of it, and the glow also shows around the avatar in the sidebar.
- Mono MP3s (for example 64 kbps podcasts and audiobooks) no longer show a length about 15% too long in the list, the player and the media widget: the length now comes from the file's own frame count, and while a local song plays the player's measured length replaces a clearly wrong stored one.
- Linux: the desktop media widget and dock can now name NullWave and show its logo. The AppImage's `nullwave-url.desktop` is visible in the app menu and has the logo as its icon (it was hidden and had none).
- Linux: the watched folder no longer imports a song that is still being copied (Linux has no file lock for that); it waits until the file has not changed for 4 seconds.
- Files dropped into the inbox (watched) folder or imported as a folder with names like "Song - Album" now get the shared ending as the album, like the Add box does.
- A listen-before-adding clip (Cut or split, online search) that plays to its end now puts its button back at once.

- With crossfade on, a track shorter than the fade no longer counts as unplayable.
- Removing a track also takes it out of the list being played; listening to a preview keeps that list.
- A backup whose typed ending does not match the password choice is refused instead of saved the other way.
- A read-only settings file in a restored backup cannot stop the start; "Wipe everything" also removes older restore copies.
- The round Play button no longer washes out under the pointer.
- Radio buttons, check boxes and list selection used your Windows accent colour instead of NullWave's.

- Screen readers: settings, lists, progress bars, text boxes and buttons with icons and text now have names, the S, M and L text sizes say what they are, and new pop-up messages are announced.
- The seek, volume and settings sliders work from the keyboard (arrows, Page Up and Down, Home and End).
- The keyboard focus outline uses the readable accent colour, so it shows in the Light theme.

- A plugin that is slow to check a pasted link no longer pauses the window.
- Logs no longer hide picture addresses as if they were API keys, or repeat the "skipped" line while a service is paused.

- The library is backed up before a new version first opens it.
- Merging two playlists with the same name no longer loses the tracks from one of them.
- One-click duplicate removal no longer merges uncertain matches; they stay in Review.
- Repairing missing files no longer takes a file that belongs to another song, or one by a different artist.
- Rebuilding the library and importing AI tags are much faster with large libraries, and slow drives no longer hold it up.
- Sorting by length, longest first, no longer puts songs of unknown length at the top.
- "Wipe everything" in a data folder you chose yourself now deletes only NullWave's own files and never follows folder links.
- Removing a saved key while the system key store is unavailable no longer weakens the protection of your other keys; you are told it was not removed.
- Picture downloads now check every redirect and refuse local network addresses.
- Crash and diagnostic reports now hide paths on removable and network drives on Linux.
- A malformed YouTube link can no longer affect the name of a saved cover file.
- Skipping a song no longer counts the previous song's position as listening to the new one.
- Jumping ahead in a song no longer counts as listening for play counts or scrobbles.
- Quitting now saves your audiobook position and the last bit of listening time.
- A radio station repair no longer brings back a station you have already left.
- Next and previous chapter now work for audiobooks without an album tag, using their folder.
- A damaged file during a crossfade now shows an error instead of silently appearing to play.
- Playback errors after a crossfade now name the right song.
- Skipping or finishing a song no longer cancels a download you added yourself.
- Importing Bandcamp albums and other non-YouTube playlists now downloads from the right site.
- Splitting a mix no longer mixes up track names when "skip non-music parts" is on; split tracks are no longer trimmed.
- You can cut, split or join the same song again; the new track gets a number.
- A download whose file cannot be found now reports an error instead of linking some other file.
- You now get a message when a playlist cannot be read, and playlist import uses your browser cookies.
- Pasting a folder no longer freezes the app or stops at a folder you cannot open.
- A damaged library file no longer stops NullWave from starting: the latest good backup is restored, and the damaged file is kept.
- A damaged copy no longer replaces good backups, and the profile is saved so that a crash cannot blank it.
- Libraries that came from 0.6.4 get the storage update they skipped.
- Backups now include your settings, profile, shortcuts and chosen covers, and restoring one brings them back.
- Restoring refuses a damaged or newer backup instead of reporting success, and keeps what it replaced in the backups folder.
- A library that cannot be read no longer causes hand-picked covers to be deleted.
- A misbehaving plugin can no longer freeze the window, stall start-up or exit, or silently disappear.
- About and the README now say that NullWave is built with AI assistance.
- Tracks removed from the library (file kept) no longer come back from the watched folder.
- The watched folder leaves a file alone until it has finished copying, so audiobooks keep their names.
- Removing several tracks at once asks first.
- Find duplicates also lists local copies whose artist tag is really the song name.
- The download bar on the Windows taskbar fills again.
- "Split into tracks" is offered without a YouTube API key too, and when Add is pressed right after pasting.
- YouTube links added without an API key get their real title and length.
- The Settings logo is no longer clipped when its side bar is collapsed; the main side bar shows the same logo open and closed.
- Side bar icons use the same accent colour as the player bar.
- The Animation speed setting now reaches most transitions, not only some.
- A copy run without installing is named in the Windows media controls (it adds its own Start menu shortcut).
- Offline: radio works again once the network is back, adding a web track says you are offline, and the start-up tag lookup waits.
- Cut or split: a file with a full-scale sample crashed the waveform (and reported a fatal error).
- Windows: menus, flyouts and tooltips no longer have black corners. The default composition mode is now `winui` (`NULLWAVE_COMPOSE=lowlatency` brings the old one back).
- Offline: the artist biography and photo seen before are shown again instead of nothing.
- After the network comes back, services paused by errors are asked again at once instead of up to 15 minutes later.
- File names made on Linux no longer keep characters that Windows forbids (artist photo cache, exports, track editor parts, plugin ids).
- Text contrast now meets WCAG AA: accent-coloured text in the light theme, muted text in the dark theme, red/green/amber/blue status text in the light theme, and the red Yes/Delete button.
- The Appearance wallpaper test no longer races a background decode of a junk file; a plugin can no longer send its own Host header through the app's web access.
- "Wipe everything" (Advanced) now asks before it deletes keys, logs and downloads.
- Mono: a new track no longer starts with two short cuts while Mono is on (measured on Linux; switching Mono while a track plays still pauses about half a second twice).
- Crossfade: the window no longer freezes for up to a second when a fade finishes.
- Linux: the log no longer repeats "Loaded libvlc" dozens of times.
- When saved API keys cannot be read because their system key store is not available, a warning now appears at start and on the API Keys page (there was no warning, and the page said they stayed readable).
- Playing a song from the queue takes it out of the queue, so it no longer plays a second time.
- Settings → Appearance: at the smallest window width the Background card stacks in one column (the options were squeezed and "Fit mode" broke mid-word).
- Linux: audio now starts with only the normal VLC package installed (Fedora `vlc-libs`, Debian/Ubuntu `libvlc5`). It used to need the development package or hand-made symlinks to find `libvlc`.
- Linux AppImage: it now has the NullWave icon and sits under Audio & Video in the application menu (it had Velopack's placeholder icon, filed under Utility).
- Linux: the start-up log reports the libvlc version instead of "VLC → not found" when only the library is installed.
- The chosen audio output device is used again after a restart (VLC forgot a device set before the first track; it played on the system default). It is also kept for every following track.
- Linux/macOS: logout, reboot, `systemctl stop` and Ctrl+C (SIGTERM, SIGHUP, SIGINT) now close the app like the window does. Before, the process ended at once: no plugin shutdown, and settings changed in the last 2 seconds were lost.
- The artist panel shows the first source's answer at once and fills in the rest as they arrive, instead of waiting for the slowest.
- An incomplete artist answer (no photo, or no biography) is remembered for 10 minutes, not for the whole session, so a one-off outage heals.
- With two NVIDIA GPUs the second no longer gets glued onto the first one's name.
- A failed M3U import or radio stream lookup shows a message; clicking Download on a track that is already downloading says so.
- **Tag backfill asked about the same unknown tracks at every start**: tracks no source had tags for are now left alone for a week (a manual run still asks again). The file `enrich-tried.json` in the data folder holds the list.
- Equalizer: a flat equalizer played about 12 dB quieter than off; it now keeps the level, and the preamp you see is unchanged.
- Equalizer: switching it on or off no longer cuts about half a second of sound on Linux; it stays loaded and only changes its values.
- Mono audio now works (the old start option never produced mono): it applies at once, on both players and across tracks and crossfades. A live switch still has a short pause while the player restarts its output.
- Linux: the OS secret store was never detected (`secret-tool` has no `--version`), so keys and the pairing identity used the weaker fallback; it is now found and used.
- Radio: a directory timeout no longer marks a station as dead; only "not listed" does.
- Local files: tags are read once while the file is unchanged, not three times per import or rescan.
- Linux: the effects label and log show the graphics card name.
- The equalizer keeps working while Mono is on (it used to switch off), and its preamp slider stops at +8 dB: above that VLC's limit made the slider do nothing.
- With "accent follows music" on, the saved colour no longer flashes between two tracks.
- Developer tab no longer opens VLC's help window and finds VLC, FFmpeg and Ollama (and tells "installed" from "running").
- Changing or resetting a cover and the maintenance title clean-up and file sync no longer fail with a thread error.
- ListenBrainz still loads when the service answers with an error page.
- Last.fm lookups stop after repeated refusals and the log says why.
- A download that finishes without a file is tried once more.
- A service that says when to come back (`Retry-After`) is no longer paused for the full 15 minutes.
- Playlist import no longer matches a song to one whose title only contains it ("Love" to "Love of My Life").
- Security: a `nullwave://` link can no longer be turned into a web address and downloaded.
- Security: `--dev` is ignored next to a link; support bundles leave out your location; copied error details are redacted; remote images are limited to 10 MB.
- Security: store plugins no longer receive the proxy password; a warning appears at start when saved secrets are not protected by the system key store.
- A setting changed within 2 seconds of quitting is no longer lost.
- The plugin approval window grows to show its whole text; the security warning was cut off.
- Plugins: a failed update keeps the working copy; uninstall removes every old copy; a user copy that cannot load
  no longer disables the bundled plugin; a plugin that is slow or saves while starting no longer freezes or loops;
  spaces typed into a key box no longer delete the key; an incompatible folder is refused before the approval prompt.
- Changing the language now updates all text at once; before, much of it stayed in the old language until a restart.
- Changing the language no longer overwrites dropdown settings (audio format and quality, AI models, compose mode).
- When Last.fm refuses the key, tags and artist info come from the next free source.
- Restoring a backup keeps the latest changes; removing duplicates keeps playlist places and play counts, and leaves recordings of different length alone.
- Playback: auto-advance after picking a song mid-crossfade, playlist position after a queued song, Repeat One with crossfade, finished audiobook chapters.
- Wallpaper accent colour and picture choice, proxy passwords with symbols, ListenBrainz when starting offline, queue reorder with duplicate songs.
- Lyrics uploads named "Song - Artist" are put in the right order when the library knows the artist; trailing emoji are dropped from titles.
- Scrobbles made while offline are saved and sent later.
- Exporting twice to one folder no longer overwrites files; repairing paths no longer drops songs on an unplugged drive; backing up over a file is safe.
- Crossfade no longer runs into an audiobook; a song that plays to the end is not counted as skipped.
- The same audio file types (including .m4b) are accepted everywhere; playlist import skips songs you already have.
- Imported downloads show their length right away.
- Style fixes: Russian column headers, queue alignment, wallpaper preview and recent images, tooltip corners, missing cover icon.

### Security
- Thumbnails and artist photos are only downloaded from public http(s) addresses, never from localhost or a private network.
- Right-to-left override characters are removed from generated file names.
- Wikipedia (artist biographies) is now listed in PRIVACY.md. Dependabot and a vulnerable-package check were added.
- Proxy passwords in the OS keystore; share links no longer logged; badge trust uses the full key hash; keystore fails closed without an OS secret store; plugin redirects stay inside allowed domains.

## [0.6.5] - 06-Dec-2026

> Release-truth note: the current `[0.6.5]` section describes the intended stable close-out
> payload on `main`. The existing `v0.6.5` tag will be deleted and recreated after final
> verification. Until retagged, treat `v0.6.5` as close-out pending, not immutable published stable.

### Added

- **Plugin install, uninstall and approval**: Settings → Integrations → **Install from folder…** shows a plugin's author, version and declared permissions (internet, API keys, running programs, library access) before anything is copied; each installed plugin gets an **Uninstall** button (the folder is removed at the next start, while none of its DLLs are loaded). A plugin dropped into the plugins folder by hand is not loaded until you approve it in the same prompt, and approval stores a SHA-256 fingerprint of the folder: if any file changes or a DLL is added, NullWave asks again before it runs.
- **Update check for every build**: dev builds and the Linux tar.gz (no built-in updater) now check GitHub too and show "Update available: vX" with a link to the download, instead of never checking. Installed builds (Setup, Portable, AppImage) keep the in-app download and restart.
- **Secret-leak guard test**: CI fails if a YouTube/Google key or a key-bearing URL is committed anywhere in the source tree.
- **Linux AppImage**: `build-release.ps1 -Rid linux-x64` builds a self-updating AppImage (Velopack `linux` channel) and a portable tar.gz; the release workflow uses it and installs the matching `vpk` itself on both Windows and Linux runners.
- **ARM64 builds**: Windows on ARM (`-Rid win-arm64`: Setup.exe + Portable.zip with native ARM64 LibVLC, channels `full-arm64`/`fx-arm64`) and Linux ARM64 (`-Rid linux-arm64`: AppImage + tar.gz, channel `linux-arm64`). x64 channel and file names are unchanged, so installed apps keep updating.
- **Release workflow**: one build matrix for all four Windows/Linux targets (native ARM runner for Linux ARM64, `fail-fast: false`), `SHA256SUMS-<target>.txt` next to the downloads, and draft release notes filled in from the tagged version's CHANGELOG section.
- **Smaller updates (delta packages)**: release builds download the previous release's package first, so installed apps fetch only what changed (0.6.4 → 0.6.5: `full` 75.7 → 33.5 MB, `fx` 40.6 → 4.4 MB). A first release on a new channel or a rebuilt version ships the full package only.
- **Art wallpapers**: five new built-in backgrounds in Appearance → Background Scenes: Hokusai's Great Wave, Monet's Impression, Sunrise, Van Gogh's Starry Night Over the Rhône, Turner's Fighting Temeraire and NASA's Earthrise. All public domain, credited in THIRD-PARTY-NOTICES.
- **Right-click menus for the queue and the Files page**: queue rows get Play, Move up/down, Details, Add to playlist and Remove; files get Play, Add to queue, Add to library, Show in folder and Copy path (multi-selection: Queue/Import selected).
- **Custom track covers**: right-click a track (or a multi-selection) → **Change cover…** / **Reset cover**, or use the buttons on the cover in the detail panel. Any jpg/png/webp/bmp is stored as a JPEG (max 1200 px), embedded in the audio file when tag writing is allowed, and kept through Clear Thumbnails / Refetch YouTube thumbnails. Reset brings back the automatic cover. The **N selected** bar has a Change cover button too; the detail-panel cover buttons appear only while the cover is hovered.
- **Drag-and-drop import**: drop audio files or folders anywhere on the main window to import them.
  Locked subfolders are skipped instead of failing the whole import, and folder scans run off the UI thread.
- **M3U export**: right-click a playlist in the sidebar → Export as M3U (UTF-8 `.m3u8`, relative paths).
- **Delete key**: removes the selected tracks from the library (with Undo) or the selected queue entry.
- **Track context menu**: Open File Location and Copy File Path for local files.
- **Volume wheel**: scroll over the mini-player volume bar to change volume.
- **Search box**: Escape clears the global search and leaves the box.
- **Menu bar**: Alt/F10 menu bar fades in and out.
- **License compliance**: bundled license texts in `LICENSES/`; `LICENSES/` and `THIRD-PARTY-NOTICES.md`
  ship next to the binaries; the About tab links to the third-party notices.
- **Localization coverage**: tests verify locale key parity, referenced keys, and format
  placeholders; a missing-key runtime warning and Russian translation ratchet prevent regressions.
- **GitHub issue templates**: added bug-report and feature-request forms.
- **File Browser keep-in-place imports**: "Add to library" and bulk import from Files force the keep-in-place path, matching the UI promise.
- **File Browser sorting & search**: Sort by name, date modified, size or type with a direction
  toggle (folders stay on top in both directions); debounced, depth-limited recursive search that
  skips junctions; view-options flyout (hidden files, search depth, pin folder); drive
  connect/disconnect toasts; Backspace navigates up.
- **Local File Browser**: A dedicated "Files" page to browse, play, and queue local audio files without importing them into the main library. Features breadcrumb navigation, a type-ahead path editor, back/forward/up history, and pinned quick-access folders.
- **Thread-Safe Tag Enrichment**: The File Browser uses a two-phase load (instant directory listing, followed by background metadata extraction) with strict UI-thread marshalling to prevent race conditions.
- **Honest Library Additions**: `LibraryService.Add` now returns a boolean. The UI accurately surfaces "Already in library", "Duplicate detected", or "Add failed" toasts instead of silently dropping tracks.
- **Local File Detail Guards**: The Track Detail panel now hides "Relink" and "Share" buttons for local files that lack a streaming URL.
- **File Browser bulk actions**: extended multi-select (Ctrl-click, Shift-click) with a floating bulk bar that queues or imports selected files through the shared import pipeline.
- **File Browser toolbar**: the breadcrumb path now scrolls horizontally instead of clipping over the toolbar buttons on long paths.
- **Motion timing tokens**: `Themes/Motion.axaml` is now the single source for transition durations (micro/press/fast/page/base/panel/toast/progress/dim, plus a dedicated `DurationDip`), merged into `App.axaml`; consumers reference tokens instead of hand-written literals.
- **Filter-switch dip-dissolve**: switching source / favorites / recency / view on the Library list now dims the current list and restores the new one over the same 200 ms / `CubicEaseOut` as the page crossfade (no blank frame). Typing in search and changing sort stay instant, and the `effects-minimal` tier swaps instantly.
- **Sidebar Filters + Sources promoted**: the Favorites/Recent filters and the per-source chips now sit above the playlist/folder tree, so they stay visible without scrolling regardless of library size.

### Changed

- Scrobbling to Last.fm is off until you turn it on (Last.fm needs a paid key; Libre.fm and ListenBrainz need none).
- File pickers have clear titles (export, import, relink, profile picture).
- Dev tool: `screenshot` waits for the UI and its fades to settle first (shots right after a change showed the old frame); `set_setting` accepts text wrapped in quotes twice.
- **GitHub Actions**: `checkout` v7, `setup-dotnet` v6, `upload-artifact` v7, `download-artifact` v8, `action-gh-release` v3, all on Node.js 24 (the v4 steps ran on the deprecated Node.js 20).
- **Removed dead code**: a stale copy of the yt-dlp fetcher in the test project, a duplicate plugin-manifest factory, four unused converters, two unused enums and an unused record.
- **Removed 145 unused translation entries** (old onboarding, old What's New, retired Appearance options) from both languages.
- **Plugin confirmations are real**: a plugin asking for confirmation now gets a dialog titled with the plugin's name (it used to be refused silently). Without a window it still refuses.
- **Russian translation coverage**: the last everyday English-only messages (track removal dialog, download, radio, Last.fm, profile sharing, export, add-to-playlist, yt-dlp cache) are translated. Developer-tools toasts stay English.
- **One menu everywhere**: every right-click menu (Library, Radio, Audiobooks, playlist page, sidebar, queue, Files) is built by one shared builder and shares one look: rounded card, outlined icons, accent edge on hover, red destructive rows, captions such as "3 selected". Menus adapt to what was clicked (Pin vs Unpin, smart playlists without rename/delete, Remove from playlist on the playlist page). Multi-track actions act on the clicked page's own selection.
- **Sidebar sources**: Bandcamp, Audiomack, Archive.org and Mixcloud are always listed like YouTube and SoundCloud (count 0 until used); Archive.org and Mixcloud icons are readable on dark themes.
- **yt-dlp cancel watchdog**: after killing a cancelled download, NullWave confirms the process exited and logs if it did not.
- **Cancel thumbnail jobs**: Clear Thumbnails and Refetch YouTube thumbnails show a Cancel button on their progress toast. Covers fetched before cancelling are kept; the rest are fetched on the next start. Refetch also no longer runs twice when clicked twice.
- **Unused cover files are cleaned up** at startup: hand-picked covers (and their backups) of deleted tracks no longer pile up in the art folder.
- **Playlist covers** use the first track that has a cover, so a playlist whose newest track is still downloading (e.g. Recently Added) no longer shows an empty square.
- **Localization**: the remaining Library, queue and track-detail messages (removed/restored, added to queue, marked as audiobook/music, URL copied, details saved, share link, re-linked, AI playlist failed, queue cleared, thumbnail heal) are localized (EN/RU).
- **Track right-click menu redesigned**: icons, grouped by purpose (play / organise / cover / file), "Add to" or "Remove from Favorites" instead of Toggle, only the Audiobook/Music switch that applies, Copy URL only for web tracks, and a red Remove (Delete) at the bottom. With several tracks selected the menu shows the count and every item acts on the whole selection.
- **Maintenance tasks run side by side**: different tasks no longer wait for each other; clicking a task that is already running says so instead of silently doing nothing.
- **Sidebar playlists**: double-click no longer starts playback (two quick clicks to open a playlist used to play it). Use the row's Play button or right-click → Play.
- **Repository hygiene**: `.gitignore` now excludes `TestResults/`.
- **Diagnostics**: Crash reports, copied logs and support bundles (preferences and logs) have
  local paths and secrets redacted before anything leaves the machine.
- **Playback**: SetRate skips redundant native calls when the rate is unchanged.
- **Sidebar & Settings Bead Animations**: Replaced off-screen Y-coordinate translations with opacity fades for the active-state "bead" indicators, eliminating visual sliding glitches across the rails.
- **Effects Tier Gating**: The File Browser's listing fade-ins are now properly gated behind the `effects-minimal` tier to save battery on low-end hardware.
- **Updates tab**: Dependencies check when the tab opens and show installed → latest for yt-dlp; the Update button appears only when an update is available or the latest version is unknown. The `.NET` row was removed.
- **Localization**: Updates status text is localized in English and Russian; the FFmpeg row shows only the version. EN/RU localization added for the File Browser UI (import progress toasts still English).
- **Motion convergence**: page, right-panel and sidebar-collapse swaps, the Files-page entrance, and the remaining control transitions all read from the timing tokens; the sidebar collapse easing is unified to `CubicEaseOut` (it was the lone `QuadraticEaseOut`).
- **Files page entrance fade** handed to the page host, so the track list no longer double-fades on first paint (matches Radio/Audiobooks).
- **ControlStyles tokenized**: every remaining hardcoded transition duration in `ControlStyles.axaml` (scrollbar, toggle-knob, and the opacity/press/progress/dim/micro literals) rebound to the Motion tokens.
- **README**: centered badge cluster (CI · license · release · DeepWiki · Windows/Linux · Discussions · feature-requests); license wording corrected to "MIT with attribution"; release-packaging commands fixed to the root `build-release.ps1` / `measure-startup.ps1 -Rid win-x64 -Iterations 7`.

### Fixed

- MusicBrainz lookups: the service answers 503 "Retry-After: 1" while its shared limit is full, even for clients that keep to one request a second. A refused GET is now repeated up to twice after the wait it asks for, so a short busy spell no longer fails the lookup, pauses the source for 30 s and sends hundreds of tracks to the AI fallback.
- Favorites, Recently Added and the source filters in the sidebar now open the Library when you click them from another page (Playlists, Radio...); before, that page stayed and showed nothing.
- Tracks that no source knew are no longer marked "tried" for a week when a source was down or paused during the run (they are asked again at the next start).
- Opening a smart playlist showed the title "Smart Playlist" and two icons on top of each other; it now shows its own name and icon.
- The co-artist cards on a track no longer stay on "loading".
- **API keys can't reach the logs**: the log redactor skipped every value containing `://`, so a key inside a URL (the Last.fm sign-in link carries your `api_key`, and opened links are logged) was written in clear text, and `Uri` values were never checked. Key-bearing query parameters (`key`, `api_key`, `appid`, `api_sig`, `token`, `sk`, `secret`, …) and bare keys are now masked in every log value, in copied diagnostics and in the support bundle's logs (exception text included); the bundle's prefs also treat `sessionKey` as secret.
- **Turning off the download provider now stops every download**: switching off yt-dlp (or another active download provider) in Settings → Integrations only stopped playlist imports; single tracks, play-to-download and the Download button kept downloading. All download paths now go through the provider registry, and metadata enrichment follows the active metadata provider.
- **No more "Swapping models" line at startup**: choosing the AI model before any model is loaded is logged at Debug as "Model set", and the INF swap line appears only when a loaded model is really evicted.
- **Failed SoundCloud lookups renamed tracks to "SoundCloud track"**: the SoundCloud fetcher was a stale copy of the shared yt-dlp one and returned placeholder text on failure, which the thumbnail backfill saved as the real title. It also ignored the proxy setting and the yt-dlp on/off switch. SoundCloud now uses the shared fetcher.
- **YouTube Mix detection disagreed between screens**: the add box, the import button and the downloader each had their own check. One shared rule now; Liked/Watch Later links no longer offer an import that cannot work.
- **The Mix/Playlist question when adding a YouTube link was English-only**; it is now translated.
- **Clear thumbnails deleted playlist covers and the imported wallpaper**: they share the art folder; only track art is cleared now.
- **Reset preferences did nothing**: it deleted the settings file, but the next page change wrote the old settings back. It now resets in memory and on disk, and asks first.
- **yt-dlp argument hardening**: playlist import and SoundCloud lookups now pass the URL after `--`, like the other yt-dlp calls, so it can never be read as an option.
- **Background scenes were invisible**: they were drawn with accent tints pre-darkened almost to the window colour, so after opacity and the readability scrim nothing showed. Scenes and their previews now use the real accent colours.
- **Playlist page hid the wallpaper**: its header painted an opaque gradient; over a wallpaper it is now see-through like the rest of the page.
- **Sidebar playlist stayed highlighted** after leaving the Playlists page; the highlight now follows the open page (smart playlists highlight too).
- **Menu shortcut text was clipped** ("Delet").
- **Maintenance buttons stuck after a failure**: every button was disabled while any task ran, and a task that threw left them disabled until restart. A failed task now always releases, and its status line shows the failure.
- **Playlist opened only on the second click**: after viewing a smart playlist, clicking a normal playlist highlighted it but showed an empty page.
- **Rename box carried over** when switching to another playlist while renaming.
- **Playlist toasts were English-only**: created, deleted, renamed, added, removed and name errors are now localized (EN/RU).
- **Download folder setting was ignored**: downloads and "copy into library" imports always went to the
  built-in folder, while the orphan sweep, path repair and asset reimport scanned the folder chosen in
  Settings. Everything now uses the chosen folder. In a user-picked folder the orphan sweep and the
  "find the downloaded file" fallback only consider files NullWave wrote (the `[nw-` marker), so the
  user's own music there is never moved or mistaken for a download. The built-in folder is still swept
  and searched by path repair too, so downloads made before the setting worked are not lost.
- **AI mood playlists always picked the same tracks**: the ranking prompt showed the example answer
  `[3, 0, 7]`, and gemma3:4b copied it instead of ranking. The prompt now uses placeholders and asks for
  the full count. AI tags are capped at the 8 the prompt asks for.
- **Dropdown lists could not be scrolled**: the mouse wheel over an open dropdown scrolled (and closed)
  the page behind it. The wheel now goes to the innermost list under the pointer that can still scroll.
- **A hung Ollama froze AI features**: mood playlists and AI search waited forever for a stuck Ollama and
  blocked every later AI request. Ranking now gives up after 90 seconds and uses keyword ranking.
- **Orphan sweep recovers on its own**: when most files look unlinked because the library points at old
  paths (moved folder, new drive letter), the sweep repairs the links first and checks again instead of
  just refusing. If only the old built-in folder looks wrong, that folder is skipped and the chosen folder
  is still swept. The result message says what was repaired or skipped.
- **Scrobbling ignored the threshold and lost skipped songs**: a scrobble was sent only when a song
  played to the very end. It is now sent once the song passes the threshold (or 4 minutes), even if it is
  skipped later, and carries the time the song started, as Last.fm expects.
- **Badges from another install showed on the profile**: copying someone's `badges.json` showed their
  badges. The profile now applies the same owner check as badge import.
- **Failed imports left a copied file behind**: when two imports of the same song raced, the losing copy
  stayed in the downloads folder. It is now removed, and only successful adds are logged.
- **Deleted tracks came back**: a background job (Last.fm tag backfill, album-art extraction, SoundCloud
  backfill, the detail panel) saving a track after it was deleted re-inserted it. Updates no longer insert.
- **Deleted tracks stayed in playlists** until restart, and Undo did not restore playlist membership
  (the hooks were never connected). Removing a track now leaves every playlist; Undo puts it back.
  If the file was sent to the Recycle Bin, Undo now says it couldn't restore the track instead of claiming success.
- **Queue race**: removing tracks in the background while playback advanced the queue could throw
  "Collection was modified" and stop a bulk remove halfway. The queue is now locked.
- **Queue remove**: removing one copy of a song queued twice removed the first copy, not the selected one.
- **M3U import freeze**: the preview matched every entry against every track; large playlists hung the UI.
- **Volume while muted**: raising the volume (slider or wheel) while muted played sound under a muted icon; it now unmutes.
- **Refresh weather** button in Smart Sorting did nothing (its handler was lost in a refactor).
- **Invalidation Storm Detector** dev toggle did nothing; it now logs controls with more than 5 layout passes per hover.
- **Localization**: remaining user-facing strings are localized, and previously untranslated
  Russian values are translated; library and playlist track counts use Russian plural forms.
- **Library identity**: file paths preserve case when checking track identity on non-Windows systems.
- **File Browser**: Unix directory symlinks are detected as reparse points to prevent recursive
  traversal loops.
- **Build SDK selection**: `global.json` uses the full .NET SDK version `10.0.100`.
- **File Browser / Playback**: Encrypted (EFS) or locked audio files show a lock badge with a clear
  reason; playback refuses unreadable local files up front - one toast, no auto-next cascade.
  Crossfade no longer consumes a queued track whose file is unreadable.
- **Localization**: Switching language now updates the sidebar, smart playlists, Settings and
  profile defaults live in both directions, and persists immediately.
- **Library**: Deleting a track removes every duplicate queue entry, not just the first.
- **Updates tab**: A failed download no longer reports "No update available"; Check is disabled during a download, Download hides once staged, and download progress is shown.
- **Orphan sweep** no longer fails with "a different thread owns it": its confirmation dialog is now built on the UI thread.
- **Artist/title clean-up** no longer runs twice on new tracks. A re-upload like "C418 - Haggstrom - Minecraft Volume Alpha" (channel SMORT) now stays artist **C418**, title "Haggstrom - Minecraft Volume Alpha", instead of becoming "Minecraft Volume Alpha" by "Haggstrom".
- **Clean titles** now handles album uploads: when 3+ songs of one artist end in the same " - X" ("Haggstrom - Minecraft Volume Alpha"), X moves to the album field and the cleaned names are written into the files. Version labels ("Radio Edit", "Remastered 2011") are never taken for an album.
- **Playlist page** lost all its data (blank name, both Playlist and Smart badges, rename bar open, empty sort box): the page host gave it the playlist view model instead of the main one its bindings are compiled for.
- **AI prompt hint** (`ai:` with no mood) is now translated.
- **Stable-id test** made OS-aware (Linux keeps path case, Windows folds it), clearing the ubuntu-only failure without weakening production path identity.

### Known limitations

- Plugins are not sandboxed: an approved plugin runs inside NullWave with its full rights. The permission prompt is consent plus tamper detection, not isolation (an out-of-process plugin host is on the roadmap).
- Plugins are not signed by their authors and there is no plugin store yet; install from a folder you trust.

### Removed

- Unused code: `LibriVoxProvider`, `RadioBrowserProvider` instance search methods (the Radio Browser plugin
  does this), `LibraryService.RemoveWithFile`, `ExportService.ImportFromJson`, `TrackNormalizer.AreSameTrack`,
  the unread play history (`LibraryService.GetRecentlyPlayed`) the unbound `RecordPlay` library command, and the never-constructed `SmartPlaylistViewModel`.

## [0.6.5-beta.2] - 12-Nov-2026

### Added

- **Plugin Contracts SDK**: Extracted `NullWave.Plugins.Contracts` as a standalone NuGet-packageable project containing `IPlugin`, `IPluginHost`, `PluginManifest`, `ProviderKind`, and `PluginState` - the public API surface for future third-party plugin authors
- **Plugin Discovery Engine**: loads plugins from `<data>/plugins/<name>/plugin.json` in isolated `AssemblyLoadContext` instances, with manifest validation, a path-traversal guard, an 8s per-plugin timeout, and a `minHostVersion` compatibility gate. Discovery runs after the first frame so it never blocks the window.
- **Plugin Host**: gives plugins manifest-scoped API key access, prefixed logging and toast notifications. Library access, plugin settings storage, temp downloads and process execution are still explicit `NotImplementedException` stubs; `ConfirmAsync` returns false until a real dialog exists.
- **Radio Browser plugin (first functional external plugin)**: live station search and top-station browsing over the Radio Browser directory, no API key required. Ships as a separate assembly referenced only against the Contracts SDK.
- **Radio catalog dialog**: debounced live search, curated stations kept as a featured/offline fallback, and already-in-library stations shown as a disabled "Added" button.
- **Self-healing radio streams**: imported stations carry a `radiobrowser:<uuid>` tag. On playback failure the current URL is re-resolved click-free and playback retries; a Maintenance action previews and repairs all stations in bulk. Stations missing from the directory are tagged `radio:dead`, never deleted. Auto-repair is a persisted preference.
- **Dynamic plugin registration**: external plugins appear in Settings → Integrations as soon as they finish loading, with their real version, author and kind tags; their on/off choice persists across restarts.
- **Built-in Plugin Manifest Factory**: `BuiltInPluginManifest.FromBuiltIn()` generates manifests from existing `IProvider` implementations, bridging the legacy provider system with the future plugin architecture
- **Provider Interface Contracts**: `IDownloadProvider`, `IMetadataProvider`, `IAIProvider`, `IWeatherProvider` now extend `IProvider : IPlugin` from the Contracts project, unifying the provider and plugin type hierarchies
- **Unified FileNamer**: one naming rule for download completion, Sync, import and export;
  255-byte UTF-8 limit, FAT-safe characters, surrogate-safe truncation, keeps the [nw-id] suffix.
- **TagWriteMode**: Never / Downloads only (default) / Always, through one central rule.
- **Import modes**: Keep in place (default) or Copy into the managed library, with a duplicate
  check before any copy; operations recorded in file-ops.json (audit only; undo not implemented).
- **Recycle Bin removal**: removal can send the file to the OS Recycle Bin / Trash; unmanaged
  files are never recycled or deleted.
- **Safe export**: copies are renamed and retagged (ID3v2.3) with a relative M3U8; originals
  are never modified.
- **Install consent**: package-manager installs show the exact command and need your confirmation;
  declining runs nothing; the choice can be remembered.
- **Keystore honesty**: a notice appears when the weaker fallback key storage is in use; deleting
  keys on Linux also clears the Secret Service entry.
- **CI matrix**: build and full test suite on Windows and Ubuntu with banned-API enforcement.

### Changed

- **Plugin Lifecycle Signature**: `IPlugin.InitializeAsync` now accepts `IPluginHost` as the first parameter, though built-in plugins don't use it yet
- **Plugin State Preservation**: `PluginManager` no longer overwrites `Unavailable` or `Disabled` states with `Error` when initialization returns false
- **Type Migration**: `IPlugin`, `PluginState`, `ProviderKind`, and `PluginManifest` moved from `NullWave.Services.Plugins` to `NullWave.Plugins.Contracts` namespace
- **EffectsTierResolver Singleton**: Converted to a process-wide singleton (`EffectsTierResolver.Shared`) to ensure consistent tier resolution across the main app, Settings window, and wallpaper service.
- **Settings ViewModel**: Added `EffectsTierLabel`, `CanForceStandardTier`, and `ForceStandardEffectsTierCommand` for the new Effects Tier visibility card.
- **Startup phasing**: critical services build synchronously; hardware detection, plugin discovery and playback warm-up run after the first-frame callback.
- **Host version**: `PluginHost.HostVersion` reads the running assembly instead of a hardcoded string.
- **Settings reorganization**: Plugins and Sources merged into Integrations; new Downloads tab;
  Advanced dissolved into Maintenance and Help.
- **Honest updates**: exact package-manager exit codes, parallel dependency checks, pre-release
  detection. The yt-dlp updater no longer falls back silently to winget; update it manually.
- **Localization**: Downloads, Integrations, Maintenance, General and new dialogs fully translated
  EN/RU; the experimental banner describes only available features.

### Fixed

- **Plugin loading**: a plugin folder could load a DLL from a sibling directory sharing its
  name prefix, and failed loads left assembly contexts behind.
- **Tag-write scope**: pointing the download folder at the default downloads directory no
  longer marks every file on disk as managed under "Downloads only".
- **Russian playlist count**: the RU table used a differently-cased key, so the count fell
  back to English. Key parity is now enforced by a test.
- **Bundled plugins in release builds**: plugin assemblies are now copied into build and
  publish output; previously a published build loaded no plugins at all.
- **Audit journal**: removed an unused method that could delete a journal entry without
  reversing the file operation it described.
- **Orphan sweep safety**: previews and confirms before moving orphaned files to `_orphans`; files
  are never deleted.
- **Keystore (Linux)**: data-loss path closed; locked or missing secret store falls back to the
  legacy protector; unknown or newer formats open read-only and are never quarantined; temp files
  are created 0600.
- **Consent ghost rows**: consent is verified before the library row is inserted.
- **Playback stalls**: native LibVLC Stop runs off the UI thread under a generation lock.
- **Plugin toggle crash**: Settings reinitializes plugins with a valid `IPluginHost` instead of passing null.
- **Contract type unification**: plugin builds no longer copy `NullWave.Plugins.Contracts.dll`, so plugin types bind to the host's copy across the load-context boundary.
- **Radio Browser etiquette**: queries pass `hidebroken=true`, and stream resolution registers exactly one click instead of two.

## [0.6.5-beta.1] - 31-Oct-2026

### Added

- **Keystore v2**: Migrated from machine-ID-derived keys to OS-native secret storage. Windows uses DPAPI, Linux uses Secret Service when available, with safe legacy fallback. Existing keys auto-migrate on first launch.
- **Download Consent Gate**: Downloads now require explicit first-time consent. A dialog explains that NullWave uses yt-dlp and that you're responsible for respecting copyright.
- **.NET 10 LTS**: Retargeted from .NET 8 to .NET 10 LTS (supported until Nov 2028).
- **Smart Playlists**: Three virtual, auto-updating playlists in the "AI Playlists" folder (Recently Added, Most Played, Forgotten Favorites).
- **M3U Playlist Support**: Full import/export with preview dialog, relative/absolute paths, and stream URL preservation.
- **Provider Registry Foundation**: Architecture for managing content providers (Download, Metadata, Mood, Weather) with active-selection semantics (UI preview in this release, routing in v0.6.6).
- **New Audio Sources**: Added native yt-dlp support for Bandcamp, Audiomack, Archive.org, and Mixcloud.

### Changed

- **Radio Detection**: Early-return for known music sources prevents false positives (e.g., `radiohead.bandcamp.com` or `/track/streams-of-light`).
- **yt-dlp Runtime**: Bun removed (deprecated). Detection order: Deno (≥2.3.0) → Node (≥22.0.0).
- **429 Detection**: Tightened to match `HTTP Error 429` only, preventing false backoff.
- **Privacy Documentation**: `PRIVACY.md` now lists all network hosts contacted by the app.
- **Test Suite**: Expanded to 533 passing tests.

### Fixed

- **List Parameter Stripping**: YouTube URLs with `list=` parameter are now safely stripped using a proper URI parser, allowing single-track downloads from playlist pages without breaking the URL.
- **Semaphore Shrink-Debt**: Fixed an edge case where changing the concurrent download limit mid-download would permanently stall the queue.
- **Keystore Data Safety**: "Delete All Keys" now securely removes backup and quarantined files. First-run directory creation is guaranteed.
- **Provider Descriptors**: All 4 providers now expose `Descriptor` properties for registry integration.
- **CA2024 Warning**: Fixed `reader.EndOfStream` usage in async methods.
- **Culture-Invariant Parsing**: Fixed `FormatException` crashes on non-US systems (e.g., Russian/German) by enforcing `CultureInfo.InvariantCulture` across hardware detection, Spotify parsing, M3U import, and sleep timers.
- **Non-English Search**: Added accent-insensitive search (`é`→`e`, `ё`→`е`) and FTS5 normalization. Searching "cafe" now finds "café".
- **Font Fallbacks**: Added global font fallback chain (Segoe UI, Noto Sans, Microsoft YaHei) to properly render Cyrillic, CJK, and emoji characters in the UI.
- **Download File Recovery**: Injected a unique `[nw-{hash}]` tag into yt-dlp output templates, guaranteeing file recovery even if stdout path printing fails on Bandcamp/Mixcloud.
- **OGG Format Fix**: Mapped "ogg" to "vorbis" for yt-dlp, preventing `invalid audio format` errors.
- **Metadata Race Conditions**: Fixed edge cases where fast consecutive URL pastes could overwrite the wrong track's metadata or input fields.
- **Live Toast Activities**: Download and playlist progress toasts no longer auto-dismiss while the operation is still running.
- **YouTube Fallback**: Added automatic yt-dlp fallback when the YouTube Data API returns `BadRequest` or empty metadata.

---

## [0.6.4] - 25-Oct-2026 🏗️ "Foundations"

### Highlights

- **Multi-word AND Search**: Searching "pastel ghost" now requires both words instead of returning OR matches.
- **Safe Manual Backups**: The "Backup Database" button now uses SQLite's `VACUUM INTO` for consistent, compacted copies.
- **Non-Destructive Playlist Merging**: Renaming a playlist to an existing name is blocked; duplicate playlists are merged safely instead of being deleted on restart.
- **Cascading Deletions & Working Undo**: Deleting a track cleans it from the Queue and Playlists; Undo restores memberships.
- **Length Sort**: Sort your library by track duration, with radio streams intelligently sorted last.
- **Radio Engine Hardening**: DNS-based server discovery, buffering indicators, and ICY metadata fixes.
- **YouTube JS Runtime Auto-Detection**: Automatically passes `--js-runtimes` to `yt-dlp` if Node/Bun is detected, fixing "n challenge" signature errors.

### Added

- **Data-Driven Badge Catalog**: badge definitions live in embedded `badges.catalog.json` with rule-based evaluation; v2 canonical signing adds `KeyId` for future key rotation plus expired-badge handling.
- **Test Coverage**: added `RadioBrowserParseTests` and `BadgeCatalogTests`; the suite now has 518 passing tests.
- **Experimental Features System**: New toggle in Settings → Advanced that gates in-development features behind an "EXPERIMENTAL" badge.
- **Unified Track Normalizer**: New `TrackNormalizer` class consolidates 6+ duplicate title/artist cleaning implementations into a single source of truth (44 comprehensive unit tests).
- **Shell Helper**: New `ShellHelper` class with cross-platform `OpenFolder`, `OpenFile`, `OpenUrl` methods.
- **Preferences Architecture**: Added `Changed` event using reflection for targeted subscribers, and schema versioning (v2) with automatic migration and backups.
- **O(1) Duplicate Detection**: `LibraryService` now uses an in-memory Identity Index for instant duplicate checks during bulk imports.
- **Banned Symbols Analyzer**: Added `BannedSymbols.txt` and Roslyn analyzers to enforce UTC-only `DateTime` usage and prevent local-time regressions at compile time.
- **Shared INPC Base**: Introduced `NotifyBase` to eliminate duplicated `INotifyPropertyChanged` boilerplate across Models and ViewModels.
- **Honest Column Headers**: The Length header is now fully sortable. Status and Plays headers are now plain text (no hand cursor).
- **Global Search Persistence & Clipboard Pre-fill**: Search follows you across pages; Add Track flyout auto-pastes HTTP URLs from clipboard.

### Changed

- **Duplicate Import Protection**: YouTube URLs are canonicalized to `watch?v=<id>` (stripping tracking params) and checked against the identity index before add.
- **Download UX**: duplicate clicks on an in-flight download are silent; a finished download only autoplays when it is still the current track.
- **UTC Time Standardization**: Replaced all remaining `DateTime.Now` usages with `DateTime.UtcNow` across Diagnostics, ViewModels, and Services. Backup filenames and crash reports now use culture-invariant UTC stamps.
- **Migrated 37 Call Sites**: Replaced all uses of obsolete `TitleSanitizer` and `TrackTitleParser` with unified `TrackNormalizer` calls.
- **Playlist Cover Art**: Changing or clearing a playlist cover properly deletes the old image file and invalidates the bitmap cache. New covers use timestamped filenames.
- **AI Playlist Generation**: The `ai:` prompt filters out Radio streams and Audiobooks. Empty prompts show a helpful hint toast.
- **Artist Filter Persistence**: Clicking an artist clears the search box while preserving the filter. Typing a new search clears the artist filter as expected.
- **Massive Folder Reorganization**: Reorganized project structure into logical subfolders (`Models/Library`, `Helpers/Imaging`, `ViewModels/Shell`, `Services/Database`).
- **DatabaseService Split**: Split the 800+ line `DatabaseService` into 5 focused partial classes.
- **ProcessRunner Unification**: Migrated all raw `Process.Start` calls to the unified, deadlock-free `ProcessRunner`.
- **RelayCommand Safety**: Unified `RelayCommand` to inherit from `SafeRelayCommand`, routing all 92+ async commands through the global exception handler.
- **Schema Versioning & Migrations**: `LastPlayed` timestamps converted to UTC; schema migrations now run synchronously in a single transaction at startup.
- **Cascading Track Deletion**: Deleting a track from the Library now automatically removes it from the playback Queue and all Playlists. The "Undo" button restores the track to its original playlists.

### Fixed

- **Friendly Download Errors**: Raw `yt-dlp` exit codes are now mapped to actionable hints (e.g., "Install Node.js", "Use browser cookies") when signature or rate-limit errors occur.
- **Tool Caching Fix**: Installing `ffmpeg` or `aria2c` while NullWave is running is now detected immediately without requiring an app restart.
- **Windows Playback Fallback**: If `ffmpeg` is missing or audio format is set to "best", Windows downloads now force `.m4a` (MP4 container) to guarantee playback with the pruned VLC build, preventing silent WebM/Opus failures.
- **Radio Catalog**: Stations are now added to the library immediately upon clicking "Add", preventing data loss if the dialog is closed via the window's X button.
- **YouTube Format Failures**: missing JS runtime no longer yields "Only images are available / Requested format is not available".
- **Playback Hijack**: a completed background download no longer interrupts a track the user started in the meantime.
- **Cancelled Downloads**: cancelling no longer raises a red failure toast and no longer clears the downloading spinner while a newer download runs.
- **Radio Artist Lookups**: stations no longer trigger Last.fm bio/image fetches with genre strings as artist names.
- **"- Topic" Suffix**: single-track imports strip the YouTube " - Topic" channel suffix, matching the playlist pipeline.
- **PlayPause Spam**: a 200 ms debounce ignores held-key or double-click pause/play toggles.
- **Playlist Rename Safety**: Attempting to rename a playlist to a name that already exists now blocks the action with a warning toast instead of creating a duplicate that would be destroyed on restart.
- **Radio Misclassification**: Added a one-time repair migration that fixes tracks wrongly marked as "Radio" (e.g., tracks with "radio" in the URL like Radiohead) back to "Music".
- **Test Runner Crashes**: Fixed `AccessViolationException` crashes during rapid test execution by properly cancelling background migration tasks.
- **WAL Flush on Exit**: The database explicitly flushes the Write-Ahead Log (WAL) to the main file on app exit.
- **FTS Index Corruption**: The FTS5 search index is automatically rebuilt after running the `VACUUM` maintenance command.
- **Column Alignment**: Fixed persistent misalignment between column headers and track rows using invisible spacers.
- **ComboBox Reset Hijacking**: Fixed a bug where switching pages caused the sort dropdown to reset and overwrite the active page's sort order.
- **Memory Leaks**: Implemented strict `Dispose()` patterns in `MainViewModel` and `PlayerViewModel` to unsubscribe from Singleton services.
- **Crash Report Privacy**: `CrashHandler` redacts the local Windows username from stack traces before writing to disk.
- **Import Double-Sanitization**: Fixed bug where `ImportViewModel` would sanitize titles, then `LibraryService.Add` would sanitize them again, potentially losing metadata.
- **Sync Dry-Run Mutations**: `LibraryService.SyncOne` no longer mutates in-memory track metadata or overcounts `retagged` during dry-run previews.
- **RemoveDuplicates Ghost Entries**: `RemoveDuplicates` now routes through `Remove()`, ensuring queue and playlist junction tables are properly cleaned.
- **SourceDetector Regex**: YouTube URL validation now uses strict `[?&]v=` regex matching instead of naive `Contains("v=")`.
- **Last.fm Credential Reload**: `LastFmService` now reloads credentials in-place when connecting/disconnecting, preventing stale instances in dependent services.

### Removed

- **Obsolete Helper Classes**: Marked `TitleSanitizer` and `TrackTitleParser` as `[Obsolete]` with migration guidance.
- **Obsolete Test Files**: Deleted `TitleSanitizerTests.cs` and `TrackTitleParserTests.cs` (16 tests) as they tested the now-obsolete implementations. Functionality is covered by `TrackNormalizerTests.cs` (44 tests).

---

## [0.6.3] - 11-Oct-2026 🚀 "Responsiveness"

### Added

- **Wallpaper Scenes**: Added five procedural, accent-reactive backgrounds and scene-aware appearance presets. The Minimal effects tier reduces scene layers, skips preset scenes, and displays a low-power hint.
- **Built-in Wallpaper Collections**: Added the exclusive Starry Night public-domain artwork to the built-in gallery. Unlock it with the 21-tap About ladder; built-in images use the generation-guarded background decoder.
- **Whole-Window Wallpaper (scope addition)**: Pulled forward from the v0.6.5 visual-audit scope; added class-gated chrome, per-theme readability floors, and ambient wallpaper layers in Settings/Profile. Light's floor was raised to 90% after screenshot review. Blur and album-art sync remain deferred.
- **Async Hardware Detection**: `HardwareDetector` now runs in the background with strict 5-second timeouts via `ProcessRunner`, preventing startup hangs from wedged GPU drivers.
- **AVX/ARM64 AI Gating**: AI features are now correctly gated behind AVX/AVX2 instruction sets on x86, and properly enabled for ARM64 (ASIMD/NEON).
- **Testable Power State**: Extracted Linux `sysfs` battery parsing into a pure, cross-platform testable function that correctly ignores peripheral batteries (mice/keyboards).
- **Comprehensive AI & Power Tests**: Added xUnit coverage for the new AI recommendation matrix and sysfs power parsing.

### Changed

- **SQLite FTS5 Full-Text Search**: Replaced linear `Contains()` scans with a native FTS5 virtual table and triggers for instant global search. Added a "Rebuild Index" tool to the Maintenance tab.
- **SkiaSharp Image Pipeline**: Implemented disk-level sidecars (`.nws.jpg`), in-flight decode deduplication, and HiDPI-aware scaling to significantly reduce cold-start decode times and memory footprint during library scrolling.
- **Network Circuit Breakers**: Added a state-machine pattern (Closed/Open/HalfOpen) to `LastFmService`, `WeatherService`, and `YouTubeMetadataFetcher`. Dead APIs now trip after 3 failures and bypass network calls for 15 minutes, preventing UI hangs and background thread leaks.
- **Lazy Audio Engine**: `PlaybackService` no longer initializes LibVLC in the constructor. The engine warms up in the background after the first frame paints, shaving ~200ms off cold startup times.
- **OLED Pixel Shift**: Replaced the inert stub with a working weak-reference registry that nudges the Sidebar and MiniPlayer by 1-2px every 4 minutes to prevent burn-in, without triggering layout passes.
- **Preferences Singleton**: Consolidated `PreferencesService` into a process-wide singleton (`PreferencesService.Shared`) to eliminate debounce timer races and duplicate disk writes during startup.
- **Startup Timeline & Plugin Timeouts**: Added `StartupTimeline` for exact millisecond boot metrics. `PluginManager` now initializes all plugins in parallel with an 8-second timeout, preventing a hung external tool from blocking the UI.
- **AI Catalog Budgets**: Replaced fragile parameter-count if-ladders with transparent weight-based budgets (50% CPU / 85% GPU) and explicit Q4_K_M sizes.
- **Ollama Registry Verification**: Audited and corrected model IDs (e.g., `phi4-mini`) against the official Ollama registry and relaxed ID validation regex.

### Fixed

- **WMI VRAM Overflow**: Bypassed the 32-bit `AdapterRAM` WMI limit by looking for discrete GPU signatures (`Radeon RX`, `Arc`, `GeForce`) and assigning safe baseline VRAM budgets.
- **APU False Positives**: Integrated Ryzen APUs ("AMD Radeon Graphics") no longer trick the app into enabling the `Full` effects tier or recommending massive AI models.
- **GPU-to-CPU Fallback**: Systems with weak dedicated GPUs now correctly fall through to the CPU RAM path instead of being bottlenecked by the smallest AI model.

---

## [0.6.2] - 02-Oct-2026 🧩 "Correctness"

### Added

- **Custom WaveSeekBar (MiniPlayer)**: Replaced the standard Avalonia `Slider` with a custom `WaveSeekBar` control. Features a Samsung OneUI / Material You-style animated multi-layer squiggle with flat bottoms, organic crest variation (AM/FM modulation), and side-flanking timestamps.
- **P2P Track Sharing Foundation**: Introduced `nullwave://` URI scheme generation for tracks and profiles. Added a "Share Link" button to the Track Detail panel and smart cross-pollination routing (pasting a profile link in the track box or vice versa now shows a helpful routing toast instead of failing).
- **Unified Changelog Control**: Created a shared `ChangelogView` control that renders release notes with section-level icons (Added/Changed/Fixed), replacing duplicated markdown parsers and hand-written About tab bullets (Bug 5).
- **In-App Log Viewer**: Help tab now features a live, filterable log tail (text filter + level chips) with a "Copy Diagnostics" button for easy bug reporting.
- **"What's New" Screen**: Automatically displays a styled release notes popup on the first launch after an update.
- **Unified Process Runner (P9)**: Introduced `ProcessRunner` helper to safely execute external processes with concurrent stdout/stderr reading, preventing OS pipe deadlocks.
- **DevTools Support Bundle**: Fixed a build failure in `SettingsViewModel.DevTools.cs` caused by a missing `using Avalonia.Platform.Storage;` directive, restoring the native file picker (`FilePickerSaveOptions`) for exporting diagnostic zip bundles.
- **Dev Tab Performance section**: F3 overlay toggle button, opt-in hover tagging, Invalidation Storm Detector toggle (warns when a control exceeds 5 layout passes per hover), live container-realization counter with reset, and a compose-mode selector (`lowlatency`/`direct`/`winui`, persisted, applied on restart).
- **`InvalidationStormDetector`** attached behavior (`Helpers/Diagnostics/`) for auditing hover-time layout storms.
- **`BitmapPrewarm`** helper: chunked background pass at startup that realizes GPU textures for all cached album art, eliminating first-scroll upload hitches.
- **`RowIcons`** static geometry registry plus `MediaTypeToGeometryConverter`/`BoolToStarGeometryConverter`: track-row icons now render as lightweight `Path` elements instead of `MaterialIcon` templated controls.
- **YouTube thumbnail heal**: `LibraryService.RefetchYouTubeThumbnails()` plus Dev Tab "Heal YouTube Thumbs (aspect fix)" button - deletes legacy square-cropped `yt_*.jpg` files, invalidates their decode cache entries, nulls paths in one transaction, and re-runs the aspect-preserving backfill.
- **`BitmapCacheService.InvalidatePath`/`Clear`** for surgical decode-cache eviction, and Dev Tab "Re-crop Art Cache (trim bars)" utility.

### Changed

- **Startup Diagnostics (Bug 0)**: Replaced the `vlc.exe --version` process call with `FileVersionInfo` on Windows to prevent the black console popup from stealing focus on launch.
- **Sidebar Drag & Drop (Bug 1)**: Added a button-guard helper to prevent drag-arming from swallowing clicks on Move Up/Down, Play, and Pin buttons. Removed duplicate `PersistOrder()` calls to prevent double-saving to disk.
- **App Lifecycle**: Fixed a race condition in `App.axaml.cs` where the debounced `PreferencesService` would overwrite the `LastSeenVersion` flag, causing the "What's New" window to appear on every launch.
- **Clipboard Helper**: Updated `ClipboardHelper` to accept `PreferencesService` and `IdentityService` to support generating peer-to-peer share links.
- **Mood AI Prompt (C5)**: Added explicit JSON schema to Ollama prompts, capped `num_ctx` to prevent context overflow, and implemented a tolerant index parser.
- **Local AI Resilience (C10)**: Improved Ollama connection-refused detection and removed local file paths from AI prompts for privacy.
- **Track list virtualization**: removed `CacheLength="1.0"` from `VirtualizingStackPanel`; traces showed the extra cache viewport multiplied container rebinds during scrollbar drags.
- **Row hover highlight** moved from a `ListBoxItem:pointerover` template setter to a localized `Grid.track-row:pointerover` style hoisted into `ListBox.Styles`, keeping dirty rects row-local instead of full-viewport.
- **`SmoothScrollBehavior`** now coalesces external scroll offsets (scrollbar drag, keyboard) into one state commit per render frame and kills the spring immediately on external input to prevent offset fighting.
- **Album art decode width** standardized to 96px across row XAML, startup warm, and GPU prewarm (crisp on HiDPI, no draw-time upscaling).
- **`ThumbnailCropper`** is aspect-preserving only: legacy `CropFileToSquare` removed and its last caller (`DownloadService` playlist pipeline) switched to `TrimLetterboxInPlace`.
- **`ThumbnailDownloader`** shared `HttpClient` capped at 8s timeout; session-long 404 negative cache prevents repeated ladder probes.
- **`Program.cs`** compose-mode comment corrected (`lowlatency` = V-Sync-paced default; `direct` = uncapped, diagnostics only) and stale commented-out `BuildAvaloniaApp` blocks deleted.
- **Sidebar rows**: 150ms background `BrushTransition` removed; inner content grids marked `IsHitTestVisible="False"` to prune hit-test subtrees.
- **Library maintenance** art backfills and `ClearAllArt` now apply in a single UI wave plus one DB transaction without triggering full-list rebuilds.

### Fixed

- **Settings Header Clipping (Bug 2)**: Added `TextTrimming="CharacterEllipsis"` to the Settings window title and description headers to prevent text from overflowing the window bounds.
- **Plugins Tab Crash (P0)**: Fixed a fatal `ArgumentOutOfRangeException` in Avalonia's layout engine caused by a UI binding coercion storm when rapidly toggling plugins.
- **Toast Service**: Fixed `EnforceCap` logic to immediately remove evicted toasts, preventing unbounded collection growth and test failures in headless environments.
- **Spotify Bridge (C7/C11)**: Routed Spotify metadata through the new `SpotifyPageParser` (ignoring Album/Playlist links) and fixed `SplitArtistCredits` to prevent breaking band names like "Florence and the Machine".
- **Track Detail Dependencies**: Resolved missing namespace and constructor argument errors related to `IdentityService` and `AlbumArtService` across ViewModels.
- **Recycle-dispose crash**: `SharedImage` wrapper prevents Avalonia `Image` controls from disposing shared cached `Bitmap`s when virtualized containers recycle (`ObjectDisposedException` on `Ref<IBitmapImpl>`).
- **"Zoomed/cut" 16:9 covers**: playlist downloads no longer square-center-crop trimmed thumbnails; pre-existing bad cache entries healable from the Dev Tab.
- **30fps wheel-scroll ceiling and 3-4fps scrollbar drags**: resolved via hover-invalidation fix, rebind-volume reduction, and drag-event coalescing.
- **Uncapped 40,000fps render storm** under `NULLWAVE_COMPOSE=direct`: documented as diagnostics-only; default `lowlatency` V-Syncs correctly.
- **Dev Tab art purge** no longer blocks the UI thread and no longer orphans `AlbumArtPath` rows (routes through the Maintenance pipeline).
- **Crossfade/Pause Desync**: Fixed a critical bug in `PlaybackService` where pausing during a crossfade left the incoming player silent at volume 0. The engine now correctly aborts the fade, promotes the incoming player, and pauses it.
- **Volume Slider Drops**: Fixed an issue where `FadeAndPauseAsync` would overwrite the global `_targetVolume` with the mid-fade value (e.g., ~40%), causing the volume slider to drop and stay stuck until manually adjusted.
- **Seek Bar Desync**: Bound the MiniPlayer's position/duration properties and seek bar to the _incoming_ player during a crossfade so the UI reflects the correct track and time mid-fade.
- **Double Play-Count Bug**: Removed duplicate `NullActionLogger.TrackPlayed` calls from `LibraryViewModel.PlayTrack` to prevent tracks from being counted twice in the database per play.
- **Redundant Search Bar**: Removed the duplicate, non-functional local search bar from `PlaylistsView` in favor of the unified global search.
- **Null Reference Warnings**: Resolved `CS8602` warnings in `PlaylistsView.axaml.cs` by applying proper null-guard chains to event handlers.
- **AsyncImage Rendering**: Replaced synchronous `ImageBrush` and `PathToBitmap` converters with `AsyncImage` in `PlaylistsView` (hero tile, track rows) and `SidebarView` (playlist rows, nav items) to move decoding off the UI thread and share cache entries.
- **Queue Priority**: Updated `PlayerViewModel` (`PlayNext` and `CheckCrossfade`) to prioritize manual queue entries over active playlist progression.
- **Playlist Header Layout**: Changed the playlist header count column from a fixed `48px` to `Auto` to prevent label clipping, and aligned track row art to `Width="40"`.

---

## [0.6.1] - 23-Sep-2026 🛡️ "Stability & Safety"

### Added

- **Test Infrastructure**: Established xUnit foundation with `NULLWAVE_HOME` isolation, `FakeYtDlp` console harness, and 196 passing tests covering core services, parsers, and data safety.
- **Spotify OpenGraph Parser**: Added `SpotifyPageParser` to extract metadata from public Spotify pages without relying on yt-dlp or premium APIs.
- **Master Key Pinning**: Generated real P-256 cryptographic master key pair for official badge signing.

### Changed

- **Download Output Template**: Changed yt-dlp output to `%(title).150B [%(id)s].%(ext)s` to prevent filename collisions.
- **Database Backups**: Throttled rolling backups to once per 24 hours and only when the database has actually changed.
- **Secure Delete**: Replaced memory-heavy 3-pass overwrite with standard fast deletion; `DeleteEverything` now correctly recurses into subfolders.

### Fixed

- **Data Loss Prevention (P0)**:
    - `KeyStoreService`: Unreadable/corrupt keystores are now quarantined as `.bad-<timestamp>` instead of being silently overwritten. Atomic writes prevent mid-save corruption.
    - `PreferencesService`: Fixed `Dispose()` order so settings changed right before exit are actually saved. Corrupt `prefs.json` files are quarantined.
    - `DatabaseService`: Pending restores now run `PRAGMA integrity_check` before applying. Invalid restores are rejected, and the previous database is kept as `.pre-restore`.
- **Security & Identity (P0)**:
    - `SignedBadge`: Verification now strictly pins against the official NullWave master public key and checks the recipient fingerprint, preventing forged badges.
    - `ProfileShareService`: Capped decompression limits to prevent decompression bombs; fixed BOM round-trip bugs.
- **Download Stability (P1)**:
    - Fixed stuck URLs in `_activeDownloads` when a download is cancelled while queued.
    - Fixed `SemaphoreSlim` drift when concurrency limits are changed mid-flight.
    - Fixed infinite hangs in playlist downloads when duplicate URLs trigger the guard.
    - Added a 20-minute hard timeout ceiling to kill hung yt-dlp/ffmpeg process trees.
- **Playback & Navigation**:
    - Fixed "Previous" button oscillation (bouncing between two tracks) via history stack cleanup and a suppress-history flag during backward navigation.
    - Fixed crossfade play counts and Last.fm scrobbles not registering for the outgoing track.
    - Skip penalties now use time-based decay (`0.5^days`), allowing excluded tracks to naturally recover even if they are never played.
- **Metadata & Integration**:
    - Replaced broken yt-dlp Spotify bridge with robust OpenGraph tag scraper.
    - Fixed `TrackTitleParser` exotic separator handling and NFKC normalization.
    - Fixed `SourceDetector` host-based detection and `TrackRecord` pipe-tag splitting.
    - Fixed `PathHelper` prefix matching bug (e.g., `NullWave-old` no longer mistaken for the data folder).

---

## [0.6.0] - 19-Sep-2026 🌼 "Oxeye Daisy"

### Added

- **Light theme** with Dark / Light / System modes; theme-aware accent mixing in `ThemeService`.
- **Oxeye Daisy** signature accent (#EAB308 / #65A30D); Blue Orchid retained as a regular duo.
- **Audiobook mode**: 0.75x–2.0x speed, resume-from-position, chapter prev/next, "stop at end of chapter" sleep timer.
- **Radio page**: dedicated library page, SomaFM catalog + mood picker, and ICY now-playing metadata.
- **Onboarding Wizard Overhaul**: Expanded to a comprehensive 5-step flow (Appearance, System Dependencies, Services & API Keys, Vault/Downloads, Playback). Includes Ollama/AI model installation guides and unified styling.
- **Settings Tabs Redesign**: Unified style system across Appearance, Audio, API Keys, and Help tabs.
- **API Keys Security & UX**: Secure hidden inputs (`PasswordChar`), inline verification checkmarks, and Last.fm account connection flow.
- **Help Tab**: Quick start guides, API setup links, smart search syntax reference, keyboard shortcuts, and troubleshooting tools (open data/logs folders, restore DB).
- **Audio & Download Settings**: Dedicated Audio tab for format/quality/concurrent downloads, crossfade, and fade-on-pause configurations.
- **Local AI Tag Generation**: Fallback routing to local Ollama models (e.g., `gemma3:4b`) for genre/tag enrichment when Last.fm scrapers return zero tags.
- **Library Maintenance Tools**: Automated orphaned file sweeping, duplicate removal, and title force-cleaning (stripping "Artist - " prefixes and junk from raw YouTube download titles).
- **Localization**: full English/Russian string tables with live language switching.
- **Database safety**: rolling auto-backups with retention and restore-from-backup.
- **Proxy support**: yt-dlp proxy and geo-proxy fields.
- **Download Manager UI**: dedicated view for tracking active, completed, and failed yt-dlp jobs with retry actions.
- **Identity & Install ID**: cryptographic fingerprint generation for profile badges and track sharing prep.
- **Sleep timer** (15/30/45/60 min) with live mini-player countdown.
- **Crossfade (experimental, opt-in)**: dual long-lived `MediaPlayer` engine with generation-guarded transitions.
- **Profile window**: signed + computed badges, consolidated stats, managed avatar/banner assets under `.nullwave/profile-assets/`.
- Version-tap easter egg updated (7 taps: lore toast; 14 taps: signature accent).
- **Keyboard Shortcuts**: `Ctrl+L` now instantly focuses and selects the global search bar from anywhere in the app.
- **Rich Sidebar Tooltips**: Collapsed sidebar rail mode now shows rich, theme-aware preview flyouts (displaying playlist names, track counts, and folder contents) on hover.

### Changed

- **Unified UI System**: Checkboxes, sliders, and buttons across Onboarding and Settings now strictly use the centralized `Themes/ControlStyles.axaml` tokens.
- **Language Selector**: Moved to the Appearance step in the Onboarding wizard for better flow; removed "vibe" terminology.
- **Download Manager**: Improved rate-limit throttling and native yt-dlp fallback when `aria2c` is missing.
- **Architecture (Settings Refactor)**: Split the monolithic `SettingsViewModel` into 7 domain-specific `partial` class files (ApiKeys, Preferences, Maintenance, Updates, AI, ExternalAI, Core) to improve maintainability and enforce file-size limits.
- Playback engine: two long-lived players replace per-crossfade player creation; volume-target restore; playback-state watchdog.
- Shuffle / next / previous respect media-type context (music never pulls radio or audiobooks).
- Previous button follows the 3-second rule (restart current track after 3s).
- Sidebar: flattened tile/row shadows; avatars bind decoded bitmaps directly.

### Fixed

- **Onboarding Navigation**: Fixed missing 5th tab and layout spacing issues on "Next"/"Back" buttons.
- **API Key Visibility**: Raw text API keys are now properly masked in the Settings and Onboarding views.
- **XAML Resource Crash**: Fixed `KeyNotFoundException` for `BoolNegation` converter in `DownloadManagerView` that caused fatal crashes on popup open.
- **AI Model Unload**: Improved Ollama model swapping and VRAM eviction policies to prevent timeout hangs on exit.
- **Playlist Downloads**: Gracefully skip unavailable videos and dummy tracks during bulk YouTube playlist imports.
- **System Theme Accent Mixing**: Fixed a bug in `ThemeService` where selecting "System" theme mode caused muddy/unreadable accent colors by correctly resolving the OS-level `ActualThemeVariant` instead of `RequestedThemeVariant`.
- **Mood Generation Double-Toast**: Fixed duplicate toast notifications firing during concurrent or rapid Mood Mix generation by implementing scoped toast grouping (`scope: "mood-gen"`).
- Crossfade native crash (disposed-player race) and silent-after-crossfade playback.
- Queue/shuffle track oscillation; pause/resume state desync.
- Light-theme contrast pass (stars, shuffle/repeat icons, player buttons, grooves).

### Removed

- `Strings.resx` - legacy, unreferenced resource file removed in favor of the custom `LocalizationService` dictionary approach.

## [0.5.2] - 17-Aug-2026

### Added

- **Universal Action Feedback**: Toast notifications now support action buttons (e.g., "Undo" for deletions, "Retry" for failed downloads).
- **Single-Host Toast Routing**: Prevents duplicate toasts when the Settings window is open.
- **Toast Stacking Cap**: Limits visible toasts to 4, dropping the oldest non-live toast to prevent screen clutter.
- **Undo Pattern**: Extended to Playlist and Folder deletions, as well as Queue clearing.
- **Skip Penalty Decay**: Added exponential decay to skip penalties so accidentally skipped songs aren't permanently banned from Smart Shuffle.
- **AI Playlist Padding**: If the AI returns fewer tracks than requested for a mood playlist, it now pads the result with manual tag-matched tracks to ensure a full playlist.

### Fixed

- **Playlist URL Interception**: Playlist URLs are now intercepted _before_ creating a dummy track, preventing 400 Bad Request errors and UI flicker.
- **LocalAIService JSON Parsing**: Fixed `KeyNotFoundException` crashes when Ollama returns malformed JSON or markdown code blocks by adding `TryGetProperty` guards and markdown stripping.
- **YouTube Metadata 400s**: Replaced `EnsureSuccessStatusCode()` with a manual HTTP status check to gracefully handle 400/403/404 API rejections without throwing noisy exceptions.
- **VerifyLinks False Positives**: Drastically reduced (27 > 6) by adding `FeatureArtistRegex` and `BracketContentRegex` to `TitlesLooselyMatch`, and properly handling "Artist - Title" splits.
- **Stale Scrobble Metadata**: Fixed an issue where Last.fm scrobbles used stale cached track data instead of fetching the latest metadata from the database.

## [0.5.0] - 09-Aug-2026 🌸 "Blue Orchid"

### Added

- **Active Playlist Context**: Playback now continues through the active playlist even if the queue is cleared.
- **Slim Scrollbars**: Quiet, minimal scrollbars that reveal on hover.
- **About tab redesign** - gradient hero, version chip (tap 7x for a surprise), "What's new", clickable tech credits, GitHub/issue/license links.
- **Staged self-updater** - in-app download + restart-to-install on both OSes.
- **Live Theme Engine ("Blue Orchid")** - new singleton `ThemeService` applies accent,
  font scale, row density and sidebar width at runtime with zero restarts.
  `Themes/Colors.axaml` brushes now reference colors via `DynamicResource`, so the
  whole app re-skins instantly.
- **Signature edition + Accent Duos** - Appearance tab redesigned: "Blue Orchid"
  signature card (azure + orchid), 9 named base colors, and 10 named complementary
  **Accent Duo** pairs rendered as 50/50 split swatches. Segmented chips replace
  dropdowns for font scale and sidebar width.
- **Density system** - new tokens `TrackRowHeight`, `RowArtSize`, `RowTitleSize`,
  `RowSubSize`, `MiniArtSize`, `RowMargin`, `NavPadding`; Comfortable / Compact /
  Cozy row-style cards plus a global **Compact mode** that shrinks rows, art, nav
  padding and the mini-player bar together.
- **Gradient rollout** - `BrushAccentGradient` (dynamic stops) now drives the seek
  and volume sliders, progress bars and the now-playing accent bar.
- **Artist panel upgrade** - Track Detail shows the Last.fm artist photo with
  placeholder-hash detection (`2a96cbd8�`) and album-art fallback, plus a
  "Fans Also Like" similar-artists row.
- **Windows Support** - Conditional `VideoLAN.LibVLC.Windows` package and
  `&lt;RollForward&gt;Major&lt;/RollForward&gt;` for .NET 10 compatibility; `NullWavePaths`
  stores data under `%APPDATA%\NullWave`; `DependencyUpdateService` installs/updates
  yt-dlp and VLC via `winget`; `HardwareDetector` falls back to PowerShell/CIM on
  Windows; native libVLC discovery for Windows install locations.
- **Config hygiene** - `cspell.json` and `.markdownlint.json` updated for the new
  vocabulary (duotone, swatch, orchid, extralarge, �).
- **AI Playlist Persistence**: `ai:` search prompts now create real, persisted playlists in a dedicated "AI Playlists" folder.
- **Playlist Folders**: Added `PlaylistFolderRecord` and `CreateFolderDialog` for organizing playlists.
- **Offline Indicator**: Track list now shows an offline-ready checkmark for locally available tracks.
- **Plugin Feedback**: Toggling plugins in Settings now triggers immediate success/warning toasts.
- **Fullscreen mode**: `F11` / `Alt+Enter` toggles true fullscreen; previous window state (Normal/Maximized) is restored on exit.

### Fixed

- **Instant Sidebar Refresh**: Deleted playlists and folders now disappear from the sidebar immediately (no reboot required).
- **Live Play Counts**: `PlayCount` and `LastPlayed` now update live in the UI via `LibraryChanged` events.
- **Ghost Pin Purging**: Pinned playlists that are deleted are now automatically removed from preferences during sidebar rebuilds.
- **Unified Context Menus**: The 3-dot menu and right-click context menus now have feature parity (both include "Add to Playlist").
- **Dynamic version** display from `.csproj` (About tab, startup log, updater).
- **Track Detail/Queue right panel locked** to 320px, mutually exclusive, non-resizable.
- **Mini-player marquee** - long track titles now scroll: the title is measured at
  full width inside a clipped horizontal `StackPanel`, so overflow detection works.
- **Seek bar duration label** - `PlayerViewModel.Position` now also notifies
  `DurationDisplay`, fixing the right-hand label frozen at `00:00`.
- **Queue Oscillation**: Fixed critical bug where tracks would bounce back and forth due to history stack corruption in `PlaybackNavigator`.
- **Crossfade Stability**:
    - Fixed queue desync causing track oscillation during crossfade.
    - Added safety delay in `PlaybackService` to prevent native PipeWire segfaults on Linux during crossfade teardown.
- **Smart Shuffle Loop**: Added candidate pool floor to prevent 2-track loops under heavy skip pressure.
- **Add to Queue**: Fixed bug where command ignored the passed track parameter and used `SelectedTrack` instead.
- **Right-panel layout collapse** - `MainViewModel.ActiveRightPanelWidth` now returns
  a `GridLength` (320 open / 0 closed). The previous broken binding silently fell
  back to `1*`, leaving a huge black void and an oversized Track Detail/Queue panel.
  Panels stay mutually exclusive and non-resizable by design.
- **VerifyLinks precision** - matcher normalizes artist prefixes
  ("Eminem - X" vs "X"); decoration-aware false-positive tuning tracked in ROADMAP 9.1d.

### Changed

- **Queue System**: Refactored to use `QueueEntry` model, distinguishing between manually added and auto-filled tracks.
- **Roadmap**: Retroactively added Phase 12 (Navigation Redesign) and Phase 14 (Stability & Polish) to reflect shipped work.
- Appearance tab is now a **live** control surface (previously save-only).
- `Preferences.AccentColor` default is now `Blue Orchid`.
- Docs: README bumped to v0.5.0 "Blue Orchid"; ROADMAP gained Phase 15.

## [0.4.2] - 19-Jul-2026

### Added

- **Smart Search Syntax**
    - `LibraryViewModel.ApplySmartSearch` - key:value query syntax: `artist:`/`a:`,
      `title:`/`t:`, `source:`/`s:`, `tag:`/`genre:`, `is:favorite`/`fav`, combined
      with bare global terms (OR-matched against Title/Artist).
    - Multi-word value support via a `pendingKey`/`pendingValueParts` accumulator,
      so `artist:tame impala` parses as a single filter instead of splitting on
      whitespace.
    - Negation support: `-word` (bare exclusion) and `-key:value` (negated filter,
      e.g. `-artist:eminem`).
- **Toolbar Redesign** (`Views/Controls/TrackListView.axaml`)
    - Search box: magnifying-glass icon, inline "?" clear button, and a "?" help
      flyout documenting the smart search syntax.
    - Sort-direction toggle button next to the sort dropdown.
    - Sort dropdown now shows human-readable labels ("Date Added" instead of
      "DateAdded") via new `SortFieldDisplayConverter`.
    - Column headers (Title/Artist, Source, Plays, Added) are now clickable sort
      triggers with a direction-arrow indicator; clicking the active column
      flips sort direction.
    - Track-count label ("415 tracks") added to the header row.
    - "+ Add Track" redesigned as a self-contained flyout (URL input + Add button
        - local file/folder options), replacing the old always-visible "URL INPUT"
          row. Add button gated on new `TrackInputViewModel.IsInputUrlValid`.
- `Helpers/Converters/SortFieldDisplayConverter.cs` and `BoolToSortIconConverter.cs`

### Changed

- `LibraryService`/`LibraryViewModel` sorting now applies a secondary `.ThenBy`
  tie-breaker per `SortField` (mostly by Title), so equal-value groups (e.g.
  many tracks with `PlayCount == 0`) render in a stable, predictable order.
- `TrackInputViewModel.InputUrl` setter now also notifies `IsInputUrlValid`.

### Fixed

- `LibraryViewModel.FetchLibraryDataInternal` - search was silently ignored
  whenever a sidebar source filter (e.g. "YouTube") was active, because the
  `LibraryView.Source` branch never applied the query at all. Also fixed a
  secondary bug where `FilterBySource` results were returned completely
  unsorted regardless of the chosen `SortField`.
- `Views/MainWindow.axaml.cs` - `OnKeyDown`'s typing guard (`e.Source is
TextBox`) only matched the exact source type, but Avalonia's `TextBox` is
  templated - the real typing source is an internal `TextPresenter` - so the
  check silently failed and `M`/`N`/`Space` fired as global hotkeys (mute,
  next track, play/pause) while typing in the search box. Fixed by walking
  the visual tree from `e.Source` to check for any ancestor `TextBox`.
- `Views/Controls/TrackListView.axaml` - toolbar `Grid.ColumnDefinitions`
  didn't declare enough columns for the controls actually placed in it
  (Avalonia silently tolerates out-of-range `Grid.Column` values rather than
  erroring), leaving the layout fragile against future changes.

### Removed

- `ViewModels/Playlists/PlaylistImportViewModel.cs` - constructed and wired
  into `TrackInputViewModel`, but its one real method (`ImportPlaylist`) had
  no call sites anywhere in the app; the actual playlist-download flow has
  run through `MainViewModel`'s `DownloadPlaylistAsync` wiring since v0.4.0.
- `Views/Controls/ImportProgressView.axaml` (+ code-behind) - dead markup
  left over from before the toast-based live activity system replaced inline
  progress bars; also removed its stale reference from `MainWindow.axaml`.

## [0.4.1] - 30-Jun-2026

### Added

- **Robust Playlist Import Engine**
    - `DownloadService.DownloadPlaylistAsync` now features advanced metadata parsing, extracting `artist`, `creator`, `uploader`, and `channel` from `yt-dlp` `--flat-playlist` JSON with strict priority fallback.
    - Automatic stripping of YouTube's " - Topic" suffix from official channel names during playlist parsing.
    - Fallback to `TrackTitleParser` to split messy "Artist - Title" video names into clean, separate metadata fields.
    - Real-time enrichment via `onTrackReady` callback: tracks are linked to their local `FilePath` and passed to `LastFmEnrichmentService` immediately upon individual download completion.
    - Rate limit protection: randomized 3-8 second throttling between playlist track downloads to prevent YouTube 403 rate-limit errors.
- **Database & Library Synchronization**
    - `DatabaseService` now manages `PlaylistRecord` and `PlaylistTrackRecord` tables for full playlist persistence.
    - `PlaylistService` handles full CRUD operations, including track addition, removal, and reordering.
    - `LibraryService` now fires `LibraryChanged` events on `Add`, `Remove`, and `Update`, ensuring the UI reflects database changes instantly.
    - Startup backfillers for missing YouTube and SoundCloud thumbnails.
    - Maintenance utilities: `RepairPaths`, `ReimportAssets`, `ClearTagsForReSync`, and `ClearAllArt`.
- **UI/UX & Theming (`ControlStyles.axaml`)**
    - Comprehensive Avalonia styling system using centralized static resources.
    - New button variants: `.danger`, `.nav`, `.icon-btn`, `.player-btn` (Spotify-style borderless), `.primary`, `.secondary`, and `.ghost` with smooth hover/press transitions.
    - Custom `ToggleSwitch` template with smooth thickness and brush transitions.
    - Layout components: `.settings-card`, `.help-btn`, `.section-label`, and `.BottomSpacer`.
    - Polished `ListBox`, `TextBox`, `ProgressBar`, `Slider`, `ComboBox`, and `TabControl` styles.

### Changed

- `DownloadService` now blocks playlist URLs in the single-track `DownloadAsync` pipeline to prevent duplicate/rogue download processes.
- `DownloadCompleted` and `DownloadFailed` events now include an `isInteractive` boolean flag to distinguish between user-initiated single downloads and background playlist imports.
- `PlayerViewModel` safely ignores non-interactive download events, preventing background playlist imports from hijacking the active player UI, triggering false error toasts, or interrupting currently playing music.
- Accurate error logging: fixed misleading error logs by correctly mapping the first event argument to `trackId` instead of `url` in failure handlers.

### Fixed

- Concurrency race condition where the single-track pipeline hijacked playlist URLs, causing duplicate downloads and rate-limit throttling.
- Background playlist downloads interrupting active playback and flooding the UI with error toasts for unavailable videos.
- Playlist tracks appearing in the library with "Unknown Artist" and missing album art due to incomplete flat-playlist JSON metadata.
- Tracks not being playable immediately after playlist download due to `FilePath` not being written back to the database.

---

## [0.4.0] - 21-Jun-2026

### Added

- **Smart Sorting (Local AI + Weather)**
    - `Services/SmartSorting/HardwareDetector.cs` - detects CPU cores, RAM, and GPU VRAM (Nvidia/AMD) to recommend the optimal local Ollama model.
    - `Services/SmartSorting/LocalAIService.cs` - integrates with local Ollama instance to rank tracks based on mood and weather.
    - `Services/SmartSorting/MoodPlaylistService.cs` - orchestrates weather fetching, tag mapping, library filtering, and AI ranking.
    - `Services/SmartSorting/WeatherService.cs` - OpenWeather API integration with 1-hour caching.
    - `Services/SmartSorting/WeatherMoodMap.cs` - maps weather conditions and time of day to real Last.fm community tags.
    - Settings UI for Smart Sorting: hardware detection, model download progress, and location coordinates.
- **Last.fm Enrichment & Album Art**
    - `Services/Integration/LastFmEnrichmentService.cs` - automatically backfills missing tags and album art for untagged tracks on startup.
    - `Services/Integration/AlbumArtService.cs` - unified fallback chain for album art (YouTube > SoundCloud > Last.fm > Placeholder).
    - `Services/Metadata/TrackTitleParser.cs` - cleans messy YouTube titles (strips "Official Video", "ft.", etc.) for accurate Last.fm queries.
- **UI & Navigation**
    - `Helpers/Converters/StringEqualsConverter.cs` & `TrackIdEqualsConverter.cs` - new converters for robust page routing and now-playing indicators.
    - "Now Playing" accent bar added to track rows in `TrackListView` and `PlaylistsView`.
    - OpenWeather API key support added to the encrypted `KeyStore`.

### Changed

- `MainWindow.axaml` - replaced `ContentControl` page routing with direct `IsVisible` bindings to fix `DataContext` inheritance bugs.
- `MainViewModel` - removed `CurrentPageViewModel`; navigation now relies solely on the `CurrentPage` string property.
- `App.axaml` - removed `Application.DataTemplates` section as views are now declared directly in `MainWindow`.
- API keys in Settings now auto-save to the encrypted keystore immediately upon typing (no manual "Save" button required).
- `MetadataService` refactored to use `TrackTitleParser` for cleaner Last.fm fallback searches.

### Fixed

- Library filter tabs (YouTube, SoundCloud, etc.) not displaying filtered content due to `ContentControl` `DataContext` reset.
- Search and URL input bar bindings breaking when switching between filtered library views.
- Sidebar filter buttons not visually highlighting when active (Favorites, Recent, Sources).
- "Now playing" row indicator getting lost when switching between filtered library views.

## [0.3.1] - 14-Jun-2026

### Added

- `Services/Metadata/ThumbnailDownloader.cs` - shared static helper for
  downloading and caching remote thumbnails to `~/.nullwave/art/`
- `Helpers/Converters/SourceToBackgroundConverter.cs` - maps `TrackSource`
  to per-source badge colors (YouTube red, SoundCloud orange, etc.)
- `LibraryService.BackfillYouTubeThumbnails()` - on startup, fetches missing
  YouTube thumbnails for existing tracks via `img.youtube.com`
- `LibraryService.BackfillSoundCloudThumbnails()` - on startup, fetches
  missing thumbnails and corrects stale metadata for SoundCloud tracks

### Fixed

- YouTube thumbnails not showing - `_lastFetchedThumbnail` now cached in
  `TrackInputViewModel` and applied when track is added
- SoundCloud thumbnails not showing - fetched via `yt-dlp --print thumbnail`
  and saved to art cache on add and on startup backfill
- `TrackDetailViewModel` field name mismatch (`_track` vs `_currentTrack`)
  caused `IsFavorite` to always return false
- Favorite star always gold in miniplayer and track detail panel -
  `Opacity` now bound to `IsFavorite` via `BoolToOpacityConverter`
- Track detail panel resizing with song title length - fixed `Width="320"`
- `LibraryService.Update()` now syncs in-memory list after DB write
- `TrackDetailView` clipboard copy now uses `IClipboard.SetTextAsync()`
  correctly with `using Avalonia.Input.Platform`

### Changed

- `MetadataService.FetchFromUrlAsync` return type extended to include
  `ThumbnailPath` - all call sites updated
- Source badges in `TrackListView` and `TrackDetailView` now colored
  per source instead of generic accent color
- Services reorganized into subfolders: `Audio/`, `Download/`, `Library/`,
  `Security/`, `System/`, `Integration/`, `Metadata/`

## [0.3.0] - 13-Jun-2026

### Added

- `Views/Settings/AppearanceTab.axaml` - new Appearance settings tab with:
    - Accent color picker (Purple / Blue / Amber / Green / Red) - saved, live theming in v0.4
    - Track row style selector (Comfortable / Compact / Cozy) with visual previews
    - Font scale selector (Small / Medium / Large)
    - Sidebar width preset (Narrow / Normal / Wide)
    - Compact mode toggle (hides album art thumbnails)
- `Services/PreferencesService.cs` - JSON persistence for all General and Appearance settings; auto-saves on every change
- `Models/Preferences.cs` - `AccentColor`, `TrackRowStyle`, `FontScale`, `CompactMode`, `SidebarWidth` fields
- `Services/PlaybackNavigator.cs` - extracted shuffle/repeat/queue navigation logic from `PlayerViewModel`
- `Services/Metadata/YouTubeMetadataFetcher.cs` - split from `MetadataService`
- `Services/Metadata/SoundCloudMetadataFetcher.cs` - split from `MetadataService`
- `Services/Metadata/LocalMetadataFetcher.cs` - split from `MetadataService`
- `ViewModels/PlaylistImportViewModel.cs` - extracted playlist import state from `TrackInputViewModel`
- `Themes/ControlStyles.axaml` - `TabItem` styles extracted from `SettingsWindow` inline block
- `Themes/ControlStyles.axaml` - `.secondary` button class added

### Changed

- `SettingsWindow.axaml` - removed clipping footer, switched to `DockPanel`, tab order updated (General > Appearance > API Keys > Audio > Updates > Advanced > About)
- `ApiKeysTab.axaml` - Save button moved from global footer into tab, per-field ? saved indicator
- `ImportProgressView.axaml` - hardcoded hex colors replaced with theme brushes, added `x / total` counter
- `ConfirmDialog.axaml` - hardcoded hex colors replaced with theme brushes, buttons use `secondary`/`danger` classes
- `TrackListView.axaml` - playlist import bindings updated to `Input.PlaylistImport.*`
- `SidebarView.axaml` - indentation normalized
- `MetadataService.cs` - refactored to thin orchestrator, delegates to fetcher classes
- `PlayerViewModel.cs` - shuffle/repeat/navigation delegated to `PlaybackNavigator`
- `SettingsViewModel.cs` - appearance properties wired to `PreferencesService`

### Fixed

- Settings window content clipping at bottom - `Grid` with fixed `RowDefinitions` replaced with `DockPanel`
- Playlist import progress bar bindings broken after `PlaylistImportViewModel` extraction

## [0.2.1] - 07-Jun-2026

### Added

- `ControlStyles.axaml` - `.player-btn` style: Spotify-inspired borderless player buttons, no background box, subtle hover only
- `.player-btn.play` - filled white circle for play/pause, dark icon inside
- `PlayerViewModel` - `ShuffleForeground` property: accent color when shuffle is on, muted when off
- `PlayerViewModel` - `RepeatForeground` property: accent color when repeat is active, muted when off
- `PlayerViewModel` - `ToggleMuteCommand` with volume memory (`_volumeBeforeMute`)
- `PlayerViewModel` - `ToggleCurrentFavoriteCommand` - favorite toggle for currently playing track
- `PlayerViewModel` - `VolumeIcon` property - switches between muted/unmuted glyph
- `PlayerViewModel` - `IsCurrentFavorite` property bound to current track
- `MiniPlayerView` - favorite star button for current track in left section
- `MiniPlayerView` - mute toggle button replaces static "vol" label
- `DatabaseService` - SQLite-net backed storage: `LoadAll`, `Insert`, `Update`, `Delete`
- `TrackRecord` - flat SQLite-mapped model, tags serialized as pipe-separated string
- `LibraryService` - DB-backed: persists on `Add`, `Remove`, `Update`, `ToggleFavorite`, `RecordPlay`
- `LibraryService` - `BackfillAlbumArt()` on startup: extracts embedded art for existing tracks
- `MetadataService` - `ExtractAlbumArt()`: extracts embedded ID3 art, caches to `~/.nullwave/art/`
- `Helpers/Converters/FilePathToBitmapConverter.cs` - converts file path string to `Bitmap` for Avalonia `Image`
- `TrackDetailViewModel` - `CurrentTrackArtPath` property, refreshed via `RefreshDisplayProperties()`
- `TrackDetailViewModel` - `Save()` now calls `_library.Update()` to persist edits to SQLite
- `PlaybackService` - re-applies volume on `Playing` event to fix silent-start bug on LibVLC pipeline init
- `MainWindow` - keyboard shortcuts: Space (play/pause), </> (seek �5s), M (mute), N (next), P (previous)

### Fixed

- Track list thumbnails not showing - `Image.Source` now uses `FilePathToBitmapConverter` instead of raw string binding
- Track detail panel art not showing - same converter applied to `Detail.CurrentTrackArtPath`
- Miniplayer album art not showing - converter applied to `Player.AlbumArtPath`
- Tracks loaded from DB had no album art - `BackfillAlbumArt()` extracts and saves on startup
- Remove track not working - `RemoveTrackCommand` now accepts `Track` parameter, context menu passes `CommandParameter="{Binding}"`
- Silent start on playback - volume re-applied after LibVLC pipeline initializes
- Shuffle/repeat buttons gave no visual feedback - now use accent color when active

### Changed

- Miniplayer buttons fully redesigned - Spotify-style `.player-btn` class replaces `.icon-btn`
- Miniplayer layout switched from `StackPanel` to two-row `Grid` center section - eliminates vertical clipping
- Miniplayer fixed `Height="90"`, fixed center `Width="440"` - consistent layout at all window sizes
- `LibraryService` constructor now accepts optional `MetadataService` for art extraction
- `MainViewModel` passes `_metadata` to `LibraryService` constructor

## [0.2.0] - 06-Jun-2026

### Added

- `Themes/Shapes.axaml` - `RadiusArt` (6px) corner radius for track art thumbnails
- `Themes/ControlStyles.axaml` - `.danger` button class (red border, fills on hover)
- `Themes/ControlStyles.axaml` - `ListBoxItem` opacity transition (150ms fade-in on add)
- `MiniPlayerView` - shuffle toggle (`IsShuffle`, `ShuffleIcon`, `ToggleShuffleCommand`)
- `MiniPlayerView` - repeat mode cycle: None > All > One (`CycleRepeatCommand`, `RepeatIcon`)
- `MiniPlayerView` - seek slider now fires only on `PointerReleased` (no feedback loop)
- `MiniPlayerView` - `-5s` / `+5s` seek buttons replacing broken Unicode glyphs
- `MiniPlayerView` - volume slider restored (`Mode=TwoWay` on `Player.Volume`)
- `PlayerViewModel` - `RepeatMode` enum (None/One/All), shuffle with random non-repeat pick
- `PlayerViewModel` - `OnTrackFinished()` wired: autoplay next, repeat-one replay, repeat-all wrap
- `PlayerViewModel` - `SeekTo(float)` public method called from code-behind on seek release
- `PlayerViewModel` - `PlaySelectedTrackRequested` event - play button starts selected track when nothing loaded
- `TrackDetailViewModel` - subscribes to `Track.PropertyChanged` so `PlayCount` and `LastPlayed` update live
- `TrackListView` - unified toolbar: search + sort `ComboBox` + `SplitButton` (`+ Add` with dropdown)
- `TrackListView` - collapsible URL input row toggled by `Input.ShowUrlInputCommand`
- `TrackListView` - URL input row has `Opacity` transition (200ms fade)
- `TrackDetailView` - `Opacity` + `Margin` transitions on slide-in panel
- `TrackInputViewModel` - `IsUrlInputVisible` + `ShowUrlInputCommand` for toggling URL row
- `TrackInputViewModel` - `AddTrack()` auto-detects local file path, folder path, or HTTP URL
- `TrackInputViewModel` - `AddFolderPathAsync()` recursively imports audio files from a folder
- `TrackInputViewModel` - `StatusMessage` property for live import feedback
- `TrackInputViewModel` - playlist URL auto-detection (`IsPlaylistUrl`) triggers `ImportPlaylistAsync`
- `DownloadService` - `IsPlaylistUrl()` static helper (detects `list=`, `/sets/`, `/playlist/`)
- `DownloadService` - `DownloadPlaylistAsync()` - fetches flat metadata via `--flat-playlist --dump-json`, then downloads each track individually with per-track progress callbacks
- `SidebarView` - 32?32 logo placeholder ("N" in accent square) beside NullWave wordmark
- `MainViewModel` - wires `Player.PlaySelectedTrackRequested` > play selected or first track
- SQLite-net-pcl + SQLitePCLRaw.bundle_green packages added (persistence implementation coming next)

### Fixed

- Seek slider feedback loop - `Mode=TwoWay` > `Mode=OneWay`, seek fires on pointer release only
- Volume slider broken after previous refactor - binding and converter references cleaned up
- Play button on miniplayer did nothing when no track was loaded - now starts selected track
- `PlayCount` and `LastPlayed` in detail panel never updated after playback - fixed via INPC subscription
- `AddTrack()` fired with empty inputs showing no feedback - now toggles URL input row instead
- `AddFolderPathAsync` spurious `async` warning (CS1998) removed
- `ImportPlaylistAsync` fire-and-forget warning (CS4014) suppressed with explicit discard

### Changed

- `+ Add Track` + `Import �` two-button toolbar replaced with single `SplitButton`
- URL / Title / Artist input row collapsed by default, shown on demand
- `PlayPrevious` / `PlayNext` now operate on full library (`GetAll()`) not queue only
- Seek `-5s`/`+5s` buttons replace `?`/`?` Unicode glyphs (missing on Fedora)
- Stop button removed from miniplayer bar (still accessible via context menu)

---

## [0.1.3] - 30-May-2026

### Added

- `Themes/` folder - design system split into four files:
    - `Colors.axaml` - full color palette (dark blue, purple accent, surface layers) + all brushes
    - `Typography.axaml` - type scale xs>3xl with semantic aliases (Label, Body, Title, Heading)
    - `Shapes.axaml` - corner radii, spacing tokens, dimension constants (sidebar width, player height, avatar sizes)
    - `ControlStyles.axaml` - all reusable styles: nav/icon-btn/primary/ghost buttons, ListBoxItem, TextBox, ProgressBar, Slider, Menu, ScrollBar
- `App.axaml` reduced to thin shell - merges theme files via `ResourceInclude` and `StyleInclude`
- `Helpers/NullWavePaths.cs` - single source of truth for all `~/.nullwave/*` paths; `EnsureDirectories()` called at startup
- `Helpers/Logging/NullActionLogger.cs` - static structured logger for user actions and attributed errors
- `Helpers/Logging/NullWaveLogConfig.cs` - Serilog configuration with three separate file sinks (System, UserActions, Errors)
- `Services/StartupDiagnosticsService.cs` - logs structured startup block: version, runtime, OS, library load time, API key status, connectivity check, VLC + yt-dlp versions
- `ViewModels/UserProfileViewModel.cs` - local profile (username, bio, avatar), persisted to `~/.nullwave/profile.json`, no auth required
- `Program.cs` updated - `EnsureDirectories()` + `NullWaveLogConfig.Initialize()` called before anything else; top-level exception catch + `CloseAndFlush()` on exit
- `MainViewModel` - `IsMenuBarVisible` + `ToggleMenuBar()` for Alt-key toggle; `Profile` child ViewModel; startup diagnostics wired
- `PlayerViewModel` - `AlbumArtPath` / `HasAlbumArt` properties (Phase 6 placeholder); all playback actions emit structured log entries
- `MainWindow.axaml.cs` - `OnKeyDown` handler toggles menu bar on `Alt` press (Firefox-style)
- `SidebarView.axaml` - Discord-style local profile bar at bottom (avatar circle, username, bio, gear > Settings)
- `MiniPlayerView.axaml` - Spotify-style 3-column layout: track info + art thumbnail left, controls + progress center, volume slider right
- `MenuBarView.axaml` - hidden by default, shown/hidden via Alt key

### Changed

- All hardcoded hex colors replaced with `{StaticResource Brush*}` tokens
- All hardcoded font sizes replaced with `{StaticResource FontSize*}` tokens
- All hardcoded corner radii replaced with `{StaticResource Radius*}` tokens
- `ImportProgressView` shows track count fraction (x / total) alongside status text

### Fixed

- `MenuBarView.axaml` XAML parse errors - missing spaces between attributes
- `PlayerViewModel.AlbumArtPath` stored on ViewModel directly, not read from Track model

---

## [0.1.2] - 29-May-2026

### Added

- LibVLCSharp local file playback (play/pause/stop/seek/volume)
- yt-dlp download integration (audio download to `~/.nullwave/downloads/`)
- `PlayerViewModel` - mini player bar with track display, status, download progress
- `DownloadService` - wraps yt-dlp as process, parses progress, fires completion events
- `PlaybackService` - wraps LibVLCSharp MediaPlayer with event-driven state
- `TrackDetailViewModel` - sliding right panel (0>320px animated) with editable fields
- `ImportViewModel` - bulk folder import with progress bar and subfolder dialog
- `ConfirmDialog` - reusable Yes/No dialog
- `BoolToOpacityConverter` - favorite star opacity (full/dim)
- Play command in ? context menu per track row
- Mini player bar wired to `PlayerViewModel`

### Changed

- `MainViewModel` wired: `Library.PlayTrackRequested` > `Player.PlayTrack`
- `MainWindow.axaml` fully rewritten with sidebar, detail panel, floating + button
- Track rows now show stacked Title+Artist, play count, inline ?, ? menu
- Material.Avalonia removed (incompatible with Avalonia 12.0.3), pure custom styles used

### Fixed

- libVLC not found on Fedora (`/usr/lib64`) - symlinks + ldconfig config added
- `BoolConverters.ToObject` unavailable in Avalonia 12 - replaced with custom converter
- `FilterLastFmCommand` declared twice - duplicate removed

### Security

- API key redaction in logs verified working
- KeyStore encryption confirmed operational

---

## [0.1.1] - 28-May-2026

### Added

- YouTube Data API v3 real metadata fetching (title + channel name)
- Encrypted local API key storage (AES-256-GCM, machine-bound via `/etc/machine-id`)
- `KeyStoreService` - secure read/write/delete of API keys to `~/.nullwave/keys.enc`
- `SecureDeleteService` - 3-pass secure wipe for keys, logs, and full data
- `ConfigService` - reads from KeyStore, falls back to environment variables
- `SettingsViewModel` wired to KeyStore and SecureDelete
- Log redaction enricher - masks API key patterns in all log output
- Menu bar (File, Library, Settings, Help)
- Left sidebar navigation (Library, Playlists, Queue, Stats)
- Sidebar source filters (YouTube, Spotify, SoundCloud, Local)
- Sort commands (Title, Artist, Date Added, Play Count)
- DISCLAIMER.md, ROADMAP.md, SECURITY.md, CONTRIBUTING.md added

### Changed

- Removed Instagram from `TrackSource` (replaced with SoundCloud)
- `MainViewModel` refactored into focused child ViewModels
- API keys moved from config files to encrypted KeyStore

### Fixed

- Duplicate variable declaration in `TrackInputViewModel.AddLocalFileAsync`
- Missing using directives in `SettingsViewModel`
- `obj/bin` removed from git tracking

### Security

- API keys never stored in project folder or git history
- Keystore encrypted with AES-256-GCM, key derived from machine-id + username
- Log output redacts strings matching API key patterns
- Secure 3-pass file wipe before deletion

---

## [0.1.0] - 26-May-2026

### Added

- Initial project setup with Avalonia UI (.NET 8)
- Core track model: Title, Artist, URL, FilePath, Source, DateAdded
- `TrackSource` enum (YouTube, Spotify, Local, SoundCloud, Unknown)
- `LibraryService` with full in-memory track management
- `PlaylistService` (Create, Remove, Rename, Add/Remove/Reorder tracks)
- `MetadataService` (placeholder, API-ready)
- `UrlParserService` (YouTube ID, Spotify ID, local file support)
- `ExportService` (JSON and CSV export)
- SourceDetector, RelayCommand, AppLogger (Serilog)
- Basic Avalonia UI window
- 23 unit tests (xUnit) - all passing
