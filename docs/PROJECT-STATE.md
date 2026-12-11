# NullWave Project State

- Updated: 11-Dec-2026
- Branch: dev/v0.6.6, committed by topic on 10-Dec, not pushed
- Local build/test: 1459/1459 green; the 11-Dec fixes are not committed yet (see [OVERNIGHT-LOG.md](OVERNIGHT-LOG.md))
- Smoke test on real dev data: 78 steps; the only failures are MusicBrainz refusing requests (503)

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
2. Decide about the Last.fm key (below), then commit the 11-Dec fixes.
3. Finish v0.6.6 code:
   - plugin step 5: failed-plugin rows, zip install, load/unload one plugin, Reload
   - unverified plugin install with a warning (D13): not built unattended, it loosens a security check
   - thumbnail format and size settings: first say which thumbnail (the saved cover, or the one in the audio file)
   - watch the new smoke step in CI once (added as non-blocking)
4. Plugin steps 6 and 7. Needs the maintainer: index repository, signing key, NuGet account.
5. Release checks: gamepad on a real pad, Fedora run, pairing between two PCs, clean-machine install,
   `release.yml` smoke run, upstream SDL licence texts, release name.

## Known issues

Fixed on 11-Dec (smoke run: 78 steps, 0 failures, no binding warnings):

- Last.fm lookups pause after 5 refusals in a row and log the reason. Scrobbling is left alone.
- A download that succeeds without leaving a file is tried once more. The cause was not found: the same video
  downloaded fine later.
- Trailing emoji are removed from titles.
- "Nothing selected" binding warnings, and the Retry button warning on download rows (the button itself was not
  pressed: no test produces a failed row).

Still open:

- **The Last.fm API key is refused: "Pro Required - the owner of this API key must have an active Pro subscription".**
  Lookups now fall back to the next free source. Still to decide: keep Last.fm as a choice or remove it.
- "Song - Artist (Lyrics)" uploads are unswapped only when the library already has another song by that artist.
  Tracks imported earlier are not rewritten.
- One wallpaper test (`Prune_wallpaper_cache_keeps_only_the_active_wallpaper`) failed once in five runs, then passed 20 in a
  row. Cause unknown; it uses the shared art cache folder.
- MusicBrainz answered 503 on every launch late on 11-Dec, even with a 4-track library; cause not found (perhaps
  this connection was limited after many launches). While paused (15 minutes) its details and covers fail. Try again
  from a cold start.
- `SpaceKeyTests` failed once in about 20 full runs; cause unknown.
- With 10,000 tracks start-up stays at about 2 s and paging under 0.2 s. Scrolling was not measured.

## Known deferred items

- Sidebar section customization
- True two-layer filter crossfade
- MotionScale preference
- Stagger/follow-through/peak-end delight layer
- Ctrl+K command palette
- Notifications phase
- Factory reset
