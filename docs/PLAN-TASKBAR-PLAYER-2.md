# Taskbar player, second round: design and plan (02-Jan-2027)

The owner tried the first version on 02-Jan-2027: "It is working, no problems detected so far." This file says what comes next and why. First round: [PLAN-TASKBAR-PLAYER.md](PLAN-TASKBAR-PLAYER.md). How it works now: [guide 20](guides/20-taskbar-player.md).

# Part 1: design

## What the owner said

- It lacks animations; they would make NullWave "look way better and smoother".
- It is not customizable enough.
- The thin line and the wave become one: the wave lies where the line is, and the wave between the names and the buttons goes away.
- The small window when the song changes, with "Up next": build it.
- The wave is on by default. The player stays **hidden in 0.7.3**: "not in the current state".
- Idea: widgets for the Windows desktop, made the same way.

## How it looks

```
[cover] Flashing Lights        <3  |<  ||  >|      names get the 78 points the wave had
        Kanye West
~~~/\~~~/\~~o--------------------------------      wave on the line; the knob only under the mouse
```

```
+------------------------------------+
| [cover]  Flashing Lights           |             small window when the song changes,
| [     ]  Kanye West                |             above the player, 5 seconds
|          Up next: Stronger         |
+------------------------------------+
```

## Decisions (the calls marked * are Claude's; the owner can change each)

| Part | Decision |
|---|---|
| Line | the played part is the wave, the rest is flat. It lies behind the names, at most 9 points high*. It can be dragged to move inside the song*; the knob is seen only under the mouse* |
| Movement of the line | it glides instead of jumping once a second* |
| Settings | see the table below |
| Small window | never takes the focus, waits while the mouse is on it, a click opens NullWave. Not while NullWave is in front, not over full-screen programs. Off at first (as in 5.9) |
| "Up next" | the song queued next, or the next one of the list. Left out when NullWave does not know it yet (shuffle without a queue, repeat one, last song) |
| Hidden | as before, only with `--dev` |

### Settings

| Setting | Choices (first = default) |
|---|---|
| Cover | square, round, record (round, turns while playing)*, none |
| Buttons | all three, with favorite*, only play, none (the old "compact") |
| Line | wave, plain, none |
| Background | none, soft card, colour of the cover* |
| Width | 180 to 480 points, 300 at first |
| Artist | shown or not |
| Long titles scroll | on* |
| Animations | normal, slow*, off; always off when Windows' animations are off |
| Colour from the cover, right side, hide while paused | as before |
| Window when the song changes | off; 5 seconds, or 3, 8, 12 |

The player changes at once, so the taskbar itself is the preview.

### Animations

| When | What |
|---|---|
| The player comes and goes | fades and rises a little from the lower edge |
| New song | the cover blends into the next one, the names dip and slide up a little, the colour blends |
| Play and pause | the sign changes with a small jump, the wave rises and falls (as before) |
| Mouse on a button, press | soft background, a little smaller while pressed |
| Place or width changes | glides there, not while it is dragged |
| Larger player, small window | rise and fade in, fade out faster |
| Title too long | scrolls once at a new song and while the mouse is on it, then rests |

**It would be a failure if** the animations never rest (processor and battery all day), the player covers an icon while it glides, or the small window takes the focus from what the user types.

## What the research changed (02-Jan-2027)

Read in the issues and pages of FluentFlyout, two Windhawk mods for the taskbar, YASB, Boring Notch and Sleeve, and in Microsoft's documents. The votes are few, so they are only hints.

| Found | So |
|---|---|
| Fading all text and buttons from zero at each song [looks like a flash](https://github.com/unchihugo/FluentFlyout/issues/1337) | the names only dip to 40% and slide 6 points; the buttons stand still |
| The song window is too short for many, or stayed on the screen for ever | 5 seconds, waits under the mouse; a longer time can be chosen |
| It took the focus, slowed down games, was shown although the player was in front | never focus; not over full-screen programs; not while NullWave is in front |
| The cover of the song before; the current song as "next" | the cover blends only when the new one is loaded; "Up next" is asked after the change |
| 4 to 10% processor while idle | every movement ends; nothing is asked by a fast timer |
| [Microsoft's times](https://learn.microsoft.com/en-us/windows/apps/design/signature-experiences/motion) | coming 250 ms (curve 0,0,0,1), moving 250 ms (0.55,0.55,0,1), going 167 ms, fade 83 ms |
| Mostly wished for: screen choice, wheel for the volume, scrolling titles, which buttons | wheel exists; titles and buttons now; screen later |

## Ideas for later (none is decided)

1. **Play count-down ring:** the line around the cover instead of below (a fourth choice for "Line").
2. **Buttons only under the mouse:** the names have all the room until then.
3. **Mouse gestures:** wheel over the cover changes the song; middle click is a choice (pause, favorite, mute).
4. **Volume seen while the wheel turns:** the line shows the volume for a second.
5. **The line of the lyrics** that is sung now in place of the artist.
6. **Which screen**, or all.
7. **Drop a song or a link** on the player to put it into the queue.
8. **Colours of the season or of NullWave's theme** instead of the cover's.
9. **Sleep timer:** a small moon with the minutes that are left.
10. **Looks to choose with one click** ("Quiet", "Record", "Colourful"), made of the settings above.

**Built on 02-Jan-2027:** 2, 4, 5 and 6 (without "all screens"), see [the third round](PLAN-TASKBAR-PLAYER-3.md).

# Part 2: plan

> Built in this session, test first where the code can be tested without a window; one fresh reviewer at the end. No commit before the owner says so.

**Limits that stay:** `dev/v0.7.3` only; FluentFlyout is GPL, no code from it; never write to the pipe on the window's thread; no focus taken; nothing moves while the screen is off, in battery saver, behind a full-screen program or when Windows' animations are off; Linux builds as before.

**Watch for:** an animation that never ends; a glide that crosses the icons; a song change while the old change still moves; a small window for a song that was already running when the program started; very long titles; radio (no line, no "Up next").

### Task 1: the message and the settings (NullWave's side)

Files: `Services/System/TaskbarPlayer.cs`, `ViewModels/Playback/PlayerViewModel.Playback.cs`, `Models/Settings/Preferences.cs`, `Services/System/SettingsFile.cs`, `ViewModels/Settings/SettingsViewModel.Preferences.cs`, `Views/Settings/GeneralTab.axaml`, `Locales.cs`, `Locales.ru.cs`. Tests: `TaskbarPlayerTests`, `SettingsApplyTests`, `SettingsFileTests`.

- `TaskbarPlayerCompact` and `TaskbarPlayerWave` go (never released). New: `TaskbarPlayerCover` (`square`, `round`, `record`, `none`), `TaskbarPlayerButtons` (`all`, `favorite`, `play`, `none`), `TaskbarPlayerLine` (`wave`, `plain`, `none`), `TaskbarPlayerBack` (`none`, `card`, `cover`), `TaskbarPlayerWidth` (300, kept in 180 to 480), `TaskbarPlayerArtist`, `TaskbarPlayerScroll` (both true), `TaskbarPlayerMotion` (`normal`, `slow`, `off`), `SongWindow` (false), `SongWindowSeconds` (5).
- The message gets `song` (id of the track, to see a change), `favorite`, `upNext`, `announce`, and the looks above. `announce` is true when the small window is wanted and NullWave is not in front (asked from Windows).
- The small program runs when the player **or** the small window is switched on.
- `PlayerViewModel.NextUp`: what plays next, null for repeat one, for "stop at the end" and when it is not known. Asked once per song.
- [x] Failing tests for the message names, the limits of the width and the settings lists; then the code; then green.

### Task 2: room and line (the parts without a window)

Files: `Placement.cs`, `Helpers/WaveShape.cs`. Tests: `TaskbarPlacementTests`, `WaveShapeTests`.

- `Placement.Widths(int width, int buttons)`: least = 90 + 30 a button, at least 120; wanted = the setting, never below the least.
- `Placement.SameSide(edges, from, to)`: true when no icons lie between; only then it glides.
- `WaveShape.Follow(shown, told, seconds)`: keeps the gliding place while NullWave's word is at most one and a half steps away, else jumps to it.
- [x] Failing tests, code, green.

### Task 3: the new look

Files: `PlayerView.cs`, `Wave.cs`, new `Motion.cs`, new `ScrollText.cs`.

- `Motion`: one place for durations, curves, and the switch "off = jump to the end".
- `Wave(seek, slim)`: slim lies on the lower edge, band 2.5 points, all crests within 9 points, knob only under the mouse.
- `ScrollText`: a title that scrolls once when it is too long.
- `PlayerView` gets three looks: in the taskbar, larger, song window.
- [x] Every setting and every animation seen on pictures in Windows Sandbox.

### Task 4: windows and movement

Files: `Program.cs`, new `AboveWindow.cs` (window above the taskbar, shared by the larger player and the small window).

- Comes and goes with a fade, glides to a new place, the small window stays 5 seconds (setting) and waits under the mouse.
- [x] In the Sandbox: the small window comes at a song change, not at the start, not behind a full-screen program; the focus stays; it goes away.

### Task 5: measure, review, write down

- [x] Cost compared with the first version, in the same Sandbox: moving, paused, all animations at rest.
- [x] Whole suite, Debug and Release, Linux and ARM64 compile.
- [x] One fresh reviewer; important findings fixed.
- [x] Guide 20, [HOME-TESTS.md](HOME-TESTS.md), [HANDOFF.md](HANDOFF.md), [PLAN-0.7.3.md](PLAN-0.7.3.md).

## Results (02-Jan-2027)

Windows Sandbox, Windows 11 26100, 125%, without a graphics card:

| What | Result |
|---|---|
| Processor in 10 s, player + Explorer | moving wave 360 to 640 ms (3 to 6% of one core; round one had 282, its wave was shorter); plain line, paused and a paused record about 10 ms for the player |
| Record that turns, with the wave | about 1.5 times the wave alone: the dearest look |
| Memory (private) | 28 to 35 MB |
| Small window, real NullWave | comes 0.4 s after the change, leaves after 5 s, focus kept, right "Up next"; also without the player; not while NullWave is in front; not at the start |
| Width and place | glide in about 250 ms |
| Setting "off" | nothing moves |
| NullWave closed | nothing left |

**On the owner's laptop** (only the small program, for a few seconds): a song change keeps the taskbar waiting for 1 ms.

**The review** found, and each was seen to fail before it was fixed: Alt+F4 on the larger player ended the small program when animations were off; large covers were read on the thread that shares its input with the taskbar; the larger player grew over the taskbar when a song followed the radio. Also fixed: the background "Colour of the cover" turned grey when "Colour from the cover" was off; button names told keys that do nothing here (now "Pause", "Add to Favorites"); the seek line had no name for screen readers.

**Not checked:** the second round in the real taskbar with mouse and keyboard; other scales than 125%; a second screen; a full-screen game; a screen reader; battery over a day; Windows 10; ARM64 (it compiles).

# Part 3: widgets on the Windows desktop

> Idea 1, the card with the song, is built (02-Jan-2027). How it stays on the desktop was tried out there and is another way than the one below: [the third round](PLAN-TASKBAR-PLAYER-3.md). The other ideas are not decided.

**Recommended way:** the same small program shows a normal window without a frame that stays at the bottom, under all programs. Rainmeter works like this. No signing and no Store.

| Way | Why not |
|---|---|
| Inside Explorer's desktop window (wallpaper tools) | Windows 11 24H2 changed it and [broke such tools](https://github.com/lively-community/lively/issues/2074); a restart of Explorer takes the window away |
| Widgets board (Win+W) | not on the desktop; needs a package with a trusted certificate; only simple cards |
| Xbox Game Bar | an overlay and a second app, for the Store |

**Hard parts, to be tried first in a throwaway window:** "Show desktop" (Win+D) has [no official way out](https://devblogs.microsoft.com/oldnewthing/20110617-00/?p=10403), and since 24H2 it works differently ([example](https://github.com/OyangDer/still-today/pull/1)); several screens; virtual desktops; a screen that is taken away; full-screen programs (stop moving).

**Ideas, best value for the work first**

1. Card with cover, names, buttons and the wave. Most of it exists already.
2. Large cover, buttons only under the mouse (a second look of 1).
3. Lyrics that follow the song, two or three lines.
4. Today's minutes and the artist heard most.
5. Clock with the song.
6. Bars that follow the sound: pretty, but the most work and the most power.

Settings for a widget: size, see-through, colour from the cover, locked in place, clicks go through it, hidden when nothing plays. Linux would need its own version (KDE: a Plasma widget), because this program is for Windows only.

Found by reading web pages on 02-Jan-2027; nothing was tried. Rainmeter and Lively are GPL: ideas only.
