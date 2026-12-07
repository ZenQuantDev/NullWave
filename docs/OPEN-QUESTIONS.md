# Open questions for the maintainer (2026-12-07)

Answer inline after each `Answer:` (a word or two is enough), or in chat by number. Unanswered items keep the default shown in brackets.

## A. Release and process
1. All current uncommitted work (settings cleanup, 12 plugins, dev tools, MCP, Phase 0, keyboard, proxy) is on `dev/v0.6.6`. Commit it as one commit, or split by topic (about 7 commits)? [split by topic] Answer:
2. Ship all of it as v0.6.6, or move some (keyboard, proxy, dev tools) to v0.6.7? [all in v0.6.6] Answer:
3. Merge `dev/v0.6.6` into `main` with a PR, or a direct merge? [PR] Answer:
4. What is NullWave's licence (MIT, GPL, proprietary)? This decides what code we may reuse, for example from Nuclear (AGPL). Answer:

## B. Sources and library
5. Rank the sources by importance: YouTube, SoundCloud, Mixcloud, Audiomack, Archive.org, Bandcamp, Spotify import, local files. Answer:
6. A YouTube link with `&list=RD…` (radio mix, endless): import only that video, the first N tracks of the mix (how many?), or ask each time? [keep as now: the app already asks each time] Answer:
7. Mixcloud shows are 1-2 hour mixes. Keep each as one track, or split by tracklist into chapters? [one track, with chapters if available] Answer:
8. Archive.org audiobooks: one book entry with chapters and saved position, or each file a separate track? [one book with chapters] Answer:
9. When a link is added: download, stream only, or ask? [current "Download on add" setting] Answer:
10. Default audio format and quality (opus, m4a, mp3, flac; best or a bitrate)? Answer:
11. The same song from two sources (YouTube and SoundCloud): keep both, or merge into one entry? [keep both, mark duplicate] Answer:
12. Expected library size per user: 1k, 10k or 50k+ tracks? This sets performance targets. Answer:
13. Files view: pressing Enter on a file does not play it (found in Phase 1). Fix now, or later? [now] Answer:

## C. Settings UI (please open the app and look)
14. The new General > "Metadata & scrobbling" card and "Keyboard" section: anything to change in layout or wording? Answer:
15. Should Settings get a search box (find a setting by name)? [no] Answer:
16. Should each tab get "Reset to defaults"? [no] Answer:

## D. Keyboard
17. Space on a selected list item now plays or pauses instead of selecting (Ctrl+Space selects). Keep? [keep] Answer:
18. Next: media keys (Windows SMTC, Linux MPRIS) so keyboard play/pause keys and the Windows media overlay work? [yes, next] Answer:
19. Global hotkeys that work while NullWave is in the background? [no, media keys are enough] Answer:
20. A command palette (Ctrl+K, type an action name)? [later] Answer:
21. Show keys as "Left Arrow" or as symbols "←"? [symbols] Answer:

## E. Network and proxy
22. Do you use a proxy or VPN yourself? Which type (HTTP, SOCKS5)? Answer:
23. Is download speed a real problem today? Which source is slow, and roughly how slow? Answer:
24. May we bundle aria2c for faster downloads? It adds about 5 MB and is GPL-2 (a separate program, not linked). [no] Answer:
25. Default concurrent downloads: keep the current value? Answer:

## F. P2P
26. Which P2P feature first: (a) phone remote over Wi-Fi, (b) share playlists with friends, (c) sync between your own PCs, (d) listening party? Answer:
27. For phone remote: a web page served by NullWave (no app install), or a real phone app later? [web page] Answer:
28. Should audio files ever be sent between peers, or only metadata and links (copyright)? [metadata and links only] Answer:
29. Is a one-time Windows Firewall prompt acceptable when P2P is turned on? [yes, only when turned on] Answer:

## G. Streaks
30. Where should the streak show: Home header, Profile window, or both? [both, small in Home] Answer:
31. Any notification at all ("streak at risk")? [off by default, opt-in] Answer:
32. Do radio streams and audiobooks count toward the streak? [yes, all real listening] Answer:

## H. Wallpapers
33. Which themes first for the download catalog (forest, flowers, space, modern art, classic art, seaside, other)? Answer:
34. Who picks the images: you, or me with licence checks for your approval? [me, you approve] Answer:
35. Where to host the catalog: GitHub release assets, a separate repo, other? [separate repo] Answer:
36. Rotation: every 5 minutes with crossfade, plus an "on track change" option? [yes] Answer:

## I. Plugin store
37. Who reviews community plugins: only you? Expected turnaround? Answer:
38. Allow unsigned local plugins in developer mode? [yes, with a warning] Answer:
39. Store index repo name, e.g. `ZenQuantDev/nullwave-plugins`? Answer:
40. First plugin to move into a separate process: Radio Browser? [yes] Answer:

## J. Gamepad
41. Which controllers do you own for testing (Xbox, DualSense, DualShock 4, Switch Pro, other)? Answer:
42. Do you want a large-screen "TV mode" for couch use with a controller? [later] Answer:

## K. AI
43. Which local AI app and model do you use (Ollama, LM Studio, other)? Answer:
44. Keep AI features behind "Experimental", or make them normal settings? [keep experimental] Answer:

## L. Dev tooling and testing
45. Register the MCP server in this repo (`.mcp.json`) so I can drive the app directly in later sessions? [yes] Answer:
46. Run a dev-channel smoke test in CI (Windows runner: start the app, open every page, check logs)? [yes] Answer:
47. May automated tests do real downloads from `docs/TEST-LINKS.md` (needs network, slower)? [only on manual request] Answer:
48. Do you have a Linux machine or VM for testing? Which distro? Answer:

## M. Quality and scope
49. Screen reader support (Windows Narrator, Linux Orca): a goal? [basic labels only] Answer:
50. More languages beyond English and Russian? Which? Answer:
51. Crash reports or usage stats: none, or opt-in? [none] Answer:
52. The SVG logo (your manual task): any brand colours or style I should match in UI work meanwhile? Answer:
