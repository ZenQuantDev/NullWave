# Plan for 0.7.3 (01-Jan-2027)

Everything that can go into 0.7.3, in one list. The owner picks; only the three releases, part 1 and Docker (part 2) are decided. Collected from ROADMAP, HANDOFF, PLAN-0.7.2, UX-REVIEW, TESTING, RESEARCH and the code.

Size: **S** small, **M** medium, **L** large. These are estimates, nothing was measured.

## Already in 0.7.3

The small fixes of part 3, and before them ([PLAN-0.7.2.md](PLAN-0.7.2.md), "Speed, third round" and "Security check"): no stalls during several downloads, songs added and removed much faster, two security gaps closed, and small bugs. An overview of everything: [HANDOFF.md](HANDOFF.md), "Progress at a glance".

## Three releases (decided by the owner, 01-Jan-2027)

| Version | Date | What goes in |
|---|---|---|
| 0.7.1 | 18-Jan-2027 | big bug fixes and optimizations only |
| 0.7.2 | about 31-Jan-2027 | the new features that are built ([PLAN-0.7.2.md](PLAN-0.7.2.md)) |
| 0.7.3 | 12-Feb-2027 | this list |

- **0.7.1 and 0.7.2 are finished and pushed (01-Jan-2027).** Work goes on only here. This branch already has all code of both: a trial merge of `dev/v0.7.1`, with this branch winning, changes nothing.
- After each release the next branch moves onto `main`.

**Releasing with one click** (owner, 01-Jan-2027; to be prepared later, before 18-Jan). **Built, and on `main` since 01-Jan-2027:** the merge of a new version onto `main` checks it, builds it and waits; the owner's approval makes the release, the tag and the website public. Design and open steps: [PLAN-RELEASE.md](PLAN-RELEASE.md).

**Answers of the owner (01-Jan-2027):**
- First the small fixes (part 3) and cleaning up the code: all doubles of [CODE-STRUCTURE.md](CODE-STRUCTURE.md). Done on 01-Jan-2027: 1, 2 and 4 to 7. Then plays from the phone (3.11); the owner's biggest annoyance is the sync between phone and PC.
- NullWave is mainly for the owner, but open to anyone with the same problem. No friends use it yet. Nothing is removed.
- The phone server stays planned for 0.8.0, because others may use another player.
- Banners for 0.7.1, 0.7.2 and 0.7.3 are made: the painting with the sound line (the owner chose it from three drafts).
- 0.7.2 is called "Impression, Sunrise" (Monet), 0.7.3 "The Starry Night" (van Gogh); the owner left the painting names to us.
- The recap, the import of Spotify's file and the full-screen player are shown to everyone in 0.7.3, after the owner has tried them (part 4), not in 0.7.1.
- The i3 laptop hangs in a Windows update and is no test machine for now.
- The signed plugin packages were lost and are packed again and signed.

## 1. Before the release

| # | What | Who | Size |
|---|---|---|---|
| 1.1 | Hand tests: [TESTING.md](TESTING.md), part 9, "Check these first" | owner | S |
| 1.2 | Old laptop (i3): start time, memory, five downloads, 30 minutes of music. Folder `Desktop\NullWave-i3`. **Not possible now** (it hangs in a Windows update) | owner | S |
| 1.3 | Plugin store: 17 packages without Deezer are packed and listed (01-Jan-2027, [HANDOFF.md](HANDOFF.md)). Signed. Left: publish with 0.7.1, then take the plugins out of the package (`BundlePlugins`) in 0.7.3 (owner, 01-Jan-2027) | owner publishes, then Claude | S |
| 1.4 | Version number, changelog in plain words, release notes. The name and the banner are done | Claude | S |
| 1.5 | Move onto `main` by pull request, all checks green | Claude, after a yes | M |
| 1.6 | Fedora: five downloads at once (the tests now run in a container, part 2) | owner | S |

## 2. Docker for testing (approved by the owner, 01-Jan-2027)

**Why:** testing on Linux should need less hand work. Today GitHub tests Windows and Ubuntu; Fedora is tested by hand, Arch in a virtual machine.

**What:** after every push GitHub also builds NullWave in a Fedora and an Arch container, runs all tests, and opens every page on a virtual screen (the smoke walk that exists, `tools/NullWave.DevMcp -- --smoke --scratch`).

**Approaches:** on GitHub (chosen: nothing to install, runs by itself); Docker on the owner's PC (needs WSL and Docker, and the PC has two Linux virtual machines already); NullWave itself in Docker for users (no: sound, tray, media keys and keyring do not belong in a container).

**Limits:** no sound, tray, media keys, keyring or look. Those need a real computer.

**Steps** (size S to M)
1. A job `linux-distros` in `.github/workflows/ci.yml` with `container:` and the images `fedora` and `archlinux`; the same read-only permissions as the other jobs.
2. Install in it: .NET SDK 10, VLC library, FFmpeg, a virtual screen (Xvfb), fonts. Check first which FFmpeg Fedora offers: the track editor tests need it, and a missing one shows as "skipped", not "passed".
3. Build, all tests, smoke walk. Write down which tests fail only because of the container, and why. Never switch a test off to get green.
4. Not blocking at first. Blocking once it has passed several times in a row.
5. Update LINUX.md, TESTING.md and ROADMAP.md.

It can only be tried on GitHub, so it needs a push.

**State (01-Jan-2027):** the job `linux-distros` runs on every push and does not block yet.
- **Fedora:** passed three times in a row: all 3,536 tests, and all 77 steps of the smoke walk.
- **Arch:** passes too since `c6c7be8`: all 3,536 tests and all 77 steps. Before, two tests (`LinuxToastSinkTests`) failed only because of the container: its image has no machine number (`/etc/machine-id`), and without one the D-Bus library does not connect. A real PC always has it, so NullWave was not changed; the job now makes one.
- Left out as on Ubuntu: the tests that need VLC itself (`NeedsVlc`).
- **Next:** make it blocking once both have passed several times in a row.

## 3. Small things that help every user

| # | What | Why | Size |
|---|---|---|---|
| 3.1 | **Messages (toasts):** longer text stays longer, repeats show "x3", errors stay until closed | errors disappear before they are read ([UX-REVIEW](UX-REVIEW.md), 7e) | **done 01-Jan-2027**. Also: the same message twice shows "×2"; only the two newest errors stay, older ones close |
| 3.2 | **Download button** on a song that is only a link | decided 24-Dec-2026, not built | **done 01-Jan-2027**. A button in the Status column and "Download" in the right-click menu, also for several songs |
| 3.3 | **Playlists for phone and car** as `.m3u` beside `.m3u8` | Samsung Music refused `.m3u8`; needs one test on the owner's phone | **done 01-Jan-2027**: both files everywhere. Left: the test on the phone. A player that reads both kinds shows each playlist twice |
| 3.4 | **Lyrics as `.lrc` beside the song**, as a switch | phones, car radios and Jellyfin can read them ([RESEARCH 19](RESEARCH.md#19-docker-and-jellyfin-01-jan-2027)) | **done 01-Jan-2027**: Settings > Audio > Lyrics, off at first. Written when timed lyrics are shown. Not yet: for the whole library at once, and into the phone folder |
| 3.5 | Help page for Syncthing | the advanced way to keep a phone up to date | **done 01-Jan-2027**: Settings > Help, "Music on your phone" |
| 3.6 | Logo instead of a gear in the Linux dock (`tar.gz`) | seen by the owner | **done 01-Jan-2027**: the `tar.gz` writes its menu entry at the start, as the AppImage does. Left: one look on the Fedora laptop |
| 3.7 | Sync and follow buttons say why they do nothing when the library was read only in part | open from the review of 27-Dec-2026 | **done 01-Jan-2027**: following had it already, sync did not |
| 3.8 | Keyboard focus visible on song rows; popups grow from their button | open in UX-REVIEW | **done 01-Jan-2027**. Cause: Avalonia moves the focus with the arrow keys as if it was a click |
| 3.9 | Looks with a picture over 5 MB: shrink it instead of leaving it out | noted in the code (`SettingsViewModel.Looks`) | **done 01-Jan-2027**: smaller JPEG that fits into 5 MB |
| 3.10 | Linux: looking for a running Steam game not on the window's thread | noted in the review | **done 01-Jan-2027**: beside the player, after the play is saved |
| 3.11 | **Plays from the phone:** read the file that [Pano Scrobbler](https://github.com/kawaiiDango/pano-scrobbler) writes on the phone (CSV or JSONL) into the song history, each play once | the owner listens mostly on the phone, and statistics and recap miss that. Decided on 01-Jan-2027: no NullWave phone app, no account. First a real file from the owner's phone with Samsung Music; then a design | M |
| 3.12 | **Question windows:** "Yes" is orange, the colour of a warning, also for harmless questions ("Save each chapter as its own track?"). Keep it for deleting and similar | seen in the owner's test of 01-Jan-2027 | **done 01-Jan-2027**: six kinds of questions; deleting, permissions, restoring and clean-ups stay orange |

## 4. Finish what is built but hidden

Each one is shown to everybody only after the owner has tried it. All are built; the work left is trying, small fixes, and removing the switch.

| # | Feature | What is missing | Needs |
|---|---|---|---|
| 4.1 | Full-screen player | 30 minutes on a TV or second screen; maybe a choice of backgrounds | owner |
| 4.2 | Yearly recap | a look at the picture with real covers | owner |
| 4.3 | Playlists from Spotify's file | import the real file in the app | owner |
| 4.4 | "A month ago" mix | a look | owner |
| 4.5 | Follow a YouTube playlist | one own playlist for a few days | owner |
| 4.6 | Your own transition | listen to one | owner |
| 4.7 | Album version instead of the music video | try with own songs | owner |
| 4.8 | New songs from your artists | 5 to 10 artists for a few days | owner |
| 4.9 | System notifications | a click on a real one, Windows and Fedora | owner |
| 4.10 | Music for games | one real Steam game | owner |
| 4.11 | Identify by sound (AcoustID) | register NullWave for an **application key** (acoustid.org/new-application), then a first real try; better: sign in by a link instead of copying a key | owner, then Claude (S to M) |
| 4.12 | Phone folder | playlists (3.3), then the phone again | owner |
| 4.13 | Quieter while friends talk | one real Discord call; drop it if Discord's own setting is enough | owner |
| 4.14 | Downloadable wallpapers | a repository and a signed list; 39 pictures are ready | owner, then Claude (S) |
| 4.15 | Library sync | two devices for a week, after a backup of both | owner |
| 4.16 | Pairing with access levels | two real devices, Tailscale, Linux | owner; not for this release |

Suggested for 0.7.3: 4.1 to 4.4 and 4.11. They need one PC and little time. 4.15 and 4.16 stay hidden.

## 5. New features (larger, only if wanted)

| # | What | Size | Note |
|---|---|---|---|
| 5.1 | **Send songs to a phone over USB** | L | the main idea for 0.7.3 so far. Windows shows a phone without a drive letter, so begin with a throwaway try |
| 5.2 | Genres from MusicBrainz as suggestions | M | smart playlists are often too alike because songs have few tags; needs the owner's numbers from Library health |
| 5.3 | Accessibility: Narrator and NVDA, everything by keyboard | M to L | page by page |
| 5.4 | Larger text mode | M | check first what the present text size setting already does |
| 5.5 | Plugins from unknown makers, with a clear warning | M | a security decision for the owner |
| 5.6 | Motion: rows appear one after another, moves can be interrupted, the cover grows into the player | M | look only; must not slow old PCs |
| 5.7 | AUR package, nightly builds | S to M | AUR needs an account of the owner |

## 6. Not in 0.7.3

- **0.8.0:** the phone server (Subsonic). Real servers in Docker (Navidrome, Jellyfin) are its test partners. Playing from a Jellyfin server comes after it, once the owner uses one ([RESEARCH 19](RESEARCH.md#19-docker-and-jellyfin-01-jan-2027)).
- **Later:** Files Browser with tag editing, voice search, several audio outputs, icon packs, community languages, Flatpak.
- **No:** macOS, paid signing, NullWave in Docker for users.

## Suggested order

1. Docker checks (part 2): they then watch over everything that follows.
2. 3.1, 3.2, 3.3, 3.4, 3.6 and 3.7.
3. The owner tries 4.1 to 4.4 while that is built; AcoustID after the key.
4. Part 1, then the release.
5. 5.1 only if there is time; else it moves to a later version.

## For the changelog of 0.7.3

A test wants the newest entry of `CHANGELOG.md` to match the version, so these lines go in when the version is raised to 0.7.3:

- Fixed: a playlist file that names a song by its YouTube Shorts or live link finds the song you already have.
- Changed: your own transition between two songs is marked on the line between them, with its length; a click opens it.
- Added: a download button on songs that are only a link, in the list and in the right-click menu.
- Added: timed lyrics can be saved as a `.lrc` file beside the song (Settings > Audio; off at first).
- Added: playlists for the phone and exported folders come as `.m3u` too, for players and car radios that refuse `.m3u8`.
- Added: Help has a page about music on your phone, with a cable or with Syncthing.
- Changed: messages stay as long as it takes to read them, the same message shows "×2" instead of appearing again, and errors stay until you close them (the two newest).
- Changed: "Yes" is orange only where something can be lost.
- Changed: a look whose background is over 5 MB is saved with a smaller picture instead of without it.
- Fixed: the arrow keys show which song is in focus; menus grow from the button that opened them.
- Fixed: on Linux, the `tar.gz` shows the logo in the dock instead of a gear, and looking for a running game no longer holds up the window.
- Changed: library and playlists put equal songs in the same order, from A to Z by title, also when sorted downwards.
