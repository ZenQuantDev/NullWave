# Third-Party Notices

> **LGPL components are included.** NullWave uses libvlc, LibVLCSharp, and TagLibSharp under
> LGPL-2.1-family licenses. These libraries are dynamically linked and replaceable with
> compatible versions. Verbatim license texts and the Inter font notice are included in
> [LICENSES/](LICENSES/).

NullWave's own license terms apply only to NullWave source code. Third-party components remain
governed by their own licenses. Recipients may modify the LGPL libraries for their own use and
reverse engineer the combined work to debug those modifications, as described in LGPL 2.1 section 6.

## Bundled runtime components

Source links below are pinned to the package version's repository commit or release tag where
available. See [LICENSES/README.md](LICENSES/README.md) for the bundled verbatim license texts.

| Component | Version | License | License file | Distribution | Link mechanism | Exact-version source URL |
|---|---:|---|---|---|---|---|
| libvlc (`VideoLAN.LibVLC.Windows`) | 3.0.24 | LGPL-2.1-or-later | [LGPL-2.1.txt](LICENSES/LGPL-2.1.txt) | Bundled by default; system VLC can be selected | Native dynamic library | [VLC 3.0.24 source](https://get.videolan.org/vlc/3.0.24/vlc-3.0.24.tar.xz) |
| LibVLCSharp | 3.10.2 | LGPL-2.1-or-later | [LGPL-2.1.txt](LICENSES/LGPL-2.1.txt) | Bundled | Dynamic managed assembly | [Source commit 3082c09](https://code.videolan.org/videolan/LibVLCSharp/-/commit/3082c09ca955131c705fc4767fde03e9c4a14999) |
| TagLibSharp | 2.3.0 | LGPL-2.1-only | [LGPL-2.1.txt](LICENSES/LGPL-2.1.txt) | Bundled | Dynamic managed assembly | [TaglibSharp-2.3.0.0 source](https://github.com/mono/taglib-sharp/releases/tag/v2.3.0.0) |
| Avalonia | 12.1.4 | MIT | [MIT.txt](LICENSES/MIT.txt) | Bundled | Dynamic managed assemblies | [Source commit 2d79ba5](https://github.com/AvaloniaUI/Avalonia/tree/2d79ba55fae1b1e71c69f93a668080c9029e6a31) |
| Avalonia.Desktop | 12.1.4 | MIT | [MIT.txt](LICENSES/MIT.txt) | Bundled | Dynamic managed assembly | [Source commit 2d79ba5](https://github.com/AvaloniaUI/Avalonia/tree/2d79ba55fae1b1e71c69f93a668080c9029e6a31) |
| Avalonia.Themes.Fluent | 12.1.4 | MIT | [MIT.txt](LICENSES/MIT.txt) | Bundled | Dynamic managed assembly | [Source commit 2d79ba5](https://github.com/AvaloniaUI/Avalonia/tree/2d79ba55fae1b1e71c69f93a668080c9029e6a31) |
| Avalonia.Fonts.Inter | 12.1.4 | MIT | [MIT.txt](LICENSES/MIT.txt) | Bundled | Dynamic managed assembly | [Source commit 2d79ba5](https://github.com/AvaloniaUI/Avalonia/tree/2d79ba55fae1b1e71c69f93a668080c9029e6a31) |
| Inter font software included by Avalonia.Fonts.Inter | Package 12.1.4; font revision unverified | OFL-1.1 | [OFL-1.1.txt](LICENSES/OFL-1.1.txt) | Bundled | Embedded font resource | [Avalonia package source commit](https://github.com/AvaloniaUI/Avalonia/tree/2d79ba55fae1b1e71c69f93a668080c9029e6a31) |
| Material.Icons.Avalonia | 3.0.2 | MIT | [MIT.txt](LICENSES/MIT.txt) | Bundled | Dynamic managed assembly | [Source commit 1d6a5fe](https://github.com/AvaloniaUtils/Material.Icons.Avalonia/tree/1d6a5fe9b15d7489212f79e1d16d05e61b7166ad) |
| CommunityToolkit.Mvvm | 8.4.2 | MIT | [Component license](LICENSES/components/CommunityToolkit.Mvvm-8.4.2.txt) | Bundled | Dynamic managed assembly | [Source commit 35dfe7b](https://github.com/CommunityToolkit/dotnet/tree/35dfe7b12da0e64384bfaec7ebc0883196a89f9f) |
| QRCoder | 1.8.1 | MIT | [Component license](LICENSES/components/QRCoder-1.8.1.txt) | Bundled | Dynamic managed assembly | [Source commit d050cc7](https://github.com/Shane32/QRCoder/tree/d050cc7c0bc986f14cfedf24b947e0ec5c1a7736) |
| BouncyCastle.Cryptography | 2.7.0 | MIT | [Component license](LICENSES/components/BouncyCastle.Cryptography-2.7.0.txt) | Bundled | Dynamic managed assembly | [Source commit 4007498](https://github.com/bcgit/bc-csharp/tree/4007498b13582d90ee1eda5d9920c324428b98b3) |
| Serilog | 4.4.0 | Apache-2.0 | [Apache-2.0.txt](LICENSES/Apache-2.0.txt) | Bundled | Dynamic managed assembly | [Source commit 497f80f](https://github.com/serilog/serilog/tree/497f80fda4f9e8f98b9c13ba34b1f0530f8c4449) |
| Serilog.Sinks.Console | 6.1.1 | Apache-2.0 | [Apache-2.0.txt](LICENSES/Apache-2.0.txt) | Bundled | Dynamic managed assembly | [Source commit b3cb1f0](https://github.com/serilog/serilog-sinks-console/tree/b3cb1f042f5636161b831fa8816d70d865a5eec4) |
| Serilog.Sinks.File | 7.0.0 | Apache-2.0 | [Apache-2.0.txt](LICENSES/Apache-2.0.txt) | Bundled | Dynamic managed assembly | [Source commit 23c732a](https://github.com/serilog/serilog-sinks-file/tree/23c732a8658a0df2a5434fe69b0011800b14f0da) |
| sqlite-net-pcl | 1.11.285 | MIT | [Component license](LICENSES/components/sqlite-net-pcl-1.11.285.txt) | Bundled | Dynamic managed assembly | [Source commit 21e525c](https://github.com/praeclarum/sqlite-net/tree/21e525c7825f8947047c36b3b3a81f70d5710d33) |
| SQLitePCLRaw.bundle_green | 2.1.11 | Apache-2.0 | [Apache-2.0.txt](LICENSES/Apache-2.0.txt) | Bundled | Dynamic managed/native SQLite libraries | [SQLitePCL.raw 2.1.11 source](https://github.com/ericsink/SQLitePCL.raw/tree/v2.1.11) |
| System.Security.Cryptography.ProtectedData | 10.0.14 | MIT | [MIT.txt](LICENSES/MIT.txt) | Bundled | Dynamic managed assembly | [Source commit 0427b9a](https://github.com/dotnet/dotnet/tree/0427b9abbead3fa64c6655eb4290c537397131fa) |
| Velopack | 1.2.161 | MIT | [MIT.txt](LICENSES/MIT.txt) | Bundled | Dynamic managed assembly | [Source commit 92d6a1c](https://github.com/velopack/velopack/tree/92d6a1c91716729d449034df5c50307dcce39493) |
| ppy.SDL3-CS | 2026.1002.1 | MIT | [Component license](LICENSES/components/ppy.SDL3-CS-2026.1002.1.txt) | Bundled | Dynamic managed assembly | [Source commit 442a5a2](https://github.com/ppy/SDL3-CS/tree/442a5a2346600f574f654e95a12d6bf4305a4732) |
| SDL3 (native library in ppy.SDL3-CS) | 3.5.0 (file version) | Zlib | [Component license](LICENSES/components/SDL-3.5.0.txt) | Bundled | Native dynamic library | [Binding build sources at 442a5a2](https://github.com/ppy/SDL3-CS/tree/442a5a2346600f574f654e95a12d6bf4305a4732) |
| Avalonia.Angle.Windows.Natives | 2.1.27548.20260419 | BSD-3-Clause | [Component license](LICENSES/components/Avalonia.Angle.Windows.Natives-2.1.27548.20260419.txt) | Bundled | Native dynamic library | [Source commit 1c89805](https://github.com/AvaloniaUI/angle/tree/1c89805903c1482166356d3b950d474973180e61) |
| Avalonia.FreeDesktop | 12.1.4 | MIT | [MIT.txt](LICENSES/MIT.txt) | Bundled | Dynamic managed assembly | [Source commit 2d79ba5](https://github.com/AvaloniaUI/Avalonia/tree/2d79ba55fae1b1e71c69f93a668080c9029e6a31) |
| Avalonia.FreeDesktop.AtSpi | 12.1.4 | MIT | [MIT.txt](LICENSES/MIT.txt) | Bundled | Dynamic managed assembly | [Source commit 2d79ba5](https://github.com/AvaloniaUI/Avalonia/tree/2d79ba55fae1b1e71c69f93a668080c9029e6a31) |
| Avalonia.HarfBuzz | 12.1.4 | MIT | [MIT.txt](LICENSES/MIT.txt) | Bundled | Dynamic managed assembly | [Source commit 2d79ba5](https://github.com/AvaloniaUI/Avalonia/tree/2d79ba55fae1b1e71c69f93a668080c9029e6a31) |
| Avalonia.Native | 12.1.4 | MIT | [MIT.txt](LICENSES/MIT.txt) | Bundled | Dynamic managed assembly | [Source commit 2d79ba5](https://github.com/AvaloniaUI/Avalonia/tree/2d79ba55fae1b1e71c69f93a668080c9029e6a31) |
| Avalonia.Remote.Protocol | 12.1.4 | MIT | [MIT.txt](LICENSES/MIT.txt) | Bundled | Dynamic managed assembly | [Source commit 2d79ba5](https://github.com/AvaloniaUI/Avalonia/tree/2d79ba55fae1b1e71c69f93a668080c9029e6a31) |
| Avalonia.Skia | 12.1.4 | MIT | [MIT.txt](LICENSES/MIT.txt) | Bundled | Dynamic managed assembly | [Source commit 2d79ba5](https://github.com/AvaloniaUI/Avalonia/tree/2d79ba55fae1b1e71c69f93a668080c9029e6a31) |
| Avalonia.Win32 | 12.1.4 | MIT | [MIT.txt](LICENSES/MIT.txt) | Bundled | Dynamic managed assembly | [Source commit 2d79ba5](https://github.com/AvaloniaUI/Avalonia/tree/2d79ba55fae1b1e71c69f93a668080c9029e6a31) |
| Avalonia.X11 | 12.1.4 | MIT | [MIT.txt](LICENSES/MIT.txt) | Bundled | Dynamic managed assembly | [Source commit 2d79ba5](https://github.com/AvaloniaUI/Avalonia/tree/2d79ba55fae1b1e71c69f93a668080c9029e6a31) |
| HarfBuzzSharp | 8.3.1.3 | MIT | [Component license](LICENSES/components/HarfBuzzSharp-8.3.1.3.txt) | Bundled | Dynamic managed assembly | [Source commit 2888c73](https://github.com/mono/SkiaSharp/tree/2888c737ad016d584c74525e2d35db5097ea8576) |
| HarfBuzzSharp.NativeAssets.Win32 | 8.3.1.3 | MIT | [Component license](LICENSES/components/HarfBuzzSharp.NativeAssets.Win32-8.3.1.3.txt) | Bundled | Native dynamic library | [Source commit 2888c73](https://github.com/mono/SkiaSharp/tree/2888c737ad016d584c74525e2d35db5097ea8576) |
| Material.Icons | 3.0.2 | MIT | [MIT.txt](LICENSES/MIT.txt) | Bundled | Dynamic managed assembly | [Source commit 1d6a5fe](https://github.com/SKProCH/Material.Icons/tree/1d6a5fe9b15d7489212f79e1d16d05e61b7166ad) |
| MicroCom.Runtime | 0.11.6 | MIT | [MIT.txt](LICENSES/MIT.txt) | Bundled | Dynamic managed assembly | [Source commit 76785ef](https://github.com/kekekeks/MicroCom/tree/76785efcafd91b5902fd19dd11145f6dd655b7b4) |
| Microsoft.Win32.SystemEvents | 10.0.14 | MIT | [MIT.txt](LICENSES/MIT.txt) | Bundled | Dynamic managed assembly | [Source commit 0427b9a](https://github.com/dotnet/dotnet/tree/0427b9abbead3fa64bfaec7eb4290c537397131fa) |
| SkiaSharp | 3.119.4 | MIT | [Component license](LICENSES/components/SkiaSharp-3.119.4.txt) | Bundled | Dynamic managed assembly | [Source commit f568ac9](https://github.com/mono/SkiaSharp/tree/f568ac94dd768ef9a2f593537cfde2dd0d348ef5) |
| SkiaSharp.NativeAssets.Win32 | 3.119.4 | MIT | [Component license](LICENSES/components/SkiaSharp.NativeAssets.Win32-3.119.4.txt) | Bundled | Native dynamic library | [Source commit f568ac9](https://github.com/mono/SkiaSharp/tree/f568ac94dd768ef9a2f593537cfde2dd0d348ef5) |
| SQLitePCLRaw.core | 3.0.3 | Apache-2.0 | [Apache-2.0.txt](LICENSES/Apache-2.0.txt) | Bundled | Dynamic managed assembly | [Source commit f3f967a](https://github.com/ericsink/SQLitePCL.raw/tree/f3f967adafad853375597a6387cacb7573c5b343) |
| SQLitePCLRaw.lib.e_sqlite3 | 3.53.3 | Public domain (SQLite) | [Component license](LICENSES/components/SQLitePCLRaw.lib.e_sqlite3-3.53.3.txt) | Bundled | Native dynamic library | [Source commit e7d537a](https://github.com/sourcegear/sqlite-builds/tree/e7d537a1576bac9d7452411c4468640fa730de3e) |
| SQLitePCLRaw.provider.e_sqlite3 | 3.0.3 | Apache-2.0 | [Apache-2.0.txt](LICENSES/Apache-2.0.txt) | Bundled | Dynamic managed assembly | [Source commit f3f967a](https://github.com/ericsink/SQLitePCL.raw/tree/f3f967adafad853375597a6387cacb7573c5b343) |
| Tmds.DBus.Protocol | 0.94.1 | MIT | [MIT.txt](LICENSES/MIT.txt) | Bundled | Dynamic managed assembly | [Source commit b4a7fed](https://github.com/tmds/Tmds.DBus/tree/b4a7fed0b878f74cb54f7cca84d2889af4e596ba) |

## LGPL source availability (section 6(d))

The exact upstream source URLs for the LGPL components shipped are listed here:

- LibVLC 3.0.24: [source archive](https://get.videolan.org/vlc/3.0.24/vlc-3.0.24.tar.xz)
- LibVLCSharp 3.10.2: [source commit](https://code.videolan.org/videolan/LibVLCSharp/-/commit/3082c09ca955131c705fc4767fde03e9c4a14999)
- TagLibSharp 2.3.0: [upstream source](https://github.com/mono/taglib-sharp/releases/tag/v2.3.0.0)

This notices file, including the exact upstream source URLs, is copied into build and publish
output alongside the binaries. The corresponding source is offered from the same distribution
location as the binaries through these URLs.

### VLC plugin pruning

The installer ships an unmodified subset of the official VideoLAN 3.0.24 package. The release
script removes unused plugins and keeps selected files without modifying their contents.
Complete VLC source is available from the [upstream 3.0.24 source archive](https://get.videolan.org/vlc/3.0.24/vlc-3.0.24.tar.xz).

## User-installed tools

These tools are not distributed by NullWave and are invoked as separate processes:

- **yt-dlp** — user-installed; Unlicense; [upstream repository](https://github.com/yt-dlp/yt-dlp).
- **FFmpeg** — user-installed; licensing depends on the user's build and enabled codecs;
  [upstream repository](https://git.ffmpeg.org/ffmpeg.git).
- **Ollama** — user-installed; [upstream repository](https://github.com/ollama/ollama).

## Inter font

The Inter font notice identifies **Copyright 2020 The Inter Project Authors**
(https://github.com/rsms/inter). The font software is distributed under OFL-1.1; see
[LICENSES/OFL-1.1.txt](LICENSES/OFL-1.1.txt) and the [upstream Inter OFL file](https://raw.githubusercontent.com/google/fonts/main/ofl/inter/OFL.txt).
The Avalonia.Fonts.Inter 12.1.4 nuspec declares MIT for the package; verify the exact font
revision and the relationship between the package-level declaration and embedded font license.

## Material Design Icons

Icon path data derives from Material Design Icons by Pictogrammers, licensed under Apache-2.0.
The Material.Icons and Material.Icons.Avalonia wrapper code is MIT; see
[LICENSES/Apache-2.0.txt](LICENSES/Apache-2.0.txt).

## Other notices

- **YouTube Data API** (Google)
- **Last.fm API**
- **MusicBrainz / Cover Art Archive**
- **The Starry Night** (1889), Vincent van Gogh, public domain worldwide. Source:
  [Wikimedia Commons / Google Art Project](https://commons.wikimedia.org/wiki/File:Van_Gogh_-_Starry_Night_-_Google_Art_Project.jpg).
  Bundled as a downscaled 1600px JPEG (`Assets/Art/starry-night.jpg`); no modifications beyond rescaling.
- **The Great Wave off Kanagawa** (c. 1831), Katsushika Hokusai, public domain worldwide. Source:
  [Wikimedia Commons](https://commons.wikimedia.org/wiki/File:Tsunami_by_hokusai_19th_century.jpg).
  Bundled as a downscaled 1600px JPEG (`Assets/Art/great-wave.jpg`); no modifications beyond rescaling.
- **Impression, Sunrise** (1872), Claude Monet, public domain worldwide. Source:
  [Wikimedia Commons](https://commons.wikimedia.org/wiki/File:Monet_-_Impression,_Sunrise.jpg).
  Bundled as a downscaled 1600px JPEG (`Assets/Art/impression-sunrise.jpg`); no modifications beyond rescaling.
- **Starry Night Over the Rhône** (1888), Vincent van Gogh, public domain worldwide. Source:
  [Wikimedia Commons](https://commons.wikimedia.org/wiki/File:Starry_Night_Over_the_Rhone.jpg).
  Bundled as a downscaled 1600px JPEG (`Assets/Art/starry-rhone.jpg`); no modifications beyond rescaling.
- **The Fighting Temeraire** (1839), J. M. W. Turner, public domain worldwide. Source:
  [Wikimedia Commons](https://commons.wikimedia.org/wiki/File:The_Fighting_Temeraire,_JMW_Turner,_National_Gallery.jpg).
  Bundled as a downscaled 1600px JPEG (`Assets/Art/temeraire.jpg`); no modifications beyond rescaling.
- **Earthrise** (1968), William Anders / NASA (Apollo 8), public domain as a NASA work. Source:
  [Wikimedia Commons](https://commons.wikimedia.org/wiki/File:NASA-Apollo8-Dec24-Earthrise.jpg).
  Bundled as a downscaled 1600px JPEG (`Assets/Art/earthrise.jpg`); no modifications beyond rescaling.

## Verification pending

- [ ] Confirm the exact Inter font revision and OFL applicability to Avalonia.Fonts.Inter 12.1.4.
- [ ] Confirm the source offers remain accessible alongside each release's binaries.
