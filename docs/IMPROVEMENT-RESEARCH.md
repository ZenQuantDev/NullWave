# Improving the features we already have (19-Dec-2026)

Step 1 (done): the list. Step 2 (done, 19-Dec): one research note per row, below the list. Figures come from web pages, confirm on the official page before building.

| # | Feature (state) | Improvement question |
| - | --------------- | -------------------- |
| A | Online search and import (hidden, YouTube + SoundCloud via yt-dlp) | More free keyless sources, ranking, previews |
| B | Metadata enrichment (MusicBrainz, ListenBrainz, Last.fm optional) | Fewer misses and 503s, covers, fingerprint lookup |
| C | Lyrics panel + LRCLIB (hidden) | Better matching, synced lyrics, offline cache |
| D | ReplayGain / "Level loud tracks" (hidden) | Right way to measure loudness, tags vs scan |
| E | Equalizer, output device, mono, near-gapless (hidden) | What to check before unhiding |
| F | Song recognition, voice search (not built) | Free keyless way to do it |
| G | Downloads (yt-dlp, aria2, SponsorBlock) | Speed and reliability |
| H | Plugin store, free hosting for the index and site | Cloudflare / Vercel / GitHub Pages |
| I | Subsonic server, device pairing | Which protocol to follow |

## Findings (web research, 19-Dec-2026; figures from secondary pages, check the official page before building)

**A. Online search.** `docs/RESEARCH.md` section 14 already covers YouTube/SoundCloud via yt-dlp. New: Jamendo gives Creative Commons music, free non-commercial client id, about 35,000 requests a month (not keyless). Keep it as an optional legal source. TheAudioDB is conflicting (keyless core vs shared test key at 30/min): verify first.
**B. Metadata.** MusicBrainz: one request per second per IP, descriptive User-Agent (already done). AcoustID (Chromaprint fingerprints, free for non-commercial use) is the way to name files with bad tags and also the base for song recognition (F). Needs a free app key: check its docs.
**C. Lyrics (LRCLIB).** `/api/get` wants track, artist, album and duration (about plus/minus 2 s), prefers synced lyrics. LRCLIB recently added rate limits and does not like parallel requests: use one request at a time, 500 ms gap, back off on 429. Cache results on disk.
**D. Loudness.** ReplayGain 2.0 = EBU R128 measure at -18 LUFS, written as tags (rsgain/loudgain style), audio untouched. ffmpeg `loudnorm` re-encodes and can compress, so it is the wrong tool for "level loud tracks". MP3 needs ID3v2 tags. Keep track gain and album gain separate.
**H. Free hosting.** Cloudflare Pages: unmetered static bandwidth, about 500 builds a month, terms forbid big media files. Vercel Hobby: non-commercial only, about 100 GB a month, pauses when over. GitHub Pages: about 100 GB a month soft, 1 GB site. Cloudflare Workers free: 100k requests a day; R2: 10 GB storage, no egress fee. For NullWave (open source, tiny static site and signed plugin index) GitHub Pages is enough; Cloudflare Pages/R2 only if the index or downloads outgrow it.

**E. Equalizer, output device, near-gapless (hidden).** Exclusive output (WASAPI) skips the system mixer, so an app's own EQ, preamp, crossfade and loudness only work if NullWave applies them itself before the stream; many players tell users to switch them off for "bit-perfect". Keep shared mode as the default and treat exclusive as an opt-in. A small negative preamp (about -3 dB) avoids clipping when bands are boosted. Gapless breaks when the format changes between tracks (the output must be reopened): resample to one fixed format. Sources are forum posts; the hands-on ear test by the maintainer is still what decides unhiding.
**G. Downloads (yt-dlp).** YouTube bot checks are the main failure. The yt-dlp wiki recommends a maintained PO-token provider plugin (bgutil-ytdlp-pot-provider, with yt-dlp-getpot-wpc as fallback) and says a token does not guarantee a pass. Cookies and tokens together may conflict (one report, untested). Clients web_embedded and android_vr need no token, but this changes often. For NullWave: keep auto-updating yt-dlp (done), show a plain message on the bot check with a "use cookies.txt" hint, and check `yt-dlp -F`: if only 360p shows, a token is missing. Do not bundle a token provider before testing it on a clean PC.
**I. Subsonic server and pairing.** Subsonic API 1.16.1 plus the OpenSubsonic extensions is what Navidrome and most clients (Feishin, Supersonic, Sublime Music and others) speak; follow it and the clients come for free. Navidrome uses string ids, some clients expect numbers: test with two clients. Keep NullWave's server opt-in and LAN-only as planned. Pairing stays separate (profile cards only).

Rule of thumb from all of it: the biggest safe gains are LRCLIB politeness and caching, ReplayGain tags instead of re-encoding, and the yt-dlp bot-check message. The rest needs a decision or a listening test.

Sources: [yt-dlp PO token guide](https://github.com/yt-dlp/yt-dlp/wiki/PO-Token-Guide), [Navidrome Subsonic compatibility](https://www.navidrome.org/docs/developers/subsonic-api), [OpenSubsonic changes](https://opensubsonic.netlify.app/docs/opensubsonic-changes), [WASAPI exclusive mode (Microsoft)](https://learn.microsoft.com/en-ie/Windows/Win32/coreaudio/exclusive-mode-streams), [Cloudflare Workers pricing](https://developers.cloudflare.com/workers/platform/pricing/), [Cloudflare plans](https://www.cloudflare.com/plans.md), [Vercel Hobby plan](https://vercel.com/docs/plans/hobby), [Vercel fair use](https://vercel.com/docs/limits/fair-use-guidelines), [free hosting compared](https://dev.to/build996/vercel-vs-netlify-vs-cloudflare-pages-free-frontend-hosting-compared-3h9g), [MusicBrainz limits](https://apis.io/rate-limits/musicbrainz/musicbrainz-rate-limits/), [Jamendo API](https://freeapihub.com/apis/jamendo-api), [LRCLIB client notes](https://lrclibapi.readthedocs.io/en/stable/lrclib.html), [ReplayGain](https://wiki.hydrogenaud.io/index.php/ReplayGain), [rsgain](https://sources.debian.org/src/rsgain/3.6-2/README.md).
