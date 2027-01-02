# Research

Background studies behind features, and facts that stay useful. "(unverified)" means nobody checked it against a primary source or by running code.
Decisions are in [PROJECT.md](PROJECT.md). The studies of December 2026 for what is built since (keyboard, gamepad, pairing, streaks, wallpaper scenes, plugin store, website, proxy, licence, media keys) are in git: `git show d6c77f2:docs/RESEARCH.md`. The section numbers from 12 on stay the same.

- [Facts from finished studies](#facts-from-finished-studies)
- [Improving existing features](#improving-existing-features-19-dec-2026)
- [Wallpaper sources](#wallpaper-sources)
- [12. Ideas from other open-source players](#12-ideas-from-other-open-source-players-12-dec-2026)
- [13. Plugin sandboxing: analysis and plan](#13-plugin-sandboxing-analysis-and-plan-12-dec-2026)
- [14. Online search and import](#14-online-search-and-import-17-dec-2026)
- [15. Song recognition](#15-song-recognition-17-dec-2026)
- [16. Music for the game you are playing](#16-music-for-the-game-you-are-playing-17-dec-2026)
- [17. Voice search and accessibility](#17-voice-search-and-accessibility-17-dec-2026)
- [18. Several audio outputs at once](#18-several-audio-outputs-at-once-17-dec-2026)
- [19. Docker and Jellyfin](#19-docker-and-jellyfin-01-jan-2027)
- [20. FluentFlyout and taskbar players](#20-fluentflyout-and-taskbar-players-02-jan-2027)
- [21. The player in the panel, on Linux](#21-the-player-in-the-panel-on-linux-02-jan-2027)

---

## Facts from finished studies

### Listening streaks (`ListeningStreaks`)

- A day starts at 04:00 local time, so late-night listening counts for the day before. It counts with 10 minutes of real playback: wall-clock time while the song plays, not the position; paused and muted time does not count.
- The day of a play is written once and never worked out again, so travel does not rewrite history. Shields and freezes are replayed from the history and need no saved state.
- One free freeze per week (Monday to Sunday) and one earned shield, every 30 days in a row. No paid freezes, no "revive" offers, no rewards: only a visible count.
- Milestones: 7, 30, 100, 365 days; 10, 50, 100, 500 hours.
- Still a guess: the 10 minutes and the shield rule. Real listening times should tune them. Radio advertising cannot be detected and counts.

### Network and downloads

- The proxy covers all app HTTP and yt-dlp. **Gaps:** LibVLC playback (radio, songs from a link) does not use it; the bypass list does not reach yt-dlp (no such option); System mode uses only the first proxy of a PAC list and passes no system proxy password to yt-dlp.
- Speed is decided by yt-dlp, not by `HttpClient`. aria2c splits a file into 16 connections; for songs of a few MB that is often slower than one, and it may bring 429 or 403 answers. Never measured: one aria2c run against one yt-dlp run on the same 10 public tracks.
- Resume after a crash is yt-dlp's own (`.part` files).

### YouTube mixes (measured 07-Dec-2026, yt-dlp 2026.12.06)

A mix ends by itself: artist mixes (`RDEM`) after about 100 to 120 songs, video mixes (`RD<id>`) after about 500, and the count changes between runs. Listing takes about 1 second per 20 entries. `RDMM` (My Mix) needs cookies.

### Licence

- NullWave is plain MIT (decided 07-Dec-2026). The request for fair use and the note on name and logo are in `DISCLAIMER.md`.
- libvlc, LibVLCSharp and TagLibSharp are LGPL-2.1: fine as long as they stay separate, replaceable libraries. Never merge their code or link them statically.
- yt-dlp, FFmpeg and aria2c are separate programs. If one is ever bundled, add its licence text and, for GPL builds, a source offer.
- Code from Nuclear and Muffon (AGPL-3.0) or Moosync, Mousai and SongRec (GPL-3.0) may not be copied. Ideas may.
- SDL is a pre-release 3.5.0 from commit `ea7a2dabfd1ab6b0a5720568ffd207f5825e47f1` (pinned by ppy/SDL3-CS `2026.1002.1`), not a tagged release. Files in `LICENSES/components/` are the upstream text, unchanged.

### Media controls

Windows uses SMTC through raw COM (`GetForWindow`) instead of a package, because every package needs a Windows-only build target and the Linux CI builds the same project. Linux uses MPRIS through `Tmds.DBus.Protocol`, which Avalonia already ships.

---

## Improving existing features (19-Dec-2026)

Figures come from web pages, partly secondary ones: check the official page before building.

- **Online search.** Section 14 covers YouTube and SoundCloud. Jamendo gives Creative Commons music, free non-commercial client id, about 35,000 requests a month (not keyless). Keep it as an optional legal source. TheAudioDB is conflicting (keyless core vs shared test key at 30/min): verify first.
- **Metadata.** MusicBrainz: one request per second per IP, descriptive User-Agent (already done). AcoustID (Chromaprint fingerprints, free for non-commercial use) is the way to name files with bad tags and also the base for song recognition (F). Needs a free app key: check its docs.
- **Lyrics (LRCLIB).** `/api/get` wants track, artist, album and duration (about plus/minus 2 s), prefers synced lyrics. LRCLIB recently added rate limits and does not like parallel requests: use one request at a time, 500 ms gap, back off on 429. Cache results on disk.
- **Loudness.** ReplayGain 2.0 = EBU R128 measure at -18 LUFS, written as tags (rsgain/loudgain style), audio untouched. ffmpeg `loudnorm` re-encodes and can compress, so it is the wrong tool for "level loud tracks". MP3 needs ID3v2 tags. Keep track gain and album gain separate.
- **Exclusive output and gapless.** Exclusive output (WASAPI) skips the system mixer, so an app's own EQ, preamp, crossfade and loudness only work if NullWave applies them itself before the stream; many players tell users to switch them off for "bit-perfect". Keep shared mode as the default and treat exclusive as an opt-in. A small negative preamp (about -3 dB) avoids clipping when bands are boosted. Gapless breaks when the format changes between tracks (the output must be reopened): resample to one fixed format. Sources are forum posts.
- **Downloads (yt-dlp).** YouTube bot checks are the main failure. The yt-dlp wiki recommends a maintained PO-token provider plugin (bgutil-ytdlp-pot-provider, with yt-dlp-getpot-wpc as fallback) and says a token does not guarantee a pass. Cookies and tokens together may conflict (one report, untested). Clients web_embedded and android_vr need no token, but this changes often. For NullWave: keep auto-updating yt-dlp (done), show a plain message on the bot check with a "use cookies.txt" hint, and check `yt-dlp -F`: if only 360p shows, a token is missing. Do not bundle a token provider before testing it on a clean PC.
- **Free hosting.** Cloudflare Pages: unmetered static bandwidth, about 500 builds a month, terms forbid big media files. Vercel Hobby: non-commercial only, about 100 GB a month, pauses when over. GitHub Pages: about 100 GB a month soft, 1 GB site. Cloudflare Workers free: 100k requests a day; R2: 10 GB storage, no egress fee. For NullWave (open source, tiny static site and signed plugin index) GitHub Pages is enough; Cloudflare Pages/R2 only if the index or downloads outgrow it.
- **Subsonic server.** Subsonic API 1.16.1 plus the OpenSubsonic extensions is what Navidrome and most clients (Feishin, Supersonic, Sublime Music and others) speak; follow it and the clients come for free. Navidrome uses string ids, some clients expect numbers: test with two clients. Keep NullWave's server opt-in and LAN-only as planned. Pairing stays separate.

Sources: [yt-dlp PO token guide](https://github.com/yt-dlp/yt-dlp/wiki/PO-Token-Guide), [Navidrome Subsonic compatibility](https://www.navidrome.org/docs/developers/subsonic-api), [OpenSubsonic changes](https://opensubsonic.netlify.app/docs/opensubsonic-changes), [WASAPI exclusive mode (Microsoft)](https://learn.microsoft.com/en-ie/Windows/Win32/coreaudio/exclusive-mode-streams), [Cloudflare Workers pricing](https://developers.cloudflare.com/workers/platform/pricing/), [Cloudflare plans](https://www.cloudflare.com/plans.md), [Vercel Hobby plan](https://vercel.com/docs/plans/hobby), [Vercel fair use](https://vercel.com/docs/limits/fair-use-guidelines), [free hosting compared](https://dev.to/build996/vercel-vs-netlify-vs-cloudflare-pages-free-frontend-hosting-compared-3h9g), [MusicBrainz limits](https://apis.io/rate-limits/musicbrainz/musicbrainz-rate-limits/), [Jamendo API](https://freeapihub.com/apis/jamendo-api), [LRCLIB client notes](https://lrclibapi.readthedocs.io/en/stable/lrclib.html), [ReplayGain](https://wiki.hydrogenaud.io/index.php/ReplayGain), [rsgain](https://sources.debian.org/src/rsgain/3.6-2/README.md).

---

## Wallpaper sources

Sources whose images can be bundled or served from an MIT app's catalog:

| Source | Licence | Policy |
|---|---|---|
| NASA (images.nasa.gov) | US government work, not copyrighted; no NASA logos/insignia, no implied endorsement, care with identifiable people | [NASA images and media guidelines](https://www.nasa.gov/nasa-brand-center/images-and-media/) |
| The Met Open Access | CC0 for objects marked Public Domain (`isPublicDomain` in the API) | [Met image resources](https://www.metmuseum.org/policies/image-resources) |
| Cleveland Museum of Art Open Access | CC0 | About 30,000 images, with an API. Verified from [Creative Commons' 2019 post](https://creativecommons.org/2019/01/23/cleveland-museum/). |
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

**The 40 shown to the owner on 26-Dec-2026** (licence read from the museum's or NASA's catalogue; open every source page once more before publishing). The Art Institute of Chicago refuses scripts, so nothing is from there. **The owner keeps all of them except number 15** (26-Dec-2026), so 39 pictures; the numbers stay as they were shown.

| # | Picture | Licence | Source page |
|---|---|---|---|
| 1 | Twilight in the Wilderness, Frederic Edwin Church (3400x2123) | Cleveland Museum of Art, CC0 | https://clevelandart.org/art/1965.233 |
| 2 | Mount Vesuvius at Midnight, Albert Bierstadt (3400x2394) | Cleveland Museum of Art, CC0 | https://clevelandart.org/art/1949.541 |
| 3 | Evening Mood-Lidingö, Eugène Jansson (3400x1803) | Cleveland Museum of Art, CC0 | https://clevelandart.org/art/2005.4 |
| 4 | Mount Starr King, Yosemite, Albert Bierstadt (3400x2303) | Cleveland Museum of Art, CC0 | https://clevelandart.org/art/1922.684 |
| 5 | Fir Trees and Storm Clouds, Albert Bierstadt (3400x2490) | Cleveland Museum of Art, CC0 | https://clevelandart.org/art/1982.37 |
| 6 | An Eruption of Vesuvius, Johan Christian Dahl (3907x2629) | The Met, CC0 | https://www.metmuseum.org/art/collection/search/438159 |
| 7 | Landscape with a Windmill, Jacob van Ruisdael (3400x2451) | Cleveland Museum of Art, CC0 | https://clevelandart.org/art/1967.19 |
| 8 | Feige Waterfall (Feigefossen), Lysterfjord, Norway, Johan Christian Clausen Dahl (3400x2464) | Cleveland Museum of Art, CC0 | https://clevelandart.org/art/2019.76 |
| 9 | Early Morning After a Storm at Sea, Winslow Homer (3400x2050) | Cleveland Museum of Art, CC0 | https://clevelandart.org/art/1924.195 |
| 10 | Northeaster, Winslow Homer (3811x2613) | The Met, CC0 | https://www.metmuseum.org/art/collection/search/11130 |
| 11 | Labrador Coast, William Bradford (3400x2021) | Cleveland Museum of Art, CC0 | https://clevelandart.org/art/1965.234 |
| 12 | The Burning of the Houses of Lords and Commons, 16 October 1834, Joseph Mallord William Turner (3400x2525) | Cleveland Museum of Art, CC0 | https://clevelandart.org/art/1942.647 |
| 13 | View of Schroon Mountain, Essex County, New York, After a Storm, Thomas Cole (3400x2086) | Cleveland Museum of Art, CC0 | https://clevelandart.org/art/1917.1335 |
| 14 | The Oxbow (View from Mount Holyoke), Thomas Cole (4000x2733) | The Met, CC0 | https://www.metmuseum.org/art/collection/search/10497 |
| 15 (not used) | Sunset on the River Oise, Charles François Daubigny (3400x1914) | Cleveland Museum of Art, CC0 | https://clevelandart.org/art/1964.289 |
| 16 | View of Florence, Thomas Cole (3400x2093) | Cleveland Museum of Art, CC0 | https://clevelandart.org/art/1961.39 |
| 17 | Sunny Autumn Day, George Inness (3400x2576) | Cleveland Museum of Art, CC0 | https://clevelandart.org/art/1956.578 |
| 18 | Vale of Kashmir, Robert S. Duncanson (3400x1857) | Cleveland Museum of Art, CC0 | https://clevelandart.org/art/2014.12 |
| 19 | Heart of the Andes, Frederic Edwin Church (3811x2099) | The Met, CC0 | https://www.metmuseum.org/art/collection/search/10481 |
| 20 | The Rocky Mountains, Lander's Peak, Albert Bierstadt (3811x2284) | The Met, CC0 | https://www.metmuseum.org/art/collection/search/10154 |
| 21 | Approaching Storm from the Alban Hills, George Inness (3400x2247) | Cleveland Museum of Art, CC0 | https://clevelandart.org/art/1927.396 |
| 22 | Panoramic View of the Alps, Les Dents du Midi, Gustave Courbet (3400x2428) | Cleveland Museum of Art, CC0 | https://clevelandart.org/art/1964.420 |
| 23 | The Cliff at Étretat, Gustave Courbet (3400x2829) | Cleveland Museum of Art, CC0 | https://clevelandart.org/art/1929.465 |
| 24 | Storm Clouds, John Henry Twachtman (3400x2050) | Cleveland Museum of Art, CC0 | https://clevelandart.org/art/1935.217 |
| 25 | Low Tide at Pourville, near Dieppe, 1882, Claude Monet (3400x2508) | Cleveland Museum of Art, CC0 | https://clevelandart.org/art/1947.196 |
| 26 | Water Lilies (Agapanthus), Claude Monet (3400x1581) | Cleveland Museum of Art, CC0 | https://clevelandart.org/art/1960.81 |
| 27 | Harbor of Boston, with the City in the Distance, Fitz Henry Lane (3400x2097) | Cleveland Museum of Art, CC0 | https://clevelandart.org/art/2004.35 |
| 28 | A Mountain Stream, Julie H. Beers (3400x2010) | Cleveland Museum of Art, CC0 | https://clevelandart.org/art/2025.199 |
| 29 | Attributes of Music, François Bonvin (3400x1835) | Cleveland Museum of Art, CC0 | https://clevelandart.org/art/1980.233 |
| 30 | Moonlight, airglow and the Milky Way (8256x5504) | NASA, Public domain | https://images.nasa.gov/details/iss073e0982823 |
| 31 | Reddish airglow beneath the Milky Way (8256x5504) | NASA, Public domain | https://images.nasa.gov/details/iss073e0982696 |
| 32 | Yellow-green airglow under the stars (8256x5504) | NASA, Public domain | https://images.nasa.gov/details/iss074e0043595 |
| 33 | Earth's limb with an aurora (5568x3712) | NASA, Public domain | https://images.nasa.gov/details/iss058e005282 |
| 34 | Noctilucent clouds (4928x3280) | NASA, Public domain | https://images.nasa.gov/details/iss048e028394 |
| 35 | Noctilucent clouds after sunset (8256x5504) | NASA, Public domain | https://images.nasa.gov/details/iss074e0784417 |
| 36 | City lights, star trails and an aurora (8256x5504) | NASA, Public domain | https://images.nasa.gov/details/iss072e147691 |
| 37 | Peeking at the Earth (Artemis II) (5568x3712) | NASA, Public domain | https://images.nasa.gov/details/art002e009286 |
| 38 | Andromeda galaxy in infrared (4038x1743) | NASA, Public domain | https://images.nasa.gov/details/PIA26276 |
| 39 | Tarantula nebula (Spitzer) (8832x4968) | NASA, Public domain | https://images.nasa.gov/details/PIA23646 |
| 40 | Helix nebula (Spitzer) (4279x3559) | NASA, Public domain | https://images.nasa.gov/details/PIA09178 |

Store the source URL and licence per image in the wallpaper manifest (`Services/System/WallpaperManifest.cs`) so credits can be shown even where not required.

**Recommendation:** build the catalog only from NASA, Met/NGA/AIC/Smithsonian open access, NPS and PD/CC0 Commons files; exclude Unsplash and Pexels (both licences forbid this use). The 12 candidates above were a first pass; the list of 40 is the later one.

The Great Wave and Earthrise are bundled already. Not checked in either pass: the Rijksmuseum (believed CC0) and Pixabay (own licence, treat as excluded).

### Picking pictures

- Public domain or CC0 only, never CC BY or CC BY-SA. NASA pictures: no logos, no identifiable people.
- No visible text, logos, signatures, museum labels or people in close-up. Dark enough for readable text.
- Flag bright pictures as not OLED-safe (`oledSafe`).
- Paintings: only when the painter is dead long enough in both the US and the EU. Most art of the 20th century is not free.

### Suggested categories (the maintainer picks)

Nature and landscape paintings (Hudson River school, Turner, Hiroshige prints), Japanese woodblock prints, space (NASA/ESA
public-domain frames), abstract and pattern art, night skies, seascapes. This fills the missing "nature" gap without photos from
sites with their own terms.

### Next steps

The owner chose 39 of the 40 above, and the download code is built, hidden ([guide 12](guides/12-wallpapers.md)). Left: a last look at every source page, the repository, the signed list and the address. GitHub Pages limits (about 1 GB site, 100 MB per file) are enough for 40 pictures of about 1.5 MB.

---

## 12. Ideas from other open-source players (12-Dec-2026)

From a report the maintainer pasted on 12-Dec-2026 (PommeBar, now-playing-taskbar-widget, YesPlayMusic, Mochy Music, pear-desktop and others). Its sources were not checked. What NullWave has already is left out. None of these is decided:

| Idea | Note |
|---|---|
| D1 Crossfeed, bass boost, stereo expander, limiter | LibVLC has no such filter; needs a custom filter or another engine |
| D2 Menu items or panels from a plugin | needs a change of the plugin contract |
| D3 Cover-flow or record-shelf album browser | touches the main window |
| D4 "Related songs" in the details panel | small |
| D5 One "Deep Dive" artist view | reuse the existing providers and their cache |
| D6 Mini-player window or taskbar widget | the owner wants the taskbar one (02-Jan-2027): [section 20](#20-fluentflyout-and-taskbar-players-02-jan-2027) |
| D7 `nullwave://play`, `pause`, `next` | cheap, but any web page could trigger it: needs a confirm setting |
| D8 Local control API for users | privacy and security first (token, localhost only). `nullwave-dev` is a developer tool |
| Visualizers | see [PLANS.md](PLANS.md#audio-system) |

Suggested order: a screen-reader pass, visualizer, D5, D4, D6 (mini player), D1, D7, D2, D3, D8.
Not planned: native spatial audio (out of reach with LibVLC), a three-pane browser, key and tempo matching in crossfades, CSS themes (a file could break the layout).

---

## 13. Plugin sandboxing: analysis and plan (12-Dec-2026)

Written after three read-only reviews: the plugin code, the project docs and threat model, and the outside options.
The outside part came from memory, not live searches. Every version, date and API detail in section 3 is unverified;
check it before building on it.

### 1. Where we are (updated 27-Dec-2026)

- **In-process plugins** (the 16 bundled ones, and user folders after the approval prompt) run with the app's rights. A collectible `AssemblyLoadContext` isolates types, not security. A plugin can read files, open sockets, start processes, and call DPAPI as the same Windows user, which reaches every stored key.
- **Through the host API** a plugin is limited: `allowedDomains` on `host.Http`, key access only for declared names in a per-plugin namespace, `readLibrary` gating, `RunProcessAsync` always refused. Direct code bypasses all of it.
- **Store plugins run in a child process** (`NullWave --plugin-host <dir>`, JSON lines over stdio, no library). Since 24-Dec-2026 every kind except `Download` and `Search` works there, with calls back to the app for HTTP, settings and declared keys, and with cancel. The process gets only a short list of environment variables. Only NullWave's own store plugins may declare keys.
- Decisions: D2 (store plugins in a child process, Ed25519), D13 (unverified installs after a warning), bundled plugins run in-process and trusted. The owner wants them out of the package (24-Dec-2026): after the signed list is published, `BundlePlugins` goes to `false` and they come from the store, into a child process.

### 2. Findings that shaped the design

1. A proxy that checks domains is policy, not enforcement, while the child can open its own sockets.
2. The real hole is the same-user key store. Only an OS boundary closes it, so the host API alone cannot.
3. No call is hot. Plugins never see audio, so the delay of a pipe does not matter.

### 3. Options (outside research, unverified)

| Option | Security | Effort | Notes |
|---|---|---|---|
| In-process (today) | none | done | |
| Child process only | crash isolation, API policy | done | |
| Child + OS confinement | Windows: good with AppContainer; Linux: bwrap or Landlock; macOS: weak | medium, then per OS | **chosen** |
| WebAssembly (Wasmtime, Extism) | strongest | high; C# authors get an experimental toolchain | later, optional |
| Embedded JS or Lua (Jint) | medium | low | wrong fit for existing C# plugins |

`AssemblyLoadContext`, AppDomains and code access security are not boundaries in modern .NET.

### 4. Plan, in stages

| Stage | What | Status |
|---|---|---|
| 0 | Say honestly what is and is not enforced (SECURITY, store docs, permission screen). | docs updated 12-Dec |
| 1 | **Windows Job Object** around the child: dies with the app, no other processes, 1 GiB memory ceiling. `Services/Plugins/Store/ChildJob.cs`, tested. | **built 12-Dec** |
| 2 | **HTTP through the app (built 12-Dec):** the child sends requests over the pipe (`PluginRpc.cs`); the app applies allowedDomains, redirects, proxy and circuit breaker; 512 KB bodies. Since 24-Dec: keys, `SetSetting`, cancel and a proxy for every kind except `Download` and `Search`. Store plugins still cannot show toasts, ask, open pages or read the library. | built |
| 3 | **Windows AppContainer (built 12-Dec):** `AppContainerProcess.cs`, started suspended, in the job; one profile per plugin; rights granted on the app folder (ALL APPLICATION PACKAGES) and the plugin folder. A once-per-run probe decides the tier (`ChildLauncher`); if it fails, plugins run in the job only, and the log says so. Tested: the child reads no other file, cannot connect even to 127.0.0.1, cannot spawn. | built |
| 4 | Linux: `bwrap --unshare-net` when present, else Landlock; else run unconfined and say so. macOS: unconfined and labelled until a signed helper exists. | not started |
| 5 | Move one bundled network-only plugin (ListenBrainz) to the child as the proof, then decide the rest. Bundled plugins may stay in-process. | replaced: all of them move through the store (see 1), not tried with the published list |
| 6 | Optional WASM tier. | later |

Rules for every stage: the UI shows the real tier per plugin ("confined", "partly confined", "not confined") and never
claims network enforcement unless the child cannot open sockets. A dev flag runs plugins in-process for debugging.

### 4b. Measured on 12-Dec (Windows 11, .NET 10, throwaway app in a scratch folder)

The stage 3 unknown was whether the .NET runtime runs under these limits. It does:

| Child started with | Runtime starts | Read a user file | Write a user folder | Network |
|---|---|---|---|---|
| Low integrity level (restricted copy of the user token) | yes | allowed | denied | allowed |
| AppContainer, no capabilities | yes, once the app folder is granted read to `ALL APPLICATION PACKAGES` | **denied** | denied | **denied** |

So Low integrity alone would not protect the key store (reads still work, and DPAPI decrypts as the same user).
AppContainer does: the child sees only what the app grants. The plugin folder needs an ACL grant at install time; the
.NET install under Program Files was readable without one. Not yet tested: stdin/stdout pipes into an AppContainer
child (handle inheritance is expected to work), the installed (self-contained or framework-dependent) layout, Windows 10,
and an antivirus. The test app is not kept in the repo.

### 4c. Stage 3 result (12-Dec)

Under test the child ran in an AppContainer via `dotnet NullWave.dll --plugin-host`; stdin/stdout through inherited anonymous
pipes works, and the three handles are the only ones passed (handle list). Not yet checked: the installed layout with
`NullWave.exe` under `%LOCALAPPDATA%` (Velopack), a .NET install outside Program Files, Windows 10, antivirus. Each of
them falls back to the job tier, never to nothing, and the log line says which tier is in use. The plugin row shows the tier (built 12-Dec, Settings > Integrations); the install-approval screen does not yet.

### 5. What stage 1 does and does not do

Does: the child cannot start another process, cannot commit more than 1 GiB, and is killed when NullWave exits or
crashes. Checked by a test with a hostile fixture (it fails when the job is switched off).
Does not: limit files, the key store, or the network. Do not describe it as a sandbox.
Known small gap: the child runs a few milliseconds before it is placed in the job; plugin code is loaded only when
`init` arrives, after that.

### 6. Open points for the maintainer

- One process per plugin or one shared per trust tier (cost of many runtimes against isolation between plugins).

---

## 14. Online search and import (17-Dec-2026)

Idea: search several sources from inside NullWave and add tracks in a couple of clicks. The plugin interface
(`IMusicSearchProvider`) is on the roadmap.

### What we already have

- NullWave can download and update `yt-dlp` (it is a separate program). `SpotifyBridgeService` already searches with `ytsearch1:`.
- A download queue, the Add box for links, duplicate detection, source badges, the Ctrl+K palette.
- The plugin manifest accepts a `Search` kind, but there is no interface for it yet (`docs/PLUGINS.md`).

### Measured here (yt-dlp 2026.12.12, one query, one run)

| Search | Result |
| ------ | ------ |
| `ytsearch5:` with `--flat-playlist` | title, uploader, length, link in about 3 s; no key |
| `scsearch5:` with `--flat-playlist` | the same in about 5 s; the first hit was a **30-second preview** |
| Bandcamp | yt-dlp has no Bandcamp search |

### Sources

| Source | Search without a key | Notes |
| ------ | -------------------- | ----- |
| YouTube (yt-dlp) | yes | can hit the "not a bot" check; covered by yt-dlp updates, not guaranteed |
| SoundCloud (yt-dlp) | yes | hide or mark previews (30 s); official API keys need a paid Artist Pro account (secondary sources) |
| YouTube Data API | user's key | daily search limit is small; sources disagree on the exact cost, so keep it optional |
| Bandcamp | no official public search | only scraping, which may break its terms: keep "paste a link" |
| Jamendo | free client id | Creative Commons music, legal to download; terms need reading before use |
| Internet Archive, Audius | not checked | candidates for legal sources |
| Deezer, iTunes | not checked here | useful for clean titles and covers, not for full tracks. Later: Deezer's terms allow only approved developers, its plugin was removed (26-Dec-2026) |

### Other projects

- **Nuclear** (the closest): every source is a plugin (streaming, metadata, lyrics, playlists, dashboard), with a
  plugin store. AGPL-3.0, so take ideas only, never code (NullWave is MIT).
- **Muffon**: merges several sources and metadata services; AGPL-3.0.
- **Moosync**: local files plus YouTube and Spotify in one playlist; GPL-3.0.

### Suggested design

1. A "Search online" view, or a second tab in Ctrl+K: one box, results appear per source as each answers.
2. A row shows title, artist, length, source badge, and "Already in library" when it is.
3. Two actions: **Add** (keeps the link, streams) and **Download**; multi-select for several at once. Both reuse the
   existing add and download paths.
4. Ranking: push "official audio" and matching length up; mark previews, live versions and covers.
5. First version: YouTube and SoundCloud through yt-dlp, built in, no keys. Then turn it into the `Search` plugin
   interface so other sources are plugins (store plugins need child RPC first).

Built (17-Dec, shown to everyone since 0.7.0): Ctrl+K "Search online" opens a dialog that searches YouTube and SoundCloud, with
Add / Download for several rows. Tried on Windows and Fedora. Left: ranking, live and cover marks, a mix-split offer
for long results, and the `Search` plugin interface.

Built since: listening before adding. For 0.7.2, hidden: the album version of a music video ([guide 09](guides/09-album-version.md)) and playlists from Spotify's data file ([guide 19](guides/19-spotify-playlists-file.md)).
Later: "find a better version" for a dead link, search for a whole album, paste a track list and match it.

Risks: search is slower than paste (seconds), results change with yt-dlp updates, downloading may be against a site's
terms (the README and DISCLAIMER already say this is the user's responsibility).

Not checked: Nuclear's search interface code and screens, result quality over many queries, Linux.

Sources: [Nuclear](https://github.com/nukeop/nuclear),
[Nuclear overview](https://hysenlabs.com/projects/nukeop-nuclear),
[SoundCloud API access issue](https://github.com/soundcloud/api/issues/628),
[YouTube quota overview](https://dev.to/pikacho/youtube-api-quota-in-2026-what-10000-units-buy-and-how-to-get-more-data-3j4e),
[Jamendo API](https://developer.jamendo.com/v3.0/docs),
[open-source client list](https://github.com/chayotic/Open-Source-Music-Streaming-Apps).

---

## 15. Song recognition (17-Dec-2026)

Since then, naming a file through AcoustID is built and hidden ([FUTURE-DESIGN 1](FUTURE-DESIGN.md)); recognising what plays is not built.

Goal: hear what plays (PC output or microphone), name it, and send it to the online search so it can be added in one click.

**Bottom line:** no option is free, needs no key, is clean on terms and also works on a short clip from the middle of a song. The first version below gives up "free and keyless" to stay clean on terms.

### Recognition options

| Option | Short clip of unknown song | Cost and key | Licence / risk |
|---|---|---|---|
| AcoustID + Chromaprint | No | Free for open-source apps | Built for whole files |
| Shazam protocol (SongRec, ShazamIO) | Yes | Free, no key | Unofficial, terms risk |
| AudD | Yes | 300 free, then paid; own token | Official API |
| ACRCloud | Yes | 14-day trial, then paid; own project | Official API |
| ShazamKit | Yes | Apple developer setup | No Windows or Linux |
| Self-hosted fingerprinting | Only songs you indexed | Free | Cannot name new songs |

- **AcoustID:** "designed for identifying full audio files"; noisy phone recordings are not the intended use ([FAQ](https://acoustid.org/faq)). A clean capture starting mid-song should fail too (inferred, not tested). It could still serve the "audio fingerprint duplicates" item for local files.
- **SongRec:** [GPL-3.0](https://github.com/marin-m/SongRec), sends only a fingerprint to Shazam. NullWave is MIT, so its code cannot be copied or ported in. No takedown found (unverified that none happened).
- **ShazamIO:** [MIT, reverse-engineered API](https://github.com/shazamio/ShazamIO), Python. [shazamio-core](https://github.com/shazamio/shazamio-core) releases up to 2.0.0 contain GPL code from SongRec.
- **Shazam terms:** [Apple Media Services terms](https://www.apple.com/legal/internet-services/itunes/us/terms.html) list Shazam as a Service and say "You may access our Services only using Apple's software". Whether Apple enforces this against unofficial clients is unverified.
- **AudD:** [300 free requests](https://docs.audd.io/llms.txt), usable within 14 days, no card; then [$5 a month for 1,000, extra $0.005 each](https://audd.io/). A public `test` token allows 10 a day and must not ship in the app. Standard uploads are [up to 10 MB](https://docs.audd.io/).
- **ACRCloud:** [14-day trial without a card](https://docs.acrcloud.com/tutorials/recognize-music), then pay per use; rates and trial caps sit behind the login. A small ongoing free allowance is reported [by Audile](https://github.com/aleksey-saenko/MusicRecognizer) (unverified).
- **ShazamKit:** [Apple platforms](https://developer.apple.com/shazamkit) and an [Android library](https://developer.apple.com/shazamkit/android/) only.
- **Self-hosted:** [SoundFingerprinting](https://github.com/addictedcs/soundfingerprinting) (.NET, MIT), [Panako](https://github.com/JorenSix/Panako) (AGPL), [Olaf](https://github.com/JorenSix/Olaf) (C, licence not checked). All match against your own index, so they do not solve this feature.

### What similar apps do

- [Mousai](https://github.com/SeaDve/Mousai) (Linux, GPL-3.0): microphone or desktop audio, uses AudD; logging in to AudD gives more tries.
- [Audile](https://github.com/aleksey-saenko/MusicRecognizer) (Android, GPL-3.0): AudD, ACRCloud or Shazam; own AudD token, or a heavily limited keyless mode.
- [SongRec](https://github.com/marin-m/SongRec): microphone and command line (`recognize`, `--json`); Linux first, Windows only by building it.

### Capturing audio

- **Windows output:** [WASAPI loopback](https://learn.microsoft.com/en-us/windows/win32/coreaudio/loopback-recording) records the whole system mix, shared mode only; protected content may be blocked.
- **Windows library:** [NAudio `WasapiLoopbackCapture`](https://github.com/naudio/NAudio/blob/master/Docs/WasapiLoopbackCapture.md) (new dependency; marked obsolete in NAudio 3, unverified). ffmpeg has [no WASAPI input](https://trac.ffmpeg.org/ticket/9408) (ticket state not re-checked).
- **SDL3** (already a dependency, `ppy.SDL3-CS`): records microphones. Its [monitor hint](https://wiki.libsdl.org/SDL3/SDL_HINT_AUDIO_INCLUDE_MONITORS) works with the PulseAudio driver only and must be set before SDL starts. Windows loopback in SDL3 was not confirmed.
- **Linux output:** record the default sink's [monitor source](https://wiki.debian.org/audio-loopback), for example `pactl get-default-sink`, then `ffmpeg -f pulse -i <sink>.monitor -t 12 clip.wav`. Should also work on PipeWire through pipewire-pulse (command unverified; needs `pactl` and an ffmpeg with PulseAudio).
- **Microphone:** SDL3 on both systems, or the default capture device with the same tools as above.
- Loopback also hears NullWave itself and notification sounds.

### Privacy

- AudD receives the **recorded audio**. SongRec and Shazam send a fingerprint. AudD's retention period is not stated in the pages read (unverified).
- Shazam also receives the [IP address with the fingerprint](https://www.apple.com/legal/privacy/data/en/music-recognition/).
- A microphone picks up speech in the room. Record only on a button press, show that it is recording, keep the microphone opt-in, delete the clip afterwards, and name the service in the privacy notes.

### Recommended first version

1. A "Recognise" button, hidden until the user adds their **own AudD token**. Store it with `KeyStoreService`, send it in the POST body, keep it out of logs.
2. Record about 12 seconds (length unverified, tune by testing) of **PC output** by default; microphone as a second, opt-in choice.
3. Windows: NAudio loopback and microphone. Linux: ffmpeg with the PulseAudio monitor or default source.
4. Put "artist title" into the existing online search and let the user pick and add. No automatic download.
5. Handle "no match", silence, bad token and used-up quota with clear messages.

**Not in the first version:** built-in Shazam protocol, continuous listening, recognition history, ACRCloud (needs host, key, secret and request signing), local fingerprint index.

**Decision for the maintainer:** if "free and keyless" matters more than terms risk, the only route found is the Shazam protocol. It would conflict with the Apple clause quoted above, and GPL code could not be bundled; an optional user-installed SongRec on Linux is the narrowest form of it.

---

## 16. Music for the game you are playing (17-Dec-2026)

Idea: NullWave notices the running game and offers a fitting playlist (say, a calm mix for a 3-hour ACC drive),
later maybe with an in-game overlay. A first version (Steam only) is built for 0.7.2, hidden ([guide 10](guides/10-game-music.md)): detection worked with a real start of tModLoader, a full round with a real game and Linux are not tried. The rest is not built. **(unverified)** marks what no source or check confirmed.

### How Discord and Steam know

- **Discord** has a public list of games with executable names per OS
  ([unofficial docs](https://discord-userdoccers.pages.dev/resources/game)). It answered without a key here; ACC is in it
  as `win64/ac2-win64-shipping.exe`, Steam id 805550. The exact matching rules are not published **(unverified)**.
  The list is undocumented by Discord and we found no licence to reuse it: do not ship or depend on it.
- **Steam** knows its own launches. On Linux it wraps the game in a `reaper` process and sets `SteamAppId` in the game's
  environment ([compat tool interface](https://gitlab.steamos.cloud/steamrt/steam-runtime-tools/-/blob/0cc0c2cea1234ece877629343a0955fd2606fbb8/docs/steam-compat-tool-interface.md)).

### Detection options

| Way | How | Notes |
|---|---|---|
| Steam, Windows | `HKCU\Software\Valve\Steam`, value `RunningAppID` | The value exists on a Windows PC with Steam (0 when no game runs). Behaviour during a game not tested. Not a documented API. |
| Steam, Linux and Proton | read `SteamAppId` from `/proc/<pid>/environ` ([used by VN Presence](https://jayng9663.github.io/blog/p/vn-presence/)) | Works for native and Proton per the doc above. Flatpak Steam or NullWave may block it **(unverified)**. `~/.steam/registry.vdf` with `RunningAppID` is **(unverified)**. |
| Steam names | `libraryfolders.vdf`, `appmanifest_<id>.acf` | [Gameloop.Vdf](https://github.com/shravan2x/Gameloop.Vdf) (MIT) parses them; reading just `name` may not need a package. |
| Epic | `C:\ProgramData\Epic\EpicGamesLauncher\Data\Manifests\*.item` ([reader](https://docs.rs/crate/game-detector/0.2.1/source/src/epic_games.rs)) | Gives install folders; match the running process path. |
| GOG, Windows | registry keys under `GOG.com\Games` **(unverified)** | Same path matching. |
| Heroic, Linux | `installed.json` under Heroic's `legendary` and `gog_store` folders ([1](https://github.com/DavidoTek/ProtonUp-Qt/pull/271), [2](https://docs.rs/crate/ludusavi/0.18.0/source/src/scan/launchers/heroic.rs)) | Lutris not checked. |
| Anything else | user picks a running program once | Process list only; no shared database needed. |

### Game genres without a key

- **Wikidata**: data is [CC0](https://www.wikidata.org/wiki/Wikidata:Data_access); a game is found by Steam id (property
  P1733); genre is P136 and requests should carry a plain app User-Agent **(both from memory)**. Coverage not measured. Best choice.
- **Steam store `appdetails`**: returns genres with no key, but is undocumented and rate limited (about 200 calls per
  5 minutes, community figure, **unverified**). The [Web API terms](https://steamcommunity.com/dev/apiterms) do not name
  it, so whether they cover it is unclear. Avoid at first.
- IGDB and RAWG need keys **(from memory)**: left out, per the free and keyless rule.

### From game to mood

1. The user's own choice for that game (a mood or a playlist), saved and never overwritten.
2. Otherwise a small genre table: racing to energetic, puzzle or simulator to calm, horror to dark, story RPG to
   melancholic. These are guesses, so show the reason ("Racing, so: energetic") and let one click change it.
3. Later: learn from what gets played and skipped while each game runs, stored locally. Plain counts are enough.

The same game can want different moods (a long endurance drive against a sprint), so the user's choice beats genre. `MoodPlaylistService.GenerateAsync` takes a location and reads the weather, so it needs a new entry point that takes a mood and reuses the ranking behind it.

### Telemetry (later)

- ACC publishes shared memory pages `acpmf_physics`, `acpmf_graphics`, `acpmf_static`
  ([pyaccsharedmemory](https://libraries.io/pypi/pyaccsharedmemory)). It could tell a long
  race from a hotlap or a pause **(field details unverified)**. Read only, no injection.
- Under Proton a [bridge program](https://github.com/gotzl/pyacc) or [simapi](https://spacefreak18.github.io/simapi/simd_usage)
  is needed to see those pages from Linux. One reader per game: worth it only if people ask.

### Overlay options

| Option | Reach | Ban risk and cost |
|---|---|---|
| Always-on-top mini player | borderless or windowed games; usually not exclusive fullscreen ([FAQ](https://www.th.gl/faq/overlay-not-visible-fullscreen)) | No injection, so the lowest risk **(no vendor guarantee)**. New window: `MiniPlayerView` today is the bottom bar of the main window. |
| Xbox Game Bar widget | Windows only | Must be a [UWP app](https://learn.microsoft.com/en-us/gaming/game-bar/overview) published [through the Store](https://learn.microsoft.com/en-us/gaming/game-bar/guide/distribution): a second app. |
| DLL injection | also exclusive fullscreen | Anti-cheat may block the DLL or the game ([EAC report](https://learn.microsoft.com/en-us/answers/questions/5840101/easy-anti-cheat-untrusted-system-file-globalrootde)); [VAC](https://developer.valvesoftware.com/wiki/Valve_Anti-Cheat) restricts injected code and [its bans are permanent](https://help.steampowered.com/faqs/view/571A-97DA-70E9-FF74). **Do not do this.** |

Media keys and the Windows and Linux media controls already let players skip tracks without any overlay.

### Privacy

- Off by default, with one switch and a plain sentence on what is read.
- Read only what is needed: the Steam app id first. The process list is never stored or logged; diagnostics leave
  game names out.
- Choices and play counts stay on the PC and can be cleared. No game data goes to Last.fm, ListenBrainz or cloud AI.
- A genre lookup sends a game id to Wikidata, so say so in PRIVACY and give it its own switch.

### Similar projects

- [PlayniteSound](https://github.com/joyrider3774/PlayniteSound) (MIT): music per game event inside the Playnite
  launcher. Borrow the idea of a per-game choice with a fallback.
- [Playnite](https://github.com/JosefNemec/Playnite) (MIT): its library add-ons cover Steam, Epic and GOG; a reference for
  where each store keeps installs.
- [game-detector](https://docs.rs/crate/game-detector/0.2.1/source/src/steam.rs) and
  [gamekit](https://pkg.go.dev/github.com/ApolloF/gamekit): other languages, ideas only; licences not checked.
- No player that suggests a playlist from the running game turned up in one search (not proof that none exists).

### Recommended first version (built 26-Dec-2026; how it works now: guide 10)

1. Opt-in, **Steam only**: `RunningAppID` on Windows, `SteamAppId` on Linux, checked about every 15 seconds.
2. A quiet in-app notice: "Playing X. Start a calm mix?" with Play, Change and Never for this game. Never switch or
   interrupt music by itself.
3. The user picks a mood or playlist per game; the pick is remembered. No genre lookup needed yet.
4. Test the game-to-choice logic with a fake detector; try detection with a real game on Windows and Linux.

Then, in order: Wikidata genre defaults, Epic, GOG and manual programs, learning from listening, always-on-top mini
player, ACC telemetry. No injection.

---

## 17. Voice search and accessibility (17-Dec-2026)

Read-only research. Nothing was run in the app and no screen reader was tried. "(unverified)" means no source was checked.

### A. Offline speech-to-text

| Option | Licence | Model size (English / Russian) | Platforms | Verdict |
|---|---|---|---|---|
| [Whisper.net](https://github.com/sandrohanea/whisper.net) (whisper.cpp) | MIT; [ggml models](https://huggingface.co/ggerganov/whisper.cpp) MIT | one multilingual file: tiny 75, base 142, small 466 MiB; base q5 57, small q5 181 | Windows and Linux x64 | **Use this** |
| [Vosk](https://alphacephei.com/vosk/models) | Apache 2.0 ([NuGet](https://www.nuget.org/packages/Vosk) too) | small: 40 MB / 45 MB; big: 1.8 GB each | Windows and Linux x64 (unverified) | Fallback |
| [Windows.Media.SpeechRecognition](https://learn.microsoft.com/en-us/windows/uwp/ui-input/speech-recognition) | part of Windows | none to ship | Windows only | No |
| System.Speech (SAPI) | part of Windows | none to ship | Windows only; no Russian recogniser (unverified) | No |

- Whisper.net 1.9.1 needs AVX, AVX2, FMA and F16C on x86/x64; older CPUs need the `Whisper.net.Runtime.NoAvx` package. It accepts a GBNF grammar.
- Russian support comes from the multilingual models (not the `.en` ones). Accuracy on artist names, or English names spoken inside Russian, is untested: try base q5 and small q5 on real library names before choosing.
- Vosk is small and streams partial results, but needs one model per language, and its NuGet package was last updated in May 2022. Small Russian error rates are 12-32% depending on the test set.
- Windows: free dictation goes to an online service and needs a network. [Voice Access](https://support.microsoft.com/en-us/topic/set-up-voice-access-9fc44e29-12bf-4d86-bc4e-e9bb69df9a0e) is a system tool, not an API, and does not list Russian. Neither API helps Linux.

**Push-to-talk design (proposal)**
- Off by default. Turning it on asks before downloading the model, with the size shown; pin the file's SHA-256.
- Hold a rebindable key (a new `KeyAction` in `Helpers/UI/Keymap.cs`; needs key-up handling) or hold a mic button beside search. Offer press-to-start, press-to-stop too, for people who cannot hold.
- Window focus only, no global hotkey. No wake word, no always-open mic.
- Capture 16 kHz mono with SDL3, already a dependency (`ppy.SDL3-CS`; [recording API](https://wiki.libsdl.org/SDL3/SDL_OpenAudioDeviceStream), unverified in this app). Keep audio in memory; never write or log it.
- Pause or duck playback while listening. Cap a take at about 10 s; Escape cancels.
- Put the text in the search box, editable. Search only; spoken commands can come later.
- Show a visible "listening" state and announce it with `AutomationProperties.LiveSetting`.
- Add the model and library licences to the notices, and one line about the microphone to the privacy text.

### B. Accessibility: what the platform gives

- Avalonia [documents](https://docs.avaloniaui.net/docs/app-development/accessibility) UI Automation on Windows and AT-SPI2 on Linux (new in [12.0](https://avaloniaui.net/blog/avalonia-12)). The app was on 12.1.4 then and is on 12.2.2 since 0.7.0; Orca was not tried again.
- **Linux is not dependable yet.** [#22697](https://github.com/AvaloniaUI/Avalonia/issues/22697) (open, reported on 12.1.5, Fedora 45 with GNOME 51): Orca ignores Avalonia apps, even on X11; the [fix](https://github.com/AvaloniaUI/Avalonia/pull/22705) is still a draft. [#22696](https://github.com/AvaloniaUI/Avalonia/issues/22696) (open): the Wayland backend exposes nothing (NullWave does not opt into it). The latter page also says a missing-main-window bug on X11 (#22376) was fixed in 12.1.5, so 12.1.4 likely has it too (inferred). Do not claim Linux screen-reader support.
- A tooltip is only help text, [not the name](https://raw.githubusercontent.com/AvaloniaUI/Avalonia/12.1.4/src/Avalonia.Controls/Automation/Peers/ControlAutomationPeer.cs). `Helpers/AccessibleNames.cs` already copies it into the name for buttons.
- A button whose content is a panel [does not collect the panel's text](https://raw.githubusercontent.com/AvaloniaUI/Avalonia/12.1.4/src/Avalonia.Controls/Automation/Peers/ContentControlAutomationPeer.cs) into its name.

**WCAG 2.2 for desktop** ([WCAG2ICT](https://www.w3.org/TR/wcag2ict-22/), an informative W3C note)

| Point | Meaning here |
|---|---|
| 1.4.3 / 1.4.11 contrast | 4.5:1 text; 3:1 large text and the parts needed to see a control |
| 1.4.4 resize text | 200%, or what the platform's text-size setting offers |
| 2.1.1 / 2.1.2 keyboard | everything works by keyboard; no traps |
| 2.1.4 character keys | single-letter shortcuts can be turned off or changed (built: Settings switch and shortcut editor) |
| 2.4.7 / 2.4.11 focus | visible, and not hidden behind overlays or toasts |
| 2.5.7 dragging | a non-drag way to do every drag |
| 2.5.8 target size | 24x24 device-independent units, or enough spacing |
| 4.1.2 / 4.1.3 | name, role, value; status messages are announced |
| 2.3.3 motion (AAA) | animations can be reduced |

### Left from the check of 17-Dec-2026

Built since: names for buttons, switches, lists, boxes and progress bars; `WaveSeekBar` by keyboard with a peer of its own; the focus ring in `BrushAccentText`; announced toasts; darker or lighter text colours where 4.5:1 was missed.

- Images without a name (some are decorative), and explicit button sizes under 24 (`AppearanceWallpaperView`, `TrackDetailView`).
- Text size: the app's Small/Medium/Large is 92-110%, far short of 200%; the Windows text-size setting is not read.
- High contrast: the wallpaper hides, but there is no high-contrast palette.
- Reduced motion: followed on Windows; `Helpers/Platform/SystemMotion.cs` always says "on" on Linux.
- Dragging: the queue has Alt+Up/Down. Sidebar playlist reordering by drag needs a keyboard or menu route checked.
- Borders and slider grooves are 1.5-1.7:1, which matters where they are the only sign of a control.
- A pass with Narrator and NVDA on Windows, keyboard only, every window. A headless test that fails on an unnamed control exists for Settings only.
- Linux: retest Orca on Avalonia 12.2.2 or later, and read the desktop's animation setting.
- Voice search: prototype Whisper.net, measure English and Russian accuracy and delay, then build the design above.

---

## 18. Several audio outputs at once (17-Dec-2026)

Question: play through several devices (say 3 Bluetooth and 2 wired) in sync, or different music on each.
Nothing is built or tried. Today NullWave plays through one chosen device (`PlaybackService.SetOutputDevice`, on the
two crossfade players).

### What is possible

| Goal | Possible | How good |
|---|---|---|
| Different music on different devices | Yes | Reliable: each extra "zone" is its own player set to its own device |
| Same music on several wired devices | Yes | Close, after a delay setting per device; drift has to be corrected |
| Same music on wired and Bluetooth together | Partly | Bluetooth adds its own delay (reports of 200-500 ms on one headset) that differs per device and may change |
| Three Bluetooth devices on one adapter | Uncertain | Shared bandwidth; stutter likely. A second USB adapter may help |

Sample-exact sync cannot be promised. In one room a small offset is heard as an echo.

### Ways to play the same music

1. **The system does it.** Windows 11 [Shared Audio](https://techcommunity.microsoft.com/blog/windowsosplatform/share-the-moment-listen-together-with-shared-audio/4522401):
   two Bluetooth LE Audio devices on supported PCs, nothing for NullWave to do. Linux: a PipeWire or PulseAudio
   combined output; NullWave could list it like any device. Reports of
   [Bluetooth bandwidth and sync trouble](https://gitlab.freedesktop.org/pipewire/pipewire/-/issues/2401) remain.
2. **One player per device**, started together (as [vlc-sync-play](https://github.com/cardinalby/vlc-sync-play) does with
   VLC). Quick to try, but the players drift apart. A prototype only.
3. **Decode once, copy to every device**: LibVLC audio callbacks feeding one SDL3 stream per device (SDL3 is already a
   dependency), each with a delay slider and small speed corrections for drift. The real solution, and a large one: LibVLC
   no longer handles device, volume or mute on that path, so crossfade, volume and mute have to work there too.
   Whether the equalizer still applies with callbacks is unverified.

LibVLC has no built-in way to send one stream to several devices
([closest upstream ticket](https://code.videolan.org/videolan/vlc/-/issues/19984)).

### How it would fit NullWave

1. **Zones first** (different music): a "Play on another device" action on a playlist. One plain extra player with its own
   device, queue, volume and stop button. No crossfade, no scrobbling, media keys stay with the main player.
2. **Then a throwaway test** of way 3 with two devices, to hear the sync before any interface is designed.
3. **Then "Play on several devices"** in Settings > Audio: ticked devices, a delay slider each, a test click to line them
   up. Off by default; the normal path stays as it is.

Needs real hardware to test.

## 19. Docker and Jellyfin (01-Jan-2027)

Question of the owner: is there a reason to support them, and what could make developing or using NullWave better? Nothing is built or tried, and nothing is decided. "(unverified)" = not checked against a primary source.

**Short answer:** Docker is useful for *testing*, not for running NullWave. Jellyfin is useful as a *place songs come from* (NullWave plays what is on a home server), but only if the owner or users have such a server. Neither is needed for 0.7.1 or 0.7.2.

### Docker for users: no

- NullWave is a desktop app: sound, tray, media keys, keyring, drag and drop and the graphics card all belong to the desktop. In a container each of them has to be passed in by hand, or the whole desktop is shown in a browser (as the [LinuxServer images](https://docs.linuxserver.io/images/docker-baseimage-selkies/) do).
- On Linux, Flatpak solves the same problem properly (ROADMAP, 0.8.0+). On Windows the installer does.
- A NullWave *server* without a window would fit Docker well, but it would be a second product: the services sit in the same project as the window today. Navidrome and Jellyfin already do this job. Only worth a thought after the phone server of 0.8.0.

### Docker for developing: useful, small

| Idea | What it gives | Cost |
|---|---|---|
| **D1. Real servers as test partners** | Navidrome and Jellyfin start with one command, with made-up songs. Needed for section J below and to compare answers for the phone server | small; only when one of those is built |
| **D2. Fedora and Arch in CI** | CI tests Windows and Ubuntu only; Fedora is tested by hand on the laptop. A container job could build, test and start the `tar.gz` on both | about a day; can come at any time. GitHub's Ubuntu machines have Docker already |
| D3. Linux tests on the Windows PC | the tests run on Linux without the laptop | needs WSL and Docker or Podman on the PC (none is installed); the Hyper-V machines `nw-ubuntu` and `nw-arch` do it already, so little gain |
| D4. A ready-made container for contributors | nothing to install | one maintainer, .NET is enough: no |

Limits: no real sound card and no real desktop in a container, so tray, media keys, keyring and the look still need a real machine.

### What Jellyfin is

A free media server at home (films, series, music) with apps for phone and TV. [Navidrome](https://www.navidrome.org/docs/usage/features/jellyfin/) is the same for music only. Navidrome speaks the Subsonic API and, as an experiment, also the Jellyfin API. Jellyfin has no Subsonic API of its own, only [third-party plugins](https://github.com/williamkray/subfin-plugin). [Feishin](https://github.com/jeffvli/feishin) is a desktop player for all of them.

### Jellyfin and NullWave: three directions

| Idea | What the user gets | Size | Notes |
|---|---|---|---|
| **J1. NullWave as a player for a home server** | songs of the server appear beside local ones: search, play, playlists, favorites; moods, weather and smart playlists work on them too | large: several weeks (estimate) | the only one that brings something Feishin does not have: one library from files, links *and* a server |
| **J2. Live well beside a server** | the download folder is also a good Jellyfin or Navidrome library: clean tags and covers, lyrics as `.lrc` beside the song, playlists as `.m3u8` | small: days | no address, no key, no network. Shares its work with the `.m3u` playlists for the phone that are still open in 0.7.2. Jellyfin reads [`.lrc` beside a song](https://jellyfin.org/docs/general/server/media/music/); that it takes over `.m3u8` files is unverified |
| **J3. NullWave as a server** | phone apps play NullWave's library | planned for 0.8.0 (Subsonic) | stay with Subsonic. The Jellyfin API as a second language, as Navidrome does it, only if phone users ask for it |

**A way to the phone that needs no new code:** Jellyfin or Navidrome on the PC reads NullWave's download folder, and a phone app (Finamp, Jellify, Symfonium) plays it. The PC has to be on. Worth trying before building more for the phone. J2 makes it better.

### What J1 would need

1. **Which language first:** Subsonic covers Navidrome and many others; Jellyfin needs its own code. One interface for both, one built first, depending on which server people really have.
2. **The plugin system is not enough.** `IPlaylistImportProvider` gives plain web addresses. The secret would be part of the address and land unencrypted in the library. Needed: a new kind of source whose songs keep only a server id, and a key in the key store.
3. **Playing.** Since [Jellyfin 12.0](https://github.com/jellyfin/jellyfin/releases/tag/v12.0) a secret in the address is refused; it goes into the [`Authorization` header](https://gist.github.com/nielsvanvelzen/ea047d9028f676185832e51ffaf12a6f). LibVLC seems to offer no way to set that header (unverified). So NullWave would have to fetch the song itself and hand it to the player.
4. **Signing in** with Quick Connect: the app shows a code, the user approves it on the server. No password is typed into NullWave.
5. **Security:** the address filter (`UrlGuard`) blocks private addresses on purpose, and a home server has one. One exception for exactly the server the user entered, never for addresses that come from elsewhere. Warn when it is plain `http`. Add it to `PRIVACY.md`.
6. Offline: a song of a server that is off must look like a song on an unplugged drive, not like a deleted one.

### Suggested order

1. **J2** in 0.7.2 or 0.7.3, together with the `.m3u` playlists: small, and everybody with a server, a phone or a car stick gains.
2. **D2** whenever there is a free day: it replaces part of the hand tests on Fedora.
3. **J1** not before 0.8.0, and only when a real user has a server. Begin with a throwaway try of playing (point 3), because that decides the rest.
4. **Not:** NullWave in Docker, a server without a window, the Jellyfin API as a server.

---

## 20. FluentFlyout and taskbar players (02-Jan-2027)

[FluentFlyout](https://github.com/unchihugo/FluentFlyout) shows the song of any player in the Windows taskbar and in small windows. C#, .NET 10, WPF. Read: README, licence, release notes, the first page of its issues, and the file that places the taskbar player. Not read: its settings, its main window, the single issues. Nothing was tried.

**Licence: GPL-3.0 or later, and NullWave is MIT: ideas only, never code.** Write our own from Microsoft's documentation.

| What it has | For NullWave |
|---|---|
| Player in the taskbar: cover, title, buttons, progress | **built** 02-Jan-2027 ([guide 20](guides/20-taskbar-player.md)), also without buttons and with a larger panel on a click |
| Long titles scroll | **built**: once at a new song and under the mouse |
| Left, middle or right; hidden while paused | **built**; ours is dragged to any free place |
| Which screen; extra distance | **built**: main or second screen; no extra distance |
| Mouse wheel for the volume, menu on right click | **built** |
| Colour taken from the cover | **built**, with the code of NullWave's own accent |
| Small window on a media key, "Up next" when a song ends | **built** for a song change (5.9), not for media keys |
| Moving bars in the taskbar (visualizer) | the wave as progress line takes their place; bars that follow the sound: later, they cost more power |
| Choose between several players | no: NullWave shows its own music |
| Window for Caps Lock and Num Lock, its own volume window instead of the one of Windows | no: not about music, and it needs to listen to every key |
| Translations by volunteers (Weblate) | later, with the community languages |
| Store version that updates itself | see [PUBLISHING.md](PUBLISHING.md#microsoft-store) |

**How its taskbar player works, in words:** its window becomes a child of the taskbar window of Explorer. Twice a second it reads where the taskbar, the Widgets button and the tray are, moves itself there, and cuts its window to the visible part, so that clicks beside it reach the taskbar. It does not look for free room. It has to start again when Explorer restarts or the screens change.

**Known trouble (from its issues and release notes):** flickers when another program is in the taskbar too; jumps beside the weather button; wrong place with a taskbar that hides itself; overlaps on a second screen with a low resolution; high processor use together with programs that change the taskbar. Plan for the same.

**Looked up for NullWave (02-Jan-2027):** no example of an Avalonia window inside the taskbar was found. Others report a [blurred window](https://redlib.hackliberty.org/r/windowsdev/comments/1fwo9p4/application_inside_taskbar_for_win11) and [drawing that gets out of step](https://learn.microsoft.com/en-us/answers/a/12736602) on Windows 11 (forum posts, not tried). On the owner's laptop (Windows 11 24H2, 1920 pixels at 125%, icons centred, no Widgets button) the icons took 849 to 1070 and the tray began at 1605, so about 680 points were free on the left.

**What NullWave can reuse:** the three buttons in the taskbar preview (`ThumbnailButtons`), the Windows media controls (`SmtcMediaControls`), the entries of the tray menu (`TrayService`).

Two more, seen only on pictures of the owner: a free Spotify player in the taskbar (Reddit, r/truespotify) with like, shuffle, repeat and volume; and one in the Microsoft Store with a larger panel above the taskbar and a small window when the song changes or stops.

---

## 21. The player in the panel, on Linux (02-Jan-2027)

Question of the owner: how would the taskbar player, the small window and the desktop card work on Linux? Read: sources and documents named below. **Nothing was run on Linux.**

**Short answer: do not build a player of our own for the panel.** GNOME and KDE draw their panel themselves, and on Wayland a program cannot choose where its window stands, so the way used on Windows does not exist. But both desktops already show a player for every program that speaks MPRIS, and NullWave does (`MprisMediaControls.cs`).

| Desktop | What is there today |
|---|---|
| KDE Plasma | a widget in the panel with cover and song, mouse wheel for the volume, a larger player on a click: nearly our taskbar player |
| GNOME | cover, title and buttons under the clock; extensions such as "Media Controls" put them into the panel |

| Windows | On Linux | Size |
|---|---|---|
| Player in the taskbar | make our MPRIS complete: "open NullWave" (`Raise`, today switched off), shuffle, repeat, address of the song, lyrics | S |
| Small window when the song changes | a normal notification with the cover that replaces the last one; off at first | S |
| How to get it into the panel | a help page for the KDE widget and one GNOME extension, after trying both | S |
| Card on the desktop | maybe as an Avalonia window through XWayland; has to be tried on Fedora first | M, unsure |

**Not:** a GNOME extension of our own (breaks with new GNOME versions, has its own review), a KDE widget of our own, `layer-shell` (GNOME does not have it).

Order, if the owner wants it: MPRIS, notification, help page, then a try of the card.

Sources: [MPRIS](https://specifications.freedesktop.org/mpris-spec/latest/), [desktop notifications](https://specifications.freedesktop.org/notification-spec/latest/), [layer-shell](https://wayland.app/protocols/wlr-layer-shell-unstable-v1), [rules for GNOME extensions](https://gjs.guide/extensions/review-guidelines/review-guidelines.html), the code of GNOME Shell and of the `mediacontroller` widget in KDE's plasma-workspace.
