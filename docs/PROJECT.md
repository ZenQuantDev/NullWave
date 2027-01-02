# Decisions and rules

> The maintainer's decisions that still apply, with the reason where it matters. Cleaned up on 23-Dec-2026.
> Current state and next steps: [HANDOFF.md](HANDOFF.md). Open work: [ROADMAP.md](../ROADMAP.md). Written designs: [FUTURE-DESIGN.md](FUTURE-DESIGN.md).
> Older versions of this file (0.6.6 diary, 52 questions of 07-Dec-2026, phase reports) are in git at commit `d6c77f2`.

- [Standing rules](#standing-rules)
- [Releases and names](#releases-and-names)
- [Product decisions](#product-decisions)
- [Owner answers of 24-Dec-2026](#owner-answers-of-24-dec-2026)
- [Decisions D1 to D16](#decisions-d1-to-d16)
- [Decided, do not redo](#decided-do-not-redo)
- [Known and left as is](#known-and-left-as-is)
- [Architecture constants](#architecture-constants)
- [Release and verification protocol](#release-and-verification-protocol)
- [Parking lot](#parking-lot)

## Standing rules

- No commit or push until the maintainer says so; no AI attribution lines.
  **Compact commits, at most 10-12 a day** (owner, 26-Dec-2026; before that 15 per session). Important commits are not counted, but only urgent ones qualify. Merge commits count, the day is the owner's local day. So put related fixes, their tests and docs into one commit. At the limit, wait for the next day or ask. Pushed commits are not rewritten to get the number down.
  Push with the GitHub CLI login if the credential manager hangs
  (command in `CLAUDE.md`). Docs go along with the change they belong to; an important docs correction may be committed by itself (owner, 24-Dec-2026).
- Design choices are the owner's: suggest two or three ways and let them choose what to keep, change or drop.
- Never open `.env` or touch API keys, the real data folders or the private store key. Do not kill the maintainer's running NullWave.
- Everything built for a later release stays hidden behind `DevMode.ShowFutureFeatures` until it is tested (`ShowV07Features` now covers only access levels and links of paired devices). Nothing is unhidden before the maintainer has tested it.
- Do not change the look of the main window. Layouts must adapt to the window size.
- A user plugin never replaces or changes a built-in plugin and gets no built-in API keys.
- No public betas. NullWave is described openly as AI assisted.
- Keyless free providers are the default; keyed ones are opt-in.
- Windows and Linux only: no macOS (no hardware, no money). No paid code signing.
- Every idea needs a written spec before work starts.
- The maintainer ticks [TESTING.md](TESTING.md) and [HOME-TESTS.md](HOME-TESTS.md); do not tick boxes for them.
- Docs dates are DD-Mon-YYYY; time in code is UTC (`DateTime.Now` is banned by analyzer RS0030).

**Contributors:** only the maintainer should author commits. Dependabot PRs are not merged directly (the bot would become the commit author): apply the bump as a normal
commit and close the PR. The one early exception (gitleaks-action 3.0.0) stays. A second GitHub account must commit with the same author e-mail so GitHub counts it as the
same person; it also needs write access and goes through pull requests like any other change.

**Working rules**

1. One change at a time: failing test, fix, full test run.
2. No `FIX:`/`SAFETY:` comment without a test that fails without it. Comments and docs never claim behaviour the code lacks.
3. No destructive test unless the data folder is provably temporary (sandbox-home guard). Database tests share one collection so they never run in parallel against one file.
4. Verify, then claim: say what was not run or not seen.
5. Docs are code: the docs-truth tests check version agreement and the network-host list. No test counts in user docs.

## Releases and names

- How a release is made: [PLAN-RELEASE.md](PLAN-RELEASE.md). The merge onto `main` builds it, the owner's approval publishes it together with the website.
- The git tag is plain (`v0.7.0`) and is made by that approval. The GitHub release title adds a name: `NullWave v0.7.0 - "Name"`.
- **Major** releases (0.5.0 Blue Orchid, 0.6.0 Oxeye Daisy, 0.7.0 Christmas Rose) are named after a **flower**, and the flower also gives the signature edition its colors.
- **Minor** releases (0.7.1, 0.7.2 ...) are named after a **painting** (the wallpapers already in the app: Starry Night, The Great Wave, Impression Sunrise, Starry Rhone, The Fighting
  Temeraire, Earthrise). Topic words like "Foundations" or "Launch Readiness" are not names; 0.6.6 and older keep theirs in the history.
- Order: 0.7.0 (released 01-Jan-2027), 0.7.1 (18-Jan-2027) bug fixes and optimizations, 0.7.2 (31-Jan-2027) new features, 0.7.3 (12-Feb-2027) improvements, 0.8.0 phone server (Subsonic), then song recognition ([ROADMAP](../ROADMAP.md)).
  Changed by the owner on 24-Dec-2026: the server comes before recognition, because the phone is where they listen most.

## Product decisions

**Sources and library**
- Source ranking: 1 YouTube, 2 SoundCloud, then Archive.org for audiobooks and songs not found elsewhere; other sources exist so users have the choice. Local files are the core: NullWave
  turns online songs into local files and sorts them every way possible, "a local Spotify with more functions".
- The library is the source of truth for title and artist: a file with both swapped is repaired from the library, never copied into it.
- Metadata: MusicBrainz is the default source, with Wikipedia as a free fallback. Deezer was removed in 0.7.2 because of its terms (owner, 26-Dec-2026). **Last.fm** stays an optional plugin, off by default and never the default source: since
  1 Dec 2026 its lookups and new API keys need Last.fm Pro; a key made before still sends plays for free. Tags and similar artists come from ListenBrainz (no key), artist photos from Wikipedia.
- Better tags (22-Dec-2026, moved to 0.7.1 on 23-Dec-2026): measure first, then decide; better tags for existing features, no new smart playlists yet; genre and year only as tags, no new columns.
  Reason: smart playlists are often the same or hold 2-5 tracks, because tracks carry too little genre, mood and year.
- Track identity: AcoustID lookup is opt-in with a plain explanation (what is sent, to whom, when). Only file and download recognition is promised; microphone mode is an experiment.
  Schema in 0.7.0 (done), working feature after 0.8.0.
- Wipe everything wipes everything, without exceptions; songs go to the Recycle Bin, never a hard delete.

**Interface**
- Settings have no reset per tab: one master reset is better. No global hotkeys.
- Sidebar: no full redesign, at most 6 pins. Colours of Favorites, Recently Added and sources stay different on purpose.
- The Christmas Rose theme has no snow, particles or extra animation, so old hardware is fine. TrueBlack keeps its black surfaces and takes only the accent.
- Subsonic server: 0.8.0, without accounts (one generated key per device). Portable mode and Discord Rich Presence were dropped from 0.7.0 and are not planned now.
- TV mode (a full-screen player like Spotify's): built for 0.7.2, still hidden. The gamepad stays a small extra.
- Languages, later: Georgian, German, Italian, French, Chinese (Simplified and Traditional), Korean, Japanese, Spanish, through community translation. The maintainer can verify Georgian.

**Plugins and store** ([PLUGINS.md](PLUGINS.md))
- The index is the raw file in the index repository only, no jsDelivr copy. Update checks are off by default. Since 24-Dec-2026 the store takes every plugin kind except `Download` and `Search` (NullWave 0.7.0 takes radio only).
- The app downloads only signed packages; the private key stays on the maintainer's PC.

**Website and signing**
- `github.io` address, built from `site/` in this repository, docs pages reuse `GUIDE.md`. No custom domain.
- SignPath (free signing) was put off by the owner on 23-Dec-2026: it wants independent reviews of the project first.
- Release banners: Claude draws two or three, the owner chooses; no generated images ([FUTURE-DESIGN 5b](FUTURE-DESIGN.md)).

## Owner answers of 24-Dec-2026

**The idea in one line.** As comfortable as a paid music service, but free and for everyone: a link from YouTube becomes a song with the right name, cover and tags, in your own library.
In public texts, no brand names or logos of others as advertising (see [DISCLAIMER.md](../DISCLAIMER.md)).

**Who it is for.** First the owner and a few friends, but anyone should be able to use it. The goal is fun, not income; a Ko-fi link is possible, not needed. News goes to Reddit and the owner's
social media, nothing else. Nobody tests releases beforehand, so the checks by Claude and CI matter more.

**How it is used.** About 600 songs, mostly from YouTube. The owner listens mostly **on the phone**, with files copied from NullWave (Samsung Music; Quick Share or cable), and on the PC while playing games. Most used: adding and cleaning up songs,
playing, playlists. Audiobooks are not used by the owner, but stay.

| Topic | Decision |
|---|---|
| Bug found shortly before a release | Critical: fix it; move the date only if the time is too short. Small: write it down, fix it in the next version |
| Time between releases | Two weeks is fine, three weeks to a month is fine too |
| ARM64 | Test on GitHub's ARM64 machines if that works. If not, publish the files and say that they are not tested |
| Names of 0.7.1, 0.7.2 and 0.7.3 | "The Great Wave", "Impression, Sunrise", "The Starry Night". Their banners show the painting with the sound line (owner, 01-Jan-2027) |
| Pairing ideas | All five are wanted: rescue, guest pass, mixtape, our mix, chain playlist |
| Copied link | Offer it by itself ("Add this link?"), with a switch to turn it off. It must be safe: only web links, never other copied text, nothing sent before the click, nothing in the log |
| Sync | The user chooses what and how. All details: [PAIRING.md](PAIRING.md), "Sync: owner's rules" |
| Phone (0.8.0) | Wanted, at home and outside. The phone may change favorites and play counts. The server also runs from the tray |
| Smaller files for the phone | Yes, but ask the user first |
| Download button on a song | Yes. Today only a failed download can be tried again |
| Full-screen player | Yes, like Spotify's; the same thing as TV mode |
| Built ahead, hidden | Sync, full-screen player, yearly recap, downloadable wallpapers and system notifications. **Changed on 25-Dec-2026:** not in the 0.7.1 branch but in 0.7.2, like all new features ([NEXT-FEATURES](NEXT-FEATURES.md)). All built on 26-Dec-2026; wallpapers only as code ([PLAN-0.7.2](PLAN-0.7.2.md)) |
| What goes where (25-Dec-2026) | 0.7.0 is released, `dev/v0.7.0` is closed. Bug fixes and similar go to 0.7.1, new features to 0.7.2 |
| Older branches (01-Jan-2027) | Only `dev/v0.7.3` is worked on. 0.7.1 and 0.7.2 get only their release steps; a serious bug found in them is discussed with the owner first |
| Pairing in 0.7.1 (01-Jan-2027) | Stays hidden; the release does not wait for it |
| Old branches (01-Jan-2027) | Cleaned up on the PC and on GitHub when everything is finished, not before |
| Song history | NullWave may save (from 0.7.2) which songs are played, only on the PC, with a switch to turn it off and a button to clear it, in its own table (26-Dec-2026). The yearly recap needs it |
| New features, answers of 26-Dec-2026 | All proposals in [NEXT-FEATURES](NEXT-FEATURES.md) are used. Full-screen player: cover and lyrics |
| Yearly recap | Yes, made only on the PC |
| Languages | Georgian first, then other common ones. Made and checked by the community; AI alone is not enough of a check |
| Demo of the app | A GIF or short video for README, website and Reddit; Claude helps to make it |

Nothing to do: accents in the light theme look right, window resizing is no longer a problem.

## Decisions D1 to D16

Background: [RESEARCH.md](RESEARCH.md).

| # | Area | Decision |
|---|------|----------|
| D1 | Keyboard | Single-letter shortcuts (N, P, M) stay on by default, with a switch that turns them off (WCAG 2.1.4). `keymap.json` is user-editable. |
| D2 | Plugin store | Index on GitHub. Store plugins run in an isolated child process that talks over stdin/stdout. Signed with **Ed25519** (`BouncyCastle.Cryptography`; .NET 10 has no standalone Ed25519 type). App identity and profile signing stay ECDSA P-256. |
| D3 | Wallpapers | A small default set is bundled so first run works offline (since 23-Dec-2026 10 images with the winter set, at most 5 MB), with licence and attribution per image. The full catalog would be a runtime download, cached on disk. No catalog repository exists yet. |
| D4 | Streaks | A day starts at 04:00 local, 10 minutes of real active playback count. Changed 18-Dec-2026: one automatic freeze per ISO week, plus one shield banked at every 30 days in a row (held: 1 at most). The 14-day shield and the repair window are gone. The 10 minutes are a guess until real listening times show better. |
| D5 | P2P | TLS 1.3 with full certificate hash pinning, QR code pairing, signed profile payloads, no share links in logs. `SslStream`, QUIC or an MIT/Apache-2.0 library. **SIPSorcery is excluded** because of its BDS/geographic licence rider. |
| D6 | Website | Replaced: built as plain HTML from the repository's markdown (`site/build.ps1`), not with Astro. |
| D7 | Proxy | Proxy passwords live in the OS keystore, never in preferences. One proxy configuration for all app HTTP, playlist enumeration and yt-dlp. Default "System". |
| D8 | Gamepad | `ppy.SDL3-CS` (MIT) with neutral button prompts, off by default, Windows and Linux. |
| D9 | Commits | Split by topic, merge to `main` by pull request. |
| D10 | Source priority | See "Sources and library" above. |
| D11 | Streak display | In the Profile only; on the home page a fire icon by the avatar, hidden until hovered. "Streak at risk" notice opt-in, off by default. |
| D12 | Space key | Space always plays/pauses, except while typing in a text box. |
| D13 | Plugins for everyone | Any user may install unverified plugins after a warning and a no-liability agreement; verified plugins are reviewed (up to 1 week) by the maintainer or approved moderators. Bundled plugins stay in process. The agreement text is not built. |
| D14 | Diagnostics | Crash reports and usage logs are always on and **local**. Anything sent to the developer stays opt-in. |
| D15 | P2P order | **Changed 23-Dec-2026:** reconnect, remote and sending first, library sync later ([PAIRING.md](PAIRING.md)). It should also work across the internet, not only on the LAN. Phone library sync later, without a NullWave phone app. |
| D16 | Media keys | OS media controls on by default, no setting: Windows SMTC over raw COM, Linux MPRIS2 via `Tmds.DBus.Protocol`. Any failure logs one warning. |

Seven security fixes came before them (P1 to P7: proxy password in the keystore, proxy for playlists, no share link in the log, share switch respected, badge key not on the command
line, no machine-derived key, full key hash as trust value). All done; tests in `Phase0SecurityTests.cs`.

## Decided, do not redo

- **In-place file organising** (rename or move originals) is not built on purpose: the rule "originals are immutable under export and organize" forbids it until the Files-browser write path
  ships with consent, a retained backup and a journal. The track editor always writes new files next to the original.
- **Native OS toasts** were built on 26-Dec-2026 for 0.7.2, hidden ([guide 05](guides/05-system-notifications.md)). A click on one and Linux are not tried yet. Before that they were left out on purpose.
- A written `keymap.json` keeps its own shortcut list (it cannot tell an old default from a key the user removed; delete the file to get new defaults).
- Plugins are registered when all have started (the slowest, about 1 s, delays providers; fixing it needs registering from several threads).
- Track links `nullwave://.../track/...` can be copied only with the off-by-default sharing switch, and opening one shows a "not supported" message.
- The wallpaper catalog needs no per-redirect check (https only and a pinned SHA-256; only the hidden "Download more" calls it).
- The database and wipe code keep their similar-looking copy steps: each differs, and this is data-safety code.
- Wiping a custom data folder removes NullWave-named folders whole, `downloads` included.
- The command palette does not open while Onboarding is open: that is the modal dialog, not a bug.
- "Review" changes title and artist in files only if the tag-writing setting allows; the album is kept in the library only.
- A preview shows "LIVE STREAM" in the player bar because it plays like radio. YouTube previews ask for m4a first: the webm address answers 403 to the player.
- `LibraryService.Add` returns `false` for a track whose file is missing: a track with no file would make a dead row.
- `LastPlayed` of 0.6.4 libraries stays local time on purpose: converting twice would shift correct values.

## Known and left as is

- An authenticated **geo proxy password** is on the yt-dlp command line (yt-dlp has no variable for it). Fix when needed: pass the options on stdin with `--config-locations -`.
- Plugins that ship with NullWave and ones installed from a folder run inside the app with its rights. Store plugins run in a separate process, confined on Windows; on Linux they only have
  the separate process ([research 13](RESEARCH.md#13-plugin-sandboxing-analysis-and-plan-12-dec-2026)).
- **MusicBrainz** often answers 503: its shared limit (`X-RateLimit-Zone: global` or `search-shed`, `Retry-After: 1`), whatever the client sends. The plugin asks up to five times, about a second apart (0.7.2); after that the song counts as not known.
- "Song - Artist (Lyrics)" uploads are unswapped only when the library already has another song by that artist. Tracks imported earlier are not rewritten.
- "Roses" stayed at 0:00 after an import: not reproduced, needs a fresh log from a failing import.
- `LocalTagCache` may be stale on FAT's 2 s timestamps.
- High contrast only hides the wallpaper; NullWave keeps its own colours. Real support = a palette from the system colours.
- Opening Profile or Settings the first time takes 0.3 to 0.5 s in a dev build (XAML load and JIT). Start-up with 10,000 tracks is about 2 s.
- Headless UI tests are order-dependent on Linux CI. `SpaceKeyTests` and `Prune_wallpaper_cache_keeps_only_the_active_wallpaper` failed once in many runs and passed on rerun:
  if one fails again, run with `--logger trx` and read the message before changing anything.
- A running Debug `NullWave` blocks any Debug build; `dotnet build-server shutdown` gets past a hang at "Restore".

## Architecture constants

Change only by explicit decision.

### Invariants

- UTC everywhere in code; local-time APIs are banned at compile time.
- User-owned files are never hard-deleted: recycle/trash for explicit removal, orphans folder for sweeps.
- **Originals are immutable under export and organize**: those operations work on copies only. Tag writes are governed separately by `TagWriteMode`; `Always` is an explicit opt-in
  permitting tag writes to any existing file, including files outside the managed library. In-place _structural_ changes to external originals (rename, move, overwrite) remain
  forbidden until the Files-browser write path ships with consent, a retained backup, and a journal entry.
- Consent gates every download and every package install; consent is single-flight and checked before any database insert.
- Keys never live in the repo or git history; OS-protected store, otherwise only in memory for the session; unknown or newer key formats open read-only and are never quarantined.
- Tests run only against sandbox data folders.
- Imports default to Keep in place; Copy is opt-in; Move is unimplemented (it ships only after undo exists).
- Mix/list links are decided by the user once, with an option to remember the choice; they are never guessed.
- Tag-write default is Downloads only.
- The file-operation journal is an audit log until undo ships; no comment may claim undo.
- Everything NullWave stores is under the user data dir: encrypted keys, audit journal, library database, managed downloads (with orphans subfolder), art cache, three log channels.
  `NULLWAVE_HOME` relocates the whole dir for dev runs and tests.

### File sizes (advisory)

ViewModel and Service 300 lines, View 200, code-behind 50. Split when a clear responsibility boundary improves comprehension, not only to satisfy a line count.

## Release and verification protocol

1. CI green on Windows and Ubuntu; zero unexplained skipped tests. Merge to `main` only then.
2. Feature freeze before a release: fixes only. Version bumps happen only in release commits.
3. Clean-machine pass on at least one machine without your data: onboarding, first import, first consented download, first export, radio, audiobook resume, update check.
4. Release notes describe only what shipped; unverified claims are cut.
5. Published tags and artifacts are immutable; fixes ship as the next version.
6. CHANGELOG, README and ROADMAP agree with the code.

The steps for the current release are in [HANDOFF.md](HANDOFF.md).

## Parking lot

Not planned. Every idea keeps its smallest first version so it can be picked up without re-scoping.

| Idea | Smallest first version | Fit |
| --- | --- | --- |
| Library Doctor (the single tools exist in Settings > Maintenance; missing is one page for all) | One screen listing dead paths, duplicates, zero durations, inconsistent names, garbled tags; dry-run, fix, undo; reuses existing maintenance tools | Very high |
| Tag mojibake rescue | Detect mis-decoded ID3 text and offer a re-decode preview | High |
| Waveform seek bar (today only the track editor shows a real one; the seek bar draws a decorative wave) | Precompute peaks offline; render inside the seek bar | Med-High |
| Library reorganization with undo | Dry-run preview with template paths; the audit journal gains its first consumer | Med |
| Harmonic queue from tags | Read existing key/BPM tags and queue compatible tracks; no analysis engine; avoid AGPL libraries | Med |
| Campfire (LAN shared queue) | On top of pairing ([PAIRING.md](PAIRING.md), FUTURE-DESIGN 15) | Med |
| "Report a problem" button (does not exist yet; today: Help > Export support bundle and the GitHub page) | Opens a pre-filled GitHub issue with the redacted log | Med |
| One icon style for everything | An option in Appearance that gives every icon and similar button the same style, accent tile or coloured | Med |
| Surer artist biography (the Wikipedia fallback is built) | Match the artist through MusicBrainz, so a namesake is not shown | Med |
| Pairing without copy and paste | Find devices on the local network, then compare the 6-digit code. Needs a protocol change (the invite's secret token is what protects the code today) | Med |
| Now-playing facts card | Text-only year/origin from public metadata | Low-Med |
| Stem separation | Offline, batch, experimental, off by default; not real-time | Low |
