# NullWave Project State

- Updated: 10-Dec-2026
- Branch: dev/v0.6.6, committed by topic on 10-Dec, not pushed
- Local build/test: 1413/1413 green
- Smoke test on real dev data: 78 steps, 0 failures (`dotnet run --project tools/NullWave.DevMcp -- --smoke`)

## Where v0.6.6 stands

v0.6.6 carries all three plans: plugins, wallpaper and audio. R3-R14 stay in v0.7.0.

| State | Item |
| --- | --- |
| ✅ | Plugin steps 1-4 and 3b (12 bundled providers, host API, lyrics, playlist import and discovery kinds) |
| ✅ | Wallpaper W1-W8 (album art, accent from music, recent images, high contrast, auto, readability, looks) |
| ✅ | Audio: equal-power crossfade, 10-band equalizer, ReplayGain, output device, mono |
| ✅ | Keyboard, gamepad, media keys, proxy, pairing, streaks, queue and details redesign, lyrics panel |
| ✅ | Audit fixes (scrobble backlog, export names, audio file types, audiobook crossfade, finished songs not counted as skips) |
| ✅ | 10-Dec style fixes: Russian headers, queue alignment, wallpaper card, tooltips, missing art, lengths of imported tracks |
| ✅ | 10-Dec review fixes: a locked image no longer breaks look export, look import lists only what it applies, Reset appearance turns off accent-from-music and weather scenes |
| 🟡 | Hand tests: most boxes ticked. Open: see below |
| ✅ | Thread error on cover change/reset, title clean-up and file sync; ListenBrainz load failure |
| 📋 | Plugin steps 5, 6, 7 |
| ❓ | Loudness scanner and near-gapless: not built; decide to do or move to v0.7 |

## Hand tests still open (docs/V0.6.6-MANUAL-TESTS.md)

- Card layout (wallpaper card at both window sizes)
- High contrast
- Recent images (marked as partly passed; the × button is fixed now, run it again)
- All 8 items under "Audit fixes"
- All items under "10-Dec fixes"

## Next actions

1. Run the open hand tests with a fresh build.
2. Fix the known issues below.
3. Finish v0.6.6 code:
   - plugin step 5: failed-plugin rows, zip install, load/unload one plugin, Reload, Open plugins folder
   - unverified plugin install with a warning (D13)
   - thumbnail format and size settings
   - aria2c status and install help
   - accessible names on icon-only buttons
   - run the smoke test in CI (it exists locally); 5k/10k library speed check
4. Plugin steps 6 and 7. Needs the maintainer: index repository, signing key, NuGet account.
5. Release checks: gamepad on a real pad, Fedora run, pairing between two PCs, clean-machine install,
   `release.yml` smoke run, upstream SDL licence texts, release name.

## Known issues (from a real-library log, 10-Dec; not fixed)

- Tag lookup keeps calling Last.fm after hundreds of HTTP 403 answers; it should stop and say why.
- "Title - Artist (Lyrics)" uploads get title and artist swapped.
- One playlist download ended with "no output file found" although yt-dlp reported success.
- `DownloadManagerView` logs a `RetryCommand` binding warning for every row.

## Known deferred items

- Sidebar section customization
- True two-layer filter crossfade
- MotionScale preference
- Stagger/follow-through/peak-end delight layer
- Ctrl+K command palette
- Notifications phase
- Factory reset
