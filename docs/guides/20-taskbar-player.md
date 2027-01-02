# Guide 20: Player in the Windows taskbar and card on the desktop

**State:** built on 02-Jan-2027 in three rounds, Windows only. The owner tried the first one: "working, no problems". It stays **hidden in 0.7.3** (`--dev`; owner, 02-Jan-2027). Settings > "Taskbar and desktop" (a page of its own since 02-Jan-2027; it is in the list only when the hidden features are on): the player, the card, their common look, and the small window when the song changes. All off by default.

**Open and unverified**
- The owner tried the second and third round on 02-Jan-2027 and found four faults; they are repaired the same day (see "Repaired" below) and wait for another try.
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
| Background of the player (and of the larger one) | none, soft card, colour of the cover |
| Color of the line | the cover (NullWave's accent when it has no colour), NullWave's accent, Windows' accent, black or white |
| Animations | normal, slow, off (always off when Windows' are off) |
| Width | 180 to 480 points, 300 at first |
| Screen | main, second, third, fourth, as many as the PC has; counted from left to right (without such a taskbar: the main one) |
| Switches | buttons only under the mouse, artist, sung line in place of the artist, long titles scroll, right side, hide while paused |

**The sung line** needs lyrics with times. It asks the user's lyrics sources for every song that plays (not for radio, podcasts and audiobooks), so it is off at first and the setting says it. The words never move. The card and the larger player have two rows for them; what is still too long comes in parts of similar length, each for as long as it is sung.

**Small window when the song changes:** cover, names and "Up next" above the taskbar for 5 seconds (3, 8 or 12 can be chosen). It never takes the focus, waits under the mouse, and a click opens NullWave. It does not come while NullWave is in front, over a full-screen program, or for the song that plays when NullWave starts. It also works without the player.

**Song on the desktop:** a card with cover, names, buttons, line and times, behind all windows. It stays with Win+D. Drag it anywhere, also to another screen; a click on the cover opens NullWave. Size (small, normal, large), background (solid, see-through, colour of the cover, none) and locked have their own settings; cover, colour of the line, animations and the sung line are shared with the player. It works without the player too. When its screen is gone it comes to the nearest one. It keeps off the desktop icons: over one, it goes to the nearest free place, and back when the icon is gone. Without a background the words are white with a shadow.

If an icon comes too near, the player goes to the end of its side, then it gets narrower, changes side, and hides when the taskbar is full. Text is dark on a light taskbar, and a line that could hardly be seen there gets lighter or darker. Radio has no line.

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
| Where the desktop icons are | `DesktopIcons.cs` |
| The look, clicks, dragging | `PlayerView.cs`, `Wave.cs`, `ScrollText.cs` (long titles), `SungText.cs` (the sung line) |
| Cutting a sung line into parts; a line that can be seen: without Windows, tested | `SungParts.cs`, `LineColour.cs` |
| Every animation: times, curves, when nothing may move | `Motion.cs` |
| The shape of the wave, shared with `WaveSeekBar` | `Helpers/WaveShape.cs` |
| NullWave's side: starts it, sends the song, does what is clicked | `Services/System/TaskbarPlayer.cs`, made in `Views/MainWindow.Closing.cs` |
| The settings | `ViewModels/Settings/SettingsViewModel.Taskbar.cs`, the page in `Views/Settings/DesktopTab.axaml` |

The sung line comes from `LyricsViewModel` (`IsShownInTaskbar`, `SungLine`, `SungSeconds`). Tests: `TaskbarPlacementTests`, `SungPartsTests`, `TaskbarPlayerTests`, `WaveShapeTests`, `SettingsApplyTests`, `LyricsTests`. Why it is built like this: [PLAN-TASKBAR-PLAYER.md](../PLAN-TASKBAR-PLAYER.md) and, for the second round and ideas, [PLAN-TASKBAR-PLAYER-2.md](../PLAN-TASKBAR-PLAYER-2.md); for the card and the third round, [PLAN-TASKBAR-PLAYER-3.md](../PLAN-TASKBAR-PLAYER-3.md).

## Repaired on 02-Jan-2027, after the owner's try

| Seen | Why | Now |
|---|---|---|
| Cover "None", but the card shows it | the choice was made for the taskbar only, and the card ignored it | "None" counts everywhere; a click on the names of the card opens NullWave then |
| Background "None", but the card has one | the choice only changed a tint; the card was always solid or see-through | the card has its own choice, with a real "None" |
| The line has another colour at the start than later | white until the cover is known, then the cover's | NullWave's accent until then, and a choice of four |
| Long sung lines cannot be read | they scrolled once, fast, and jumped back | parts, see above |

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
- The desktop icons are read when the card comes, after a drag, when the screens change and once a minute (5 ms). Widgets of other programs on the desktop are not seen: drag the card beside them.
- FluentFlyout is GPL: ideas only, never its code.

## Test it without touching your own taskbar

Windows Sandbox, with the published folder shared into it. It has animations switched off (`SPI_SETCLIENTAREAANIMATION` turns them on) and cannot change its scale.
