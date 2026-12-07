# Gamepad and controller support (v0.6.6)

Snapshot: 6-Dec-2026, branch `dev/v0.6.6`. Desk research plus a read-only grep of the code. Items marked **(unverified)** were not confirmed against a primary source or by running code. Scope: PlayStation (DualShock 4, DualSense), Xbox, Nintendo (Switch Pro, Joy-Con) and generic pads, on Windows 11 and Linux.

Status: decided (D8 in [DECISIONS.md](DECISIONS.md)): `ppy.SDL3-CS` (MIT) with neutral prompts, scheduled after Phase 7. Implemented 2026-12-07 (`Helpers/UI/GamepadMapper.cs`, `Services/System/GamepadService.cs`, `Views/GamepadRouter.cs`); the text below is the pre-implementation research. Nothing was tested with a physical controller.

## 1. Current state

Bottom line: NullWave has **no controller input code at all**. There are no references to Gamepad, Joystick, XInput, SDL, HidSharp, GameInput, or HID APIs. The only `Controller` hits are unrelated class names (`Helpers/Diagnostics/PerfOverlayController.cs`, `Views/MainWindow.axaml.cs`, `Views/SettingsWindow.axaml.cs`, `Views/ProfileWindow.axaml.cs`, `Services/SmartSorting/HardwareDetector.cs`).

Relevant platform facts from the project files:

| Item | Value | Source |
|---|---|---|
| UI framework | Avalonia 12.1.4 (`Avalonia`, `Avalonia.Desktop`, `Avalonia.Headless`) | `Directory.Packages.props:9-10,33` |
| Target | net10.0 | `NullWave.csproj:5` |
| Compiled bindings | on by default | `NullWave.csproj:8` |
| Installer | Velopack 1.2.161 | `Directory.Packages.props:30` |
| Linux packaging | AppImage (per the v0.6.x build commits) | `git log` `6422b05` |

Implication: all input work is new. The navigation model below has to sit on top of Avalonia's existing focus system, and no existing key handling was checked for conflicts.

## 2. Library options compared

| Option | Platforms | Covers | Licence | Maintenance (as found) | AOT / trimming | Native shipping |
|---|---|---|---|---|---|---|
| **ppy.SDL3-CS** (`ppy/SDL3-CS`) | Win, Linux, macOS | SDL3 gamepad API, mapping DB, hotplug events | MIT (repo README and LICENCE) | Active upstream; the package is a dependency of osu-framework. Version listed inconsistently: 2025.1205.0 on one page, 2026.1002.1 in a feed snapshot **(unverified which is current)** | Not stated by the project **(unverified)** | Native `SDL3.dll` / `libSDL3.so` must be shipped. The README says binaries come from a "Build Native" workflow, so check the nupkg contents for win-x64 and linux-x64 **(unverified)** |
| **SDL3-CS** (`edwardgushchin/SDL3-CS`, NuGet `SDL3-CS`) | Win, Linux, macOS | Same SDL3 surface | Not shown on the NuGet page (links to a "License Info" page) | 3.4.20, updated 6-Nov-2026, about 203.6K downloads. Targets net7.0 to net10.0. **Not the ppy package**: the name is confusingly close | Not stated | Per-platform native package families (the managed wrapper is separate) |
| **Graphix-CS / Sdl3Sharp / CSDL3** | Varies | SDL3 wrappers | Varies | Forks or hand-written wrappers. Graphix-CS warns not to reference it together with SDL3-CS. Sdl3Sharp is alpha (0.0.2-alpha.4). | Varies | Varies. Avoid for now |
| **SDL2 via Silk.NET or SDL2-CS** | Win, Linux, macOS | Older SDL gamepad API | Silk.NET MIT; SDL zlib | Older. SDL2 is still supported, but SDL3 is the current line | Varies | Same native-shipping issue |
| **XInput (P/Invoke to `xinput1_4.dll`)** | Windows only | Xbox 360/One/Series pads, and any pad that Windows maps to XInput | Own code | Windows system DLL, not versioned by a package | Trivial P/Invoke, AOT-safe | **None**: the DLL ships with Windows. Does not see DualSense or Switch Pads directly |
| **Windows.Gaming.Input** (`Windows.Gaming.Input` WinRT) | Windows 10+ | Gamepad API, pads that WGI recognises | Platform | UWP-era API. Microsoft's GameInput page calls it the porting source, not the default **(from Microsoft docs, see sources)** | Needs WinRT projection; trimming has to be checked **(unverified)** | None (OS) |
| **GameInput** (Microsoft, NuGet / GDK) | Windows (PC) and Xbox | Microsoft's recommended input API for new code. Gamepad, raw HID and keyboard readings | Redistributable, Microsoft terms **(check)** | Current. Requires a GameInput runtime on PC **(unverified: whether it ships in-box on Windows 11 or needs a redistributable)** | No .NET binding verified. Would need P/Invoke to the COM-style C API **(unverified)** | Runtime redistribution **(unverified)** |
| **HidSharp** (`IntergatedCircuits/HidSharp`) | Win, Linux, macOS | Raw HID: DualSense, DS4, Switch Pro reports, any HID pad | Apache 2.0 per the author's site. Mirrors and package indices disagree (one lists "other"); the LICENSE file is the source of truth **(check)** | Last NuGet release 2.1.0 in 2019 per one listing, plus 2.6.4 on another mirror. Upstream commit date not verified | Pure managed; native `hidapi` on some platforms **(unverified)** | None for Windows; Linux needs udev rules for raw access |
| **SDL with HIDAPI drivers** (built into SDL3) | Win, Linux, macOS | DualSense, DS4 and Switch Pro via HIDAPI inside SDL, with rumble and sensors | Part of the SDL3 build | Maintained by SDL | Via the SDL binding | Same as SDL3 |

Recommendation of the options: **SDL3 (ppy.SDL3-CS) as the one stack** for both OSes, because SDL already handles the HID drivers for DualSense and Switch Pro, and it handles the mapping DB. Use the BCL `Windows` XInput P/Invoke as a fallback only if the SDL native DLL is rejected (no extra DLL). Do not write raw HID by hand.

## 3. Recommended stack

1. **Input:** `ppy.SDL3-CS` (MIT). Use `SDL_EVENT_GAMEPAD_ADDED`, `SDL_EVENT_GAMEPAD_REMOVED`, and the gamepad button and axis events. Use the SDL GameController mapping database (`gamecontrollerdb.txt`) so names are standardised across pads.
2. **Native shipping:** `SDL3.dll` in the Windows Velopack package, and `libSDL3.so` in the AppImage (`$ORIGIN` rpath or `LD_LIBRARY_PATH` wrapper). Both need a test on a clean VM before release **(unverified: AppImage rpath handling)**.
3. **Not chosen:** raw HidSharp (needs per-controller report parsing and Linux udev rules), GameInput (no verified .NET binding), WGI (legacy). XInput P/Invoke is kept as an emergency fallback.
4. **Trimming / AOT:** not verified against ppy.SDL3-CS. Add a smoke test that opens the native library under `PublishTrimmed` / `PublishAot` before committing to AOT **(unverified)**.
5. **Steam Input:** tell users, in the Integrations tab, that Steam Input can hide or double a pad (see section 7).

## 4. Button mapping table

Button names are from the SDL gamepad model, which uses **positions** (south, east, west, north) rather than printed labels. That is why Nintendo's A and B are swapped relative to Xbox. The mapping below is by position and should be checked against the SDL gamepad header before coding **(unverified against SDL source in this session)**.

| SDL position | Xbox | PlayStation | Nintendo (Switch Pro) | Generic / neutral |
|---|---|---|---|---|
| South | A | Cross | B | South (bottom face) |
| East | B | Circle | A | East (right face) |
| West | X | Square | Y | West (left face) |
| North | Y | Triangle | X | North (top face) |
| Left shoulder | LB | L1 | L | LB |
| Right shoulder | RB | R1 | R | RB |
| Left trigger (analog) | LT | L2 | ZL | LT |
| Right trigger (analog) | RT | R2 | ZR | RT |
| Back / select | View | Create / Share (DualSense); Share (DS4) | - (Minus on Pro) | Back |
| Start / menu | Menu | Options | + (Plus) | Start |
| Guide / home | Xbox | PS | Home | Guide |
| Left stick click | LS | L3 | LS | LS click |
| Right stick click | RS | R3 | RS | RS click |
| D-pad | D-pad | D-pad | D-pad | D-pad |
| Touchpad (DS4 / DualSense) | - | Touchpad click | - | Touchpad (optional) |

Joy-Con (single) reports are handled as a Switch Pro subset by SDL. Pairing two Joy-Cons into one virtual pad is **(unverified)**.

Labels in the UI should follow the **connected pad's** family when known, otherwise the neutral set.

## 5. Deadzones and input handling

- **XInput reference values (Microsoft XInput docs, from memory, not fetched in this session):** left stick deadzone 7849 of 32767, right stick 8689, triggers 30 of 255. These are the values Microsoft's sample uses and are a reasonable starting point for XInput pads. **(unverified against the docs page in this session)**
- **Radial versus axial:** radial deadzone (on the magnitude of the stick vector) gives smooth diagonal input. Axial (per axis) causes diagonal bias. Use radial for navigation and for seek / volume.
- **SDL:** SDL 3 applies its own joystick deadzones and exposes raw axes. Apply the app's own radial deadzone on top. Starting value of about 0.15 to 0.25 with a rescale of the remaining range **(common practice, unverified)**.
- **Drift:** stick drift on worn pads can be above 0.2. Expose the deadzone as a setting (default 0.2), not a hard-coded value.
- **Trigger threshold:** treat as pressed above about 0.5 for focus actions, and use the raw value for volume or seek.

## 6. Hot-plug

- **SDL:** `SDL_EVENT_GAMEPAD_ADDED`, `SDL_EVENT_GAMEPAD_REMOVED`, and `SDL_EVENT_GAMEPAD_REMAPPED` are the connect, disconnect, and remap events. On ADDED, call `SDL_OpenGamepad(id)` and keep the handle. On REMOVED, call `SDL_CloseGamepad` and drop the handle; SDL sends no further events for it. The wiki page for ADDED only links to the event-type page, so the exact rules are **(unverified: taken from SDL3 docs as remembered)**.
- **Multiple pads:** keep a dictionary of instance id to handle. Treat the most recently pressed pad as the active one, or the first one, and state which in settings.
- **Battery:** `SDL_GetGamepadPowerInfo` (SDL3) returns the battery level and state. Not checked in this session **(unverified)**.
- **XInput:** no hot-plug event; poll `XInputGetState` about once a second, and cache the result. Battery is available through `XInputGetBatteryInformation`.
- **GameInput:** exposes device add and remove callbacks. Not used here.
- **Reconnect:** on a REMOVED for the active pad, fall back to the next connected pad without losing the focus target.

## 7. Navigation model

Focus-based navigation on top of Avalonia's focus system:

| Control | Action |
|---|---|
| D-pad or left stick | Move focus (spatial, Avalonia `XYFocus`) |
| A / Cross (south) | Activate focused control (`Button.Command`) |
| B / Circle (east) | Back (close dialog, go up one level) |
| LB / RB (L1 / R1) | Switch tab (next / previous) |
| LT / RT (L2 / R2) | Seek or volume (optional, with a modifier) |
| Start / Options | Open the nav drawer or menu |
| Guide / PS | Ignored (the OS owns it) |
| Hold A (long press, about 600 ms) | Context action (for example, add to queue) **(design choice, not sourced)** |

Avalonia mapping: focus moves through `Focusable`, `IsTabStop`, and `TabIndex` on controls, which the Avalonia focus docs describe. Directional movement uses the 2D `XYFocus` scheme, per the Avalonia focus docs. The docs say that focus engagement is not implemented yet, so controls that handle the arrow keys themselves (such as sliders) need a check **(unverified in this version: the fetched docs were for the current tree, not 12.1.4)**.

Input bridge: SDL events are posted to the Avalonia UI thread through `Dispatcher.UIThread.Post`, then translated into `KeyEventArgs` or into calls to `Focus()` and `RaiseEvent`. Do not synthesise OS keystrokes.

Stick drift and repeat:
- Use a **repeat delay of about 400 ms** before auto-repeat starts, then a **rate of about 8 to 12 moves per second** while held.
- Only fire a move when the stick crosses the radial deadzone and passes a 50% threshold in one direction. Require the stick to return to neutral before the next move (edge trigger), so drift cannot repeat a move.
- Values above are common practice **(unverified)**.

## 8. Media controls

| Action | Input |
|---|---|
| Play / pause | A on the Now Playing screen, or Start hold |
| Next / previous | RB / LB while Now Playing is focused |
| Seek | Left stick X (hold, with the repeat rules above) |
| Volume | Right stick Y or LT/RT, with the deadzone |

Hardware media keys and the OS media session (SMTC on Windows, MPRIS on Linux) are a separate task and not covered here **(unverified: whether NullWave already registers SMTC)**.

## 9. Prompts and licensing

Desk research found no official Sony, Microsoft, or Nintendo button-icon licence terms in this session. Community sources disagree, so this section is a risk summary, not legal advice.

| Set | Safe to ship? | Basis |
|---|---|---|
| Own neutral glyphs (A/B/X/Y text, drawn shapes) | **Yes** | You own the art |
| Generic labels ("South", "A/Cross") as text | Yes | Plain text |
| Kenney Input Prompts pack | Likely yes (CC0) **(check the licence file in the download)** | Not verified in this session |
| OpenGameArt controller prompt packs | **Check each licence.** Some packs drop the Sony shapes because of Sony's trademark | Community comments only |
| Xbox button glyphs (Microsoft) | **Needs check.** Microsoft's brand guidelines require agreement; no public statement found | Not found |
| PlayStation shapes (triangle, circle, cross, square) | **Needs check.** Treated as trademarked by community sources | Community comments only |
| Nintendo button glyphs | **Needs check.** Treated as trademarked | Not found |

Recommendation: ship the **neutral set** as the default, with an opt-in "use platform labels" setting that shows text only (for example "Cross"), not logos, and check the platform developer guidelines before adding any real glyphs.

## 10. Open questions

1. Does the ppy.SDL3-CS nupkg bundle native `SDL3.dll` and `libSDL3.so` for win-x64 and linux-x64, and what version is current?
2. Does SDL3 apply a deadzone to raw axes, and if so, what is the default?
3. Does a PS or Switch pad that Steam Input hides still appear through SDL? (Steam Input creates virtual pads and may hide the physical one, from memory, **unverified**.)
4. Is GameInput redistributable, and does it need a runtime on Windows 11? Only needed if SDL is rejected.
5. Does AppImage rpath resolve `libSDL3.so` without a wrapper?
6. Trimming and AOT: does ppy.SDL3-CS survive `PublishTrimmed` and `PublishAot`?
7. Avalonia 12.1.4 focus: do the `XYFocus` and focus-engagement behaviours match the docs fetched here (which were for an older tree)?
8. Which glyph licences hold for shipping (Microsoft, Sony, Nintendo), and does a developer agreement exist for each?
9. How does NullWave handle Linux raw HID access (udev rules) if HIDAPI is used through SDL?

## 11. Sources

- ppy.SDL3-CS repository (MIT, binding scope, build workflow): https://github.com/ppy/SDL3-CS
- ppy.SDL3-CS NuGet package: https://www.nuget.org/packages/ppy.SDL3-CS
- SDL3-CS (edwardgushchin) NuGet package: https://www.nuget.org/packages/SDL3-CS
- SDL_GetGamepadSensorData (SDL3 wiki): https://wiki.libsdl.org/SDL3/SDL_GetGamepadSensorData
- SDL_EVENT_GAMEPAD_ADDED (SDL3 wiki stub): https://wiki.libsdl.org/SDL3/SDL_EVENT_GAMEPAD_ADDED
- HidSharp (author's site, Apache 2.0 claim): https://zer7.com/software/hidsharp
- HidSharp mirror (TeamMajdata): https://gh.r-mj.com/TeamMajdata/HidSharp
- Steam Input duplicate-device reports (user reports only): https://steamcommunity.com/groups/SteamClientBeta/discussions/1/1649918688128349405
- Steam Input workarounds (community guide): https://windowsreport.com/?p=1469273
- DualSense as DirectInput device on Windows (Microsoft Q&A): https://learn.microsoft.com/en-us/answers/questions/3876833/dualsense-controller-is-connecting-to-windows-howe
- GameInput readings (Microsoft Learn): https://learn.microsoft.com/en-us/gaming/gdk/docs/features/common/input/overviews/input-readings
- GameInput fundamentals (Microsoft Learn): https://learn.microsoft.com/en-us/gaming/gdk/_content/gc/input/overviews/input-fundamentals
- XInput (Microsoft Learn): https://learn.microsoft.com/en-us/windows/desktop/xinput
- Avalonia focus docs: https://docs.avaloniaui.net/docs/input-interaction/focus
- Avalonia KeyboardNavigation API: https://docs.avaloniaui.net/api/avalonia/input/keyboardnavigation
- Sony / Xbox / Nintendo icon licensing (community threads only, no official source found): https://opengameart.org/comment/84611
