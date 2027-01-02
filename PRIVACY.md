# Privacy Policy

## Local-First Architecture

NullWave is a local-first application. Your music library, playlists, listening history, and preferences are stored on your device. Release builds use `~/.nullwave/` on Linux and `%APPDATA%\NullWave\` on Windows; debug builds use `~/NullWaveDev`. Set `NULLWAVE_HOME` to override the data directory. We do not operate servers, collect analytics, or transmit your personal data.

The listening streak (Settings > General, on by default, can be switched off) keeps a local table of when music actually played and for how long. It is stored in the library database on your device and is never sent anywhere or included in profile sharing. Switching it off stops the recording; days already stored are kept.

The song history (Settings > General, on by default, can be switched off) keeps a local list of the songs you played: title, artist, when, and for how long. It is stored in the library database on your device and is never sent anywhere or included in profile sharing. Songs you remove from the library stay in the list. Switching it off stops the recording; "Clear song history" deletes the list. Backups of the library contain it. The yearly recap (in development, shown only with `--dev`) is worked out from it on your PC, and its picture is only saved where you choose.

"Music that learns your game" (in development, shown only with `--dev`; off by default) reads which Steam game is running: on Windows the value `RunningAppID` that Steam keeps in the registry, on Linux the `SteamAppId` of running programs. The number and name of the game are saved with the songs you play, in the library database on your device, so backups of the library contain them. Nothing is sent. "Forget this game" deletes them.

"Quieter while friends talk" (in development, shown only with `--dev`; Windows only, off by default) reads only how loud the apps you chose are. Nothing is recorded, saved or sent.

A YouTube playlist you follow (in development, shown only with `--dev`) is saved in the library database: its address and the videos in it. Backups of the library contain them.

The phone folder (in development, shown only with `--dev`) holds copies of the songs you chose, in the folder you picked, and two small files that list them, `.nullwave-export.json` and `.nullwave-export-state.json`. NullWave sends nothing from it; a program that syncs that folder does what you set it up to do.

Loading a settings file first saves your current settings, without saved keys, in the backups folder as `settings-before-import-…`.

Backups stay on your device. Each has a `.settings.zip` beside it with your settings, profile, badges, shortcuts, profile pictures and chosen covers, never your saved keys. A backup made with a password is one encrypted file; automatic backups are not encrypted.

## Third-Party Network Contacts

When you use certain features, NullWave may contact these external services:

### App Updates

- **api.github.com / github.com**: Opening Settings → Updates, or pressing Check, contacts GitHub for NullWave releases (every build; builds without the updater only read the public release list and link the download) and the latest yt-dlp version.

### Music Metadata & Streaming

- **ws.audioscrobbler.com**: Last.fm scrobbling, and metadata if your key is from a Last.fm Pro account (requires your API key). A scrobble that fails (for example while offline) is kept in `scrobble-backlog.json` in the data folder, for up to 14 days, and sent again later; the same applies to ListenBrainz and Libre.fm
- **www.googleapis.com**: YouTube Data API for video metadata (requires your API key); saving a new key asks once whether YouTube accepts it
- **img.youtube.com**: YouTube video thumbnails
- **youtube.com** (via yt-dlp): a YouTube playlist you follow (in development, shown only with `--dev`) is read about once a day while NullWave runs, and a song that is missing from it is looked up once. Only the address of the playlist or the video is sent
- **lrclib.net**: LRCLIB lyrics, only when the LRCLIB plugin is on (no key; off by default). Sends the playing track's title, artist, album and length, while the lyrics are shown; with "Sung line in place of the artist" (in development, shown only with `--dev`) for every song that plays
- **open.spotify.com**: Spotify page metadata (public scraping, no API key)
- **musicbrainz.org**: MusicBrainz track and artist lookups (no key). Looking for the album version of a song also sends its title and artist, to learn how long that version is. On by default; turn it off in Settings → Integrations. If you follow an artist (in development, shown only with `--dev`), the artist's name is sent once so that you can choose the right one, and after that the new releases of that artist are asked for about once a day while NullWave runs
- **commons.wikimedia.org / upload.wikimedia.org / thumb.wikimedia.org**: the photo of an artist whose Wikipedia page has a free one, and its author and licence. Sends the file name of the picture
- **en.wikipedia.org / ru.wikipedia.org**: Artist biography and photo from Wikipedia (no key), asked together with the other metadata sources and shown when none of them has them. Sends the artist name only (the Russian site when the name is written in Cyrillic)
- **coverartarchive.org**: Album covers for MusicBrainz matches, and for new releases of artists you follow (in development, shown only with `--dev`). It sends the picture request on to **archive.org** servers, which then see it too
- **api.acoustid.org**: Only when you press "Identify by sound" on a song, and only after you entered your own AcoustID key. Sends a fingerprint of the first two minutes (numbers that describe the sound; it cannot be played), the length of the song and the key. No file name, title or path. You see the answer before anything is changed
- **api.listenbrainz.org**: ListenBrainz scrobbling, only when the plugin is on (your user token)
- **labs.api.listenbrainz.org / api.listenbrainz.org**: genre tags and similar artists, asked together with musicbrainz.org while that plugin is on (no key, no account). Sends the title and artist of the song, then the public number the song or artist has there
- **libre.fm**: Libre.fm scrobbling, only when the plugin is on and connected

Albums > "Find albums" sends the title and artist of each track without an album to the music info sources above that are on. Nothing is saved until you accept the matches.

### Weather & Mood (Optional)

- **api.openweathermap.org**: Weather data for mood-based playlists (requires your API key)
- **dataservice.accuweather.com**: AccuWeather, when its plugin is on (requires your API key)
- **api.weatherapi.com**: WeatherAPI.com, when its plugin is on (requires your API key)
- **api.open-meteo.com**: Open-Meteo (no key). On by default, used when no other weather service is set up; turn it off in Settings → Integrations
- **geocoding-api.open-meteo.com**: Open-Meteo city search (no key). Gets the city name you type in Settings → Smart features, only when you press Search
- **api.met.no**: MET Norway (Yr), when its plugin is on (no key)

Weather requests send your approximate coordinates (the city you chose, rounded to about 1 km). Local AI plugins (Ollama, LM Studio, llama.cpp, Jan, KoboldCpp) only talk to the address you give them, by default this computer.

### Radio & Streaming

- **radio-browser.info** (and its volunteer-run mirror servers): Community radio station directory. Searches and station lookups are sent to one of these servers. Resolving a station's stream URL for playback registers one "play" with the directory. Radio streams themselves connect directly to each station's own server. When you add a direct link of a site NullWave does not know, that server is asked once whether the address is a live stream.
- **somafm.com**: SomaFM internet radio streams. With the SomaFM plugin from the plugin store, also its channel list (api.somafm.com)
- **laut.fm**: only if you install the laut.fm plugin from the plugin store: station searches (api.laut.fm) and streams

When you open the radio directory or search in it, every radio plugin that is switched on is asked. A station that uses a playlist address (.pls or .m3u) is first read by NullWave to find the stream.

### External Plugins

Plugins from the plugin store run in a separate process and make their web requests through NullWave, to the addresses shown before you install them and, for local AI plugins, the server address you type in their settings. On Linux that process is not confined. Plugins you add from a folder or zip file run in-process with NullWave's own privileges and may make their own network calls. NullWave asks for your approval, showing the plugin's declared permissions, before a user-installed plugin runs for the first time and again whenever its files change. The statement that NullWave does not transmit your data applies to NullWave itself, not to third-party plugins.

### Downloads (via yt-dlp)

- **Various platforms**: YouTube, SoundCloud, Bandcamp, Audiomack, Archive.org, Mixcloud, and 1000+ other sites supported by yt-dlp
- **bandcamp.com**: Bandcamp audio downloads and metadata
- **audiomack.com**: Audiomack audio downloads and metadata
- **archive.org**: Internet Archive audio downloads
- **mixcloud.com**: Mixcloud audio downloads
- **on.soundcloud.com**: only when you add a SoundCloud short link. NullWave opens it once to see whether it leads to one song or a list
- **sponsor.ajay.app** (SponsorBlock): only when "Cut non-music parts of YouTube videos" is on (off by default). yt-dlp asks it which parts of a video are not music, with the first 4 characters of a hash of the video id, so the site does not learn the exact video
- **github.com**: yt-dlp version checks and updates

### Clipboard

When you open the "Add track" box or your profile, NullWave looks at the text you copied last, on your PC only. If it is a web link or a profile code, NullWave offers to use it. A link with a user name or password in it is never offered. Nothing is looked up or sent before you press that button. Settings > General > "Offer copied links" turns this off.

### Online search (command palette, Ctrl+K)

- **youtube.com and soundcloud.com** (via yt-dlp): only when you choose "Search online". Sends the words you typed. Covers of the results come from the image servers of the two sites (such as i.ytimg.com and i1.sndcdn.com), and "Listen without adding" streams the song from them. Typing in the palette alone sends nothing; library matches are found on your device.
- Two parts in development (shown only with `--dev`) also search youtube.com, each only after you start it: "Find the album version" sends the title and artist of that song, and importing playlists from Spotify's data file sends the title and artist of the missing songs, if you tick that they should be looked for. The file itself is read on your device only.

### Plugin Store (signed plugin list)

- **raw.githubusercontent.com**: only when you open the Store tab or press Refresh there (Settings > Integrations), open a plugin install link, such as "Install in NullWave" on the website, or press Install in the window that offers NullWave's own plugins after the setup or an update (or, if you switch it on, once a day to show "update available"), NullWave downloads the signed plugin list (`plugins.json` and its signature) from the NullWave-plugins repository. The request is a plain GET: GitHub sees your IP address and the app's User-Agent. NullWave sends no id and no list of your installed plugins. The list is checked against a public key built into the app before anything from it is used; a copy is kept on your PC so the store still opens offline.
- **github.com** (release downloads): when you press Install or Update on a plugin, open its install link, or press Install in the window that offers NullWave's own plugins, its package is downloaded from that repository's releases (GitHub may redirect to its own download servers). The package must match the hash and signature in the list, and NullWave asks you before installing (once for all plugins you ticked in that window).

### Local AI

- **ollama.ai**: Downloads AI models for local mood playlist generation (runs entirely on your device)

### Proxy

Settings > Downloads > Network & Proxy has one proxy setting (Off, System, Custom) used by NullWave's own HTTP requests (metadata, thumbnails, plugins, radio directory, Spotify bridge, update checks) and by yt-dlp. Requests to your own computer (localhost, such as local AI servers) never go through it. A proxy does not make you anonymous: the proxy operator sees which sites NullWave contacts, and the sites see the proxy's address instead of yours. Radio and track playback (LibVLC) does not use this setting. "Test connection" makes one request to the GitHub releases API, which the update check already contacts.

All API keys, proxy passwords and the install identity key are stored locally in an encrypted keystore on your device, protected by the operating system's secret store (Windows DPAPI, or Secret Service on Linux). Proxy passwords are never written to the preferences file. If no OS secret store is available, new secrets are kept in memory only until NullWave closes; secrets saved earlier with the older machine-derived key stay readable and move into the OS store once one is available. Third-party services have their own privacy policies and see your IP address when contacted.

## Device Pairing (LAN)

Profile > Sharing has "Allow pairing on this network". It is off at every start, and nothing listens until you turn it on. While on, NullWave accepts TCP connections (port 53318, or another free port) from private and link-local IPv4 addresses only; Windows may ask for firewall permission. There is no discovery, no server and no internet traversal.

Pairing uses a one-time invite (QR code or text, valid 5 minutes) that contains this computer's local address, the port, the hash of your public key and a random token. Show it only to the device you are pairing. Connections use TLS 1.3 with certificates on both sides, and each side accepts only the other's exact public key. When a device uses the invite, this computer asks "wants to pair" and shows a 6-digit code that the other screen also shows; nothing is saved on either side unless you press Allow within 60 seconds. Deny or no answer uses up the invite.

A paired device receives your computer name and your signed profile card (name, bio, top artists, tags and tracks, badges, counts). No files, audio, library or API keys are sent. Each side saves the other's computer name, key hash and pairing date in the preferences file; "Remove" deletes the entry. Diagnostics exports leave this list out.

"Keep reachable" (in development, shown only with `--dev`; off by default) keeps the listener on while NullWave runs, also after a restart, so that paired devices can connect again. A device without an open invite that is not paired is refused. With it on, NullWave tries the saved local addresses of your paired devices at start, after a network change and then at most every 5 minutes, and keeps one encrypted connection open to each. Paired devices see that you are online and learn this computer's local and VPN addresses and port. Each side also saves the other's addresses, when it was last seen, and whether you marked it as yours or a friend's (this mark is not sent). "Remove" tells the other device if it is online.

Two more parts are in development and shown only with `--dev`. **Send a list:** you pick songs or a playlist and one paired device, and see every line before it goes out. It contains titles, artists, albums, track numbers, lengths, tags, public web links and the MusicBrainz id, and only if ticked your notes, favorite marks and small covers. It never contains music files, file paths, play counts or keys. The other person decides whether to open it. **Remote:** a device you allow under "What this device may do" (or marked as yours) sees the current song, position, volume and the next five songs, and can ask to play, pause, skip or, with full control, change the volume. Both use the same encrypted connection; no server is involved.

**Library sync** (in development, shown only with `--dev`; off by default) works only between devices that you marked as yours on both sides, and only for what you tick on both: favorites, playlists, play counts, and the settings for theme, crossfade, equalizer and volume levelling. To find the same songs, each device sends the other the title, artist, length, public web link, sound key, MusicBrainz and AcoustID ids and the time of the last play of every song in its library. It never sends music files, file paths, notes, the song history or keys. Everything goes over the same encrypted connection; no server is involved. A backup of your library is made on your device before the first sync.

Profile share strings you copy yourself (`NW2.`) contain the same profile card plus your public key and a signature.

## AI Features

AI-powered features (mood playlists, smart sorting) run locally on your device via Ollama. No audio, metadata, or listening habits are sent to external AI providers. All processing happens on your machine.

## Diagnostics Exports

Crash reports, copied logs and support bundles redact local directory paths, secret-like preference values (including proxy settings) and `user:password@` credentials in URLs before they leave the machine. Log files stored locally in the data directory are not redacted.

## This Website

The NullWave website is plain pages hosted on GitHub Pages. It sets no cookies, counts no visits and loads nothing from other sites. GitHub receives your IP address and browser details when you open a page, as any web host does ([GitHub's privacy statement](https://docs.github.com/en/site-policy/privacy-policies/github-general-privacy-statement)). If you choose a theme in the menu, that choice is saved in your browser only; "Auto" removes it. Turning the winter snow off is saved the same way; turning it on removes it.

## Data Deletion

You have full control over your local files:

- Use the "Remove" context menu on individual tracks
- Run "Sweep orphaned files" in Settings → Maintenance
- Delete the data folder (`~/.nullwave/` or `%APPDATA%\NullWave\`) to remove everything

## Contact

NullWave is open source. Review the code, report issues, or contribute at:
https://github.com/ZenQuantDev/NullWave
