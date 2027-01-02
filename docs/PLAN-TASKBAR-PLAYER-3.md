# Taskbar player, third round, and the first desktop widget: design and plan (02-Jan-2027)

The owner on 02-Jan-2027: "Start working on all of those ideas please." That means the five in the last answer: four for the taskbar player and the first widget. Before this: [second round](PLAN-TASKBAR-PLAYER-2.md). How it works now: [guide 20](guides/20-taskbar-player.md).

**Goal:** volume on the line, buttons only under the mouse, the sung line, a choice of screen, and a card with the song on the desktop.

**Limits that stay:** `dev/v0.7.3` only, hidden (`--dev`), no commit without the owner's yes. No code from FluentFlyout, Rainmeter or Lively (GPL). Nothing slow and no writing to the pipe on the window's thread. Never take the focus. Nothing moves while nobody can see it. Linux builds as before.

# Part 1: design (every call here is Claude's; the owner can change each)

| Idea | Decision |
|---|---|
| Volume on the line | while the wheel turns and 1.2 s after it, the line is flat and as long as the volume; the artist's place says "Volume 45%". Seen also if the line is switched off |
| Buttons only under the mouse | a switch, off at first. The names use the room until then. The player's own width does not change, so nothing jumps |
| Sung line | a switch, off at first: the line sung now in place of the artist; the artist is back when nothing is sung or there are no timed lyrics. A line that is too long scrolls once, faster than a title. **It asks the user's lyrics sources for every song**, and the setting says so |
| Screen | "Main screen" (default) or "Second screen". No second taskbar: the main one. "All screens" is left out |
| Card on the desktop | off at first. Cover, names, buttons, line and times: the larger player that exists already. Behind all windows |
| Card: place | drag it anywhere, also to another screen. First time: top right corner. If its screen is gone it comes to the nearest one, and goes back when the screen returns |
| Card: settings | size (small, normal, large), see-through, locked. Cover, colours and animations are the player's |
| Card: power | no movement while windows cover it, the screen is off, a program is full-screen, or in battery saver |

**How the card stays on the desktop (tried in Windows Sandbox, 11 24H2, 26100):**

| Way | Behind windows | Win+D | Win+M | Explorer restarted |
|---|---|---|---|---|
| only put at the bottom | yes | **gone** | yes | gone with Win+D |
| owned by the desktop window (`Progman`) | yes | stays | stays | **gone** with Win+D |
| **owned by it, and again when Explorer was started again** | yes | stays | stays | stays |
| raised while the desktop is in front | **no** | stays | stays | stays |

The third one is used: every 2 seconds the small program checks whose window the card is, in the same look at the taskbar that it takes anyway. As a window owned by Explorer's it shares its input, so the old rule counts here too: nothing slow on its thread.

**It would be a failure if** the card covers a window, takes the focus, cannot be found again after a screen is taken away, or costs power behind a maximized window.

# Part 2: plan

**Watch for:** the volume shown while a song changes; buttons that vanish during a click; lyrics of the song before; a second screen that comes and goes; a card dragged half off the screen; NullWave closed while the card is dragged; the card without the player and the other way round.

### Task 1: the message and the settings (NullWave's side)

Files: `TaskbarPlayer.cs`, `LyricsViewModel.cs`, `Preferences.cs`, `SettingsFile.cs`, `SettingsViewModel.Preferences.cs`, `GeneralTab.axaml`, `Locales*.cs`, `PRIVACY.md`. Tests: `TaskbarPlayerTests`, `SettingsApplyTests`, `LyricsTests`.

- State gets `volume` (0 to 1), `lyric` (null: not wanted; "": nothing sung now), `card` (null, or `x`, `y` (null: first place), `size`, `seeThrough`, `locked`). Looks get `hover` and `screen`. Texts get `volume`.
- Preferences: `TaskbarPlayerHover`, `TaskbarPlayerLyrics` (false), `TaskbarPlayerScreen` (`main`, `second`), `DesktopCard` (false), `DesktopCardX`, `DesktopCardY` (null), `DesktopCardSize` (`normal`, `small`, `large`), `DesktopCardSeeThrough`, `DesktopCardLocked` (false).
- `LyricsViewModel.IsShownInTaskbar` loads like `IsShownElsewhere`; `SungLine` is the text of the current line, null for none.
- Command `{"do":"place","x":..,"y":..}` keeps the card's place.
- [x] Failing tests, code, green.

### Task 2: the parts without a window

Files: `Placement.cs`. Tests: `TaskbarPlacementTests`.

- `Placement.OnScreen(x, y, width, height, screens)`: the nearest place wholly inside one screen; as it is when it fits.
- [x] Failing tests, code, green.

### Task 3: the look

Files: `PlayerView.cs`, `Wave.cs`, `ScrollText.cs`.

- [x] Volume, buttons under the mouse, sung line: seen on pictures in the Sandbox.

### Task 4: screen and card

Files: `Taskbar.cs`, `Program.cs`, new `DesktopCard.cs`.

- [x] Sandbox: the card at a song, behind windows, Win+D, Explorer restarted, dragged, locked, three sizes, covered (no movement), without the player. Second taskbar: with a stand-in window, because there is no second screen here.

### Task 5: measure, review, write down

- [x] Cost: card moving, covered, paused.
- [x] One fresh reviewer; important findings fixed.
- [x] Whole suite, Debug, Release, Linux and ARM64 compile.
- [x] Guide 20, HOME-TESTS, HANDOFF, PLAN-0.7.3.

## Results (02-Jan-2027)

Windows Sandbox, Windows 11 26100, 125%, one screen, without a graphics card. With the real NullWave: card alone and with the player, sung line, volume, drag, off and on, place kept after a restart, nothing left when NullWave is closed, settings in English and Russian.

| What | Result |
|---|---|
| Card | behind a folder; stays after Win+D, also when Explorer was started again; never takes the focus (button, line, drag); a click does not lift it over a window; dragged off the screen it comes back to the edge; locked, it stays |
| Second screen | with a stand-in for a second taskbar: the player goes there, and comes back when it is gone |
| Processor in 10 s, small program | player 422 ms (round two: the same range), card 250 ms, both 609 ms; paused, or the card covered: about 0 to 20 ms; covered with a new sung line every 2 s: 47 ms |
| Memory (private) | 28 to 33 MB |

**The review** found, and each was seen to fail before it was fixed:
- With the sung line on, the names of stations, podcasts and audiobooks went to the lyrics sources too. Now only songs.
- With only the card on, the shared settings were hidden, also the switch that asks the sources for every song.
- A covered card still faded and scrolled the sung line.
- A click on the line while it showed the volume moved the song.
- With "Show the artist" off, the artist was seen whenever nothing was sung.

Not real: "a hand that slips 1 or 2 pixels on the cover moves the card" (tried with 3: Windows waits for a real drag).

**Left as it is, small:** with a taskbar at the top (Windows 10) and several screens, the card's first place may be on the wrong screen.

**Not checked:** the owner's own desktop and taskbar, a real second screen, other scales than 125%, touch, a screen reader, Windows 10, ARM64 (it compiles), battery over a day.
