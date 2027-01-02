# Player in the Windows taskbar: design and plan (02-Jan-2027)

Point 5.8 of [PLAN-0.7.3.md](PLAN-0.7.3.md). The owner said yes on 02-Jan-2027 and wants it finished before 04-Jan-2027. **Built on 02-Jan-2027; the owner tries it next.** How it works now: [guide 20](guides/20-taskbar-player.md). What other programs do and where they fail: [RESEARCH 20](RESEARCH.md#20-fluentflyout-and-taskbar-players-02-jan-2027).

# Part 1: design

**What the owner wants:** "a small player always on the screen in taskbar", inside the Windows 11 taskbar as in FluentFlyout, kept apart from NullWave and not built with Avalonia (owner's idea: a plugin in WPF or WinUI 3).

```
[cover] Flashing Lights        |<  ||  >|
        Kanye West
=============---------------------------- (thin progress line)
```

| Part | Decision |
|---|---|
| On or off | off at first; Settings > Taskbar and desktop. Shown only with the hidden features until the owner has tried it |
| What is in it | cover, title, artist, previous, pause, next, progress line |
| Click | on the cover: opens NullWave; elsewhere: a larger player above the taskbar with a seek bar (added 02-Jan-2027, from the owner's picture of FluentFlyout) |
| Mouse wheel | volume, 5% a step, as in the mini player |
| Right click | the tray menu that exists (has the favorite too) |
| Place | dragged to where the user wants it (added 02-Jan-2027), or left or right as a setting; never on an icon; the other side if the chosen one is full; hidden if both are |
| Compact, wave, colour from the cover | settings (added 02-Jan-2027). The wave is the one of NullWave's mini player |
| No song; or paused, with "Hide while paused" | hidden. Without that setting it stays while paused ("always on the screen") |
| Radio | no progress line |
| Full-screen games and films | goes away with the taskbar |
| Close to tray | the player stays; quitting NullWave removes it |

**Left out:** a choice of screen (main screen only), bars that follow the sound (the wave takes their place), like / shuffle / repeat buttons, other players, Linux. The small window when the song changes (5.9) gets its own plan; the same program can show it.

**It would be a failure if** NullWave could freeze the taskbar, cover an icon, take the keyboard focus, or leave something running after it is closed.

## How it is built, and why

**A separate small program, `NullWave.Taskbar.exe`, in WPF for the .NET Framework 4.8 that is part of Windows.** NullWave starts it, sends it the song, and gets the clicks back.

| Looked at | Result (02-Jan-2027) |
|---|---|
| **WPF for .NET Framework 4.8** (chosen) | part of Windows 10 since 1903 and of Windows 11 ([Microsoft](https://learn.microsoft.com/en-us/dotnet/framework/install/on-windows-11)), supported as long as Windows is. A test window was 7 KB and needs no download. Builds with our .NET 10 tools |
| WPF for .NET 10 | 59 MB with .NET inside (measured), or a runtime that most users of our normal installer lack |
| WinUI 3 | needs the Windows App SDK beside it; no source for it inside the taskbar was found |
| Avalonia in NullWave itself | NullWave's window thread and the taskbar would wait for each other: [windows joined like this share one input queue](https://devblogs.microsoft.com/oldnewthing/20130619-00/?p=4043) |
| A plugin from the store | not possible as the store is: those run locked in, without windows, and end after 3 minutes without use. Opening that lock would weaken it for every plugin. So: as separate as a plugin, but part of NullWave's Windows package, like the updater |

**The try (Windows Sandbox, Windows 11 26100, 125%, throwaway program):** the window is inside the taskbar, sharp, without a box behind it; its button and the Start button react; all icon places can be read (446 ms the first time); 0 ms of processor time in 20 s, 63 MB of memory; after a restart of Explorer the window is gone, but the program lives and can make a new one. White text cannot be read on a light taskbar: the colour must follow. Not proven: what the taskbar does while the **small program** itself hangs (my measurement was wrong, because Start was already open).

# Part 2: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task by task (the owner agreed to one session and one review at the end). Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** an optional player in the Windows 11 taskbar that shows NullWave's song and controls it.

**Architecture:** `NullWave.Taskbar.exe` reads the taskbar, picks a free place and shows the player there. NullWave starts it as a child process and talks to it with one JSON object per line, with the classes that plugins use (`PluginPipe`, `PlainChildProcess`, `ChildJob`).

**Tech stack:** .NET Framework 4.8 with WPF for the small program; .NET 10 and Avalonia 12 for NullWave. One new build-only package, `Microsoft.NETFramework.ReferenceAssemblies` 1.0.3 (not shipped).

**Spec:** part 1 of this file.

## Global constraints

- Branch `dev/v0.7.3` only. No commit before the owner says so; no AI trailer.
- FluentFlyout is GPL-3.0-or-later: do not open or copy its code. Microsoft's documentation only.
- Linux must build, test and start as before, and its package must not contain the program.
- Sizes in points: wanted width 300, least width 180, margin 8. Multiply by the taskbar's scale.
- The window never takes focus.
- Texts in `Locales.cs` and `Locales.ru.cs`. No `DateTime.Now`. No new network address.
- Tests must not create `new MainViewModel()` (it disturbs other tests).

## Review focus

1. NullWave is closed or crashes while the player is shown: the small program ends too (task 3).
2. Many open programs: the player gets narrower, changes side or hides, and never covers an icon (task 1).
3. Explorer restarts: one player comes back by itself (task 4, Sandbox).
4. A very long title, or radio without a length: cut with "…", buttons stay in place, no line (tasks 3 and 4).
5. The small program cannot start or keeps crashing: NullWave goes on, tries three times, then stops trying (task 3).

### Task 1: where it goes

**Files:** create `taskbar/NullWave.Taskbar/Placement.cs`; test `tests/NullWave.Tests/TaskbarPlacementTests.cs` (the file is linked into the tests, like `BadgeIssue.cs`).

**Produces:** in `NullWave.Taskbar.Placement`, real pixels from the taskbar's left end:
```csharp
public static (int Left, int AppsLeft, int AppsRight, int Tray)? Edges(IEnumerable<(string Id, int Left, int Right)> buttons, int trayLeft);
public static (int Wanted, int Least) Widths(bool compact, bool wave);   // 300 and 180; compact 210 and 120; wave 78 more wanted
public static (int X, int Width)? Place((int Left, int AppsLeft, int AppsRight, int Tray) edges, int barWidth, double scale, double at, (int Wanted, int Least) widths);
```

`at` is the place: 0 = left end, 1 = right end, between them x = `at` × (taskbar − width). It stays exactly there while it covers nothing.

- [x] **Step 1: failing tests.** `Place` with tray 1605 and scale 1.25 (first row: the owner's taskbar):

| Left | AppsLeft | AppsRight | right | X | Width | |
|---|---|---|---|---|---|---|
| 0 | 849 | 1070 | no | 10 | 375 | |
| 0 | 849 | 1070 | yes | 1220 | 375 | |
| 0 | 300 | 1070 | no | 10 | 280 | little room: narrower |
| 0 | 200 | 1300 | no | 1310 | 285 | left is full: right side |
| 0 | 0 | 500 | no | 1220 | 375 | icons on the left |
| 190 | 849 | 1070 | no | 200 | 375 | beside the Widgets button |
| 0 | 200 | 1500 | no | nothing | | full |

  `Edges` with the buttons of the try (`StartButton` 518 to 574, `Appid: …Explorer` 909 to 964, `SystemTrayIcon` 1206 to 1261) and tray 1207 gives (0, 518, 964, 1206); `WidgetsButton` left of the icons moves `Left`, right of them it moves `Tray`; no icons gives nothing (never guess over someone's icons).
- [x] **Step 2:** `dotnet test tests/NullWave.Tests --filter TaskbarPlacementTests` does not compile.
- [x] **Step 3:** Implement both.
- [x] **Step 4:** Same command passes.

### Task 2: the small program

**Files:** create `taskbar/NullWave.Taskbar/NullWave.Taskbar.csproj`, `app.manifest` (Windows 10 id, which child windows with transparency need; `PerMonitorV2`), `Program.cs` (messages, timer, closing), `Taskbar.cs` (finding and reading the taskbar), `PlayerView.cs` (the look). Change `Directory.Packages.props`, `NullWave.csproj` (leave `taskbar/**` out of its own code; build it; copy it to `taskbar/` in the output and the package, not for Linux), `NullWave.slnx`.

**Consumes:** task 1. **Produces:** the messages, one JSON object per line:

- to the program, always the whole state: `title`, `artist`, `cover` (file or null), `playing`, `progress` (0 to 1, below 0 = no line), `shown`, `at`, `colour` (of the cover, or null), `length` (seconds), `compact`, `wave`, and the texts `previous`, `playPause`, `next`, `open`;
- from the program: `{"do":"previous|playPause|next|open|menu"}` `{"do":"volume","by":1}` (wheel steps), `{"do":"move","at":0.3}` and `{"do":"seek","at":0.5}`.

- [x] **Step 1:** Build it with plain references (no `UseWPF`), so that Linux can compile it too. `dotnet build NullWave.csproj` puts `taskbar/NullWave.Taskbar.exe` beside NullWave.
- [x] **Step 2:** The window is created as a child of `Shell_TrayWnd` and answers `WM_MOUSEACTIVATE` with "do not activate". Every 2 s, on a background thread, the taskbar is read; the window is moved only when its place changed, made again when it is gone or the scale changed, and removed when it should not be shown. Text colour from `SystemUsesLightTheme`.
- [x] **Step 3:** Before `open` and `menu` it calls `AllowSetForegroundWindow` for NullWave, whose process id it gets as its argument. It ends when its input closes.

### Task 3: NullWave's side

**Files:** create `Services/System/TaskbarPlayer.cs`; test `tests/NullWave.Tests/TaskbarPlayerTests.cs`; change `WindowsTrayMenu.cs` (`Show` to internal), `TrayService.cs` (`internal void ShowMenu()`), `Views/MainWindow.Closing.cs` (`AttachTray`, `Closed`).

**Produces:**
```csharp
internal sealed record TaskbarPlayerState(string Title, string Artist, string? Cover, bool Playing, double Progress, bool Shown, bool Right,
    string Previous, string PlayPause, string Next, string Open);
internal sealed class TaskbarPlayer : IDisposable
{
    public TaskbarPlayer(MainViewModel vm, Action open, Action menu);
    internal static bool ShouldShow(bool hasSong, bool playing, bool hidePaused);
    internal static double Line(float position, bool radio);   // steps of 1/150, -1 for radio: about one message a second
}
```

- [x] **Step 1: failing tests.** `ShouldShow`: no song → false; paused with `hidePaused` → false; else true. `Line(0.5f, true)` is -1, `Line(0.5f, false)` is 0.5, and 0.501 gives the same value as 0.5. On Windows: the built program ends by itself within 10 s after its input is closed.
- [x] **Step 2:** `dotnet test tests/NullWave.Tests --filter TaskbarPlayerTests` does not compile.
- [x] **Step 3:** Implement. Only the newest state waits to be sent. The program runs only while the setting is on. If it ends by itself it is started again, at most three times in a run.
- [x] **Step 4:** Same command passes.

### Task 4: settings, texts, the whole

**Files:** `Models/Settings/Preferences.cs`, `Services/System/SettingsFile.cs` (`LeftOut`), `ViewModels/Settings/SettingsViewModel.Preferences.cs`, `Views/Settings/GeneralTab.axaml` (below "Keep running in the tray"), `Locales.cs`, `Locales.ru.cs`, a guide in `docs/guides/`, HOME-TESTS, HANDOFF, the changelog lines in PLAN-0.7.3.

**Produces:** `TaskbarPlayer`, `TaskbarPlayerHidePaused`, `TaskbarPlayerCompact` (all false), `TaskbarPlayerAt` (0), `TaskbarPlayerWave`, `TaskbarPlayerCoverColour` (both true). `TaskbarPlayerRight` is only the quick switch for `at`.

- [x] **Step 1:** Add the preferences only: `Every_setting_is_decided` in `SettingsFileTests` fails.
- [x] **Step 2:** Put them into `LeftOut`, add the properties as `CloseToTray` does, and the rows. English: "Player in the taskbar" / "Shows the song and its buttons in the Windows taskbar. Off by default."; "On the right side"; "Hide while paused". A change applies at once.
- [x] **Step 3:** Debug and Release without warnings; the whole suite without failure.
- [x] **Step 4:** NullWave itself in the Sandbox, with pictures: both sides, 100 and 150%, light and dark, a long title, many open programs, a restart of Explorer, NullWave closed and killed; processor and memory over a minute, written down here.
- [x] **Step 5:** One review of the whole change by a fresh reviewer; fix what is important.
- [ ] **Step 6:** The owner tries it in the real taskbar; then ask for the commit.

## Results

Windows Sandbox, Windows 11 26100, 125%, without a graphics card, 02-Jan-2027:

| What | Result |
|---|---|
| First seen after the start | 3.3 s (4.5 s before the small program drew without the graphics card) |
| Processor in 10 s, player + Explorer, before -> after the review | moving wave 578 -> 282 ms (about 3% of one core); line 344 -> 141 ms; paused 313 -> 172 ms |
| Memory (private) | 31 -> 27 MB |
| NullWave reads nothing while 1,500 wheel steps are sent | the taskbar answers at once |
| 12 damaged covers | the small program goes on |
| "Next" three times with "hide while paused" | the window stays; after a real pause it hides |
| Focus kept after 5 clicks and drags | 0 of 5 before the fix, 5 of 5 after it |
| Restart of Explorer | back by itself (4.3 s in one run) |
| Small program killed; NullWave killed; NullWave closed | starts again; nothing left; nothing left |
| Many programs open | hidden, and back when they are closed |
| Seeking in the panel, dragging, volume, next, menu, hide while paused | work with the real NullWave |

**Found and fixed on the way:** it crashed while reading the taskbar; it counted its own buttons as icons; a click took the focus; a panel that opened without focus ended the program.

**The owner's laptop** (Windows 11 26100, 1920 px, 125%, TranslucentTB running; only the small program, no mouse or keyboard used), 02-Jan-2027:

| What | Result |
|---|---|
| First seen after the start | 0.2 to 0.4 s |
| With TranslucentTB | transparent, sharp, no box, text readable; TranslucentTB uses nothing extra |
| Screen off | player 0 ms, Explorer 0 ms in 10 s |
| Memory (private) | 48 MB |

**The review** found five important things, all fixed: a full pipe could stop the taskbar; the player did not follow the icons in Windows' "presentation" state; "hide while paused" removed it at every song change; a damaged cover ended the small program; the panel had a wrong size between screens of different scales.

It compiles for win-arm64, and the Linux build leaves the small program out.

**Known limits:** a new icon can lie under a dragged player for up to 2 s. After a right click and Esc the focus does not go back to the program before (the tray menu does the same).

**Not checked:** 100 and 150% (the Sandbox refuses another scale), a second screen, how it comes back when the screen is switched on again, the cost of the newest version on the laptop with the screen on, clicks and dragging in the real taskbar.
