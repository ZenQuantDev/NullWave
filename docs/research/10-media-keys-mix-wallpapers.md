# Media keys, YouTube mixes, SDL licence texts, wallpaper sources (2026-12-07)

Research for v0.6.6. Not legal advice. Facts checked against the repo, the local NuGet cache, live yt-dlp runs and the linked pages on 2026-12-07.

## 1. Media keys and OS media controls

### What the code already has

- `ViewModels/Playback/PlayerViewModel.cs`: `PlayPauseCommand`, `NextTrackCommand`, `PreviousTrackCommand`, `StopCommand`, `CurrentTrack` (`Track.AlbumArtPath` is a local file path for the cover), `State` (`PlaybackState.Stopped/Playing/Paused`), `Position` (0..1 fraction, seek goes through `_playback.Seek(frac)`).
- `Services/Audio/PlaybackService.cs`: `Position`/`Duration` as `TimeSpan`, `Seek(float)`, events `StateChanged`, `PositionChanged`, `DurationDiscovered`.
- `Helpers/UI/Keymap.cs`: in-window shortcuts only (`Space`, `N`, `P`, ...). Nothing reaches the app when another window has focus. No WndProc hook, no D-Bus code exists yet.
- Build: single `net10.0` TFM; CI builds and tests on `windows-latest` **and `ubuntu-latest`**; Linux release packages are built on Ubuntu runners (`.github/workflows/ci.yml`, `release.yml`). Anything that only builds on Windows breaks CI.

### Windows: System Media Transport Controls (SMTC)

Once a desktop app owns an SMTC instance for its HWND, Windows routes the hardware media keys to it even when the app is not focused, and the volume/media flyout shows title, artist and cover. So SMTC replaces any media-key hook; no `RegisterHotKey` needed.

Options checked:

| Option | TFM change? | Builds on Linux CI? | Verdict |
|---|---|---|---|
| Switch to `net10.0-windows10.0.19041.0` (projected `Windows.Media.*` types from `Microsoft.Windows.SDK.NET.Ref`) | Yes: multi-target `net10.0;net10.0-windows10.0.19041.0`, pick TFM per RID in `build-release.ps1`, tests project too | Yes with `EnableWindowsTargeting=true` | Works, but doubles build matrix, every SMTC file needs `#if WINDOWS`, and adds `Microsoft.Windows.SDK.NET.dll` (about 25 MB untrimmed) to the Windows output. Too costly for ~10 API calls. |
| `Microsoft.Windows.CsWinRT` 2.3.1 (MIT) in embedded mode (`CsWinRTEmbedded=true`, `CsWinRTIncludes=Windows.Media;Windows.Storage.Streams;Windows.Foundation`) | No, embedded mode supports `net5.0+`/`netstandard2.0` ([docs/embedded.md](https://github.com/microsoft/CsWinRT/blob/master/docs/embedded.md)) | **No**: projection is generated at build time by `cswinrt.exe` (Windows-only) from Windows SDK metadata. Would need the generated sources checked in. | Workable only with checked-in generated code (thousands of lines). Not worth it. |
| NuGet wrappers: `LibSMTC` 1.1.0, `Dubya.WindowsMediaController` 2.5.6, `Playhead` 1.0.4 ([NuGet search](https://www.nuget.org/packages?q=SystemMediaTransportControls)) | `LibSMTC` targets `net8.0-windows10.0.19041` / net472 ([nuget](https://www.nuget.org/packages/LibSMTC)); Dubya and Playhead are *consumers* of other apps' sessions (`GlobalSystemMediaTransportControlsSessionManager`), not publishers | n/a | None fits: all need a Windows TFM, low downloads, single maintainers. |
| **Raw COM via `[GeneratedComInterface]` + `RoGetActivationFactory`** | No | Yes (plain C#, no Windows build tooling) | **Recommended.** Zero dependencies, trimming/AOT-safe, ~250-350 lines in one file. |
| `RegisterHotKey(VK_MEDIA_PLAY_PAUSE, ...)` / `WM_APPCOMMAND` | No | Yes | Fallback only: no flyout, no cover, and `RegisterHotKey` steals the keys from other players. `WM_APPCOMMAND` only arrives while focused. |

Interop path (documented: [ISystemMediaTransportControlsInterop::GetForWindow](https://learn.microsoft.com/en-us/windows/win32/api/systemmediatransportcontrolsinterop/nf-systemmediatransportcontrolsinterop-isystemmediatransportcontrolsinterop-getforwindow), [desktop SMTC](https://learn.microsoft.com/en-us/previous-versions/windows/desktop/mediatransport/isystemmediatransportcontrols); reference C# ports: [AdamBraden/WindowsInteropWrappers](https://github.com/AdamBraden/WindowsInteropWrappers/blob/master/CoreWindowInterop/SystemMediaTransportControlsInterop.cs), [datasone/MPVMediaControl](https://github.com/datasone/MPVMediaControl/blob/master/MPVMediaControl/SystemMeidaTransportControlsInterop.cs)):

1. HWND: `TopLevel.GetTopLevel(mainWindow)!.TryGetPlatformHandle()!.Handle`.
2. `WindowsCreateString("Windows.Media.SystemMediaTransportControls")` -> `RoGetActivationFactory(hstr, IID_ISystemMediaTransportControlsInterop {DDB0472D-C911-4A1F-86D9-DC3D71A95F5A})` (combase.dll).
3. `interop.GetForWindow(hwnd, IID_ISystemMediaTransportControls {99FA3FF4-1742-42A6-902E-087D41F965EC})`.
4. On `ISystemMediaTransportControls` (IInspectable vtable): `put_IsEnabled`, `put_IsPlayEnabled`, `put_IsPauseEnabled`, `put_IsNextEnabled`, `put_IsPreviousEnabled`, `put_PlaybackStatus`, `get_DisplayUpdater`, `add_ButtonPressed`, `UpdateTimelineProperties`, plus `ISystemMediaTransportControls2.add_PlaybackPositionChangeRequested` for seek from the flyout.
5. `DisplayUpdater`: `put_Type(Music)`, `get_MusicProperties` -> `put_Title`/`put_Artist`/`put_AlbumTitle`, `put_Thumbnail(RandomAccessStreamReference.CreateFromStream(stream))` where `stream` comes from the synchronous Win32 `CreateRandomAccessStreamOnFile(AlbumArtPath, FileAccessMode.Read, IID_IRandomAccessStream, out ptr)` (shcore.dll), then `Update()`. This avoids `StorageFile` async plumbing.
6. Event handlers are small managed COM objects implementing the parameterised `TypedEventHandler<...>` IIDs (compute with the WinRT pinterface algorithm or copy from the SDK's `windows.media.h`; verify, do not guess).

Wiring: one `Services/System/MediaControlsService.cs` (`OperatingSystem.IsWindows()` -> SMTC, `IsLinux()` -> MPRIS), subscribed to `PlayerViewModel` `PropertyChanged` (`CurrentTrack`, `State`) and calling the existing commands on button presses (marshal to `Dispatcher.UIThread`). Keymap stays as is.

### Linux: MPRIS2 over D-Bus

- `Avalonia.Desktop` 12.1.4 -> `Avalonia.FreeDesktop` 12.1.4 already depends on **`Tmds.DBus.Protocol` 0.94.1 (MIT)**; it is in the local cache (`%USERPROFILE%\.nuget\packages\tmds.dbus.protocol\0.94.1`) and already ships in every build. Latest on NuGet is 0.95.2. Adding `<PackageVersion Include="Tmds.DBus.Protocol" Version="0.94.1" />` + a `PackageReference` costs zero extra bytes. It is NativeAOT/trim compatible ([protocol docs](https://github.com/tmds/Tmds.DBus/blob/main/docs/protocol.md)). Do not use the older reflection-based `Tmds.DBus` package.
- Server side: implement `IPathMethodHandler` for path `/org/mpris/MediaPlayer2`, `connection.AddMethodHandler(...)`, reply via `context.CreateReplyWriter(sig)` / `context.Reply(...)`, then `RequestName("org.mpris.MediaPlayer2.nullwave")` on `Connection.Session`.
- Minimal surface ([MPRIS spec](https://specifications.freedesktop.org/mpris/latest/)):
  - `org.mpris.MediaPlayer2`: `Raise`, `Quit`; props `CanQuit`, `CanRaise`, `HasTrackList=false`, `Identity="NullWave"`, `DesktopEntry`, `SupportedUriSchemes=[]`, `SupportedMimeTypes=[]`.
  - `org.mpris.MediaPlayer2.Player`: `Play`, `Pause`, `PlayPause`, `Stop`, `Next`, `Previous`, `Seek(x offsetUs)`, `SetPosition(o trackId, x posUs)`, `OpenUri(s)` (no-op); props `PlaybackStatus`, `Metadata` (`mpris:trackid` as object path e.g. `/org/nullwave/track/<guid-no-dashes>`, `mpris:length` µs, `mpris:artUrl` = `file://` + `AlbumArtPath`, `xesam:title`, `xesam:artist` (array), `xesam:album`), `Position` (µs, polled, never in `PropertiesChanged`), `Rate=1`, `MinimumRate`, `MaximumRate`, `Volume`, `CanGoNext`, `CanGoPrevious`, `CanPlay`, `CanPause`, `CanSeek`, `CanControl=true`; signal `Seeked(x)`.
  - `org.freedesktop.DBus.Properties`: `Get`, `GetAll`, `Set` (Volume only) and the `PropertiesChanged` signal on track/state change.
  - `org.freedesktop.DBus.Introspectable`: return the XML (`context.ReplyIntrospectXml`).
- If no session bus (headless, some AppImage sandboxes): log once and skip.

**Recommendation:** Windows: raw-COM SMTC via `[GeneratedComInterface]` + `RoGetActivationFactory` + `ISystemMediaTransportControlsInterop.GetForWindow` (no package, stays `net10.0`, builds on Linux CI); fallback none needed. Linux: MPRIS2 with `Tmds.DBus.Protocol` 0.94.1 (MIT, already shipped via Avalonia.FreeDesktop). Both behind one `MediaControlsService` that observes `PlayerViewModel`.

## 2. YouTube mix (`list=RD...`) import

Code: `Services/Download/DownloadService.cs` `DownloadPlaylistCoreAsync` adds `--playlist-end 50` and a toast when `YouTubeListLink.IsMix(url)`.

How yt-dlp handles mixes (source: `_extract_inline_playlist` in [yt_dlp/extractor/youtube/_tab.py](https://github.com/yt-dlp/yt-dlp/blob/master/yt_dlp/extractor/youtube/_tab.py)): it pages the `next` endpoint, yielding only videos after the last seen id, and **stops when a page returns no videos or no new videos**. So a mix is finite from yt-dlp's view; there is no page cap. It is a lazy generator, so `--playlist-end N` stops paging early.

Live runs, yt-dlp 2026.12.06, `--flat-playlist`, metadata only:

| URL | Entries | Time |
|---|---|---|
| `watch?v=A7AiISHcA8A&list=RDEMCjA7Hc1Wj8mWb37dxTLPrQ` (artist mix "Mix - Baby Jane") | 115 (`playlist_count` 115, all unique) | 7.7 s |
| `watch?v=A7AiISHcA8A&list=RDA7AiISHcA8A` (video mix) | 535 on one run, 544 on the next (all unique) | ~27 s |
| `watch?v=dQw4w9WgXcQ&list=RDdQw4w9WgXcQ&start_radio=1` | 502 | ~27 s |
| video mix with `--playlist-end 50` / `200` | 50 / 200 | 5.0 s / 11.3 s |

Findings: artist (`RDEM`) mixes end near ~100-120; video (`RD<id>`) mixes run to ~500+, and the count changes between runs (YouTube generates it). More than 50 can be fetched; the only cost is time (~1 s per ~20 entries) and the download queue size. `RDMM` (My Mix) needs cookies.

Picker design: when `IsMix`, show a small choice before import: **25 / 50 (default) / 100 / 200 / All**. Pass `--playlist-end N`; for "All" omit it and keep the existing 5-minute metadata timeout. Toast text becomes "YouTube Mix: importing first N tracks" (or "all tracks, can be 500+"). Remember the last choice in preferences only if asked; otherwise always default to 50.

**Recommendation:** keep 50 as default, add a 25/50/100/200/All picker that maps to `--playlist-end` (All = no flag, warn "can be 500+ tracks").

## 3. SDL licence files

The other files in `LICENSES/components/` have **no header line**: they are the upstream text verbatim (CRLF in the working tree, LF in the index). The two files now follow that.

- `LICENSES/components/SDL-3.5.0.txt`: there is no `release-3.5.0` tag (latest release tag is `release-3.4.22`). ppy/SDL3-CS tag `2026.1002.1` pins submodule `External/SDL` at commit `ea7a2dabfd1ab6b0a5720568ffd207f5825e47f1`, whose `SDL_version.h` says 3.5.0. Replaced with [LICENSE.txt at that commit](https://github.com/libsdl-org/SDL/blob/ea7a2dabfd1ab6b0a5720568ffd207f5825e47f1/LICENSE.txt). Changes: wording was already identical; upstream whitespace restored (the two blank lines after the copyright line and after "subject to the following restrictions:" contain two spaces, "not required." has a trailing space, and a final empty line was added).
- `LICENSES/components/ppy.SDL3-CS-2026.1002.1.txt`: replaced with [LICENCE at tag 2026.1002.1](https://github.com/ppy/SDL3-CS/blob/2026.1002.1/LICENCE) (British spelling filename). Changes: removed the invented "MIT License" title line; copyright line is now `Copyright (c) 2024 ppy Pty Ltd <contact@ppy.sh>.`; the body is re-wrapped to upstream's 80-column lines. Wording of the grant and disclaimer is unchanged.

`THIRD-PARTY-NOTICES.md` rows still point to these paths; no change needed there.

**Recommendation:** keep the files as now replaced; note in `THIRD-PARTY-NOTICES.md` (optional) that SDL is a pre-release 3.5.0 build from commit `ea7a2da`, not a tagged release.

## 4. Wallpaper sources

Sources whose images can be bundled or served from an MIT app's catalog:

| Source | Licence | Policy |
|---|---|---|
| NASA (images.nasa.gov) | US government work, not copyrighted; no NASA logos/insignia, no implied endorsement, care with identifiable people | [NASA images and media guidelines](https://www.nasa.gov/nasa-brand-center/images-and-media/) |
| The Met Open Access | CC0 for objects marked Public Domain (`isPublicDomain` in the API) | [Met image resources](https://www.metmuseum.org/policies/image-resources) |
| National Gallery of Art (US) | CC0 for open-access images | [NGA open access](https://www.nga.gov/open-access-images.html) |
| Art Institute of Chicago | CC0 for public-domain works (`is_public_domain`) | [AIC open access](https://www.artic.edu/open-access/open-access-images) (API is behind Cloudflare, not verified by script) |
| Smithsonian Open Access | CC0 for items marked CC0 | [si.edu/openaccess](https://www.si.edu/openaccess) |
| US National Park Service | NPS-made photos are public domain (check each credit line; some are from contractors) | [NPS disclaimer](https://www.nps.gov/aboutus/disclaimer.htm) |
| Wikimedia Commons (PD / CC0 files only) | Per file; licence is the uploader's claim, re-check the file page | [Reusing content](https://commons.wikimedia.org/wiki/Commons:Reusing_content_outside_Wikimedia) |

Unsplash and Pexels: **not suitable** for a redistributed catalog.

- [Unsplash License](https://unsplash.com/license): grants a licence "to download, copy, modify, distribute, perform, and use images from Unsplash for free", but forbids "Compiling images from Unsplash to replicate a similar or competing service." A downloadable wallpaper catalog is arguably exactly that. (Old "(Unsplash)" files on Commons marked CC0 date from Unsplash's pre-2017 CC0 era; avoid them anyway to stay clear.)
- [Pexels License](https://www.pexels.com/license/): "Don't redistribute or sell the photos and videos on other stock photo or wallpaper platforms." This names wallpaper platforms directly.

Candidates (two per theme; licences read from the source API or file page on 2026-12-07, nothing downloaded):

| Theme | Image | Licence | Source page |
|---|---|---|---|
| forest | Spruce forest at Holma (4864x3648) | CC0 | https://commons.wikimedia.org/wiki/File:Spruce_forest_at_Holma.jpg |
| forest | Forest north Euboea Greece (5596x3437) | CC0 | https://commons.wikimedia.org/wiki/File:Forest_north_Euboea_Greece.jpg |
| city | Brooklyn Bridge night lighted 1982 (4700x3676) | Public domain | https://commons.wikimedia.org/wiki/File:Brooklyn_Bridge_night_lighted_1982.jpg |
| city | International Commerce Centre on Victoria Harbour, Hong Kong (3500x2045) | CC0 | https://commons.wikimedia.org/wiki/File:International_Commerce_Centre_on_Victoria_Harbour.jpg |
| sea | Pacifica Pier Waves (6000x4000) | CC0 | https://commons.wikimedia.org/wiki/File:Pacifica_Pier_Waves_(33440674255).jpg |
| sea | Northern coast Crete rocks waves detail (4592x2759) | CC0 | https://commons.wikimedia.org/wiki/File:Northern_coast_Crete_rocks_waves_detail.jpg |
| mountains | Nez Perce Peak and Grand Teton (4032x2060) | Public domain | https://commons.wikimedia.org/wiki/File:Nez_Perce_Peak_and_Grand_Teton.jpg |
| mountains | Marmolada, Italy (3904x2604) | CC0 | https://commons.wikimedia.org/wiki/File:Marmolada,_Italy.jpg |
| art | Hokusai, The Great Wave off Kanagawa (Met 45434) | CC0 (`isPublicDomain: true`) | https://www.metmuseum.org/art/collection/search/45434 |
| art | Van Gogh, Wheat Field with Cypresses (Met 436535) | CC0 (`isPublicDomain: true`) | https://www.metmuseum.org/art/collection/search/436535 |
| space | Earthrise, Apollo 8 (AS08-14-2383) | NASA, public domain | https://images.nasa.gov/details/as08-14-2383 |
| space | The Blue Marble, Apollo 17 (AS17-148-22727) | NASA, public domain | https://images.nasa.gov/details/as17-148-22727 |

Store the source URL and licence per image in the wallpaper manifest (`Services/System/WallpaperManifest.cs`) so credits can be shown even where not required.

**Recommendation:** build the catalog only from NASA, Met/NGA/AIC/Smithsonian open access, NPS and PD/CC0 Commons files; exclude Unsplash and Pexels (both licences forbid this use); start with the 12 candidates above after a final per-file licence check.
