# Test links

Real links from the maintainer (2026-12-07) for manual and dev-channel testing (`import_url`, see [DEV-CONTROL.md](DEV-CONTROL.md)).
Use a scratch `NULLWAVE_HOME` when importing, so the real library is not touched. Each entry is a real download: keep runs small.

| Site | Kind | Link | Covers |
|------|------|------|--------|
| YouTube | Playlist | https://youtube.com/playlist?list=PL3817D41C7D841E23 | Playlist import, enumeration via proxy |
| YouTube | Video inside a radio mix | https://www.youtube.com/watch?v=A7AiISHcA8A&list=RDEMCjA7Hc1Wj8mWb37dxTLPrQ&start_radio=1 | Single video vs. endless "RD" mix handling |
| YouTube | Playlist | https://youtube.com/playlist?list=PLKBWcWelelBAfgpJvrMU-qGGJJ-_Lqt1C | Second playlist |
| SoundCloud | Set | https://soundcloud.com/buzzing-playlists/sets/buzzing-mexico | SoundCloud set import |
| SoundCloud | Discover set | https://soundcloud.com/discover/sets/trending-by-genre:electronic | Generated/system set |
| Mixcloud | Show | https://www.mixcloud.com/stereounderground/021226-stereo-underground-the-lightning-seeds-the-pigeon-detectives-blondie-u2-the-jam-jamie-t/ | Long mix, DJ as artist |
| Mixcloud | Show | https://www.mixcloud.com/CosmicGate/cosmic-gate-wake-your-mind-radio-episode-660/ | Radio episode |
| Audiomack | Album | https://audiomack.com/nove-bloc/album/bh001 | Album import |
| Archive.org | Audiobook (LibriVox) | https://archive.org/details/ourlittleromancousin_2610_librivox | Audiobook, chapters |
| Archive.org | Audiobook (LibriVox) | https://archive.org/details/moby_dick_librivox | Large audiobook |

The links were given with tracking parameters (`si=`, `utm_*`); they are removed above. Pasting the original form is itself a useful test: the app should strip or ignore those parameters.
