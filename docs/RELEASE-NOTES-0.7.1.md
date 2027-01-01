## NullWave v0.7.1 - "The Great Wave"

![NullWave 0.7.1 The Great Wave: safer library, cover editor, long mixes as albums](https://raw.githubusercontent.com/ZenQuantDev/NullWave/v0.7.1/docs/screenshots/release-0.7.1.webp)

Important bug fixes, faster work with many songs, and a few new tools for your library.

### 📥 Which file to download?
**Windows**
* **`NullWave-0.7.1-Setup.exe`** (recommended): installer with .NET 10 and the audio engine included.
* **`NullWave-0.7.1-Framework-Setup.exe`**: smaller installer; downloads the .NET 10 Desktop Runtime if it is missing.
* **`NullWave-0.7.1-Portable.zip`**: no installation, run it from any folder or USB drive.
* On an ARM64 PC, use the files with `arm64` in the name.

**Linux**
* **`NullWave-0.7.1-linux-x64.AppImage`** or the portable `.tar.gz` (use `arm64` on ARM).

*(⚠️ Note: the app is not signed yet, so Windows SmartScreen may warn you. Click **More info** → **Run anyway**. You can check the download against the `SHA256SUMS` files.)*

---

### Fixed

* **Spotify links work again.**
* **Your songs are safer**: rebuilding the library no longer puts songs at risk, a damaged library loses nothing more, and saves wait when the disk is full or the database is busy.
* **The window keeps reacting** while several songs download.
* **The queue plays every song once**, also after you moved, added or removed songs by hand.

### Faster

* Removing thousands of songs, and undoing it, no longer freezes the window.
* A song added from a YouTube link shows up in about 4 seconds instead of 7.

### New

* **Cover editor**: crop, turn and straighten covers, or remove their borders. The original picture is kept.
* **Long mixes become albums**: save each chapter of a long YouTube video as its own track.
* **Convert** songs to MP3, M4A, OGG, Opus or FLAC. Needs FFmpeg.
* **Cut non-music parts** of YouTube videos (off by default), and **your own order** in the sidebar.

### Security

* Pictures that claim a huge size are no longer opened, NullWave only runs its own or installed tools, and store plugins see less of your system.

---

**Full changelog**: [CHANGELOG.md](https://github.com/ZenQuantDev/NullWave/blob/v0.7.1/CHANGELOG.md) · [v0.7.0...v0.7.1](https://github.com/ZenQuantDev/NullWave/compare/v0.7.0...v0.7.1)
