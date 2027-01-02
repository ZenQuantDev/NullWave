# Guide 20: Player in the Windows taskbar and card on the desktop

**State:** built on 02-Jan-2027 in three rounds, Windows only. The owner tried the first one: "working, no problems". It stays **hidden in 0.7.3** (`--dev`; owner, 02-Jan-2027). Settings > "Taskbar and desktop" (a page of its own since 02-Jan-2027; it is in the list only when the hidden features are on): the player, the card, their common look, and the small window when the song changes. All off by default.

**Open and unverified**
- The second and third round in the owner's real taskbar and desktop: they were tried in Windows Sandbox only.
- Other scales than 125%, a real second screen (tried with a stand-in), a taskbar at the side, a taskbar that hides itself, touch, a screen reader, Windows 10, ARM64.
- Battery use over a day.

## What it does

```
[cover] Flashing Lights        <3  |<  ||  >|
        Kanye West
~~~/\~~~/\~~o--------------------------------      the wave is the line; the knob only under the mouse
```

| Do | Result |
|---|---|
| drag on the line | moves inside the song |
| click on the names | a larger player above the taskbar: cover, buttons, seek bar, times. Another click, Esc or a click elsewhere closes it |
| click on the cover | opens NullWave |
| drag | moves it; it stays there and never goes onto an icon |
| mouse wheel | volume, 5% a step; the line and the second row show it for a moment |
| right click | the tray menu |

| Setting | Choices (first = default) |
|---|---|
| Cover | square, round, record (turns while playing), none |
| Buttons | three, with favorite, only play, none |
| Progress line | wave, plain, none |
| Background | none, soft card, colour of the cover |
| Animations | normal, slow, off (always off when Windows' are off) |
| Width | 180 to 480 points, 300 at first |
| Screen | main, second (without a second taskbar: the main one) |
| Switches | buttons only under the mouse, artist, sung line in place of the artist, long titles scroll, colour from the cover, right side, hide while paused |

**The sung line** needs lyrics with times. It asks the user's lyrics sources for every song that plays (not for radio, podcasts and audiobooks), so it is off at first and the setting says it.

**Small window when the song changes:** cover, names and "Up next" above the taskbar for 5 seconds (3, 8 or 12 can be chosen). It never takes the focus, waits under the mouse, and a click opens NullWave. It does not come while NullWave is in front, over a full-screen program, or for the song that plays when NullWave starts. It also works without the player.

**Song on the desktop:** a card with cover, names, buttons, line and times, behind all windows. It stays with Win+D. Drag it anywhere, also to another screen; a click on the cover opens NullWave. Size (small, normal, large), see-through and locked have their own settings; cover, background, colours, animations and the sung line are shared with the player. It works without the player too. When its screen is gone it comes to the nearest one.

If an icon comes too near, the player goes to the end of its side, then it gets narrower, changes side, and hides when the taskbar is full. Text is dark on a light taskbar. Radio has no line.

## Where the code is

| Part | File |
|---|---|
| The small program `NullWave.Taskbar.exe` (WPF, .NET Framework 4.8) | `taskbar/NullWave.Taskbar/` |
| Where it goes, without Windows, tested | `Placement.cs` |
| Reading the taskbar | `Taskbar.cs` |
| Start, and reading what NullWave sends | `Program.cs` |
| What a message contains (the same records as in `TaskbarPlayer.cs`) | `PlayerState.cs` |
| Window in the taskbar, when what opens, what is said back | `TaskbarWindow.cs` |
| Window above the taskbar (larger player, small window) | `AboveWindow.cs` |
| Card on the desktop | `DesktopCard.cs` |
| The look, clicks, dragging | `PlayerView.cs`, `Wave.cs`, `ScrollText.cs` |
| Every animation: times, curves, when nothing may move | `Motion.cs` |
| The shape of the wave, shared with `WaveSeekBar` | `Helpers/WaveShape.cs` |
| NullWave's side: starts it, sends the song, does what is clicked | `Services/System/TaskbarPlayer.cs`, made in `Views/MainWindow.Closing.cs` |
| The settings | `ViewModels/Settings/SettingsViewModel.Taskbar.cs`, the page in `Views/Settings/DesktopTab.axaml` |

The sung line comes from `LyricsViewModel` (`IsShownInTaskbar`, `SungLine`). Tests: `TaskbarPlacementTests`, `TaskbarPlayerTests`, `WaveShapeTests`, `SettingsApplyTests`, `LyricsTests`. Why it is built like this: [PLAN-TASKBAR-PLAYER.md](../PLAN-TASKBAR-PLAYER.md) and, for the second round and ideas, [PLAN-TASKBAR-PLAYER-2.md](../PLAN-TASKBAR-PLAYER-2.md); for the card and the third round, [PLAN-TASKBAR-PLAYER-3.md](../PLAN-TASKBAR-PLAYER-3.md).

## Rules that still apply

- **A program of its own.** A window inside the taskbar shares its input with Explorer; a hanging NullWave would stop the taskbar.
- **Leave out our own buttons when reading the icons.** They are inside the taskbar too; counting them made the player shrink and vanish.
- **Ask `AutomationElement.FromHandle` before `CacheRequest.Activate`.** Inside, the element has no handle and the next call fails.
- **Give the focus back after a click.** Windows takes it away before the window is asked (`WM_MOUSEACTIVATE` comes too late).
- **WPF leaves out mouse moves while the window moves along.** Ask Windows for the mouse position and move once more at the end.
- **Never write to the pipe on the window's thread.** If NullWave does not read, a full pipe would stop the taskbar. A thread of its own writes; what does not fit is dropped.
- **Read only the part of the taskbar with the icons** (`DesktopWindowContentBridge`): about 4 times cheaper than the whole taskbar. Windows of other programs in the taskbar count as icons.
- Nothing is read or drawn while the screen is off or the PC is locked. The wave also stands still in battery saver, behind a full-screen program, and if Windows' animations are off.
- **An endless animation goes on costing power when it is paused or taken off its element.** Stop its clock (`Controller.Stop()`, then `Remove()`): a paused record cost 7 times less after that.
- **Read pictures on another thread.** Anything slow on the window's thread makes the whole taskbar wait.
- **A window that is closing must not be closed again** (Alt+F4, then it loses the focus): WPF ends the program for that.
- **Ask Windows whether NullWave is in front** (`GetForegroundWindow`). Avalonia's `IsActive` was seen true with Explorer in front.
- **The card is owned by the desktop's window (`Progman`).** Only so it stays with Win+D. After a restart of Explorer it has to be owned again, and it shares its input with Explorer like the player: nothing slow there.
- **A covered card does not move.** It asks Windows at nine places whether it can be seen; a new movement has to ask `_still` too, not only `Motion.On`.
- The icons are read every 2 s, so a new icon can lie under a dragged player for that long.
- FluentFlyout is GPL: ideas only, never its code.

## Test it without touching your own taskbar

Windows Sandbox, with the published folder shared into it. It has animations switched off (`SPI_SETCLIENTAREAANIMATION` turns them on) and cannot change its scale.
