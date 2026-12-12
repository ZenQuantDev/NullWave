# Overnight log, 2026-12-11

Started 00:30. Wrap up by 05:30 (the maintainer shuts the PC down about 06:00).

Rules: no commits or pushes, no installs or system settings, never open `.env` or touch keys, no destructive
actions on real data, skip Last.fm (its key now needs Pro) and Spotify. Problems too big for tonight are written
down here.

## Plan

1. Last.fm refused: fall back to a free metadata source.
2. Account tab path; flaky wallpaper test.
3. Open items from the docs (PROJECT-STATE "Next actions", OPEN-QUESTIONS 🔧 rows), tested.
4. Hand tests in V0.6.6-MANUAL-TESTS.md that can be driven through the dev channel.
5. Review of older features and fixes.

## Done

- Last.fm refused: lookups now move to the next free source (MusicBrainz). Tested (1427/1427).
- Four read-only review agents sent: audio/playback, wallpaper/appearance, plugins/panels, library/download.
- Plugins/panels review: 6 findings, all confirmed in code and fixed, tests being run: proxy password with `#/?`,
  ListenBrainz offline at start lost listens, failed artist lookup cached until restart, queue moved the wrong
  copy of a song, Radio Browser lost when two mirrors hang, no lyrics line when opened while paused.
- Account tab: path now has the full card width, button below.
- Flaky test: repeating the run to catch it.
- Wallpaper review: 8 findings, all fixed (music accent lost on track change and theme change, stale picture decode,
  "Custom" chip with no image, near-5 MB look file not importable, Auto label and Auto weather at start, Reset
  appearance slider). Building and testing next.
- Audio/playback review: 8 findings, all fixed (auto-advance stuck after picking a song mid-crossfade, playlist
  restarting after a queued song, repeating auto-queue, Repeat One with crossfade, finished audiobook chapters,
  pause mid-crossfade losing the play count, very short songs with crossfade, missing file leaving the old song
  playing). Need build, tests and a live check.
- Radio Browser: `nl1` and `at1` mirrors no longer resolve; replaced by `fi1`.
- Library review: 8 findings, all fixed; two had tests at this point, the other six got theirs later (reimport stealing another track's file, restore losing journal
  data, Remove duplicates dropping playlist places and merging different recordings, names differing only in marks
  treated as one, Force clean titles cutting again, export overwriting a playlist file, M3U matching "Love" to
  "Love of My Life", old databases skipping two migrations).
- Build clean, 1438/1438, smoke 78 steps with 0 failures (about 01:00).
- Seen, not changed: MusicBrainz answered some lookups with 503 or timed out (8 s). Cause not found: it also happened
  with a 4-track library. Failed tracks are retried at the next start.

## Resumed 02:05

- Speed: 5k and 10k tracks start in about 2 s, pages switch in under 0.2 s. Only the seeding command froze the
  screen. Scrolling not measured.
- Screen readers: icon-only buttons take their tooltip as the name; 11 without a tooltip got a name.
- Smoke test added to CI (Windows, non-blocking until seen to pass; not run on GitHub).
- aria2c status line in Settings > Downloads. Account tab path checked on screen.
- "Open plugins folder" button; the Integrations header wraps when narrow.
- **Language change was broken:** XAML text did not refresh (Avalonia 12 wants the "Item" notification), and the
  refresh cleared dropdowns and saved the empty value (audio format/quality, AI models, compose mode). Fixed, with a
  test per settings tab. If you switched language in your own install, check those settings once.
  The dev settings match tonight's first backup.
- The dropdown overwrite happens without the language fix too, so it was an older bug.
- Added tests for the other six library fixes; each fails when its fix is removed.
- Live playback run on generated files (crossfade 3 s): auto-advance, picking a song mid-fade, pause mid-fade and
  Repeat One behave. A missing file now also resets the position.
- Final: 1458/1458 tests. Smoke: 78 steps; one failure per run from MusicBrainz 503. Dev `prefs.json` is identical
  to tonight's first backup.
- Flaky tests: `SpaceKeyTests.Only_menus_and_dropdowns_keep_space` failed once in about 20 runs, cause unknown (so
  did the wallpaper cache test earlier). Neither reproduced.

## Left for you

- Questions: which thumbnail should the format/size setting change? Build the unverified plugin install (it loosens a
  security check)?
- Plugin step 5 beyond the folder button (needs load/unload at runtime).
- Hand tests in V0.6.6-MANUAL-TESTS.md; none were ticked.
- Not tried in the running app: queue move/drag with duplicates, audiobook
  chapters, wallpaper fixes, Remove duplicates on a real library, lyrics while paused. Nothing was judged by ear.
- Nothing is committed.

## Last checks

- Live: a queued song inside a playlist plays next, then the playlist goes on (Alpha, queued Delta, Bravo, Charlie).
- Track changes made on a worker thread reach bound rows without errors (test added), so Remove duplicates is safe.
- 1459/1459 tests.

## Finished about 03:00
