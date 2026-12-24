## NullWave v0.7.0 - "Christmas Rose"

![NullWave 0.7.0 Christmas Rose: lyrics, equalizer, track editor and plugins](https://raw.githubusercontent.com/ZenQuantDev/NullWave/v0.7.0/docs/screenshots/release-0.7.0.webp)

Lyrics, a command palette, sound settings, a track editor and a plugin store, in a new winter look.

### 📥 Which file to download?
**Windows**
* **`NullWave-0.7.0-Setup.exe`** (recommended): installer with .NET 10 and the audio engine included.
* **`NullWave-0.7.0-Framework-Setup.exe`**: smaller installer; downloads the .NET 10 Desktop Runtime if it is missing.
* **`NullWave-0.7.0-Portable.zip`**: no installation, run it from any folder or USB drive.
* On an ARM64 PC, use the files with `arm64` in the name.

**Linux**
* **`NullWave-0.7.0-linux-x64.AppImage`** or the portable `.tar.gz` (use `arm64` on ARM).

*(⚠️ Note: the app is not signed yet, so Windows SmartScreen may warn you. Click **More info** → **Run anyway**. You can check the download against the `SHA256SUMS` files.)*

---

### Highlights

* **Command palette** (Ctrl+K): run commands, play a song, open a playlist, or search YouTube and SoundCloud. Listen first, then add or download.
* **Lyrics** that follow the song, from the song file or from LRCLIB (free, no key; switch it on in Settings → Integrations).
* **Sound**: equalizer with presets, ReplayGain, mono, choice of output device, and albums without gaps.
* **Track editor**: cut, split and join songs without losing quality. Your original file is never changed. Needs FFmpeg.
* **Plugin store**: signed plugins, checked before every install. Each one shows the websites it contacts before you install it.
* **Safer downloads**: a Stop button for playlists, unfinished downloads continue at the next start, and a list of failed songs with the reason.
* **Send to phone** and **Find duplicates by sound**.
* **A new look**: the Christmas Rose theme, winter wallpapers, three densities in every window, and sidebar sections you can move and hide.
* Newer local AI models, an optional tray icon, city search for the weather, and a long list of fixes. One of them: on Windows, songs no longer lose their last second.

### Good to know before you update

* Your library is upgraded at the first start, and a backup is made first. Older versions of NullWave show a warning when they open an upgraded library.
* ReplayGain is on for songs that carry ReplayGain tags, so some may play quieter or louder than before. Settings → Audio turns it off.

---

**Full changelog**: [CHANGELOG.md](https://github.com/ZenQuantDev/NullWave/blob/v0.7.0/CHANGELOG.md) · [v0.6.6...v0.7.0](https://github.com/ZenQuantDev/NullWave/compare/v0.6.6...v0.7.0)
