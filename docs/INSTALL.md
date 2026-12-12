# Installation

NullWave ships as a Windows installer (Velopack) plus cross-platform builds from the release matrix.
It needs **VLC** for playback and **yt-dlp** for downloads; both are auto-probed at first run.

## Requirements

- **.NET 10 Desktop Runtime** — required only for the `fx` (framework-dependent) installer; the
  `full` installer bundles it.
- **VLC** — `PlaybackService` initializes LibVLC from the registry location (Windows) or
  the system's `libvlc.so.5` (Linux; no symlinks or development package needed). Without it, local playback and radio are unavailable.
- **yt-dlp** — downloads from YouTube/SoundCloud/Bandcamp/Audiomack/Archive.org/Mixcloud. The app
  probes the version and can stage an update; on Windows it will not silently fall back to winget.
- **ffmpeg** — optional; improves transcode/demux coverage.
- **OS** — Windows 10/11 (x64 + ARM64), Linux (x64 + ARM64), macOS (arm64 + x64, unsigned).

## Windows

Run the installer:

- **`full`** — self-contained, bundles the .NET runtime. Largest, zero prerequisites.
- **`fx`** — framework-dependent, fetches the .NET 10 Desktop Runtime. Smaller.

ARM64 PCs (Snapdragon / Surface Pro X) use the `-arm64` files of the same two installers; they run
natively and follow their own update channels (`full-arm64`, `fx-arm64`). Every build comes from
`build-release.ps1` (`.\build-release.ps1 -Rid win-x64` or `-Rid win-arm64`). Each release also
lists `SHA256SUMS-<target>.txt` to verify a download. Bundled LibVLC is
pruned to an audio-only plugin set, so **local `.webm`/`.mka` files are not supported in release
builds** (use the dev `dotnet run` build, which keeps the full plugin set).

First run shows an onboarding wizard (data directory, API keys, theme). API keys are **optional** —
a missing key disables that provider (e.g. OpenWeather mood hints) without affecting the library.

## Linux

Each release ships two self-contained Linux builds per architecture (`x64` and `arm64`, e.g.
Raspberry Pi 5 or ARM laptops), from `build-release.ps1 -Rid linux-x64` / `-Rid linux-arm64`:

- **`NullWave-<version>-linux-<arch>.AppImage`**: make it executable (`chmod +x`) and run it.
  Updates itself through the Velopack `linux` (x64) or `linux-arm64` channel.
- **`NullWave-<version>-linux-<arch>-Portable.tar.gz`**: extract and run `NullWave`. No updater.

Both play audio through the system VLC (`libvlc`), so install VLC from your distribution first (Fedora: `sudo dnf install vlc-libs`;
Debian/Ubuntu: `sudo apt install vlc`). The ordinary package is enough: NullWave finds `libvlc.so.5` itself.
An AppImage needs FUSE 2 (Fedora: `fuse-libs`, Ubuntu 22.04+: `libfuse2`); without it run it with
`./NullWave-*.AppImage --appimage-extract-and-run`.

The default data directory is `~/.nullwave/`, containing keys, profile data, the library,
downloads, artwork, and logs:

```text
~/.nullwave/
├── keys.enc
├── profile.json
├── avatar.png
├── library.db
├── downloads/
├── art/
└── logs/
```

Set `NULLWAVE_HOME` to relocate the data directory. 

## macOS

The matrix publishes unsigned `nullwave-osx-arm64.tar.gz` and `nullwave-osx-x64.tar.gz`. A signed,
notarized `.dmg` is a separate certified build step (cannot be produced from a non-Mac host).
Keyboard shortcuts map Ctrl→Cmd.

## Data directory

All state (library DB, art cache, plugins, prefs, logs, wallpapers) lives under the platform data
directory, overridable with `NULLWAVE_HOME`. The support bundle (Settings → DevTools) redacts local
paths and secrets before export.

## Troubleshooting

Encrypted (EFS) or locked files show a lock badge and refuse playback up front (one toast, no
auto-next cascade). Radio streams self-heal on failure via their `radiobrowser:<uuid>` tag. See
[TROUBLESHOOTING.md](TROUBLESHOOTING.md) for the full matrix.
