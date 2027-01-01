<p align="center">
  <img src="Assets/Logo/nullwave-256.png" alt="NullWave logo" width="128" height="128">
</p>

<h1 align="center">NullWave</h1>

<p align="center">
  Music player and organizer for Windows and Linux: your local files plus YouTube, SoundCloud and Bandcamp in one library.<br>
  Plugins, radio, on-device AI sorting and weather-based Mood Mix.
</p>

<p align="center">
  <a href="https://github.com/ZenQuantDev/NullWave/releases"><img alt="release" src="https://img.shields.io/github/v/release/ZenQuantDev/NullWave?include_prereleases&label=release&color=blue&style=flat-square"></a>
  <a href="https://github.com/ZenQuantDev/NullWave/actions/workflows/ci.yml"><img alt="CI" src="https://github.com/ZenQuantDev/NullWave/actions/workflows/ci.yml/badge.svg"></a>
  <a href="LICENSE"><img alt="license" src="https://img.shields.io/badge/license-MIT-green?style=flat-square"></a>
  <a href="https://deepwiki.com/ZenQuantDev/NullWave"><img src="https://deepwiki.com/badge.svg" alt="Ask DeepWiki"></a>
  <img alt="Windows" src="https://img.shields.io/badge/Windows-0078D4?logo=windows&logoColor=white&style=flat-square">
  <img alt="Linux" src="https://img.shields.io/badge/Linux-FCC624?logo=linux&logoColor=black&style=flat-square">
</p>

<p align="center">
  <a href="#download">Download</a> ·
  <a href="#features">Features</a> ·
  <a href="#keyboard-shortcuts">Shortcuts</a> ·
  <a href="#building-from-source">Build</a> ·
  <a href="docs/PLUGINS.md">Plugins</a> ·
  <a href="ROADMAP.md">Roadmap</a> ·
  <a href="https://github.com/ZenQuantDev/NullWave/discussions">Discussions</a>
</p>

> [!IMPORTANT]
> NullWave is an independent project, not affiliated with YouTube, Google, Last.fm, SoundCloud, Spotify or any other service it can talk to. Read [DISCLAIMER.md](DISCLAIMER.md) before use, and [PRIVACY.md](PRIVACY.md) to see every address the app contacts.

<p align="center"><img src="docs/screenshots/library-dark.webp" alt="Library in the dark Christmas Rose theme" width="100%"></p>
<p align="center">
  <img src="docs/screenshots/lyrics.webp" alt="Synced lyrics next to the library" width="49%">
  <img src="docs/screenshots/library-light.webp" alt="Library, light theme" width="49%">
</p>
<p align="center">
  <img src="docs/screenshots/palette.webp" alt="Command palette with songs and online search" width="49%">
  <img src="docs/screenshots/track-editor.webp" alt="Track editor with a part selected on the waveform" width="49%">
</p>
<p align="center">
  <img src="docs/screenshots/audio.webp" alt="Settings, Audio: equalizer and ReplayGain" width="49%">
  <img src="docs/screenshots/appearance.webp" alt="Settings, Appearance: colours and logo" width="49%">
</p>
<p align="center"><sub>The pictures show free music and paintings (CC0).</sub></p>

## What it is

NullWave lets you save, organize, download, and play music from YouTube, SoundCloud, Bandcamp, radio streams, and local files in one unified library. It features context-aware playlist generation using local weather and on-device AI. Organizer-first, player second.

**What it is not:** no accounts, no cloud library, no tracking. Your library stays on your PC, and you may only download what you have the right to download.

New in v0.7.0: command palette with online search, synced lyrics, equalizer and ReplayGain, a track editor, the plugin store, downloads that continue after a restart, Send to phone, and the Christmas Rose theme.

## Download

Get the latest build from the [Releases page](https://github.com/ZenQuantDev/NullWave/releases).

| Platform | Package |
|---|---|
| Windows x64 / ARM64 | installer |
| Linux x64 / ARM64 | AppImage, portable `tar.gz` |

Needs the tools listed under [Requirements](#requirements) (libVLC, yt-dlp, a JavaScript runtime; FFmpeg is optional).

## Features

**Library**
- Add tracks by link (YouTube, SoundCloud, Spotify single songs, Last.fm) or from local files; drag files or folders onto the window.
- Albums and Artists pages; a missing album can be filled in from file tags or your metadata sources, shown to you before it is saved.
- Fast search with operators: `artist:`, `title:`, `tag:`, `is:favorite`, `-exclude`.
- Favorites, play counts, queue, playlists with folders, M3U import and export, duplicate guard.
- Multi-select with a floating action bar; Delete removes with Undo.
- A Files page to browse and play local audio without importing it.
- Command palette (Ctrl+K): run commands, play songs, or search YouTube and SoundCloud.
- Track editor: cut, split and join songs without losing quality; the original is never changed (needs FFmpeg).
- Unfinished downloads continue at the next start; failed ones are listed with the reason.
- Send to phone: copy songs with tags, covers and playlists to a folder for a USB copy.
- Song history: which songs you played and when, kept on your device; you can switch it off or clear it.

**Player**
- LibVLC playback, shuffle, repeat, seek, sleep timer, optional crossfade (experimental).
- Audiobook mode: speed, resume, chapters. Live radio with ICY metadata and a searchable station directory.
- Synced lyrics from the song file or from LRCLIB (free, no key, off by default). If the words come early or late, move them; NullWave remembers it for that song.
- Equalizer with presets, ReplayGain, mono, choice of output device, albums without gaps.
- Media keys, Windows taskbar buttons, MPRIS on Linux, gamepad.

**Smart**
- Weather and time-of-day mood playlists, ranked by a local Ollama model if you run one; the app picks a model that fits your hardware.
- Metadata from MusicBrainz, ListenBrainz and Wikipedia, all without a key, and (with a Pro key) from Last.fm. Artist photos come from Wikipedia, with author and licence; similar artists from ListenBrainz. Every network address is listed in [PRIVACY.md](PRIVACY.md).

**Plugins**
- A store with signed plugins (Settings > Integrations), checked before every install and run in a separate process. See [docs/PLUGINS.md](docs/PLUGINS.md).

**Looks**
- Light, dark, true-black and system themes; the Christmas Rose edition, 10 accents and 10 two-colour pairs; wallpapers and scenes; three densities; font scaling. All apply live.
- The logo is Graphite by default, White if you like, and wears your accent pair when you pick one.
- English and Russian, switchable without a restart:

<!-- i18n:start -->
| Language | Translated |
|---|---|
| English | 100% |
| Русский | 100% |
<!-- i18n:end -->


**Care**
- Originals are never changed by export or organize; removal goes to the Recycle Bin. Rolling backups with one-click restore; a backup you make yourself can be password-protected.
- Settings as a file: save look, sound, playback and sidebar and load them on another PC. Keys, folders and songs are not in it.
- A few short tips show once; Help has a "Good to know" part.
- Maintenance tools: orphan sweep (moves, never deletes), duplicate finder, link and path repair, database vacuum.
- Keys are stored encrypted (DPAPI on Windows, Secret Service on Linux). "Wipe everything" backs up first and finishes at the next start.

## Keyboard Shortcuts

Defaults (Settings → Help lists your current keys; F1 opens that list). Bare keys do not fire while you type in a text box.

| Keys | Action |
|---|---|
| Space | Play / pause (anywhere in the main window, except while typing or in an open dropdown or menu) |
| N / Ctrl+Right, P / Ctrl+Left | Next / previous track |
| Left / Right, Shift+Left / Shift+Right | Seek 10 s / 30 s |
| Ctrl+Up / Ctrl+Down, M | Volume up / down, mute |
| Ctrl+K | Command palette: commands, songs, online search |
| Ctrl+L or Ctrl+F, Esc | Search, clear search |
| Ctrl+1 … Ctrl+6 | Library, queue, playlists, radio, audiobooks, files |
| Ctrl+B, Alt or F10, F11 or Alt+Enter | Sidebar, menu bar, full screen |
| Ctrl+, , F1, F3 | Settings, shortcut list, performance overlay |
| Alt+Up / Alt+Down, Delete, Ctrl+S | Queue: move or remove the selected track, save the queue as a playlist |
| Ctrl+Tab / Ctrl+Shift+Tab | Settings: next / previous tab |

- **Single-key shortcuts** (N, P, M) can be turned off in Settings → General → Keyboard (WCAG 2.1.4); Ctrl/Alt keys keep working.
- **Remap**: change shortcuts in Settings → General → Keyboard, or in the file. *Open keymap file* creates `<data directory>/keymap.json` with the defaults
  (`"bindings": {"NextTrack": ["N", "Ctrl+Right"], ...}`, an empty list turns an action off). Restart NullWave to apply edits to the file.
  Bad entries keep the default; if two actions share a key, the one listed first keeps it (both logged as warnings).

## Tech Stack

| Layer                | Technology                                                                                                           |
| -------------------- | -------------------------------------------------------------------------------------------------------------------- |
| Language / Framework | C# 14, .NET 10 LTS, Avalonia UI 12 (MVVM)                                                                            |
| Playback             | LibVLCSharp + system libVLC                                                                                          |
| Download             | yt-dlp                                                                                                               |
| Metadata             | TagLib# (file tags), MusicBrainz, ListenBrainz, Wikipedia; optional: YouTube Data API v3, Last.fm                    |
| Smart Sorting        | Ollama (local AI); weather from Open-Meteo (no key) or OpenWeather                                                                                |
| Logging              | Serilog (system, user-actions, errors and performance logs)                                                                  |
| Security             | DPAPI on Windows; Secret Service (`secret-tool`) on Linux; without it, new keys are kept only until the app closes |
| Persistence          | SQLite-net-pcl                                                                                                       |

---

## API Keys

Keys are stored encrypted in the NullWave data directory - never in the project folder or git history. Manage them via **Settings → API Keys** inside the app, or set environment variables as fallback:

```bash
export NULLWAVE_YOUTUBE_KEY="your_key"
export NULLWAVE_LASTFM_KEY="your_key"
export NULLWAVE_OPENWEATHER_KEY="your_key"
```

---

## Requirements

- **.NET 10 Desktop Runtime**: only for the `fx` installer (it fetches it); the other packages include it
- **libVLC** (Bundled in Windows installer; Linux requires `sudo dnf install vlc-libs` or `sudo apt install libvlc5`)
- **yt-dlp** (`winget install yt-dlp.yt-dlp` or `pip install yt-dlp`)
- **JavaScript Runtime** (Deno ≥2.3.0 **recommended**, or Node.js ≥22.0.0, or QuickJS on PATH - required for YouTube signature challenges)
- **FFmpeg** (Optional, but highly recommended for audio transcoding and embedding metadata/album art)

**Linux note:** the ordinary VLC package is enough (`vlc-libs` on Fedora, `libvlc5` or `vlc` on Debian/Ubuntu). NullWave finds `libvlc.so.5` in `/usr/lib64`, `/usr/lib/x86_64-linux-gnu` and the like, so no symlinks are needed.

Optional secure key storage requires `libsecret-tools` on Debian/Ubuntu or `libsecret` on Fedora.

---

## Building from source

```bash
git clone https://github.com/ZenQuantDev/NullWave.git
cd NullWave
dotnet build
dotnet run
```

### Release packaging

```powershell
.\build-release.ps1                         # win-x64, v0.7.2, full + fx
.\build-release.ps1 -Rid win-arm64          # Windows on ARM: full-arm64 + fx-arm64
./build-release.ps1 -Rid linux-x64          # on Linux (pwsh): AppImage + portable tar.gz; also linux-arm64
.\measure-startup.ps1 -ExePath .\publish\full\NullWave.exe -Runs 7
```

A new version that reaches `main` starts the Release workflow. It checks the version, the notes and the changelog, builds every target, drafts the GitHub Release with the notes from `docs/RELEASE-NOTES-<version>.md`, and publishes it with its tag once the maintainer approves. For a manual build, upload everything in `publish-artifacts/`. The `fx` installer fetches the .NET 10 Desktop Runtime; `full` bundles it. Bundled LibVLC is pruned to an audio-only plugin set, so local `.webm`/`.mka` files are not supported in release builds.

---

<details>
<summary><b>Data directory</b></summary>


In release builds, the data directory defaults to `%APPDATA%\NullWave` on Windows and `~/.nullwave/` on Linux. Debug builds use `~/NullWaveDev` to avoid touching release data. Set `NULLWAVE_HOME` to override the data directory on any platform.

```
<data directory>/
  keys.enc          ← encrypted API keys
  keys.enc.v1.bak   ← one-time legacy key backup during migration
  file-ops.json     ← file-operation audit journal
  profile.json      ← local user profile (username, bio, avatar path)
  avatar.png        ← profile picture
  library.db        ← SQLite music library
  prefs.json        ← preferences
  keymap.json       ← your shortcuts, if you changed them
  backups/          ← library and settings backups
  scrobble-backlog.json ← plays still to be sent
  plugins/          ← installed plugins
  downloads/        ← yt-dlp audio downloads
  art/              ← cached album art (YouTube thumbnails, SoundCloud covers)
  logs/
    NullWave-YYYYMMDD.log       ← all events
    UserActions-YYYYMMDD.log    ← user action log
    Errors-YYYYMMDD.log         ← errors with source attribution
    Perf-YYYYMMDD.log           ← performance measurements
```

Plugins from the store and your own plugins live in `<data directory>/plugins/`. A build that comes with NullWave's own plugins has them beside the application under `plugins/`. Your own plugin cannot use the ID of one of NullWave's plugins.

</details>

## File Safety

Export and organize operations work on copies, leaving originals unchanged. Tag writes follow
the selected `TagWriteMode`; `Always` is an explicit opt-in that permits writes to any existing
file. Explicit removal sends managed audio to the OS Recycle Bin or Trash, while unmanaged
files are left untouched. The file-operation journal is for auditing only; undo is not
implemented.

---

<details>
<summary><b>Project structure</b></summary>


```
NullWave/
  Themes/               ← design system (Colors, Typography, Shapes, ControlStyles)
  Models/               ← Track, Playlist, UserProfile
  ViewModels/           ← MVVM ViewModels
  Views/
    Controls/           ← UserControls (Sidebar, MiniPlayer, TrackList, etc.)
  Services/             ← business logic (Library, Playback, Download, Metadata, etc.)
  plugins/
    NullWave.Plugins.Contracts/     ← plugin contracts shared with the host
    NullWave.Plugins.*/             ← bundled providers, one folder each
  Helpers/
    Logging/            ← NullActionLogger, NullWaveLogConfig
```

</details>

---

## Roadmap

See [ROADMAP.md](ROADMAP.md) for the full phased development plan.

---

## How AI is used

I build NullWave on my own and I'm still learning, so I use AI tools to move faster: mostly Claude (Anthropic), and also Qwen. A good share of the code, tests and documentation was written or edited with them. It isn't vibe-coding, though: I decide what gets built and how it should behave.

You will still run into odd code structure and bugs here and there. That is what a solo project by a beginner looks like, and bug reports and pull requests are very welcome.

The AI features inside the app are a separate thing. They run on your computer and stay off until you set them up.

## Author

ZenQuant

## License

MIT - see [LICENSE](LICENSE). The NullWave name and logo are not covered by the licence: modified versions must use a different name (see [DISCLAIMER.md](DISCLAIMER.md)). Third-party notices and bundled license texts are in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) and [LICENSES/](LICENSES/). See [DISCLAIMER.md](DISCLAIMER.md) for terms of use.
