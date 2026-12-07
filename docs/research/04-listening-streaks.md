# Listening Streaks: Design Research

Status: research and proposal. No application code changed.
Scope: listening only. Keeps people listening to music; no XP, levels, leaderboards or mascots.

## Decision

Approved in [DECISIONS.md](DECISIONS.md), item D4 (Phase 4). Ship the proposed rules in section 2 and 3:

- 04:00 local day boundary (section 2, Valid day and Rollover).
- 10 minutes of real active playback per valid day (section 2). Seeking does not count: time is wall-clock while the track is playing, not the playback `Position` used today (section 1).
- Streak shields and the weekly freeze (section 3), and the 24-hour repair window (section 3).
- Local stats hooks, so that real listening times can tune the thresholds later.

**To tune:** the 10-minute threshold and the shield rule are guesses until the stats hooks show real listening times. See DECISIONS.md open question 3, and open questions 1 and 7 below.

## 1. Current data

**What exists today**

- `Helpers/Time/ListeningStreaks.cs`: `ListeningStreaks.Compute(IEnumerable<DateTime> playedUtcDates, DateTime nowUtc, TimeZoneInfo? userZone)` returns `(Current, Longest)`. It converts each timestamp to a local date with `TimeZoneInfo.ConvertTimeFromUtc`, takes distinct days, and counts runs. It has no test file.
- `ViewModels/Profile/UserProfileViewModel.Stats.cs:88-93`: the only caller. Input is `allTracks.Where(t => t.LastPlayed.HasValue).Select(t => t.LastPlayed!.Value)`, `allTracks` being Music only (line 40).
- `Assets/Badges/badges.catalog.json:127-136`: a `streak` badge (`longestStreak >= 7`, Fire icon). `UserProfileViewModel.Stats.cs:131` exposes `longestStreak` as the metric.
- `ViewModels/Profile/UserProfileViewModel.Stats.cs:69`: `TotalListeningTime = sum(Duration * PlayCount)`. This is an estimate, not measured listening.
- `ViewModels/Profile/UserProfileViewModel.Commands.cs:143-150`: `BuildSharePayload()` (profile share). It includes TopTracks; I did not verify whether it carries any streak field.
- `Models/Settings/Preferences.cs:35`: `ScrobbleThreshold = 0.50f`. There is no streak setting.
- No `Streak`, `Achievement` or `Session` table exists. `PlaybackNavigator.RecordPlay` (`Services/Audio/PlaybackNavigator.cs:61`) only adds to an in-memory `_history` list, so it is not persisted.

**Play events: what is stored**

- There is no play-event table. Play data is two columns on `Tracks` (`Models/Records/TrackRecord.cs:28-29`): `PlayCount` (int) and `LastPlayed` (DateTime?, one value).
- `Services/Library/LibraryService.cs:349-359` `RecordPlay(Guid id)`: `PlayCount++`, `LastPlayed = DateTime.UtcNow`, then `_db.UpdateAsync(track)`.
- Timestamps are UTC. Migration 10 (`Services/Database/DatabaseService.Migrations.cs:100-112`) converted old local `LastPlayed` values to UTC. `UtcTime.AsUtc` (`Helpers/Time/UtcTime.cs`) treats Unspecified as UTC.
- Schema version is at least 11 (`Step(11, ...)` on line 62 adds `IsOffline`).

**Consequence (the key finding)**

`ListeningStreaks` sees one date per track: the date of its most recent play. A day disappears from the streak as soon as no track's `LastPlayed` lands on it. Example: play track X on Monday, play X again on Wednesday. Monday is gone, so a 2-day streak reads as broken. Today's streak number is therefore wrong, and it will undercount in almost every real listening pattern. The existing badge and the `longestStreak` value inherit the same error. The fix needs a per-day record (section 6).

**What counts as a play today**

- `ViewModels/Playback/PlayerViewModel.Playback.cs:546-550` (`CheckPlayRecorded`): a play is recorded once `elapsed >= Math.Min(30, duration * ScrobbleThreshold)`, where `elapsed = Position * duration`. `Position` is the playback fraction, so **seeking forward counts as listening**. Wall-clock time is not used. Paused time does not advance `Position`, but a seek to 50% does.
- `_playRecorded` is reset per track at line 100 (`_playRecorded = false`).
- Radio: `Playback.cs:102-111` starts the stream without a duration. `CheckPlayRecorded` returns early when `duration <= 0` (line 548), so radio does not record a play. This is inferred from the code path; I did not run it.
- Audiobooks are not excluded from `RecordPlay` (no MediaType check at line 550), but the scrobble path excludes them (line 525).

**Scrobble rule**

- `Services/Integration/ScrobbleRule.cs:16-21`: `duration > 30s` and `played >= min(duration * threshold, 240s)`. Matches Last.fm's documented rule (30 s floor, 50% or 4 minutes, whichever is first). Source: [Last.fm scrobbling docs](https://www.last.fm/api/scrobbling). Multiple third-party sources repeat this rule; the Last.fm page is the primary one.
- `PlayerViewModel.Playback.cs:522-538` (`TryScrobble`): runs on every position tick and fires once per track. It is compiled out in DEBUG builds (line 533). The timestamp is `_trackStartTime`.
- Scrobbling is a separate path (`TrackScrobbleRequested` event). The streak work must not reuse it or send anything through it.

**Time zone handling**

- `ListeningStreaks.Compute` defaults to `TimeZoneInfo.Local` and converts at read time. Because the zone is applied when the stats are computed, travelling to another zone changes past days retroactively.

## 2. Rules

**Valid day**

- Unit: a listening day is a local calendar date that starts at **04:00 local** (rollover). A play at 02:30 counts toward the previous day. Rationale: late-night listeners keep their streak; 04:00 is after most sessions end.
- A day is **valid** when qualifying listening time on that day reaches **10 minutes** (default, **to tune**). 15 minutes was considered; 10 is lower friction for a one-song-per-commute user. Open question 1.
- Qualifying listening time is measured by **wall-clock time while the track is actually playing**, using a monotonic stopwatch. It starts on play, stops on pause, stop, track end, or app quit. Seeks do not add time; only elapsed playback counts. This replaces the current `Position`-based rule for streaks only. The existing play count is not changed.
- Counts toward the day: Music, Audiobook, and Radio time (time in the stream while playing and not muted). Ads inside a radio stream cannot be detected reliably, so they count. Open question 3.
- Does not count: paused time, muted time (volume 0 or mute toggle), time with no audio output, and background time when the app has no active playback.
- Podcasts: no separate MediaType exists in the code I read. Treat as Audiobook until a type exists. Gap noted in section 10.

**Time zone**

- Store, per listening segment, the UTC epoch (ms) at start and end, plus the IANA zone ID at start and the computed **day key** (`yyyy-MM-dd`, local, rollover applied). Day key is computed at write time and never recomputed.
- Stats read day keys directly. Travel therefore does not rewrite history. A trip from UTC+1 to UTC-8 creates a new day key sequence from that moment on; past days keep their keys.
- The current streak is counted from the **day key of "now"** at the time of the read, using the current zone. A user who crosses a zone line may see "today" move, which is acceptable and matches the calendar they see.

**Rollover**

- Between 00:00 and 04:00 local, "today" for streak purposes is still the previous day key. A streak is not lost at midnight.
- The streak is **alive** if the most recent valid day key is today, or yesterday when today has no valid day yet. The streak is shown as 0 only after a full missed day key has passed.

## 3. Grace, freezes and recovery

**Proposal (v1)**

- **Weekly freeze**: one automatic freeze per ISO week (Mon-Sun, local). If a day key has no valid day and the week's freeze is unused, the freeze is applied silently and the streak continues. Freezes do not stack beyond one per week and cannot be bought.
- **Shield (earned)**: every 14 consecutive valid days grants one shield (**to tune**, open question 7). A shield covers a missed day and is used before the weekly freeze, so the weekly freeze is kept for a later week when both are available.
- Simplification: shields and weekly freezes are the **same mechanism** with a different source. One pool, max 2 held (1 weekly, 1 earned). Visible as a single count in the stats view.
- **Repair window (24 hours)**: if a streak breaks, the user can repair the missed day by listening validly during the 24 hours after that day's rollover ends. Repair is offered only once per streak and only if no freeze was used in the last 7 days.
- No time-limited "revive" offers, no paid freezes.

**Why these choices**

- Duolingo's freeze is bought in advance, auto-applied when a day is missed, and capped at two equipped ([Duolingo blog](https://blog.duolingo.com/how-duolingo-streak-builds-habit)). The same page says raising the cap to two increased daily active learners by +0.38%. That is a company claim, with no sample size given.
- The INSEAD work finds that an intact streak predicts continued behaviour, that the effect is stronger when users blame themselves for a break, and that it is attenuated when a broken streak can be repaired ([INSEAD knowledge summary](https://knowledge.insead.edu/marketing/consumer-streaks-are-motivating-key-keeping-them-alive); [INSEAD publication listing](https://www.insead.edu/faculty-research/publications/journal-articles/or-track-how-broken-streaks-affect-consumer)). This supports a repair path.
- A Psychology Today summary of the same line of work reports about 66% chose another exercise after an intact streak versus about 58% after a broken one ([Psychology Today](https://www.psychologytoday.com/us/blog/ulterior-motives/202306/how-broken-streaks-sap-motivation)). Effect size is small and the sample is not stated in the summary.
- Loss aversion is the proposed mechanism. The Duolingo page itself names it as the driver. Evidence is mostly from blogs and company material. Treat it as a plausible explanation, not a tested one.
- Counter-evidence: a Mobbin write-up of a streak-design study cites Lally's habit research as finding that a missed day "did not materially affect the habit formation process" ([Mobbin](https://mobbin.com/blog/streaks-are-about-losing-a-study-of-859-streak-designs)). I did not verify the primary source. The evidence on whether a break hurts is mixed.

**Annoyance risks (why this can backfire)**

- A streak that never breaks loses meaning. Keep freezes scarce.
- A user who breaks a long streak and sees "repair" may feel the app is pressuring them. Keep the repair offer quiet (in the stats view, not a banner).
- Overjustification: rewarding listening with badges can reduce intrinsic enjoyment. The original experiment used preschoolers and an expected award. Lepper, Greene and Nisbett (1973), J. Personality and Social Psychology 28:129-137 ([citation via typeset.io](https://typeset.io/pdf/undermining-children-s-intrinsic-interest-with-extrinsic-3qn44yqiou.pdf)). The effect is contested in later reviews. The design choice follows: no streak-based rewards, no unlocks, just a visible count.

## 4. Clock and offline edge cases

**Clock rules**

- Durations use a **monotonic** clock (Stopwatch). Wall-clock time is used only to assign a day key and to store the event timestamp.
- Each segment is stored with start and end UTC epoch ms. The day key is written once and is immutable.
- **Future events**: reject any event with start UTC more than **5 minutes** ahead of the current UTC. Hold it as "quarantined" and do not award a day. Re-check on next launch; discard if still in the future after 24 hours.
- **Clock set backwards**: the day key is computed from the stored key, not from a fresh clock read. A backward jump cannot award a day that is already awarded. Awards are idempotent: the day record is keyed by `(day_key)` and upsert keeps the first award.
- **Clock jumps forward** (more than one day): the streak sees missing days. Treat as ordinary missed days. The freeze and shield logic applies. Do not invent days.
- **NTP correction** (small jitter, under 5 minutes): no effect, since day keys are computed per segment and rollover is at 04:00.
- **DST**: day key is computed from local time at write time. Spring-forward gap (02:00-03:00 does not exist): map to 03:00 local. Fall-back repeat hour: the 04:00 rollover is far from the repeat, so no day is double counted. A DST change never moves a rollover across the 04:00 boundary.

**Offline**

- The streak is local-only, so there is no network queue. Offline listening is recorded as normal. Scrobbles have their own queue; do not mix them.
- Attribution: the day key comes from the segment start time captured at playback start, not from when the write happens. A listen started offline on Tuesday, saved on Thursday, belongs to Tuesday.
- If the app is closed mid-listen (crash, power loss), the open segment is closed at the last persisted heartbeat. Persist a heartbeat every 60 seconds; a crash loses at most 60 seconds of listening, which is an acceptable bias.

## 5. Milestones

Fixed list, no more:

- **Streak days**: 7, 30, 100, 365 (counted on valid days, current or longest).
- **Listening hours** (total valid listening, measured): 10, 50, 100, 500.

Reuse the existing `badges.catalog.json` rule shape (`metric`/`op`/`value`) rather than a new system. The existing `streak` badge (7 days) should be re-pointed to the new longest-streak value once the per-day data exists. Milestones are shown once, in the stats view. No push notification for milestones.

## 6. UI cues and settings

**Where the count appears**

- A fire icon with the day count next to the sidebar avatar, shown only on hover (D11; replaces the earlier "● 12" header cue). Hidden when the streak is 0.
- Optional flame icon, off by default to avoid a mascot-like feel. Use an existing icon from the app's icon set (existing `Fire` icon in `badges.catalog.json`).
- Stats view: current, longest, shields held, and the next milestone.
- Dot colour: an existing brush resource (`BrushAmber` is already used by the Veteran badge). Dot turns neutral when the day is not yet valid.

**Not included by default**

- No status bar item in v1 (I did not find a status bar component in the views I searched; see gaps).
- No OS notification. An opt-in "remind me before my day ends" can be added later, off by default. Push or OS notifications are not part of this design.

**Settings**

- One switch: "Show listening streak" (default on). Short explanation under it: "Counts days you listen to at least 10 minutes. Stored only on this device."
- A second switch for the optional end-of-day reminder, default off, only if the reminder is built later.
- Preferences field: add to `Models/Settings/Preferences.cs` alongside `ScrobbleThreshold`. Use the settings view's existing style classes; I did not inspect those classes, so this is a gap.

## 7. Privacy

- All streak data is local, in the same SQLite database as the library. No telemetry.
- Optional sharing only through the existing profile share (`BuildSharePayload`, `ProfileShareService`). A streak number is included only when the user ticks it for that share. Default off.
- Never sent to Last.fm, ListenBrainz or any scrobble plugin. The scrobble path (`TryScrobble`, `TrackScrobbleRequested`) must not read streak data.
- Export and delete: the streak table is included in the DB backup. Clearing history also clears streak days (open question 6).

## 8. Rule spec and tests

**Pseudocode**

```
// Accumulate listening, per segment, wall clock while playing
on PlaybackTick(dt_monotonic, state, mediaType, muted):
    if state == Playing and not muted and mediaType in {Music, Audiobook, Radio}:
        segment.playingSeconds += dt_monotonic
        segment.dayKey = segment.dayKey ?? DayKey(segment.startUtc, zone, rolloverHour=4)

on SegmentEnd(segment):
    if segment.startUtc > UtcNow + 5min: quarantine(segment); return
    write segment (idempotent on segment.id)
    day = dayTotals[segment.dayKey] += segment.playingSeconds

// Day validity
IsValid(day) = dayTotals[day] >= 600 seconds (10 min)

// Current streak, read time
today = DayKey(UtcNow, currentZone, 4)
cursor = IsValid(today) ? today : today - 1
freeze = weekly freeze available for ISO week of cursor
streak = 0
loop:
    if IsValid(cursor): streak += 1; cursor -= 1
    else if pool.TryUse(cursor):   // shield first, then weekly freeze, one per day
        cursor -= 1; streak += 0 (streak continues, day not counted)
    else break
return streak

// Shield grant
if consecutiveValidDays % 14 == 0 and pool.count < 2: pool.Add(Shield)

// Repair
if a streak just broke at day B and NowUtc <= end of day B + 24h and no freeze used in last 7 days and not already repaired this streak:
    offer repair for day B (valid on next valid listen)
```

**Test list**

1. Two plays of the same track on different days produce a 2-day streak (regression for the `LastPlayed` bug).
2. Play at 02:30 local counts toward the previous day key; play at 04:00 starts the new day.
3. 9 min 59 s of listening is invalid; 10 min is valid.
4. Seeking to 90% without playing adds no listening time.
5. Paused time and muted time add nothing.
6. Radio stream while playing adds time; radio not playing adds nothing.
7. Future-dated segment (+10 min) is quarantined and awards no day.
8. Clock set backwards by 2 days does not re-award an already awarded day.
9. Spring DST: a play at 02:30 on the gap day maps to 03:00 and is not lost.
10. Fall DST: 01:30 repeated hour produces one day key, not two.
11. Travel from UTC+1 to UTC-8: past day keys unchanged after reading in the new zone.
12. Offline segment started Tuesday, saved Thursday, counted on Tuesday.
13. Crash mid-segment: last heartbeat is the end point; at most 60 s lost.
14. Weekly freeze used once per ISO week; second missed day in the same week breaks the streak.
15. Shield earned at 14 valid days; pool never exceeds 2.
16. Repair offered once per break, and only within 24 hours.
17. Current streak 0 only after a full missed day key; streak alive during 00:00-04:00.
18. No streak data appears in any scrobble payload (Last.fm, ListenBrainz).
19. Milestone badge at 7 days re-points to new longest-streak value.

Unit tests can target a pure `DayKey` / `ComputeStreak` helper modelled on `ListeningStreaks.cs`, which already has the right shape. Add a test file; none exists today.

## 9. Open questions

1. Daily threshold: 10 min (proposed) or 15 min? Needs usage data NullWave does not yet collect. Consider a short A/B period.
2. Should muted listening count? Proposed no.
3. Radio ads: cannot be detected reliably. Accept counting them, or exclude radio from streaks entirely?
4. Podcasts: no separate MediaType found. Is one planned?
5. Should the existing `PlayCount`/`LastPlayed` be backfilled into day records? Only one date per track exists, so backfill would be incomplete. Proposed: start streaks from the day the feature ships, and say so in the UI.
6. Does "clear history" clear streak days?
7. Shield rule (every 14 days, max 2 held): is this too generous? Could be 21 days.
8. Whether to surface "repair" at all, given the mixed evidence in section 3.
9. Apple Activity rings: I could not verify how Apple counts streaks or treats rest days. The search returned only general ring information. Needs a narrower search before claiming Apple's behaviour.

## 10. Sources

Code (all paths under `C:/Users/Alex/Desktop/VS Code Projects/NullWave/`):

- `Helpers/Time/ListeningStreaks.cs`
- `Helpers/Time/UtcTime.cs`
- `ViewModels/Profile/UserProfileViewModel.Stats.cs` (lines 40-93, 131, 69)
- `ViewModels/Profile/UserProfileViewModel.Commands.cs` (143-150)
- `ViewModels/Playback/PlayerViewModel.Playback.cs` (60-135, 522-551)
- `Services/Integration/ScrobbleRule.cs`
- `Services/Library/LibraryService.cs` (349-359)
- `Services/Audio/PlaybackNavigator.cs` (61-69)
- `Services/Database/DatabaseService.Migrations.cs` (1-130)
- `Models/Records/TrackRecord.cs` (28-29, 53-92)
- `Models/Settings/Preferences.cs` (35)
- `Assets/Badges/badges.catalog.json` (127-136)

External:

- Last.fm scrobbling rules: https://www.last.fm/api/scrobbling (primary; 30 s floor, 50% or 4 min)
- Duolingo, how streaks build habit (freeze cap, +0.38%, +1.7%, 3.6x claims; no sample sizes): https://blog.duolingo.com/how-duolingo-streak-builds-habit
- Duolingo streak freeze mechanics (third-party summary, not verified against Duolingo): https://duolingoguides.com/tools/streak-calculator/
- INSEAD, consumer streaks: https://knowledge.insead.edu/marketing/consumer-streaks-are-motivating-key-keeping-them-alive
- INSEAD, broken streaks: https://www.insead.edu/faculty-research/publications/journal-articles/or-track-how-broken-streaks-affect-consumer
- Psychology Today, broken streaks sap motivation (66% vs 58%): https://www.psychologytoday.com/us/blog/ulterior-motives/202306/how-broken-streaks-sap-motivation
- Mobbin, streak designs (Lally citation, secondhand): https://mobbin.com/blog/streaks-are-about-losing-a-study-of-859-streak-designs
- Lepper, Greene, Nisbett (1973), overjustification (abstract and secondary citations; full text not read): https://typeset.io/pdf/undermining-children-s-intrinsic-interest-with-extrinsic-3qn44yqiou.pdf

Unverified or not found:

- Apple Watch streak and rest-day behaviour: search returned only ring basics. No Apple source for streak rules was found.
- "3 consecutive days" claim attributed to a 2025 Journal of Behavioral Decision Making paper: found only in a blog. Not used.
- Duolingo freeze cap rising to 5 after 100 days: third-party only. Not used.
- Duolingo revival event (30+ day streak, three lessons): a past promotion. Not used.

Gaps in the codebase search:

- No status bar component or Home header found by grep. Need a view-level check before placing the cue.
- Settings style classes not inspected.
- Whether `BuildSharePayload` includes streak fields not verified.
