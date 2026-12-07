# Maintainer answers (2026-12-07)

The 52 questions from 2026-12-07 with the maintainer's answers, condensed, plus what follows from each.
**Status:** ✅ settled, nothing to do · 🔧 small task · 🔬 needs research before work · ❓ still open.
New decisions are also in [research/DECISIONS.md](research/DECISIONS.md) (D9 onward); new work is in [../ROADMAP.md](../ROADMAP.md).

## A. Release and process
| # | Question | Answer | Status / follow-up |
|---|----------|--------|--------------------|
| 1 | One commit or split | Always split by topic, so it is clear what changed where. | ✅ Rule for all future commits. Done for the v0.6.6 work (10 commits, local). |
| 2 | Release split | Everything is v0.6.6. There will be no v0.6.7; the next release is v0.7.0. | 🔧 Bump `<Version>` from 0.6.5 to 0.6.6. |
| 3 | PR or direct merge | PR probably better; does not matter much. | ✅ PR. |
| 4 | Licence | Started as MIT without much thought; later edits do not fit MIT. Research and fix. | 🔬 Done: [research/09-license-review.md](research/09-license-review.md). ❓ Choose option A, B or C. |

## B. Sources and library
| # | Question | Answer | Status / follow-up |
|---|----------|--------|--------------------|
| 5 | Source ranking | 1 YouTube. 2 SoundCloud (good, but some artists, e.g. Kanye, are region-blocked). Archive.org for audiobooks and songs not found elsewhere. Local files are core: NullWave turns online songs into local files and sorts them every way possible, "a local Spotify with more functions". Others exist so users have the choice. | ✅ Priority order for testing and fixes: YouTube > local files > SoundCloud > Archive.org > rest. |
| 6 | YouTube mix (`list=RD…`) | Today imports the first 50 (code: `DownloadService.cs:828-847`, `--playlist-end 50`). Wants it expanded: ask the user how many. | 🔬 How many entries yt-dlp can actually return for a mix (it may be finite per request), then a count picker in the existing mix dialog (default 50). |
| 7 | Long mixes (Mixcloud) | Splitting long tracks into parts is a wanted feature; also a **track editor** (crop, merge, more). | 🔬 Discuss later; v0.7.0 candidate. |
| 8 | Audiobooks | Resume position and speed already work. Wants the same split-by-chapter feature. | 🔬 Same feature as 7. |
| 9 | Download vs stream | Pasting any YouTube link (single, playlist, mix) auto-detects and auto-downloads. | ✅ No change. |
| 10 | Audio format/quality | Format and bitrate options already exist. Missing: **thumbnail options**: format (today always WebP) and resolution; default = current behaviour. | 🔧 Thumbnail format + resolution settings. |
| 11 | Duplicates from two sources | Both are kept today and marked with their sources. Wants an interactive window to choose which stays; keeping both only makes sense if they differ. | 🔬 Duplicate resolver: how to detect, what to compare (duration, bitrate, source, tags). |
| 12 | Library size | About 5k tracks seems fine; not confirmed. | 🔧 Measure with the dev channel: `seed` 5k and 10k fake tracks, time start-up, scrolling, search. |
| 13 | Files view Enter | Files view does only "half" of what it should; there is a listen-without-import mode. Maintainer will test. | ❓ Waiting for the maintainer's test. Files v2 needs a plan (ROADMAP Phase 32). |

## C. Settings UI
| # | Question | Answer | Status / follow-up |
|---|----------|--------|--------------------|
| 14 | General tab / Keyboard | General tab is fine. Keyboard: a visual keyboard like the VIA configurator, showing what each key does, in its **own window**, plus a **conflict checker** against NullWave's own shortcuts *and* other apps' shortcuts (like PowerToys). | 🔬 Visual keymap editor + conflict checker. Note: Windows only reveals other apps' *global* hotkeys (by failing to register them); in-app shortcuts of other apps cannot be read. |
| 15 | Settings search | Not a settings-only box. Planned: one **unified search** for everything: library tracks, settings (with inline toggles/options), online search with quick import. | 🔬 Same feature as 20; v0.7.0. Reference: PowerToys Run / Command Palette (screenshot provided). |
| 16 | Reset per tab | No. One master reset is better. | ✅ Exists: "Reset preferences" (`SettingsViewModel.ApiKeys.cs:157`). Full tiered reset is ROADMAP Phase 26. |

## D. Keyboard
| # | Question | Answer | Status / follow-up |
|---|----------|--------|--------------------|
| 17 | Space on a list item | Space must **always** play/pause. | 🔧 Remove the Button/MenuItem/ComboBox exception; keep only text boxes (typing a space). |
| 18 | Media keys | Did not understand. Explained: the play/pause/next keys on keyboards and headsets, and the Windows media flyout (song, cover, buttons) / Linux MPRIS. | ✅ Decided v0.6.6 (DECISIONS D16): OS media controls on by default, SMTC on Windows, MPRIS on Linux (`Services/System/MediaControlsService.cs`). Linux not run yet. |
| 19 | Global hotkeys | No. | ✅ |
| 20 | Command palette (Ctrl+K) | Yes, needs research; an important v0.7.0 feature. | 🔬 Merged with 15. |
| 21 | Key labels | Text with an arrow, e.g. "← Left". | 🔧 |

## E. Network
| # | Question | Answer | Status / follow-up |
|---|----------|--------|--------------------|
| 22 | Own proxy/VPN | None, no experience. Asks for a recommendation. | ✅ Recommendation: keep the built Phase 2 setting (default "System" = old behaviour); no further proxy work unless users ask. |
| 23 | Download speed | Not a problem. The slowdown is the anti-bot waiting time sites require; pasting several playlists already queues everything. | ✅ |
| 24 | aria2c | Already optional and unnoticed. Make it easier to set up and toggle; do not bundle. | 🔧 Show detected/not detected, add install help (winget / dnf) like the FFmpeg onboarding, keep the on/off switch. |
| 25 | Concurrent downloads | 1-5, 5 is best. Anything else to improve? | 🔬 Ideas: pause/resume the whole queue, per-site limits, retry with back-off, visible "waiting for site" state. Note: higher concurrency raises YouTube bot-check risk. |

## F. P2P
| # | Question | Answer | Status / follow-up |
|---|----------|--------|--------------------|
| 26 | First P2P feature | **Syncing tracks between two NullWave apps first**, and it must work across the internet, not only on the same network. Phone sync wanted too, later. | 🔬 Internet sync needs NAT traversal or a relay (research options: relay server, hole punching, existing open relays like Syncthing's; cost and privacy). Pairing from Phase 3 is the base. |
| 27 | Phone | Was cut off in the question ("phone remote"). No NullWave phone app; a smart way to sync the PC library to the phone is wanted. | 🔬 Idea: serve the library through the Subsonic/OpenSubsonic API (ROADMAP Phase 30) so existing phone players can stream or download from it. |
| 28 | Send audio files between peers? | Not answered (lost from the paste). | ❓ Own devices: fine. To other people: copyright risk. |
| 29 | Firewall prompt | Both permanent and one-time are fine. | ✅ Windows' own prompt already offers that. |

## G. Streaks
| # | Question | Answer | Status / follow-up |
|---|----------|--------|--------------------|
| 30 | Where to show | Profile only. On the home page a small fire icon next to the avatar, hidden until the mouse hovers there. | 🔧 Replace the toolbar "● N" with the hover-only fire icon by the avatar. |
| 31 | Notification | Off by default, option to turn on. | 🔧 Opt-in switch (needs the notifications work, ROADMAP Phase 25). |
| 32 | Radio/audiobooks count | Yes. | ✅ Already so. |

## H. Wallpapers
| # | Question | Answer | Status / follow-up |
|---|----------|--------|--------------------|
| 33 | Catalog themes | Did not understand. Meant: which picture categories the downloadable wallpaper packs should have (nature, space, art...). | ❓ |
| 34 | Who picks images | I search the internet for images legally fine to bundle; maintainer approves. | 🔬 Collect public-domain / CC0 candidates with sources for approval. |
| 35 | Hosting | On the future NullWave website (GitHub Pages, free domain). Wallpapers need a closer look and more ideas. | 🔬 GitHub Pages limits to check (site size ~1 GB, 100 MB per file, bandwidth). |
| 36 | Rotation | YES. | ✅ Built (1/5/15/60 min, on track change, crossfade). |

## I. Plugin store
| # | Question | Answer | Status / follow-up |
|---|----------|--------|--------------------|
| 37 | Reviews | Hosted on the website too. Reviewed by the maintainer or approved moderators, marked **verified**. Unverified plugins installable with a warning and an agreement that the developer is not liable. Verification up to 1 week. | 🔬 Store design: verified vs community listings, moderator signing keys, liability notice. |
| 38 | Unsigned local plugins | Allowed for **all users**, not only dev mode, at their own risk. | 🔧 Today: local plugins need a one-time approval (`PluginTrust`), store refuses unsigned. Add an "unverified" install path with the warning. |
| 39 | Store location | `ZenQuantDev/nullwave-plugins` or the website; needs decision. | ❓ |
| 40 | Radio Browser out of process | Asked what Radio Browser is. It is a bundled plugin (`plugins/NullWave.Plugins.RadioBrowser`) that reads the public radio-browser.info directory. | ✅ No change: bundled plugins stay in process; only store plugins run in a child process. |

## J. Gamepad
| # | Question | Answer | Status / follow-up |
|---|----------|--------|--------------------|
| 41 | Controllers | GameSir Tegenaria Lite (wired; Switch/PC/Android/iOS). Gamepad should be a small extra. | 🔧 Test with it on PC (XInput mode). |
| 42 | TV mode | YES, later; similar to Spotify's fullscreen mode. | 🔬 v0.7.0 or later. |

## K. AI
| # | Question | Answer | Status / follow-up |
|---|----------|--------|--------------------|
| 43 | Local AI | Ollama with qwen3:8b and gemma3:4b; used rarely. | ✅ Test target for AI features. |
| 44 | Experimental | Yes, until properly developed and tested. | ✅ |

## L. Dev tooling
| # | Question | Answer | Status / follow-up |
|---|----------|--------|--------------------|
| 45 | `.mcp.json` | Yes. | ✅ Added `.mcp.json` (2026-12-07). |
| 46 | CI smoke test | Yes. | 🔧 Windows runner: start with `--dev`, open every page, check log. |
| 47 | Real downloads in tests | Yes. | 🔧 Read as permission to accept the Downloader Terms in throwaway test folders. Run locally/on request; GitHub runners are often bot-blocked by YouTube. |
| 48 | Linux | Laptop dual-boots Windows 11 and Fedora; tools installed later. Daily work on the PC. | ✅ Fedora is the Linux test target. |

## M. Quality
| # | Question | Answer | Status / follow-up |
|---|----------|--------|--------------------|
| 49 | Screen readers | Not considered; "we can add it". | 🔧 Basic: names on icon-only buttons (also helps tests and the dev `click` command). |
| 50 | Languages | Later: Georgian, German, Italian, French, Chinese (Simplified and Traditional), Korean, Japanese, Spanish. Maintainer can verify Georgian. Community translation. | 🔬 Community tools (Weblate, Crowdin) need a file format translators can use; today strings are C# dictionaries (`Locales.cs`). Free plans usually need an open-source licence (see 4). |
| 51 | Crash reports / usage stats | Crash reports always on, cannot be turned off. Usage always on, saved with the logs. Review what exists. | ✅ Today both are **local only**: crash report written to the Desktop and opened (`CrashHandler.cs`), actions logged (`NullActionLogger`). Local always-on is fine. Sending anything to the developer must stay opt-in (privacy policy, EU GDPR). Idea: "Report" button that opens a pre-filled GitHub issue with the redacted log. |
| 52 | Logo | Likes the placeholder; wants more detail, e.g. waves in the background. Wants research and help. | 🔬 Logo concepts as SVG for the maintainer to pick from; the final file stays the maintainer's task. |

## Still open from the morning report
1. ✅ Done: pairing asks "wants to pair" on the host with a 6-digit code shown on both screens; Allow within 60 s or nothing is saved (protocol v2).
2. Streaks start at 0 (no usable history). OK?
3. Dropped streak repair rule ("no freeze in last 7 days"). OK?
