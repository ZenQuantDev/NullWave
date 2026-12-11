# Settings cleanup plan (v0.6.6)

Status: done (committed on dev/v0.6.6). Kept as the record of why.
Design pages: plan https://claude.ai/artifact/QkPiHRSUtn7ibdqHb7ut8D, reviewed plan https://claude.ai/artifact/G6qoWdHVdpETn2yKuBEEJJ

## Done before this plan (uncommitted, verified)
- Plugin fixes + step 3b: 12 new bundled plugins (LM Studio, llama.cpp, Jan, KoboldCpp, AccuWeather, WeatherAPI, Open-Meteo, MET Norway, ListenBrainz, Libre.fm, MusicBrainz, Deezer). Only Open-Meteo and MusicBrainz on by default (`enabledByDefault`).
- Provider Routing moved from Integrations to General.
- Last check: build 0 warnings / 0 errors, `dotnet test tests/NullWave.Tests` 1009/1009.

## Findings (checked in code)
- `Preferences.AutoFetchMetadata` has no reader. Automatic lookups start in 4 places:
  - track added: `MainViewModel.Integration.cs` `Input.TrackAdded` -> `_enrichment.EnrichAsync`
  - playlist download: same file, `onTrackReady` -> `EnrichAsync`
  - startup: `StartPluginDependentWork` -> `BackfillAsync`, only when `AutoGenerateMoodPlaylist` is on (hidden coupling)
  - cover art: `DownloadService` -> `AlbumArtService.GetArtPathAsync` -> `TryLastFmAsync`
- Manual backfills: Maintenance "Clear thumbnails" and "Force metadata re-sync" (`MainViewModel.Maintenance.cs`).
- On-demand lookups (stay on): artist info in track details (`TrackDetailViewModel` ~393), pasted Last.fm URL (`MetadataService.FetchLastFmUrlAsync`).
- `UseLocalAI` is real: Mood Mix uses AI ranking vs tags only (`MainViewModel.Integration.cs:758`).
- Start/Stop AI button (`ToggleAIServiceAsync`) only sets a label and pauses the health ping.
- Concurrent downloads control in Audio, Downloads and onboarding (one pref).
- Scrobbling spread over: General switch (`ScrobbleToLastFm`, gates all scrobblers), Last.fm account block in API Keys, routing.
- Mislabels: "AI Metadata Cleaning" (`AutoCleanMetadata`, rule-based), Smart weather banner (OpenWeather only), `Settings_PageDesc_Audio` mentions scrobbling, Last.fm-only texts (Force re-sync, Help), Ollama-only Smart Features text, Download Model shown for backends that cannot pull.
- Other duplicates: backups in two Maintenance sections, data/logs folder + restore DB in Help and Maintenance, Experimental vs Force All (both only feed `ShowAdvancedFeatures`).

## Plan
1. Switch "Automatic online lookups" (same pref `AutoFetchMetadata`):
   - off: `EnrichAsync` returns early; `BackfillAsync(manual: false)` returns early; `TryLastFmAsync` skips.
   - Maintenance buttons call `BackfillAsync(manual: true)`.
   - startup backfill moved out of the Mood Mix branch; Mood Mix still starts after it.
   - switching on starts one backfill.
   - source thumbnails, embedded tags, on-demand lookups unaffected.
2. General tab card "Metadata and scrobbling": lookups switch, scrobbling switch, threshold, list of enabled scrobble services with status + Connect/Disconnect (Last.fm account block moved here from API Keys; keys stay in API Keys; ListenBrainz links to its token setting). Provider Routing right below. Existing styles: `section-label`, `settings-card`, `help-btn`, primary/ghost buttons.
3. "Use local inference" -> "Use AI for Mood Mix". Start/Stop -> "Check connection". Hide Download Model when the backend cannot pull.
4. Wording fixes listed above, EN + RU. Onboarding uses the same title/text.
5. Duplicates: remove concurrent downloads from Audio; merge backup sections; trim Help copies.
6. Docs: PRIVACY.md, ARCHITECTURE/tracker notes.

## Checks
- Before and after: build, `dotnet test tests/NullWave.Tests`, app run with scratch `NULLWAVE_HOME` and a log scan for ERR/WRN.
- New tests: off skips enrichment, on runs it, manual backfill runs either way; EN/RU locale test.

## Decisions (2026-12-06)
- Keep "Experimental features" in General; move "Force all features" to Dev Tools.
- Move Auto-play next and Skip penalty to Audio; Download on add to Downloads.
- App launch allowed for checks (scratch `NULLWAVE_HOME`).
- Work split: back-end gate + tests, settings UI + locales, then docs and a final review.

## Progress
- Item 1 (lookups gate): done by back-end agent. 5 new tests in `tests/NullWave.Tests/AutoFetchMetadataTests.cs`; build clean, 1014/1014.
- Items 2-5 (settings UI + locales): done. Build clean, 1014/1014, app start log clean. Stale strings fixed (weather help, experimental-hidden text, AI ready text). Start/Stop is now `CheckAIConnectionAsync`.
- Known small gaps: Download Model visibility refreshes only on AI status change (not on routing change); 16px empty gap in the scrobble card when no extra scrobbler is enabled.
- P2P research: done, see `docs/P2P-RESEARCH.md` (no network P2P code exists yet; identity, signed badges, share strings only).

## Next: dev tooling (approved 2026-12-06, in this order)
1. Headless view tests (Avalonia.Headless.XUnit): render every settings tab, fail on binding errors.
2. `--dev`: route Avalonia binding errors to the Serilog log so log scans catch them.
3. Dev control channel, only with `--dev`/`NULLWAVE_DEV=1`: current-user-only named pipe, JSON commands: state, navigate, get/set_setting (no secrets), import_url, play/pause/next/seek, search/list_tracks, invoke (command by name), click/scroll (AutomationId), screenshot (PNG), logs, wait_idle. Destructive commands only with a scratch NULLWAVE_HOME.
4. Startup flags: `--home <dir>`, `--page <Page[/Tab]>`, `--seed N`, `--screenshot <png> --exit`.
5. `tools/NullWave.DevMcp`: stdio MCP server (ModelContextProtocol C# SDK) forwarding to the pipe; dev-only, not shipped.

## Dev tooling progress (2026-12-06)
- Items 1-2 done: `tests/NullWave.Tests/SettingsViewBindingTests.cs` (15 tests, headless, every settings tab + onboarding); `Helpers/Logging/AvaloniaBindingLogSink.cs` logs `[Binding]` warnings in dev mode (verified live; LogToTrace does not replace it).
- Items 3-4 done: `Services/DevControl/*`, `Helpers/DevMode.cs`, `docs/DEV-CONTROL.md`, 24 tests. Live-tested: all commands, `--home/--page/--seed/--screenshot/--exit`. Build clean, 1053/1053.
- Item 5 done: `tools/NullWave.DevMcp` (ModelContextProtocol 2.4.1, 26 tools incl. `launch`), `tests/NullWave.Tests/DevMcpPipeClientTests.cs` (4 tests). Live-tested over stdio MCP. Docs: `docs/DEV-CONTROL.md` "MCP server". 1057/1057.
- Found by the binding sink (pre-existing; no longer in the code when checked on 2026-12-11): `TrackListView.axaml:176/223` and `PlaylistsView.axaml:245/274` bind `Player.CurrentTrack.Id` while nothing plays (null), 10 `[Binding]` warnings per run.

## Overnight run rules (maintainer, 2026-12-07)
- Scope: everything decided in `docs/research/DECISIONS.md`, in order: Phase 2 proxy, Phase 3 P2P foundation, Phase 4 streaks, Phase 6 plugin store, Phase 7 wallpapers, then gamepad (D8). The website (D6) is out of scope.
- On a failed phase: keep its changes, write the problem here, continue with the next phase if it does not depend on it.
- Allowed: small real downloads from `docs/TEST-LINKS.md` into a scratch `NULLWAVE_HOME`; new MIT/Apache/BSD NuGet packages that the decisions name (listed in the report).
- No commits or pushes.
- When all phases are done and verified: `shutdown /s /t 600` (cancel with `shutdown /a`).
- Power: switched to the "Power saver" plan at 01:10 for the night. At wrap-up (03:50) restore Balanced: `powercfg /setactive 381b4222-f694-41f0-9685-ff5bb260df2e`. The maintainer's own `shutdown /s /t 10800` fires at about 04:04; no extra shutdown needed.

## Morning report (night of 2026-12-07)
Nothing is committed. Final build: 0 errors, 0 warnings, 1239/1239 tests. Work finished about 02:10.

| Phase | State | Not verified / missing |
|-------|-------|------------------------|
| 1 Keyboard | Done | Space and seek with real audio; "Open keymap file" click |
| 2 Proxy | Done | A real working or authenticated proxy; LibVLC playback ignores the proxy |
| 3 P2P groundwork | Done | Two real PCs, Linux, firewall prompt; no reconnect after pairing |
| 4 Streaks | Done | Audible playback end to end, radio buffering |
| 6 Plugin store | Core only | No key, index repo or download UI (see `docs/PLUGIN-STORE.md`) |
| 7 Wallpapers | Done, catalog core only | No catalog repo; crossfade and on-track-change not watched live |
| Gamepad | Done, off by default | No physical controller; Linux/ARM64 at runtime; the new "Enter plays the focused row" has no test or live run |

Fixed by review: plugin HTTP redirects now stay inside `allowedDomains` (test `A_redirect_is_followed_only_to_an_allowed_host`).
Checked, not a bug: window close is ignored while the first-run or "What's new" dialog is open; without them the app exits cleanly.
New package: BouncyCastle.Cryptography 2.6.2 and ppy.SDL3-CS 2026.1002.1.
Real downloads NOT tested: the app first asks to accept the Downloader Terms, and that acceptance is yours to give. The radio-mix test link correctly opened the "import the mix?" dialog.
Also before release: compare the two hand-written licence texts for SDL and SDL3-CS in `LICENSES/components` with upstream.

### Please decide
1. Pairing: add a "Allow this device?" prompt with a matching code on both screens? Today whoever sees the invite first can pair. (Recommended: yes)
2. Streaks start at 0 (no usable history), so an old "On a Streak" badge can disappear. OK?
3. Streak repair rule "no freeze used in the last 7 days" was dropped, because with it repair could never apply. OK?
4. The 52 questions in `docs/OPEN-QUESTIONS.md`.
5. May I accept the Downloader Terms in throwaway test folders, so real downloads can be tested?
