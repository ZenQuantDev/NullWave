# Handoff (01-Jan-2027)

The one summary of the current state; other docs point here. Read this, then [PROJECT.md](PROJECT.md) (rules and decisions), then [ROADMAP.md](../ROADMAP.md) (all open work).
Branches: `main` (0.7.0, released 01-Jan-2027), `dev/v0.7.0` (kept for its history), `dev/v0.7.1` (18-Jan-2027) and `dev/v0.7.2` (about 31-Jan-2027), both finished, and `dev/v0.7.3` (12-Feb-2027), the only one that is worked on. Finished work is in [CHANGELOG.md](../CHANGELOG.md).
The docs were cleaned up on 23-Dec-2026: older records, diaries and full specs of built features are in git at commit `d6c77f2` (`git show d6c77f2:docs/<file>`).

## Progress at a glance (01-Jan-2027, evening)

**Done**

| What | Where |
|---|---|
| 0.7.0 is released, with the website | `main` |
| 0.7.1 "The Great Wave": finished, in pull request 37, on top of `main`, with its banner | `release/v0.7.1` |
| 0.7.2 "Impression, Sunrise": finished, waits for its turn | `dev/v0.7.2` |
| No more stalls during several downloads; adding, removing and undoing many songs is much faster; two security gaps closed | 0.7.1, 0.7.2 and 0.7.3 |
| A Spotify link finds the song and not a long mix | 0.7.1 (pull request 37) and 0.7.3 |
| Small fixes of part 3 of [PLAN-0.7.3.md](PLAN-0.7.3.md): download button on links, lyrics as `.lrc`, `.m3u`, readable messages, help for the phone and more | 0.7.3 |
| The same code written twice is there once (points 1, 2 and 4 to 7 of [CODE-STRUCTURE.md](CODE-STRUCTURE.md)) | 0.7.3 |
| One-click release: merge, then one approval | on `main` (pull request 36) |
| Every push is tested on Windows, Ubuntu, Fedora and Arch | GitHub |
| New website with seasons and scenes is public | `main` (pull request 38) |
| Banners for 0.7.1, 0.7.2 and 0.7.3 "The Starry Night" | `docs/screenshots/` |
| 17 plugin packages made, list signed | only on the owner's PC, `artifacts/` |

**Only `dev/v0.7.3` is worked on** (owner, 01-Jan-2027: no going back to the older branches). 0.7.1 and 0.7.2 get only their release steps.

**Started, not finished**

| What | What is missing |
|---|---|
| Website looks broken after an update, if the browser kept the old style file | repaired on `dev/v0.7.3` and in pull request 37; goes online with 0.7.1 |
| Plugins leave NullWave (0.7.3) | 0.7.1 released, then the list published, then `BundlePlugins` to `false` |
| Plays from the phone (3.11) | a Pano Scrobbler file from the owner |
| "Identify by sound" | the AcoustID **application** key |
| Full-screen player, recap, Spotify import, "A month ago" | the owner tries them, then they are shown to everyone |
| Same code in the song rows (point 8 of CODE-STRUCTURE) | measure scrolling before and after |
| Plugins can suggest songs, but the app never asks them (point 3) | the owner decides: use it or remove it |
| WinGet, [pull request 513610](https://github.com/microsoft/winget-pkgs/pull/513610) | Microsoft; then the README line and `WINGET_TOKEN` |
| Fedora and Arch checks | make them blocking after several green runs |

**Next, by date**

| When | Owner | Claude |
|---|---|---|
| now | copy `nullwave-store.key` and `artifacts/` to a second place | works on `dev/v0.7.3` only |
| before 10-Jan | tests 1 to 7 with `NullWave-0.7.1-Portable.zip` | asks first if they show a serious bug |
| 18-Jan | "Rebase and merge" pull request 37, approve, publish the plugin list | gives the commands, then takes the plugins out of 0.7.3 |
| before 31-Jan | tests of 0.7.2 ([TESTING.md](TESTING.md), part 9) | `release/v0.7.2` with banner and the Spotify link fix |
| before 12-Feb | tries the hidden features, `.m3u` in Samsung Music, the logo in the Fedora dock | shows the features, raises the version to 0.7.3, `release/v0.7.3` |
| if there is time | | sending songs to the phone over USB, first a small try (5.1) |

## Start here

**Now (01-Jan-2027): this is `dev/v0.7.3`,** made from `dev/v0.7.2`, for bug fixes and improvements overall (owner). The version still says 0.7.2. The owner starts each topic; the list: [PLAN-0.7.3.md](PLAN-0.7.3.md).
- **0.7.1 and 0.7.2 are finished and pushed (01-Jan-2027): no commits there any more** (owner). Both wait only for the owner's hand tests and their release. **0.7.1 is in pull request 37** (branch `release/v0.7.1`; it alone has the fix of the Spotify link, 0.7.3 has it too). The owner merges it, and approves the release on 18-Jan-2027. **The new website is online since 01-Jan-2027**, before 0.7.1 (pull request 38, with the plugin texts of 0.7.0); `release/v0.7.1` was put on top of it. Updating 0.7.0 to 0.7.1 was tried in Windows Sandbox, with the installer and with the update package: songs, playlist and settings stay. The owner's tests of 01-Jan-2027 were made on 0.7.3, not on 0.7.1. The 8 tests of 0.7.1 are in `docs/PLAN-0.7.1-FIXES.md` on `dev/v0.7.1`, those of 0.7.2 in [TESTING.md](TESTING.md), part 9. Banners for 0.7.1, 0.7.2 and 0.7.3 exist (`docs/screenshots/release-<version>.webp`). The one of 0.7.1 is in pull request 37; the one of 0.7.2, with the first lines of its release notes, goes into its release branch.
- **Done in 0.7.3 (01-Jan-2027, Windows laptop):**
  - The app no longer stalls for seconds during several downloads (cause and numbers: [PLAN-0.7.2.md](PLAN-0.7.2.md), "Seen in the log"). A download started with the play button was measured too: no hitch over 0.25 s.
  - The search for songs of a playlist file stops at once when YouTube blocks it; it could start a few more lookups. This also made `SongFinderTests.Five_failures...` unreliable.
  - `WallpaperAppearanceTests.Custom_wallpaper_source...` no longer fails when its picture is still being read.
  - Review of the above and a third speed round (numbers, causes and what was left alone: [PLAN-0.7.2.md](PLAN-0.7.2.md), "Speed, third round"): a link is looked up once instead of twice and with fewer questions; songs leave playlists and the playing list together; three faults in how the output of yt-dlp and ffmpeg is read.
  - Security check of the whole app: two gaps closed (pictures that claim a huge size, programs planted in the start folder), the rest found in order ([PLAN-0.7.2.md](PLAN-0.7.2.md), "Security check"). What is encrypted and what is not is in [SECURITY.md](../SECURITY.md).
  - The same code written twice is now there once (YouTube ids, sorting, colour picker, ffmpeg, writing small files, small helpers): about 360 lines less. What is open: [CODE-STRUCTURE.md](CODE-STRUCTURE.md).
  - A Spotify link takes the YouTube result that is about as long as the song; it took the first one, which can be a mix of 20 minutes. Your own transition is marked between the two songs ([guide 13](guides/13-own-transition.md)).
  - All small fixes of part 3 of [PLAN-0.7.3.md](PLAN-0.7.3.md) except 3.11 (waits for the owner's file from Pano). Looked at in a hidden Windows Sandbox; what is left to try is in that table.
  - Debug and Release build without warnings, all 3612 tests pass on Windows. Not run on Linux by hand.
  - Every push is also tested on Fedora and Arch in containers on GitHub (state: [PLAN-0.7.3.md](PLAN-0.7.3.md), part 2).
- **Everything that can go into 0.7.3, with the approved Docker checks, the dates of the three releases and the wish for a one-click release: [PLAN-0.7.3.md](PLAN-0.7.3.md).**
- **Next in 0.7.3, in this order:**
  1. Before 18-Jan-2027: the one-click release. Approved on 01-Jan-2027; the script and the workflow are on `dev/v0.7.3`. The branch `main` is allowed in the GitHub environment `release`. On `main` since 01-Jan-2027 (pull request 36; the run ended after `plan`, as it should). Next: the merge of pull request 37 ([PLAN-RELEASE.md](PLAN-RELEASE.md), task 4, step 6).
  2. On the Fedora laptop: try five downloads at once, and look at the gear instead of the logo in the dock (`tar.gz`).
  3. Owner decides: "Send to phone" straight over USB (a new feature, not looked into yet).
  4. Keep an eye on `SettingsViewBindingTests.A_painting_ends_the_slideshow...`: it failed once on 0.7.1 and the error was not written down. Save the output if it happens again.
- **Order of release stays 0.7.1, 0.7.2, 0.7.3:** the updater only offers higher numbers. Each branch moves onto `main` after the one before it is released.

**What goes where (owner, 25-Dec-2026):**

| Version | What | State |
|---|---|---|
| 0.7.0, `main` | nothing more | **released 01-Jan-2027**. The branch `dev/v0.7.0` stays, without new commits |
| 0.7.1, branch `dev/v0.7.1` | bug fixes and similar, and what is already built there | **finished**, release 18-Jan-2027 |
| 0.7.2, branch `dev/v0.7.2` | new features: the 14 in [NEXT-FEATURES.md](NEXT-FEATURES.md), records in [guides/](guides/README.md) | all 14 are built (26-Dec-2026, Windows laptop; the wallpapers only as code), most hidden behind `--dev`. Also built: free sources instead of Last.fm, and playlists from Spotify's data file (hidden). Then seven audits: 27 bugs fixed, a faster start, sidebar, song list and import, one font. Then the fixes of the owner's hand tests and a second speed round (remove, undo and sort thousands of songs). 3448 tests pass on Windows and Fedora, Debug and Release build without warnings on Fedora (27-Dec-2026); not tried by hand on Fedora. **All committed and pushed** (26 and 27-Dec-2026). Then a review on Fedora and the old bugs, 3523 tests pass on Fedora, version set to 0.7.2 (27-Dec-2026). What to check: [TESTING.md](TESTING.md), part 9. State and what comes next: [PLAN-0.7.2.md](PLAN-0.7.2.md) |

**What a new session does next:** nothing by itself. Ask the owner. **Review findings of 27-Dec-2026:** fixed; what is still open, and what can be done next, is in [PLAN-0.7.2.md](PLAN-0.7.2.md#review-on-fedora-27-dec-2026). Waiting are the owner's look at 0.7.2 ([PLAN-0.7.2.md](PLAN-0.7.2.md), "Waits for the owner") and what is listed under "Waiting for the owner".
**Known bugs:** the ones left open after 0.7.0 are fixed in 0.7.2 (27-Dec-2026), except a rare loud start of a crossfade on Linux that could not be reproduced. See [FEDORA-BUGS.md](FEDORA-BUGS.md).

**State.** 0.7.0 is released.
There is no 0.6.7. Schema 13 is in: no more database changes in 0.7.0. Debug and Release build with 0 warnings, 2619 tests pass (25-Dec-2026, Fedora).

**Code audit, 24-Dec-2026: finished.** The back end was read for bugs, then the fixes and the code around them twice more. The list, with what is left: [FEDORA-BUGS.md](FEDORA-BUGS.md), "Code audit of 24-Dec-2026".

| Part | State |
|---|---|
| First look, 35 bugs | fixed on Windows (`5844a49`, `826ceec`), read again on Fedora |
| Second and third look, 29 + 18 points | fixed on Fedora: library and data `664720f`, downloads and track editor `0f953a8`, playback `68bf42f` |
| Website, 8 small findings | the Windows session has merged the patch into its 0.7.1 work |
| Small points left open | listed in FEDORA-BUGS.md; fixed in 0.7.2 except one (27-Dec-2026). None stops the release |
| Windows, at `f498aa0` | tests, builds, "Wipe everything" and "Restart to update" are fine. One small gap found (FEDORA-BUGS, "Left open": a link that is still looked up); it only shows with `--dev`, and is fixed in 0.7.1 |
| Fourth look, 24-Dec-2026 evening | two small bugs fixed with tests on Fedora (shuffle, "Split into parts"), and two traps in the release plan (now in "For the next release" below) |
| Fifth look, 24-Dec-2026 night | the code behind the windows, read for the first time: four small bugs fixed (seek bar, "Add to playlist", one English text, a file name) |
| Sixth look, 24-Dec-2026 night | the settings pages and the view models: nine bugs fixed with tests. The worst: changing the language could switch automatic update checks off (0.6.6 has it too) |
| Packages of `f498aa0` on Linux x64 (Windows session, Ubuntu and Arch VMs) | AppImage, tar.gz, "Installed from", locked and reset keyring, no keyring at all, a SoundCloud set of 50, tray: all pass. Three small bugs found and fixed (FEDORA-BUGS, "Found in the VMs") |
| Packages of `3d82075` on Windows x64 | WinGet update from 0.6.6, installer, portable, installer without .NET: all pass in the Sandbox. **Found:** on a small screen the title bar was off the screen. Fixed afterwards (FEDORA-BUGS, "Found on Windows"), so look at it again with new packages |

Who does what: the Windows session has the website, the front end, `dev/v0.7.1` and all testing (owner, 24-Dec-2026: the PC is stronger, and it has the Sandbox and the VMs); the Fedora session has the back end and the docs of 0.7.0.

**Shown to everyone since 23-Dec-2026:** lyrics, plugin store, all audio features, track editor, command palette with online search. To see what users see: `--dev --release-view`.
**Still hidden in 0.7.0:** cover editor, splitting long mixes, cutting non-music parts, "Finish setting up" card, access levels for paired devices. 0.7.1 shows all but the last.

**0.7.0 was released on 01-Jan-2027:** `main` and tag `v0.7.0` at `26ea16f`, 46 files on the release page, banner in place. The website is public since the same day (below).
- **Keep the branch `dev/v0.7.0`:** its commits have new ids on `main`, and the older docs are in git only at `d6c77f2` on this branch.
- **For the next release** (all steps: [PLAN-RELEASE.md](PLAN-RELEASE.md)): CI on `release/<version>` has to be green in every check, CodeQL too, not only the test runs. "Rebase and merge" takes at most [100 commits](https://docs.github.com/en/repositories/creating-and-managing-repositories/repository-limits) and no merge commits;
  0.7.0 went `git switch -c release/v0.7.0 dev/v0.7.0`, `git rebase origin/main`, PR, then `git push origin release/v0.7.0:main` (GitHub shows the PR as merged). Never open the PR from a `dev/` branch: GitHub deletes the branch of a merged PR.
- **No tag by hand any more** (as soon as the new workflow is on `main`): the merge onto `main` builds a draft and waits for the owner: Actions > the run > Review deployments (within 30 days). The approval makes the tag, the release and the website public. Publish the draft by hand only if that last step fails. The approval comes from the environment `release`; a failed smoke walk stops the release.
- Never tried: updating to 0.7.0 with the built-in updater on Linux, a real ARM64 machine. The rehearsal of 25-Dec-2026 is in git (`git show 26ea16f:docs/HANDOFF.md`).
- If CI fails with "a different thread owns it" (`EmptiedKeyTests`, seen once): not an app bug, run the job again.

**0.7.1 (branch `dev/v0.7.1`, target about 18-Jan-2027; owner, 23-Dec-2026):** main topic **pairing**, for own devices and friends: plan, steps and ideas in [PAIRING.md](PAIRING.md) (parts may ship in 0.7.2 or 0.7.3).
**Deadline (owner, 24-Dec-2026): most features are finished by 04-Jan-2027.** After that the owner has no time for big work, so everything that needs them (trying the app, choosing designs, sign-ups, texts) comes before that day.
**Pairing stays hidden in 0.7.1** (owner, 01-Jan-2027): the release does not wait for it.
**New features go to 0.7.2** (owner, 25-Dec-2026; before that five of them were to be built hidden in the 0.7.1 branch): song history, sync, full-screen player, yearly recap, downloadable wallpapers, system notifications and eight more. Designs: [NEXT-FEATURES.md](NEXT-FEATURES.md); what was built: [guides/](guides/README.md); background: [FUTURE-DESIGN 27](FUTURE-DESIGN.md).
**New rule:** compact commits, at most 10-12 a day, urgent ones not counted ([PROJECT.md](PROJECT.md), "Standing rules").
State 25-Dec-2026, pushed, with the app code of 0.7.0 merged in (Debug and Release without warnings, 2727 tests pass on Windows and Fedora); the full list is in `ROADMAP.md`:
- Shown to everyone since 24-Dec-2026: cover editor, splitting long mixes, cutting non-music parts, "Finish setting up". Tried in the app by Claude, **not yet by the owner**; to hide one again, put `DevMode.ShowV07Features` back.
- New: convert songs and covers, genre and year from the song's own file, copied links offered by a button, "Other model" box, hints on empty pages (details in `CHANGELOG.md`).
- Plugin store takes every plugin kind except `Download` and `Search`. Packed again on 01-Jan-2027, without Deezer: 17 packages in `artifacts/store/`, the list with them in `artifacts/NullWave-plugins` (a clone; neither is in git, only on this PC, so copy them before cleaning up). **Signed on 01-Jan-2027 with the real key** (list serial 2, 19 entries, checked with the public key of the app). Publish after 0.7.1 is on `main`: the checker of 0.7.0 knows only radio plugins, and the website would not build with this list.
  MusicBrainz is there twice: 1.0.0 for NullWave 0.7.1, and 1.2.0, which needs plugin API 1.4 (0.7.2). Each NullWave takes the newest one it can run; all packages were installed with the code of 0.7.1 and of 0.7.3, signed with a throwaway key.
  15 packages are built from `43120b8` (`release/v0.7.1`), MusicBrainz 1.2.0 and Last.fm 1.0.1 from `96a914b`. The clone also has changes for its own checks: every plugin kind, and the checker from `main`.
  Publish them **together with 0.7.1, not before**: steps 3 to 6 in [plugins/store/README.md](../plugins/store/README.md). Never pack again: that changes the hashes.
- Pairing: steps 1, 2, 4 (remote) and 5a (send a list) built, still hidden behind `--dev` ([PAIRING.md](PAIRING.md)). Left before showing it: two real machines, Tailscale, Linux; then remove the switch in `DevicesViewModel` (`ShowAccess`, `ShowLinks`). Not started: step 3 (find devices) and 5b to 9.
- **Owner's list of 24-Dec-2026** ([OWNER-LIST-24-DEC.md](OWNER-LIST-24-DEC.md)): website scenes, dragging, sidebar order, settings, plugin page, API keys, local AI, fingerprints, artist photos, offline test. Built and tested by Claude, **not yet by the owner**.
  - Fingerprints: `SongIdentifier.AppKey` is empty, so "Identify by sound" is hidden. The owner registers NullWave at acoustid.org/new-application (free) and the key goes there. Never tried with the real service.
  - Tried on 01-Jan-2027 without the plugins in the package (code of 0.7.3): all 3612 tests pass, and each of the 16 packages starts in its own process (about 1 s, about 10 MB each; it ends after 3 minutes without work).
  - **They leave in 0.7.3** (owner, 01-Jan-2027), not earlier: 0.7.1 and 0.7.2 still come with them. Order: release 0.7.1, publish the list, then the switch on `dev/v0.7.3`.
  - Plugins leave the package with one switch: `BundlePlugins` in `NullWave.csproj` to `false`, **after** the signed list is published ([plugins/store/README.md](../plugins/store/README.md)). New users then get the "Choose your plugins" window.
- Better tags: genres from MusicBrainz as suggestions wait for the owner's numbers (Settings > Maintenance > Library health > Check).
**Not on top of `main` yet (01-Jan-2027).** `main` allows no merge commits. 0.7.1 moves as part of its release, 0.7.2 once after it: note the old tip, rebase, and at the end the difference to the old tip may hold only the files of the release.
Tried locally on 01-Jan-2027: it works, and all tests passed on Windows. That trial is out of date as soon as 0.7.1 gets its fixes, so do it again then. A force-push needs the owner's yes.
The owner approves the release by hand.

**Owner answers of 24-Dec-2026** (sync, phone, download button, full-screen player, bugs before a release): [PROJECT.md](PROJECT.md), "Owner answers of 24-Dec-2026".

**Waiting for the owner:**
- **0.7.1 and the fixes of 0.7.2** (27-Dec-2026): some fixes made on `dev/v0.7.2` are for bugs that 0.7.1 has too ("Sweep orphaned files" and "Repair paths" with a partly read library, "feat." in tags: [PLAN-0.7.2.md](PLAN-0.7.2.md#audit-of-the-five-commits-26-dec-2026)). Should they be ported, or does 0.7.1 ship without them?
- **0.7.2:** look at the finished features. What each one waits for: [PLAN-0.7.2.md](PLAN-0.7.2.md).
- **Copied links** (0.7.1): the Add box and Profile offer what you copied, and nothing is looked up before you press the button. `PRIVACY.md` says so. In 0.7.0 reading the clipboard does nothing.
- **Website:** public since 01-Jan-2027: <https://zenquantdev.github.io/NullWave/>, in the repository's "Website" field, confirmed in Google Search Console with a tag in `site/template.html` (keep it), `sitemap.xml` sent.
  Publish again after a change on `main`: run the Website workflow there with "publish". It refuses while the newest release is older than the source. Try a change first with `pwsh site/build.ps1 -Out site-out`.
  All 12 pages were checked live in Edge at 1366 and 384 px. Left: the owner reads the legal pages (`PRIVACY.md`, `DISCLAIMER.md`, `SECURITY.md`, `site/legal.body.html`); Google should have read the sitemap by about 04-Jan-2027; Bing Webmaster Tools;
  the `winget` command on the download page when the WinGet PR is merged. Not checked: Safari, real phones, a click on "Install in NullWave" in a browser.
- **Other stores** (Scoop, Copr, Chocolatey, AUR, Flathub): rules and steps are in [PUBLISHING.md](PUBLISHING.md). For Flathub the owner writes the manifest and the pull request, not an AI session. AUR needs an account; the corrected draft on `dev/v0.7.1` (`1abf11a`) was built and installed on Arch.
- WinGet PR https://github.com/microsoft/winget-pkgs/pull/513610: sent for 0.6.6, waits for a moderator. On 01-Jan-2027 a moderator asked for manifest schema 1.28.0; pushed the same day (`423cc52`), the new check was still open then (NullWave is not in the WinGet list yet, 01-Jan-2027). `winget.yml` skipped 0.7.0, because there is no token yet. After the merge: install line in README, then the
  `WINGET_TOKEN` secret (classic token, `public_repo`) so `winget.yml` can send later versions.
- Three playlists added 21-Dec 23:16-23:17 have to be added again.
- SignPath: put off by the owner on 23-Dec-2026 (it wants independent reviews of the project first).
- Banner credit line; a pinned Discussions post; ZenQuantCode must accept the write invitations on both repos.

**Test machines for Linux:** the Fedora laptop ([LINUX.md](LINUX.md)); Ubuntu (GNOME) and Arch (KDE) in Hyper-V on the owner's PC, `nw-ubuntu` and `nw-arch`, login in `%LOCALAPPDATA%\NullWaveVM\login.txt`; start them only when needed.

**Dependencies (checked 22-Dec-2026):** all current. Newer exist only for three packages of the .NET 11 generation (`System.Drawing.Common`,
`System.Security.Cryptography.ProtectedData`, `Microsoft.Extensions.TimeProvider.Testing`); they wait until NullWave moves from .NET 10.

## Already checked: do not do it again
- **Claude, 24-Dec-2026, Fedora, with all fixes of the audit:** Debug and Release without warnings, 2574 tests, smoke walk 77 steps with 0 failures (its pictures were not looked through).
  Volume, mute and pause during a crossfade, measured on a silent sound device after the second look.
- **Claude, 24-Dec-2026, Windows, `f498aa0`:** Debug and Release without warnings, 2574 tests; "Wipe everything" in Windows Sandbox while a song played: the copy in Documents has the library, the settings
  and the preferences, and NullWave starts as new. GitHub CI is green on Windows and Linux.
  Updating in the Sandbox with test builds that take updates from a local folder: "Restart to update" also while a download runs (all three answers), a test version offered and taken back. About names a Portable.zip copy correctly.
  WinGet in the Sandbox, 0.6.6 to 0.7.0: works, the data stays. With local manifests and the packages of 23-Dec-2026, like the Portable.zip check.
- **Claude, 23-Dec-2026, Fedora 45 laptop:** tar.gz and AppImage, update from 0.6.6, radio, sound settings (measured, not heard), MPRIS, downloads, lyrics, palette, track editor, winter pictures, file rights;
  the plugin store from its real address (install, play, remove SomaFM and laut.fm).
  Pairing over Wi-Fi with the laptop as host and the PC as guest (same code on both, no firewall change needed). Details and what was not tried: [FEDORA-BUGS.md](FEDORA-BUGS.md).
- **Owner, 23-Dec-2026:** update from 0.6.5 to 0.6.6 in the app, equalizer, Wipe everything.
- **Claude, 23-Dec-2026, packages of the release rehearsal** (this PC and Windows Sandbox without .NET and VLC; `tools/sandbox/Test-Sandbox.ps1`): install 0.6.6 and update to 0.7.0 (songs, settings,
  language kept; backup made; schema 13), delta package gives the same 400 files as the full one, clean install, all 77 smoke steps, Framework installer fetches .NET, uninstall (app, shortcuts and
  link handler gone, music data stays), `nullwave://` link with the app closed and open, pairing PC and Sandbox (same code, Deny, used invite refused).
  Not tried: the download of the update from GitHub inside the app, the approve step, arm64, the Sandbox joining the PC.
- **Owner, 22-Dec-2026, real library:** schema 13 with its backup, songs to the last second, gapless, network drive, menu bar, close question and continuing downloads,
  failed downloads list, tray and its menu, Send to phone on the S25, duplicates by sound, artist folders, Albums and Artists, save queue, lyrics from the file,
  AI models, `ai:` search, mood mix, city search, setup again, test versions switch, cover editor, keep awake, Import M3U and YouTube messages, Download on Add,
  Auto-play next, undo of removed songs, audiobook import, Russian.
- **Code read by two sessions, 22-Dec-2026:** nearly everything in Services, ViewModels, Helpers, windows, dialogs, controls, bundled plugins and tools.
  Not read: some window layouts. Read again only what changes from here.
- **Test run that aborted now and then, with a crash report on the desktop:** fixed 23-Dec-2026. The timer in `LibraryService.OnLibraryChanged` ran while the headless tests swapped the app. It now stops when there is no app, and
  tests no longer install the crash handler (`App.RegisterAntiCrashSystem`), checked with a test that crashed on purpose. A report on the desktop now always comes from the real app: take it seriously.
- **False alarms:** the support bundle does redact private data (`SettingsViewModel.BuildDiagnosticsText`); a playlist that "closed halfway" was only waiting for the close question.
- **Reviewed and left as is:** commands without a button in `LibraryViewModel` (FocusSearch, SortByLastPlayed, FilterBySource) and `FileBrowserViewModel` (ShowThisPc);
  no connect-time guard in `UrlGuard` (reason in the file); `LoudnessScanner` measures files without a result again on each scan (`shortcut:` comment in the code).

## Not checked by anyone yet
- Settings > Integrations in true black, and an outside author on a card in the running app (needs an outside plugin).
- Linux: the tray and its menu (GNOME shows no tray icons without an extension; starting NullWave again brings the window back); the dock icon of the 0.7.0 AppImage, by eye.
- Owner, 24-Dec-2026: there is no ARM64 machine and no SignPath licence. ARM64 was started on GitHub's machines only: playing a song, the installer and the AppImage are not tried. SignPath stays untested. A USB stick is there for the test below.
- The tray menu while Windows is in light mode; a real USB stick; a screen reader; Ollama in Docker; LM Studio.
- Updating: the check against GitHub itself; AppImage, Flatpak and AUR copies naming their install source; Velopack with SignPath.
- Plugin store: an update from the real list (there is no newer version yet).
- WinGet: arm64, the real WinGet source (after the PR is merged), `winget.yml` itself.
- On screen: the logo egg in December, the `Null` playlist cover, the pin-limit message, density modes in the dark theme.
- Known and left: after a language change with Settings open, "Check all dependencies" stays cut off until Settings is opened again; the colour names in Appearance too (right after a restart).

## Good to know when changing code
- **Tray:** since Avalonia 12 an icon must be in `TrayIcon.Icons` of the application (`TrayService`). `WindowsTrayMenu` takes the right click from Avalonia's message
  window (message `WM_USER + 1024`): **check it after each Avalonia update**; if it changed, Avalonia's own menu shows. Linux uses the same `TrayService.Entries`.
- **Closing:** `MainWindow.Closing.cs`, `DownloadQueueStore` (`download-queue.json`), `PlayerViewModel.PlaysFinishedDownloads`. A Windows shutdown does not ask.
  yt-dlp ends with the app through `ChildProcessJob` on Windows; Linux has no such safety net after a crash.
- **Library:** merges and removals go through one ordered queue (`MainViewModel.QueueLibraryChange`, `PlaylistService.ApplyLibraryChanges`); `LibraryService.SaveAll`
  saves a run in one transaction; `DatabaseService.CopyIfValid` is the one way to write a backup; `DownloadService.ActiveJobs` changes only under `_jobsLock`.
- **Schema 13:** `ContentHash`, `Fingerprint`, `AcoustId`, `MbRecordingId`, `TrackKey.For`. 0.7.0 and 0.7.1 neither fill nor read them; 0.7.2 fills `ContentHash` ([guide 15](guides/15-song-keys.md)). 0.6.6 opens such a library with a
  warning and refuses to restore a backup made from it. The marker for the backup before an upgrade includes the schema version.
- **Playback:** `--file-caching=200` keeps the end of songs (`AudioSettings.EngineArgs`; numbers in PLANS.md); `CheckCrossfadeLaterAsync` times gapless;
  `EdgeSilence` skips silence; pauses inside an album are kept (`PlaybackNavigator.PeekNext`); `PlayerViewModel.StopsAtEnd` is "Auto-play next".
- **AI:** `LocalAIService.ConfigureModels` and `PickInstalled` choose the model, `AiCandidates` the songs it sees; list and measurements in FUTURE-DESIGN 25e.
- **Weather:** `CitySearch` and `SettingsViewModel.Location.cs`; coordinates typed in earlier keep working; `WeatherService` keeps them with the cached weather.
- **One way to do it:** `DurationFormatter.Format` (song length), `LocalizationService.TrackCount` and `TrackWordConverter` ("N tracks"), `ImageLoad.Upright`,
  `PlaylistService.CreateFrom` (new playlist, one save), `ImportTally` (import messages), `FoldPanel` (folding), `RecycleBin` (`.trash` folder on drives that are not fixed).
- **Speed (0.7.2):** `KeptList`/`KeptRow` (rows of long lists are used again; styles in a row use the class `selected`, not `ListBoxItem:selected`), `KeptPages` (pages stay in the window: call `Show`, do not set `Content`),
  `SidebarRows.Sync` (changes only the rows that differ; never clear and refill), `RefreshPace` (many library changes in a row). Numbers: [PLAN-0.7.2.md](PLAN-0.7.2.md#speed-26-dec-2026).
- **Font:** no file names a font; the default is the packed Inter (`OneFontTests`).
- **Lyrics parser:** `plugins/NullWave.Plugins.Lrclib/LrcText.cs`, compiled into the app too.

## Plugin index repo `ZenQuantDev/NullWave-plugins`
- Public, SHA-256 object format (`actions/checkout` does not work; the workflows fetch by hand). `main` is protected: PR and the check `validate` required, owner bypass.
- CI `verify` runs `verify-index` from `ZenQuantDev/NullWave` at `dev/v0.7.0`: switch it to `main` now that 0.7.0 is out, then make it required.
- `plugins.json` has SomaFM and laut.fm 1.0.0 since 23-Dec-2026, signed by the owner (`serial` 1). Do not pack them again: the hashes are in the list. The clone with the zips is in
  `artifacts/` on the owner's PC, not in git. Steps for the next plugin or version (owner only, the key stays on the owner's PC): `plugins/store/README.md`.

## WinGet and AUR
- Manifests and the Sandbox test command: `packaging/winget/README.md`; the x64 Sandbox test passed 21-Dec-2026. The `..\winget-pkgs\Tools` clone is kept for later tests.
- AUR draft: `packaging/aur/`, for 0.6.6. The package must write the `install-source` file; About can say "System package" only from 0.7.0.
