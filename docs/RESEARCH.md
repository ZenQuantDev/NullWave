# Research

> Merged from separate files on 14-Dec-2026. Contents:

- [Keyboard-only navigation and shortcuts (research)](#keyboard-only-navigation-and-shortcuts-research)
- [Gamepad and controller support (v0.6.6)](#gamepad-and-controller-support-v066)
- [P2P sharing research (v0.6.6)](#p2p-sharing-research-v066)
- [Listening Streaks: Design Research](#listening-streaks-design-research)
- [Research 05: Multi-image wallpaper scenes (3 to 10 photos per scene)](#research-05-multi-image-wallpaper-scenes-3-to-10-photos-per-scene)
- [Research 06: plugin isolation, permissions and a NullWave plugin store](#research-06-plugin-isolation-permissions-and-a-nullwave-plugin-store)
- [07 - NullWave GitHub-hosted website: research and plan](#07---nullwave-github-hosted-website-research-and-plan)
- [08 - Networking, proxy, and download speed research](#08---networking-proxy-and-download-speed-research)
- [NullWave licence review (2026-12-07)](#nullwave-licence-review-2026-12-07)
- [Media keys, YouTube mixes, SDL licence texts, wallpaper sources (2026-12-07)](#media-keys-youtube-mixes-sdl-licence-texts-wallpaper-sources-2026-12-07)
- [Free images for the wallpaper catalog (12-Dec-2026)](#free-images-for-the-wallpaper-catalog-12-dec-2026)
- [12. Ideas from other open-source players (12-Dec-2026)](#12-ideas-from-other-open-source-players-12-dec-2026)
- [13. Plugin sandboxing: analysis and plan (12-Dec-2026)](#13-plugin-sandboxing-analysis-and-plan-12-dec-2026)

---

## Keyboard-only navigation and shortcuts (research)

Snapshot: 6-Dec-2026, branch `dev/v0.6.6`. Read-only audit of the code plus web research. Nothing in the application
was changed. Items marked **(unverified)** were not confirmed against a primary source or by running the app.

### Decision

Approved in [research decisions and implementation order](PROJECT.md#research-decisions-and-implementation-order), item D1 (Phase 1):

- Single-letter shortcuts (`N`, `P`, `M`) stay on by default.
- A global switch turns single-letter shortcuts off (WCAG 2.1.4, section 3.4).
- A user-editable `keymap.json` (section 5) holds the bindings. Phase 1 also adds the Help tab listing of all shortcuts.

Section 4 is the proposed keymap and follows this decision. Open question 7 in DECISIONS.md (key-to-code mapping) is still open.

### 1. Current state

Bottom line: NullWave has a small set of window-level keys in one handler. Playback has keys, but there are no
global media keys, no keyboard reorder in the queue, no library-tab or settings-tab keys, and the Help tab lists only
part of what exists. Nothing is remappable.

#### 1.1 Where keys are handled

| File (lines) | Scope | What it binds |
|---|---|---|
| `Views/MainWindow.axaml.cs:282-325` (`OnKeyDown`, wired at `Views/MainWindow.axaml:18`) | Main window, bubbling | `Esc` clears global search when it has focus. `Ctrl+L` focuses and selects search. `Alt` (either side) or `F10` toggles the menu bar. `Ctrl+B` collapses the sidebar. `F11` or `Alt+Enter` toggles fullscreen. `F3` toggles the perf overlay. Then, unless focus is in a text input (`IsWithinTextInput`): `Space` play/pause, `Left`/`Right` seek, `M` mute, `N` next, `P` previous. |
| `Views/Windows/SettingsWindow.axaml.cs:45-48` | Settings window | `F3` only. |
| `Views/Windows/ProfileWindow.axaml:51-54` and `Views/Windows/ProfileWindow.axaml.cs:57-69` | Profile window | `KeyBinding` `Ctrl+S` (manual save) and `Ctrl+E` (copy share string). Code-behind `F3`, `Esc`. |
| `Views/Windows/OnboardingWindow.axaml.cs:189-199` | Onboarding | `Enter` (next), `Escape` (back, not on the last step). |
| `Views/Dialogs` `CreateFolderDialog.axaml.cs:19-22`, `CreatePlaylistDialog.axaml.cs:19-22` | Dialogs | `Enter` confirms, `Esc` cancels. These are the only confirm/cancel keys found. |
| `Views/Controls/TrackListView.axaml.cs:196-210` | Library list | `Delete` removes the selected track(s), or calls bulk remove when several are selected. Skipped when focus is in a text input. |
| `Views/Controls/QueueView.axaml.cs:54-61` | Queue list | `Delete` removes the selected queue entry. Reorder exists only as drag and drop (`OnQueueItemDrop`, lines 86-95). |
| `Views/Controls/FileBrowserView.axaml.cs:132-175` | File browser | `Enter` opens, `F5` refreshes, `Alt+Up` goes up one folder. Path editor: `Enter` commits, `Esc` cancels. |
| `Views/Menus/TrackMenu.cs:86-87`, `Views/Controls/QueueView.axaml.cs:50` | Context menus | Show the text `Del` as a label only. No `InputGesture` or `HotKey` is attached, so the menu item does not fire from the key. |

Searches with no hits in `*.cs` and `*.axaml` (whole repo, excluding `bin`): `RegisterHotKey`, `GlobalHotKey`,
`NHotkey`, `SystemMediaTransport`, `Tmds.DBus`, `MPRIS`, `MediaPlayPause`, `VolumeUp`, `HotKeyManager`, `AccessKey`.
The only `KeyBinding` elements are the two in `ProfileWindow.axaml`.

Media keys and SMTC are on the roadmap, not built: `docs/AUDIO-ROADMAP.md:66,90` (Windows SMTC via WinRT interop,
Linux MPRIS via Tmds.DBus, "planned for v0.7.0") and `ROADMAP.md:32,586`.

#### 1.2 What the Help tab tells users

`Views/Settings/HelpTab.axaml:103-132` shows six entries: Space, N / P, arrows (seek), M, Ctrl+B, Alt (menu bar).
Labels come from `Helpers/Localization/Locales.cs:225-231` and `Locales.ru.cs:205-211` (English and Russian only).

Not listed although they work: `Ctrl+L`, `F10`, `F11`, `Alt+Enter`, `F3`, `Delete`, `Ctrl+S` / `Ctrl+E` (profile),
`Enter` / `Esc` in dialogs, `Alt+Up` in the file browser.

#### 1.3 Framework

- `Directory.Packages.props:9-12`: Avalonia 12.1.4, Avalonia.Desktop, Fluent theme 12.1.4. The user's "Avalonia 12" is confirmed.
- Key handling uses bubbling `KeyDown` on the window. Child controls see keys first. A child that sets `Handled`
  stops the window handler. This is a risk for `Space` and arrow keys on focused buttons or lists. **(unverified:
  whether `Button` and `ListBox` consume `Space` and arrows before the window sees them. Needs a manual test.)**

#### 1.4 Focus and tab order

- I did not inspect `TabIndex`, `IsTabStop`, `Focusable`, or `FocusAdorner` usage in detail. They appeared in a count
  search (for example `Themes/ControlStyles.axaml`, `Views/Dialogs/CreatePlaylistDialog.axaml`) but I did not read those hits.
  **(unverified)**
- No `AccessKey` (mnemonic) use was found, so Alt+letter menu access is absent.
- `Esc` clears search only when `GlobalSearchBox` is focused (`MainWindow.axaml.cs:286`). Elsewhere `Esc` does nothing.
- No code moves focus between the sidebar, the list, and the player. Keyboard users rely on Tab order alone.

### 2. Gaps

Gaps against the list of core actions (a user should be able to do each without a mouse):

| Action | Key today | Gap |
|---|---|---|
| Play / pause | `Space` | Works only when focus is outside a text box. Not in the Help tab's full list of states. |
| Next / previous | `N` / `P` | Works. Single letters, so they fail WCAG 2.1.4 (see section 3.4). |
| Seek | `Left` / `Right` (±10 s) | Fires even when a list or tree has focus. Expect a conflict with list navigation (**unverified**). No larger jump. |
| Volume | none | No up/down key. Mute only. |
| Hardware media keys | none | No SMTC (Windows) or MPRIS (Linux). Planned for v0.7.0. |
| Global shortcuts (work when NullWave is not focused) | none | No `RegisterHotKey`. Acceptable as a default. |
| Search focus | `Ctrl+L` | Works. `Ctrl+F` (the common alternative) does nothing. |
| Queue: remove | `Delete` | Works. |
| Queue: reorder | none | Drag and drop only. Needs a key pair. |
| Library: remove | `Delete` | Works, no confirmation dialog **(unverified)**. |
| Library and queue tab switching | none | No keys for the main views. |
| Dialogs: confirm / cancel | `Enter` / `Esc` | Only two dialogs and onboarding. Other dialogs unverified. |
| Settings tabs | none | No next or previous tab key. |
| Focus between panels | none | Tab only. No F6-style pane cycle. |
| Command palette | none | Not present. |
| Shortcut cheat sheet | none (Help tab only) | Help tab is incomplete and has no keys to open it. |
| Remap or disable shortcuts | none | Nothing is configurable. |
| Alt+letter menu access | none | `AccessKey` not used. |

Conflicts and risks already in the code:

- `Alt` alone toggles the menu bar on every press (`MainWindow.axaml.cs:297-305`). This blocks any future Alt-chord
  shortcut unless it is checked for "Alt pressed alone".
- `Alt+Up` is "go up" in the file browser (`FileBrowserView.axaml.cs:172`). It cannot be reused for queue reorder unless
  scoped to the queue.
- `Left` / `Right` are global seek. They conflict with any future list or tree keys.
- `Ctrl+S` is profile save only (`ProfileWindow.axaml:52`). Not global.
- `Esc` is not a global "back" or "close panel" key.

### 3. Conventions

#### 3.1 Desktop players and power-user apps

| App | What was confirmed | Source |
|---|---|---|
| VS Code | Command palette `Ctrl+Shift+P` (Windows and Linux). Keybindings editor `Ctrl+K Ctrl+S`. Default key list via "Preferences: Open Default Keyboard Shortcuts (JSON)". `Help > Keyboard Shortcut Reference` prints a cheat sheet. User overrides in `keybindings.json`. | [VS Code default keybindings](https://code.visualstudio.com/docs/reference/default-keybindings), [VS Code keybindings](https://code.visualstudio.com/docs/configure/keybindings) (search snippets; pages not fetched) |
| Spotify desktop (Windows) | `Space` play/pause, `M` mute, `Ctrl+L` search, `Ctrl+S` shuffle, `Ctrl+R` repeat, `Alt+Shift+0` library, `Alt+Shift+1` playlists, `Alt+Shift+H` home, `Alt+Shift+Q` queue, `Ctrl+/` help. | [Spotify keyboard shortcuts](https://support.spotify.com/us/article/Keyboard-shortcuts/) (search snippet; Windows symbols partly lost in extraction **(unverified)**) |
| foobar2000 | Could not get a reliable default list. Search returned forum posts. Shortcuts are edited under Preferences > General > Keyboard shortcuts. Common claims (`Ctrl+F` search, `Ctrl+P` preferences) come from a generic tutorial and are **unverified**. | Search results only; no primary source |
| Strawberry, MusicBee, VLC, Winamp, Raycast, Sublime, Vim | **Not researched in this pass.** Gap. | None |

Convention takeaways, all supported by the VS Code and Spotify rows above:

- Space = play/pause and `M` = mute are near-universal in music apps.
- Ctrl+L = search is Spotify's Windows choice. `Ctrl+F` is the more general choice. NullWave should accept both.
- Shortcuts for views use either `Alt+Shift+<key>` (Spotify) or `Ctrl+<digit>`. The Spotify form is a multi-modifier
  chord; the proposed `Ctrl+<digit>` form avoids `Ctrl+Alt`, which is AltGr (see section 3.5). Choice is a judgement, not sourced.
- A command palette and a cheat sheet are standard in editor-style apps. Both are reached by a single key chord.

#### 3.2 Media keys

- **Windows SMTC.** [Microsoft Learn](https://learn.microsoft.com/en-us/uwp/api/windows.media.systemmediatransportcontrols) states that UWP apps using `MediaPlayer`
  are integrated with SMTC automatically. Desktop apps that do not use `MediaPlayer` must get an SMTC instance
  themselves and listen for `ButtonPressed`, `PlaybackPositionChangeRequested`, and related events. The page does not
  cover the desktop interop route (`GetForWindow` via `ISystemMediaTransportControlsInterop`) **(unverified; from prior knowledge)**.
  Inference: NullWave uses LibVLCSharp, not `Windows.Media.Playback.MediaPlayer`, so it gets no automatic SMTC.
- **Linux MPRIS.** The MPRIS spec page at `specifications.freedesktop.org/mpris` returned 404 in this pass. The
  `org.mpris.MediaPlayer2.Player` methods (`PlayPause`, `Next`, `Previous`, `Seek`, `Volume`) are from prior knowledge **(unverified)**.
- Hardware media keys are not global shortcuts. They go to the app that owns the SMTC session, so SMTC is the path.
  No `RegisterHotKey` is needed for them **(inference)**.

#### 3.3 Global hotkeys (Windows)

From [RegisterHotKey](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-registerhotkey):

- Modifiers are `MOD_ALT`, `MOD_CONTROL`, `MOD_SHIFT`, `MOD_WIN`, plus `MOD_NOREPEAT` (Vista and later).
- `WM_HOTKEY` goes to the window or thread that registered the key.
- Registration fails if the combination is already registered by another app.
- Combinations with the Windows key are reserved for the OS.
- `F12` is reserved for the debugger and should not be registered.
- Default OS keys such as `PrintScreen` can be overridden while one of the app's windows is in the foreground.

Recommendation: do not ship any global hotkeys by default. A user who wants "play/pause from any app" can opt in,
and the default should only use SMTC (see section 3.2).

#### 3.4 Accessibility: WCAG 2.1.4 Character Key Shortcuts (Level A)

From [Understanding SC 2.1.4](https://www.w3.org/WAI/WCAG21/Understanding/character-key-shortcuts.html), fetched in this pass:

- A shortcut that uses only printable characters (letters, and by extension digits and punctuation) must satisfy at least one of:
  1. **Turn off:** a mechanism disables it.
  2. **Remap:** the user can add a non-printable key (Ctrl, Alt) to it.
  3. **Active only on focus:** it works only when its component has focus.
- The criterion covers shortcuts that need Shift or AltGr, and sequences of character keys.
- Intent: prevent accidental activation, and protect speech-input users whose speech turns into key presses.

Applied to NullWave: `Space` is not a printable character, so it is fine. `N`, `P`, and `M` are printable and work globally
(outside text fields). They need a turn-off switch or a remap. The `Ctrl+L`, `Ctrl+B`, `Delete`, `Left`, and `Right`
keys are fine. Adding a disable switch for single-letter keys (with the user's choice saved) makes NullWave compliant.

#### 3.5 Layout and reserved keys

- On Windows, AltGr is delivered as `Ctrl+Alt`. A `Ctrl+Alt+<letter>` binding can fire when a user types a character
  on AltGr layouts (Polish, German, Hungarian). Avoid `Ctrl+Alt` bindings. **(known behaviour; not sourced in this pass)**
- `F10` and `Alt` are menu keys on Windows. `F1` is help. `F3`, `F5`, `F11` are app-defined in Explorer and browsers.
- Browser and OS reserved keys (`Ctrl+N`, `Ctrl+W`, `Ctrl+Tab` in some hosts) are avoided by the proposed keymap where
  possible. **(unverified against all platforms)**

#### 3.6 Cheat-sheet and palette UX

- "Press `?` or `F1`" opens a cheat sheet. VS Code uses `Help > Keyboard Shortcut Reference` for the same purpose.
  Recommendation: `F1` (no conflict in NullWave), and the cheat sheet is generated from the same keymap table, so it
  cannot drift.
- Command palette: `Ctrl+Shift+P` is the VS Code choice on Windows and Linux (sourced). Sublime and Raycast were not checked.
  Decided (2026-12-11): NullWave uses `Ctrl+K` for search; the R6 palette takes the same key.

### 4. Proposed keymap

Defaults for a fresh install. Column "Status" marks whether the key exists today.

| Action | Default key | Status | Reason | Conflicts / notes |
|---|---|---|---|---|
| Play / pause | `Space` | exists | Universal in music apps. | Must not fire when a button or list consumes Space. Test. |
| Next track | `N` (also `Ctrl+Right`) | exists (`N`); `Ctrl+Right` new | `N` stays on by default (D1). `Ctrl+Right` is a non-printable alternative for users who turn single-letter keys off. | `Ctrl+Right` moves caret in text boxes. Guard with text-input check. |
| Previous track | `P` (also `Ctrl+Left`) | exists (`P`); `Ctrl+Left` new | Mirror of Next (D1). | Same as above. |
| Seek back 10 s | `Left` | exists | Keep. | Conflicts with list or tree keys. Only when the list does not handle Left. |
| Seek forward 10 s | `Right` | exists | Keep. | As above. |
| Seek back 30 s | `Shift+Left` | new | Larger jump. | Shift+arrow selects text in boxes; guard. |
| Seek forward 30 s | `Shift+Right` | new | As above. | As above. |
| Volume up | `Ctrl+Up` | new | No existing use. | Avoid plain `Up` (list navigation). |
| Volume down | `Ctrl+Down` | new | Mirror. | As above. |
| Mute | `M` | exists | Universal. | Printable. On by default (D1); the global single-letter switch turns it off (WCAG 2.1.4). |
| Search focus | `Ctrl+L` | exists | Keep. Spotify uses it on Windows. | None. |
| Search focus (alias) | `Ctrl+F` | new | Common across apps. | None found. |
| Search focus (main key) | `Ctrl+K` | built | Asked for by the maintainer, 2026-12-11. | None found. |
| Clear search / leave search | `Esc` | exists | Keep. | Currently only when search has focus. |
| Library tab | `Ctrl+1` | new | Editor-style tab switch. | Tab list to be confirmed in code **(unverified)**. |
| Queue view | `Ctrl+2` | new | As above. | As above. |
| Playlists view | `Ctrl+3` | new | As above. | As above. |
| Remove queue entry | `Delete` | exists | Keep. | None. |
| Move queue entry up / down | `Alt+Up` / `Alt+Down` | new | VS Code "move line" convention. | `Alt+Up` is "go up" in the file browser. Scope to queue focus only. |
| Remove track from library | `Delete` | exists | Keep. | Consider a confirm dialog for bulk remove. |
| Confirm dialog | `Enter` | exists (2 dialogs) | Keep. | Apply to all dialogs. |
| Cancel dialog | `Esc` | exists (2 dialogs) | Keep. | As above. |
| Next settings tab | `Ctrl+Tab` | new | Browser convention. | Check the Settings window does not use it. |
| Previous settings tab | `Ctrl+Shift+Tab` | new | Mirror. | As above. |
| Open settings | `Ctrl+,` | new | Windows and VS Code convention. | None found. |
| Toggle sidebar | `Ctrl+B` | exists | Keep. | None. |
| Toggle menu bar | `F10` | exists | Keep. | `Alt` alone also toggles it. Keep only if Alt-chords are not added. |
| Focus next panel | `F6` / `Shift+F6` | new | Windows pane-cycle convention. | Verify focus order. |
| Fullscreen | `F11` | exists | Keep. | None. |
| Perf overlay | `F3` | exists | Keep. | Developer only. Consider hiding behind Dev tab. |
| Command palette | `Ctrl+K` | R6, v0.7.0 | The maintainer's choice. Until then `Ctrl+K` focuses the search box. | None found. |
| Shortcut cheat sheet | `F1` | new | Windows help convention. Generated from keymap. | None found. |
| Hardware play / next / prev | media keys | new (SMTC / MPRIS) | Expected by users. | Needs SMTC (Windows) and MPRIS (Linux). Not remappable in-app. |
| Global hotkeys | none | none | Avoid stealing OS and app keys. | Opt-in only, if ever. |

Keys deliberately not assigned: `Ctrl+Alt+*` (AltGr), `Win+*` (OS reserved), `F12` (debugger), `Ctrl+W`, `Ctrl+N`,
`Ctrl+Q` (common app or OS keys that users expect to close or quit).

### 5. Settings and storage design

Proposal: one JSON file, hand-editable, with a settings UI that writes the same file.

- Location: Windows `%LOCALAPPDATA%\NullWave\keymap.json`; Linux `$XDG_CONFIG_HOME/nullwave/keymap.json` (default
  `~/.config/nullwave/`). Portable mode (ROADMAP) would put it next to the exe. **Existing settings location not checked;
  confirm against the current config service before choosing.** (unverified)
- Schema:

```json
{
  "version": 1,
  "singleLetterShortcuts": true,
  "bindings": {
    "playpause": ["Space"],
    "next": ["Ctrl+Right", "N"],
    "prev": ["Ctrl+Left", "P"],
    "search": ["Ctrl+L", "Ctrl+F"]
  }
}
```

- Each action has a stable ID. Values are arrays of gesture strings in Avalonia `KeyGesture.Parse` format
  (for example `Ctrl+Shift+P`). An empty array disables the action.
- Load: read the file, parse each gesture with `KeyGesture.TryParse`, and fall back to the default for any bad action
  (log a warning, do not crash). Reject a gesture that is a reserved key (section 4).
- Conflicts: detect two actions with the same gesture in the same scope. Show a warning in the settings UI and let the
  user pick one.
- `singleLetterShortcuts: false` disables `N`, `P`, `M`, and any other printable-character bindings. This satisfies WCAG 2.1.4.
- Reset to defaults: delete the `bindings` key or the file.
- The Help tab and the `F1` cheat sheet read the same table, so they cannot drift from the real bindings.
- Hot reload is optional. The file is read at startup and after the settings page saves it.
- Testing: unit tests for parsing, fallback on bad input, conflict detection, and the single-letter switch. Per the
  repo's workflow rules, run build and `dotnet test` after the change.

### 6. Open questions

1. Does a focused `Button` or `ListBox` consume `Space`, `Left`, and `Right` before `MainWindow.OnKeyDown` runs? Needs a
   manual test on Windows and Linux.
2. Are `TabIndex`, `IsTabStop`, `Focusable`, and `FocusAdorner` set anywhere in the views? I did not read the hits.
3. Does the Avalonia 12 focus and `KeyBinding` behaviour match the 11 docs? The official Avalonia pages were not fetched
   (the search snippet says `KeyBinding` fires only when its owner has focus, and that `HotKeyManager.HotKey` is the
   window-wide option). **(unverified)**
4. Which tabs exist in the library and queue views (needed for `Ctrl+1..3`)?
5. MPRIS spec methods and property ranges: the fetch returned 404. Need a second source before implementing.
6. Does `Ctrl+,` or `Ctrl+Tab` conflict with any existing WebView or dialog in the app?
7. Where does the existing settings file live? The keymap should sit beside it.
8. Research gaps: Strawberry, MusicBee, VLC, Winamp, Raycast, Sublime, Vim-style chords, and the Windows SMTC interop route for desktop apps.

### 7. Sources

Fetched in this pass:
- [WCAG 2.1 Understanding SC 2.1.4 Character Key Shortcuts](https://www.w3.org/WAI/WCAG21/Understanding/character-key-shortcuts.html)
- [RegisterHotKey function (Win32)](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-registerhotkey)
- [SystemMediaTransportControls class (Windows.Media)](https://learn.microsoft.com/en-us/uwp/api/windows.media.systemmediatransportcontrols)

Seen as search results only (not fetched):
- [VS Code default keybindings](https://code.visualstudio.com/docs/reference/default-keybindings)
- [VS Code keybindings configuration](https://code.visualstudio.com/docs/configure/keybindings)
- [Spotify keyboard shortcuts](https://support.spotify.com/us/article/Keyboard-shortcuts/)
- [Avalonia keyboard and hotkeys](https://docs.avaloniaui.net/docs/input/hotkeys)
- [Avalonia creating mouse and keyboard shortcuts](https://docs.avaloniaui.net/docs/concepts/input/binding-key-and-mouse)

Failed or not used:
- MPRIS Player interface: `specifications.freedesktop.org/mpris/latest/Player.html` returned 404 (http and https).
- Avalonia hotkeys page fetch returned 404.
- foobar2000 search returned forum posts only; no primary default list.

Repo references: see section 1, plus `docs/AUDIO-ROADMAP.md`, `ROADMAP.md`, `Directory.Packages.props`.

---

## Gamepad and controller support (v0.6.6)

Snapshot: 6-Dec-2026, branch `dev/v0.6.6`. Desk research plus a read-only grep of the code. Items marked **(unverified)** were not confirmed against a primary source or by running code. Scope: PlayStation (DualShock 4, DualSense), Xbox, Nintendo (Switch Pro, Joy-Con) and generic pads, on Windows 11 and Linux.

Status: decided (D8 in [research decisions and implementation order](PROJECT.md#research-decisions-and-implementation-order)): `ppy.SDL3-CS` (MIT) with neutral prompts, scheduled after Phase 7. Implemented 2026-12-07 (`Helpers/UI/GamepadMapper.cs`, `Services/System/GamepadService.cs`, `Views/GamepadRouter.cs`); the text below is the pre-implementation research. Nothing was tested with a physical controller.

### 1. Current state

Bottom line: NullWave has **no controller input code at all**. There are no references to Gamepad, Joystick, XInput, SDL, HidSharp, GameInput, or HID APIs. The only `Controller` hits are unrelated class names (`Helpers/Diagnostics/PerfOverlayController.cs`, `Views/MainWindow.axaml.cs`, `Views/Windows/SettingsWindow.axaml.cs`, `Views/Windows/ProfileWindow.axaml.cs`, `Services/SmartSorting/HardwareDetector.cs`).

Relevant platform facts from the project files:

| Item | Value | Source |
|---|---|---|
| UI framework | Avalonia 12.1.4 (`Avalonia`, `Avalonia.Desktop`, `Avalonia.Headless`) | `Directory.Packages.props:9-10,33` |
| Target | net10.0 | `NullWave.csproj:5` |
| Compiled bindings | on by default | `NullWave.csproj:8` |
| Installer | Velopack 1.2.161 | `Directory.Packages.props:30` |
| Linux packaging | AppImage (per the v0.6.x build commits) | `git log` `6422b05` |

Implication: all input work is new. The navigation model below has to sit on top of Avalonia's existing focus system, and no existing key handling was checked for conflicts.

### 2. Library options compared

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

### 3. Recommended stack

1. **Input:** `ppy.SDL3-CS` (MIT). Use `SDL_EVENT_GAMEPAD_ADDED`, `SDL_EVENT_GAMEPAD_REMOVED`, and the gamepad button and axis events. Use the SDL GameController mapping database (`gamecontrollerdb.txt`) so names are standardised across pads.
2. **Native shipping:** `SDL3.dll` in the Windows Velopack package, and `libSDL3.so` in the AppImage (`$ORIGIN` rpath or `LD_LIBRARY_PATH` wrapper). Both need a test on a clean VM before release **(unverified: AppImage rpath handling)**.
3. **Not chosen:** raw HidSharp (needs per-controller report parsing and Linux udev rules), GameInput (no verified .NET binding), WGI (legacy). XInput P/Invoke is kept as an emergency fallback.
4. **Trimming / AOT:** not verified against ppy.SDL3-CS. Add a smoke test that opens the native library under `PublishTrimmed` / `PublishAot` before committing to AOT **(unverified)**.
5. **Steam Input:** tell users, in the Integrations tab, that Steam Input can hide or double a pad (see section 7).

### 4. Button mapping table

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

### 5. Deadzones and input handling

- **XInput reference values (Microsoft XInput docs, from memory, not fetched in this session):** left stick deadzone 7849 of 32767, right stick 8689, triggers 30 of 255. These are the values Microsoft's sample uses and are a reasonable starting point for XInput pads. **(unverified against the docs page in this session)**
- **Radial versus axial:** radial deadzone (on the magnitude of the stick vector) gives smooth diagonal input. Axial (per axis) causes diagonal bias. Use radial for navigation and for seek / volume.
- **SDL:** SDL 3 applies its own joystick deadzones and exposes raw axes. Apply the app's own radial deadzone on top. Starting value of about 0.15 to 0.25 with a rescale of the remaining range **(common practice, unverified)**.
- **Drift:** stick drift on worn pads can be above 0.2. Expose the deadzone as a setting (default 0.2), not a hard-coded value.
- **Trigger threshold:** treat as pressed above about 0.5 for focus actions, and use the raw value for volume or seek.

### 6. Hot-plug

- **SDL:** `SDL_EVENT_GAMEPAD_ADDED`, `SDL_EVENT_GAMEPAD_REMOVED`, and `SDL_EVENT_GAMEPAD_REMAPPED` are the connect, disconnect, and remap events. On ADDED, call `SDL_OpenGamepad(id)` and keep the handle. On REMOVED, call `SDL_CloseGamepad` and drop the handle; SDL sends no further events for it. The wiki page for ADDED only links to the event-type page, so the exact rules are **(unverified: taken from SDL3 docs as remembered)**.
- **Multiple pads:** keep a dictionary of instance id to handle. Treat the most recently pressed pad as the active one, or the first one, and state which in settings.
- **Battery:** `SDL_GetGamepadPowerInfo` (SDL3) returns the battery level and state. Not checked in this session **(unverified)**.
- **XInput:** no hot-plug event; poll `XInputGetState` about once a second, and cache the result. Battery is available through `XInputGetBatteryInformation`.
- **GameInput:** exposes device add and remove callbacks. Not used here.
- **Reconnect:** on a REMOVED for the active pad, fall back to the next connected pad without losing the focus target.

### 7. Navigation model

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

### 8. Media controls

| Action | Input |
|---|---|
| Play / pause | A on the Now Playing screen, or Start hold |
| Next / previous | RB / LB while Now Playing is focused |
| Seek | Left stick X (hold, with the repeat rules above) |
| Volume | Right stick Y or LT/RT, with the deadzone |

Hardware media keys and the OS media session (SMTC on Windows, MPRIS on Linux) are a separate task and not covered here **(unverified: whether NullWave already registers SMTC)**.

### 9. Prompts and licensing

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

### 10. Open questions

1. Does the ppy.SDL3-CS nupkg bundle native `SDL3.dll` and `libSDL3.so` for win-x64 and linux-x64, and what version is current?
2. Does SDL3 apply a deadzone to raw axes, and if so, what is the default?
3. Does a PS or Switch pad that Steam Input hides still appear through SDL? (Steam Input creates virtual pads and may hide the physical one, from memory, **unverified**.)
4. Is GameInput redistributable, and does it need a runtime on Windows 11? Only needed if SDL is rejected.
5. Does AppImage rpath resolve `libSDL3.so` without a wrapper?
6. Trimming and AOT: does ppy.SDL3-CS survive `PublishTrimmed` and `PublishAot`?
7. Avalonia 12.1.4 focus: do the `XYFocus` and focus-engagement behaviours match the docs fetched here (which were for an older tree)?
8. Which glyph licences hold for shipping (Microsoft, Sony, Nintendo), and does a developer agreement exist for each?
9. How does NullWave handle Linux raw HID access (udev rules) if HIDAPI is used through SDL?

### 11. Sources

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

---

## P2P sharing research (v0.6.6)

Snapshot: 6-Dec-2026, branch `dev/v0.6.6`. Read-only. This goes deeper than [p2p research v066](PLANS.md#p2p-research-v066), which covers the first survey. Items marked **(unverified)** were not confirmed against a primary source or by running code.

### 1. Current state (file paths)

Bottom line: NullWave still has **no network P2P code**. Nothing listens, discovers, or dials. What exists is an offline identity, signed badges, and copy-paste share strings. The prior claims were re-checked against the code and hold.

### Decision

Approved in [research decisions and implementation order](PROJECT.md#research-decisions-and-implementation-order), items D5 and P3 to P7:

- **Transport (D5):** TLS 1.3 with full certificate hash pinning (section 8.2). Use `SslStream` or QUIC, or an MIT/Apache-2.0 library.
- **Pairing (D5):** QR code pairing (section 4 and 8.4). Signed profile payloads (section 2.4). No share links in logs.
- **SIPSorcery is excluded.** Its BDS/geographic licence rider blocks adoption. It is not recommended anywhere in this study. Any WebRTC option needs a new decision.
- **Identity key stays ECDSA P-256.** The existing `IdentityService` key does not change. The Ed25519 decision (D2) applies only to plugin store signing, see [06](#research-06-plugin-isolation-permissions-and-a-nullwave-plugin-store).
- **Priority fixes (before P2P work):** P3 remove the share link from the log (section 2.5, `TrackDetailViewModel.cs:331`; the `:327` in DECISIONS.md is the `unknown-peer` line above it). P4 enforce `EnableTrackSharing` in the Share Link command (section 5.5). P5 read the badge issuer key from a file or the keystore, not argv (section 2.5). P6 review the keystore fallback key and fail closed where no OS secret store exists (section 2.1). P7 pin the full SHA-256 of the public key, not the 48-bit fingerprint (section 2.2).
- Open items: none of this is implemented. Phase order is in DECISIONS.md.

| Area | Where | State |
|---|---|---|
| Identity key (P-256) | `Services/System/IdentityService.cs:31-58` (create or load, PKCS#8 in keystore) | Working. Init failures are swallowed (`:54-57`), so `_key` can be null |
| Display fingerprint | `IdentityService.cs:60-65` (first 12 hex of SHA-256(SPKI), `NW-XXXX-XXXX-XXXX`) | 48 bits. Not suitable for authentication |
| Sign / export | `IdentityService.cs:67-68` (no null guard), `:70-83` static `Verify` | Working |
| Keystore | `Services/Security/KeyStoreService.cs:42` (Windows: DPAPI), `:48` (Linux: Secret Service), `:52` (other), `:102-108` legacy key | Fallback key is guessable (see section 3) |
| Signed badges | `Models/Profile/SignedBadge.cs`, `Helpers/Badges/*`, `tools/BadgeIssuer/Program.cs` | Working, local only. Bound to the 48-bit fingerprint |
| Profile share string `NW1.` | `Services/Integration/ProfileShareService.cs:20-21` (limits), `:38-52` encode, `:54-111` decode (V must be 0 or 1, `:102`) | Working, unsigned |
| Public code `NW-XXXX-XXXX` | `ProfileShareService.cs:26-36` (8 chars from SHA-256 of the fingerprint *string*, 40 bits) | Derived from the display string, so it cannot be verified |
| Share URI `nullwave://p/...` | `Helpers/Sharing/ShareLink.cs:52-83` | Parsing only. Nothing is registered with the OS |
| Track link `nullwave://{fp}/track/{guid}` | `ShareLink.cs:19-36`, `ViewModels/Library/TrackDetailViewModel.cs:327` | Dead end. The GUID is a local DB id |
| Track link gate | `Helpers/Platform/ClipboardHelper.cs:20` (checks `EnableTrackSharing`), `TrackDetailViewModel.cs:158` (`IsTrackSharingEnabled`), `Models/Settings/Preferences.cs:66` (default false) | The Share Link button XAML binding was not re-verified (unverified) |
| Paste routing | `ViewModels/Tools/TrackInputViewModel.cs:129, 250` (recognises `NW-`), `Views/Windows/ProfileWindow.axaml:729` (import box) | UI only |
| Sockets in code | `App.axaml.cs:14,116` (catch only), `Services/Plugins/PluginHttpHandler.cs:19` (outbound client), `tests/NullWave.Tests/ProviderPluginsTests.cs:280` (test-only loopback `TcpListener`) | No inbound listener in the app |

Searched and not found in app code: `TcpListener`, `HttpListener`, `UdpClient`, `SslStream`, `QuicConnection`, Mdns, OS scheme registration. Searched terms also include Share, Peer, Pair, Badge, Identity, and Profile (results are in the classes above).

**Tests:** 27 facts (`BadgePinningTests`, `IdentityAndBadgeTests`, `IdentityAndSharingTests`, `ProfileShareTests`, `TrackShareTests`). None cover networking.

**Roadmap:** `ROADMAP.md:389` (sharing foundation, marked done), `docs/MASTER-GUIDE.md:382` (Campfire needs pairing code and threat model first).

### 2. Security and trust

#### 2.1 Key storage
- Windows: DPAPI when available (`KeyStoreService.cs:42`). This is per-user and machine-bound, so the key cannot move between devices.
- Linux: Secret Service when available (`:48`). Without it, the fallback is `LegacyDerivedProtector`.
- Fallback key (`:102-108`): `SHA256("{machineId}:{user}:nullwave-keystore-v1")`. Machine id is `/etc/machine-id` on Linux, else `Environment.MachineName`. Any local process running as the user can recompute this. Treat `keys.enc` in fallback mode as plaintext to that user. `UsesWeakerFallback` (`:25`) already exposes the state, so the UI can warn.

#### 2.2 The 48-bit fingerprint
- `IdentityService.cs:60-65` keeps 12 hex characters (48 bits) of SHA-256(SPKI).
- A preimage-style search for a second key with the same display string costs about 2^48 key generations **(estimate, unverified)**. That is expensive but feasible with rented hardware.
- Badges (`SignedBadge.cs`) bind to this 48-bit string, so the same attack applies to badge binding.
- **Rule:** no authentication may use the display string. Pin the full SHA-256 of SPKI (or of the certificate DER, as Syncthing does). Add a `Fingerprint256` property next to the display one. New badges should carry `fp256` (canonical v3).

#### 2.3 Pinning
- Nothing is pinned today. A profile names a `Code` and `Name`, which are free text.
- The model to copy is KDE Connect and Syncthing: a self-signed cert, a stored peer public key or cert hash, and a pinned identity after first pairing. Details are in section 4.

#### 2.4 Unsigned payloads
- `ProfileShareService.cs:38-111`: payload has `Name`, `Code`, `Badges`, `TopTracks`, and `TopTags`, with no key and no signature. Anyone can claim any badge. Badges are not yet rendered for guests (only the overlap is shown), so the risk is latent.
- Fix: add `PubKey` (SPKI) and `Sig` over canonical JSON, or embed the `SignedBadge` objects and check `IsValidFor(fp256(PubKey))` on import.

#### 2.5 Threats a malicious peer could send (once a listener exists)
| Threat | Where it would arise | Mitigation |
|---|---|---|
| Path traversal in file names | Any transfer (none exists yet). LocalSend's spec leaves sanitising to implementers | Take only the base name, reject `..`, reserved Windows names, and `:`. Write into a jailed temp dir, then move |
| Oversized messages | Any framed protocol. Current profile limit is 16 KB base64 and 128 KB inflated (`ProfileShareService.cs:20-21`) | Cap frame length (for example 64 KB control, 4 MB for a chunk), cap total transfer size, and cap concurrent sessions |
| Deflate bomb | Same pattern as profile decode (`:83-87` checks the output size as it inflates) | Keep the streaming cap |
| Replay of control messages | Not applicable today | TLS gives per-session replay protection. For any out-of-band token, add nonce and expiry |
| Impersonation via mDNS names | Discovery (section 5) | TXT data is a hint. Authenticate after connecting |
| Unauthenticated listener | Nuclear remote binds 0.0.0.0 (prior doc) | Bind to private ranges by default, require a pairing token, rate-limit |
| Log leakage | `TrackDetailViewModel.cs:331` logs the full link at Information | Stop logging it. Check that `LogRedactor` covers `NW-` ids (unverified) |
| Badge issuer key on argv | `tools/BadgeIssuer/Program.cs:6,30` | Read the key from a file or env var |

#### 2.6 Trust model to adopt
- Trusted peers stored as full SPKI SHA-256, in the keystore, with a label and a date.
- Pairing requires a second factor: a QR or invite carrying the expected fingerprint and a one-time token, or a short authentication string (SAS) that both users compare.
- A peer with a weak (fallback) keystore is shown as "weak" and needs re-confirmation.

### 3. Transport options

| Option | .NET availability | Licence | Windows | Linux | NAT behaviour | Verdict |
|---|---|---|---|---|---|---|
| **TLS 1.3 over TCP, pinned self-signed cert** (`TcpListener` + `SslStream`) | BCL, no package | MIT (app) | Works. Ephemeral cert may need a PFX round trip before SChannel accepts it (from memory, unverified on .NET 10) | Works | LAN only, or port forward | **Recommended for v1** |
| **QUIC** (`System.Net.Quic`, msquic) | BCL | MIT (msquic) | msquic ships with .NET | Needs the `libmsquic` package (per prior doc, learn.microsoft.com quic overview) | Same as UDP, hole punching not included | Skip for v1. Poor fit for AppImage |
| **WebRTC data channels** (SIPSorcery) | NuGet, `SIPSorcery` 10.0.17 (pure C#) | BSD-3 plus a reported BDS use restriction added May 2025. Secondary sources disagree on wording; check the LICENSE file (unverified) | Yes | Yes | ICE and STUN, but signalling needs a server or copy-paste SDP | **Excluded (D5).** BDS/geographic licence rider. Not adopted |
| **libp2p** (dotnet-libp2p, Nethermind) | NuGet, preview (1.0.0-preview.51 per prior doc) | MIT | Yes | Yes | Hole punching "help wanted", relay in progress | Not ready |
| **iroh** (Rust) | Unofficial `N0.IrohNet` 0.101.x, native binary per RID | MIT or Apache-2.0 | Yes | Yes | QUIC, hole punching, relay | Defer. Binding compatibility with iroh 1.x unverified |

Prior doc sources: `https://www.nuget.org/packages/Nethermind.Libp2p.Protocols.Quic/1.0.0-preview.51`, `https://github.com/n0-computer/iroh`, `https://www.nuget.org/packages/N0.IrohNet/`.

Noise: `Noise.NET` (last release 2018, libsodium native) and `Torann` (early). Neither adds value over pinned TLS. Avoid.

### 4. Discovery

| Method | Pros | Cons | Verdict |
|---|---|---|---|
| **mDNS / DNS-SD** (`_nullwave._tcp`), Haukcode.Mdns | Standard. Pure managed, MIT. Prior doc lists v1.1.24 (unverified) | Dependency. Firewall prompt on Windows. Needs multicast on the LAN | Use after v1, as a hint only |
| **UDP multicast announce** (LocalSend style, `224.0.0.167:53317`) | BCL `UdpClient`, no dependency. LocalSend spec: announce flag, HTTP register fallback | Multicast blocked on some networks, Android quirks. Spec says use `224.0.0.0/24` | Good zero-dependency fallback |
| **UDP broadcast** (KDE Connect, port 1716) | Simple | Broadcast-only subnets, same firewall prompt | Acceptable, not needed if multicast works |
| **Manual `ip:port`** | Always works | Typing | Keep as fallback |
| **QR / invite** (`nullwave://pair?h=...&fp=...&t=...`) | No discovery, carries fingerprint, works with phones | One scan per pair | **Recommended primary pairing path** |

Windows firewall: the first `TcpListener` or `UdpClient` bind triggers a Windows Defender Firewall prompt. Plan a first-run explanation, and bind only when the user turns sharing on. Linux has no equivalent prompt, but `ufw` may block ports (unverified).

### 5. Transfer design

#### 5.1 Chunking
- Chunk size 1 MiB default, configurable. Audio files are typically 3-30 MB, so this gives 3 to 30 chunks, each a single frame.
- Frame: `[4-byte length][1-byte type][payload]`. Cap length at 4 MiB. Control messages are JSON, capped at 64 KiB.

#### 5.2 Resume
- Sender and receiver agree on a `transferId` (random 128-bit) and the full-file SHA-256 in the offer.
- Receiver writes to `<jail>/<transferId>.part` and keeps a bitmap of verified chunks in a sidecar file.
- On reconnect, the receiver sends its bitmap; the sender resumes from the first missing chunk.
- Offer expires after 24 h (proposed, not a standard).

#### 5.3 Integrity
- Per-chunk SHA-256 in the offer (chunk list), plus full-file SHA-256 at the end.
- Reject and re-request on a bad chunk. Abort after N failures.
- TLS already protects the link. Per-chunk hashes are for resume and for audit of partial files.

#### 5.4 Limits
- Max file size per transfer: 2 GiB (proposed).
- Max concurrent inbound sessions: 2.
- Rate limit: optional, token bucket at 8 MiB/s default (proposed).
- Offer confirm: the receiver must accept each offer. No auto-accept.

#### 5.5 Permissions: what may be shared
- Respect `Preferences.EnableTrackSharing` (default false, `Models/Settings/Preferences.cs:66`). Keep it as a master switch, but it is currently not enforced by the Share Link button.
- Share only tracks the user owns locally (files in their library). Never share files obtained through the yt-dlp provider paths without a rights check. This is a legal risk, so default to no audio transfer at all in v1.
- Recommended v1 scope: metadata and playlists only (no audio). Audio transfer, if added later, must be opt-in per track, with a label that says "you are responsible for rights".

#### 5.6 What to share, by phase
| Content | Risk | Phase |
|---|---|---|
| Signed profile cards (metadata, badges) | Low | 1 |
| Playlist as (title, artist, duration) plus optional source URL | Low | 1 |
| Playlist and favourites sync between own devices | Low to medium (own data) | 2 |
| Audio file push | High (copyright, path, size) | 3, opt-in |

### 6. Comparison with other apps

| App | Discovery | Trust | Transfer | Relevance |
|---|---|---|---|---|
| **LocalSend** v2 | UDP multicast 224.0.0.167:53317, HTTP register fallback, legacy HTTP scan. Spec at `https://github.com/localsend/protocol` | HTTPS with self-signed cert; fingerprint = SHA-256 of cert; optional PIN (search summary, details unverified) | REST `prepare-upload` and `upload` with session id and per-file token. Filenames sanitising left to implementers | Closest model for "send a track to a friend on the LAN". Interop possible |
| **KDE Connect** | UDP broadcast 1716, TCP 1714-1764 | TLS, self-signed, CN = device id, pinned cert, verification from fingerprints of both certs | Plugin packets over TLS | Closest model for pairing and trust (see `https://docs.rs/crate/kdeconnect-proto/0.2.0/source/src/transport/tls.rs`) |
| **Syncthing** | Local multicast plus global discovery over HTTPS | Device ID = base32 SHA-256 of cert DER, with check digits (`https://docs.syncthing.net/dev/device-ids.html`) | Block exchange with per-block hashes, resume | Best model for full SHA-256 identity and per-block integrity |
| **PairDrop / Snapdrop** | WebSocket signalling server, same-IP grouping | Ephemeral, no pinning. Trust is the user confirming the device on screen | WebRTC data channel | Shows the UX of "accept on screen", but needs a server. Not researched further (unverified) |
| **Resilio Sync** | Multicast and tracker | Read-only and read-write secrets, device keys | Proprietary block protocol | Not researched further (unverified) |
| **Spotify Jam** | QR or Bluetooth for in-person, account for remote | Accounts. Premium host | Shared queue, each device streams from Spotify | Reference for group queue UX: host controls, guest add. Premium gating is a business choice. Limit 32 people (press coverage, dates vary) |
| **Apple SharePlay** | Account and FaceTime session | OS-level | Sync of media playback, not files | Not researched further (unverified) |
| **Nuclear** (AGPL) | none, remote binds 0.0.0.0 | none | none | Do not copy code. Lesson: avoid unauthenticated ports |
| **Snapcast** | n/a | n/a | Clock sync for synced audio | Reference for synced playback (prior doc) |

### 7. Gap table

Effort: S = under a week, M = 1 to 3 weeks, L = more than 3 weeks.

| # | Feature | Current state | Needed change | Effort |
|---|---|---|---|---|
| G1 | Full-hash identity | 48-bit display fingerprint only (`IdentityService.cs:60-65`) | Add `Fingerprint256` (full SHA-256 SPKI). New badges use `fp256` | S |
| G2 | Signed profiles | Unsigned (`ProfileShareService.cs:38-111`) | Add `PubKey` and `Sig`. Verify on import | S |
| G3 | Keystore weak fallback | Guessable key (`KeyStoreService.cs:102-108`) | Warn in UI (`UsesWeakerFallback`), mark peer identities as weak | S |
| G4 | Null identity guard | `_key` can be null (`IdentityService.cs:54-57, 67-68`) | Guard `Sign`, `ExportPublicKey`, and hide P2P UI when null | S |
| G5 | Share Link gate | Button always visible, toggle ignored (`TrackDetailView.axaml:213`, prior doc) | Bind to `IsTrackSharingEnabled` or hide until links resolve | S |
| G6 | Log leakage | Full link logged (`TrackDetailViewModel.cs:331`) | Stop logging the link. Confirm `LogRedactor` covers `NW-` | S |
| G7 | Dead `unknown-peer` fallback | `TrackDetailViewModel.cs:327` | Remove | S |
| G8 | `nullwave://` registration | None (`ShareLink.cs:11` comment) | HKCU `Software\Classes\nullwave`, Linux `.desktop` `x-scheme-handler`, single-instance forwarding | S-M |
| G9 | Badge issuer key on argv | `tools/BadgeIssuer/Program.cs:6,30` | Read from file or env var | S |
| G10 | Transport | No listener or TLS code | `TcpListener` + `SslStream` TLS 1.3, pinned self-signed cert from identity key | M |
| G11 | Pairing | Copy-paste only | QR or invite with fingerprint and one-time token, SAS fallback | M |
| G12 | Trusted peer store | None | Keystore entries keyed by SPKI SHA-256, label, date | S |
| G13 | Discovery | None | v1: QR only. Later: UDP multicast or mDNS | S (QR) / M (multicast) |
| G14 | Framing and limits | None | Length-prefixed frames, caps, JSON control messages | S |
| G15 | Transfer offer and accept | None | Offer, confirm, deny, name sanitising, jailed write | M |
| G16 | Chunking, resume, hashes | None | 1 MiB chunks, bitmap resume, SHA-256 per chunk and per file | M |
| G17 | Rate limit | None | Token bucket | S |
| G18 | Replay and session | None | TLS session plus nonce and expiry on tokens | S |
| G19 | Windows firewall UX | None | First-run explanation, bind on opt-in only | S |
| G20 | Playlist share (offline) | None | Signed `NW1.`-style payload of title, artist, duration | S |
| G21 | Sync (own devices) | None | LWW per item with `(deviceId, lamport)` and tombstones | L |
| G22 | Listening party | None | Shared queue, synced start via clock offset (Snapcast model) | L |
| G23 | NAT traversal | None | Defer. Revisit iroh or WebRTC after licence check | L+ |

### 8. Recommended protocol

#### 8.1 Identity
- Long-term key: existing P-256 (`IdentityService`), unchanged. The Ed25519 decision (D2) is for plugin store signing only. Identity = SHA-256(SPKI DER), full 32 bytes, displayed as base32 with check digits (Syncthing style).
- Certificate: self-signed X.509 from the same key via `CertificateRequest`, CN = identity id, 10-year validity. Pinning is on the SPKI hash, not the cert.

#### 8.2 Transport
- TCP port in a fixed range (proposed 53318, range fallback). TLS 1.3 only, `SslStream`, client and server certificates both required.
- After TLS, each side sends a `Hello` frame and checks that the peer's cert hash matches the pinned value. First pairing is the only time an unknown key is accepted.

#### 8.3 Messages
All messages are length-prefixed JSON (v1). Binary chunk frames use a type byte.

```json
{
  "v": 1,
  "type": "hello",
  "id": "<base32 SPKI SHA-256>",
  "name": "Alex's PC",
  "caps": ["meta", "playlist"],
  "nonce": "<base64 16 bytes>",
  "ts": 1765000000
}
```

Other types: `pair_request` (with the invite token HMAC), `pair_confirm` (SAS result), `offer` (`transferId`, name, size, file SHA-256, chunk count), `accept`, `chunk` (index, bytes), `chunk_ack` (index, ok), `done` (file SHA-256), `cancel`.

#### 8.4 Handshake
1. Initiator scans QR (or pastes invite): `nullwave://pair?h=<host:port>&fp=<expected SPKI hash>&t=<token>`.
2. TLS handshake. Peer must present a cert whose SPKI hash equals `fp`.
3. `hello` both ways. Versions must overlap (`v`).
4. Pair: token proves the scanner has the QR. Both sides show a 6-digit SAS (SHA-256 over both SPKI hashes and nonces) and the user confirms.
5. Store trusted peer. Later connections require the pinned hash.

#### 8.5 Versioning
- Protocol integer `v` in every message. Unknown types are ignored. Unknown `v` closes the connection with a `cancel`.
- Profile payload `V` moves to 2 (signed). Canonical signing bytes are the JSON with keys in fixed order, as with the badge canonical form.

### 9. Phased plan

| Phase | Scope | Gaps | Depends on |
|---|---|---|---|
| 0. Hygiene | G4, G5, G6, G7, G9 | S | None |
| 1. Offline trust | G1, G2, G3, G12 (store only), signed profile and playlist strings | S | Phase 0 |
| 2. Scheme and link | G8, nullwave://pair links, QR invite | S-M | Phase 1 |
| 3. First listener | G10, G14, G18, G19, G11, G13 (QR only) | M | Phase 2 |
| 4. Metadata exchange | Hello, playlist send over TLS, accept prompt | M | Phase 3 |
| 5. File transfer | G15, G16, G17 (no audio by default) | M | Phase 4 |
| 6. Own-device sync | G21 | L | Phase 5 |
| 7. Listening party | G22 | L | Phase 4, clock sync |
| 8. Internet | G23 | L+ | Licence check, relay plan |

Each phase should ship with tests: tamper, wrong key, replay, oversize frame, traversal filename, and a bad chunk hash.

### 10. Open questions
- Does the product want audio transfer at all, given copyright? Recommended answer: metadata first, audio opt-in later.
- Should pairing be mandatory for playlist exchange, or allow an unauthenticated "send a card" path?
- Does the app need LocalSend interop, or a native protocol? Interop gives free reach but locks the wire format to LocalSend v2.
- Is Premium-style gating (Spotify Jam) wanted for listening parties?
- Does `TrackDetailView.axaml` bind the Share Link button to `IsTrackSharingEnabled`? Not verified this pass.
- Haukcode.Mdns latest version and licence, .NET 10 TLS PFX behaviour on Windows, and whether `System.Net.Quic` works on the AppImage: unverified.
- SIPSorcery LICENSE text: unverified. Moot, because SIPSorcery is excluded (D5).

### 11. Sources

Code (all paths relative to the repo):
- `Services/System/IdentityService.cs`, `Services/Security/KeyStoreService.cs`, `Helpers/Sharing/ShareLink.cs`, `Services/Integration/ProfileShareService.cs`, `ViewModels/Library/TrackDetailViewModel.cs`, `Helpers/Platform/ClipboardHelper.cs`, `Models/Settings/Preferences.cs`, `tools/BadgeIssuer/Program.cs`, `ROADMAP.md`, `docs/MASTER-GUIDE.md`.
- Earlier survey: [p2p research v066](PLANS.md#p2p-research-v066).

Web:
- LocalSend protocol: https://github.com/localsend/protocol
- Syncthing device IDs: https://docs.syncthing.net/dev/device-ids.html
- Syncthing security: https://docs.syncthing.net/users/security
- Syncthing device ID command line (community): https://forum.syncthing.net/t/how-to-calculate-deviceid-via-command-line/12222
- KDE Connect TLS (third-party implementation): https://docs.rs/crate/kdeconnect-proto/0.2.0/source/src/transport/tls.rs
- SIPSorcery package: https://www.nuget.org/packages/SIPSorcery
- SIPSorcery mirror (possibly stale licence text): https://gitee.com/imiyu/sipsorcery
- Spotify Jam support: https://support.spotify.com/us/article/jam/
- Spotify Jam newsroom: https://newsroom.spotify.com/tag/jam/
- Prior survey sources (Haukcode.Mdns, Makaretu, N0.IrohNet, Nethermind libp2p, Snapcast, Nuclear): see [p2p research v066](PLANS.md#p2p-research-v066) section 3.

Not researched (gaps): Resilio Sync, PairDrop/Snapdrop docs, Apple SharePlay, current .NET QUIC on Linux.

---

## Listening Streaks: Design Research

Status: research and proposal. No application code changed.
Scope: listening only. Keeps people listening to music; no XP, levels, leaderboards or mascots.

### Decision

Approved in [research decisions and implementation order](PROJECT.md#research-decisions-and-implementation-order), item D4 (Phase 4). Ship the proposed rules in section 2 and 3:

- 04:00 local day boundary (section 2, Valid day and Rollover).
- 10 minutes of real active playback per valid day (section 2). Seeking does not count: time is wall-clock while the track is playing, not the playback `Position` used today (section 1).
- Streak shields and the weekly freeze (section 3), and the 24-hour repair window (section 3).
- Local stats hooks, so that real listening times can tune the thresholds later.

**To tune:** the 10-minute threshold and the shield rule are guesses until the stats hooks show real listening times. See DECISIONS.md open question 3, and open questions 1 and 7 below.

### 1. Current data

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

### 2. Rules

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

### 3. Grace, freezes and recovery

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

### 4. Clock and offline edge cases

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

### 5. Milestones

Fixed list, no more:

- **Streak days**: 7, 30, 100, 365 (counted on valid days, current or longest).
- **Listening hours** (total valid listening, measured): 10, 50, 100, 500.

Reuse the existing `badges.catalog.json` rule shape (`metric`/`op`/`value`) rather than a new system. The existing `streak` badge (7 days) should be re-pointed to the new longest-streak value once the per-day data exists. Milestones are shown once, in the stats view. No push notification for milestones.

### 6. UI cues and settings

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

### 7. Privacy

- All streak data is local, in the same SQLite database as the library. No telemetry.
- Optional sharing only through the existing profile share (`BuildSharePayload`, `ProfileShareService`). A streak number is included only when the user ticks it for that share. Default off.
- Never sent to Last.fm, ListenBrainz or any scrobble plugin. The scrobble path (`TryScrobble`, `TrackScrobbleRequested`) must not read streak data.
- Export and delete: the streak table is included in the DB backup. Clearing history also clears streak days (open question 6).

### 8. Rule spec and tests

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

### 9. Open questions

1. Daily threshold: 10 min (proposed) or 15 min? Needs usage data NullWave does not yet collect. Consider a short A/B period.
2. Should muted listening count? Proposed no.
3. Radio ads: cannot be detected reliably. Accept counting them, or exclude radio from streaks entirely?
4. Podcasts: no separate MediaType found. Is one planned?
5. Should the existing `PlayCount`/`LastPlayed` be backfilled into day records? Only one date per track exists, so backfill would be incomplete. Proposed: start streaks from the day the feature ships, and say so in the UI.
6. Does "clear history" clear streak days?
7. Shield rule (every 14 days, max 2 held): is this too generous? Could be 21 days.
8. Whether to surface "repair" at all, given the mixed evidence in section 3.
9. Apple Activity rings: I could not verify how Apple counts streaks or treats rest days. The search returned only general ring information. Needs a narrower search before claiming Apple's behaviour.

### 10. Sources

Code (all paths under the repository root):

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

---

## Research 05: Multi-image wallpaper scenes (3 to 10 photos per scene)

Status: research only. No application source, assets, build files or git state were changed, and no images were downloaded or committed.
Companion roadmap: [wallpaper system what exists and the v066 plan](PLANS.md#wallpaper-system-what-exists-and-the-v066-plan).

### Decision

Approved in [research decisions and implementation order](PROJECT.md#research-decisions-and-implementation-order), item D3 (Phase 7):

- **Bundled:** one default scene of 3 to 5 CC0 or public-domain images, 5 MB at most in total, so first run works offline. This is phase 1 of the plan below.
- **Catalog:** the full 48-image catalog is served by runtime download, cached on disk (LRU cap, see Footprint), with attribution metadata (see Attribution UI and Manifest format). This is phase 4 below.
- **Decided (D3 updated):** keep all six bundled paintings (about 2.4 MiB) as the default offline scene; track licence and attribution metadata per image.

### Premise check

The request described "5 single-image scenes". The code shows something different:

- **9 vector scenes** are drawn in XAML (`Services/System/WallpaperScenes.cs`, `Views/Controls/WallpaperLayer.axaml`). None of them uses an image.
- **6 bundled paintings** are the image wallpapers (`Services/System/WallpaperBuiltIns.cs`). Five are always available and one (Starry Night) is an exclusive unlocked by the easter egg. The "5 single-image" set is most likely the five non-exclusive built-ins.

This document treats the image set as the target and leaves the 9 XAML scenes alone.

### Current state

#### Image assets (read with System.Drawing, dimensions measured)

| Built-in id | File | Pixels | Format | File size | Notes |
|---|---|---|---|---|---|
| greatwave | `Assets/Art/great-wave.jpg` | 1600 x 1075 | JPEG | 416 KB | Hokusai, PD |
| impression | `Assets/Art/impression-sunrise.jpg` | 1600 x 1240 | JPEG | 288 KB | Monet, PD |
| starryrhone | `Assets/Art/starry-rhone.jpg` | 1600 x 1240 | JPEG | 793 KB | van Gogh, PD |
| temeraire | `Assets/Art/temeraire.jpg` | 1600 x 1188 | JPEG | 217 KB | Turner, PD |
| earthrise (OLED-safe) | `Assets/Art/earthrise.jpg` | 1600 x 1600 | JPEG | 101 KB | NASA/Apollo 8, PD |
| starrynight (exclusive) | `Assets/Art/starry-night.jpg` | 1600 x 1267 | JPEG | 686 KB | van Gogh, PD |

Total for the six: about 2.4 MiB (2,560,862 bytes). `WALLPAPER-ROADMAP.md` §1.1 says "about 1.8 MB", which is stale. The `banner.png`, `oxeye_daisy_*.png` and `social-preview.png` files are branding, not wallpapers.

#### Settings and selection

- Preferences (`Models/Settings/Preferences.cs`): `WallpaperStyle` (None / Custom / AccentGlow / Scene / AlbumArt), `WallpaperPath` (custom image), `WallpaperSceneId` (default `aurora`), `WallpaperBuiltInId`, `WallpaperOpacity` (default 40), `WallpaperBlur` (softness 0 to 5), `WallpaperFit` (Fill / Fit / Stretch), `UnlockedExclusiveWallpapers`.
- UI: `Views/Controls/AppearanceWallpaperView.axaml`, hosted by `Views/Settings/AppearanceTab.axaml`. Style chips, a gallery of scenes and built-ins, opacity and softness sliders, fit chips. The AlbumArt chip is disabled ("soon").
- The gallery hides locked exclusives entirely (`WallpaperBuiltIns.Visible`).

#### Loading and decoding

- `Services/System/WallpaperService.cs` owns the single `Image` (a `Bitmap`) bound by `WallpaperLayer`.
- Decode target width: `DecodeWidthForBlur(blur)` returns 1920 for blur 0, and `max(160, 1920 / (1 + blur/10))` otherwise (`MaxDecodeWidth = 1920`). Blur is therefore baked into a smaller decode, not applied on the GPU.
- Decodes run in `Task.Run`, so they are off the UI thread. They use `Bitmap.DecodeToWidth(stream, width)`, a 150 ms debounce, and a generation counter. Old bitmaps are disposed via `Dispatcher.UIThread.Post(..., Background)`.
- `WallpaperGuard.ShouldSkipDecode` skips work when path and width are unchanged.
- The wallpaper path does **not** use `BitmapCacheService`. That cache (LRU, 800 entries, 4 concurrent decodes, key `path@width`) serves thumbnails and covers. `BitmapPrewarm` uploads 48 px textures in batches of 24 on the UI thread at background priority. `ThumbnailCropper` trims letterboxing in a copied file with SkiaSharp and is not used for wallpapers.
- Memory per decoded image is roughly `width * height * 4` bytes (BGRA8, CPU side), and Skia may hold a similar GPU texture:

| Decode width | 16:9 size | Decoded RAM | Notes |
|---|---|---|---|
| 1920 | 1920 x 1080 | ~7.9 MiB | current cap |
| 1920 | 1920 x 1280 (3:2) | ~9.4 MiB | |
| 2560 | 2560 x 1440 | ~14.1 MiB | |
| 3840 | 3840 x 2160 | ~31.6 MiB | 4K, W4 in roadmap |

Crossfade with two layers holds two decodes at once. A pre-decoded next image adds a third, so the peak is about 24 MiB at 1920 px and about 95 MiB at 3840 px. Those figures are arithmetic, not measured on this machine.

### Themes and curation

Six themes plus one optional extra, each with 3 to 10 images. Candidate searches only. No specific image has been verified or selected.

| Theme | Search terms | Candidate source types | Licence note |
|---|---|---|---|
| Forest | "forest canopy", "old growth woodland", "misty pine forest" | Wikimedia Commons photos (check each file); Smithsonian/NASA landscapes are rare | Photo licences vary; prefer CC0 or CC BY |
| Flowers | "still life flowers", "water lilies", "botanical illustration" | Met Open Access and Rijksmuseum paintings and prints (CC0); Wikimedia botanical plates | Paintings are PD if artist died before ~1955 (check) |
| Space | "Earth from orbit", "Hubble nebula", "Apollo lunar surface" | NASA image library and Wikimedia (NASA works are generally PD, check per file) | NASA credit requested, not required |
| Modern art | "Kandinsky composition", "Mondrian", "Malevich" | Wikimedia and museum CC0 sets for works in PD | Most 20th-century art is still in copyright (US and EU); bundle only works PD in both |
| Classic art | "Vermeer", "Rembrandt landscape", "Caspar David Friedrich" | Met, Rijksmuseum, Art Institute of Chicago (CC0 per its policy, not verified here) | Strong PD and CC0 pool |
| Seaside | "coastline at dusk", "lighthouse", "Turner harbour", "Hokusai waves" | Wikimedia photos (CC BY/BY-SA common); PD marine paintings | Photos need attribution |
| Optional: night sky or architecture | "Milky Way", "gothic cathedral interior" | NASA, Wikimedia, Met | As above |

Curation rules to adopt:

- Target 6 images per theme for phase 1, growing to 10 later. Keep one landscape and one portrait-orientation option for fit modes.
- Reject images with visible text, logos, people in close-up (privacy) or trademarks.
- Flag bright images as not OLED-safe (the existing `oledSafe` field).

### Licensing and bundling

Verification of each claim is noted below. Where a fetch failed, it is marked as a gap.

#### Unsplash
- Licence (fetched): images "can be downloaded and used for free". Selling "without significant modification" is prohibited, and so is compiling images "to replicate a similar or competing service". Attribution is not required, though it is "appreciated". The licence page has no hotlinking rules. Source: [Unsplash License](https://unsplash.com/license).
- API Guidelines (search summary, not a full fetch): apps must attribute Unsplash and the photographer with a link to their profile, must hotlink the API `urls` and trigger the `download_location` endpoint when a user chooses an image. Source: [Unsplash API guidelines](https://help.unsplash.com/api-guidelines/unsplash-api-guidelines), [attribution](https://help.unsplash.com/articles/2511315-guideline-attribution), [triggering a download](https://help.unsplash.com/api-guidelines/guideline-triggering-a-download), [hotlinking](https://help.unsplash.com/api-guidelines/guideline-hotlinking-images).
- Verdict: **do not bundle.** The licence itself allows it, but the API rules are written for hotlinked, API-driven use. Bundling a copy would be outside what they describe, so treat it as unverified. Runtime download through the API is the safe path, with attribution and the download event.

#### Pexels
- Licence (fetched): free to use and modify. Attribution is not required. Prohibited: redistributing on other stock or wallpaper platforms, and selling unaltered copies (for example as a print or on a product) without modifying them. Apps are not named as prohibited, and "your website, blog or app" appears among permitted uses. Source: [Pexels License](https://www.pexels.com/license/).
- Verdict: **runtime download preferred.** Bundling unmodified copies in a wallpaper app sits close to the "wallpaper platform" and "unaltered copy" prohibitions. Re-encoding to a new size may count as modification; that is a judgement call for the maintainer.

#### Pixabay
- Content Licence (fetched summary): free use, no attribution required. Prohibited: selling or distributing content "on a Standalone basis", meaning with "no creative effort applied", and in "substantially the same form". The full terms were not fetched (the summary says only the full Content License is binding). Source: [Pixabay licence summary](https://pixabay.com/service/license-summary/) (fetch returned HTTP 403 for the full terms, so this is a summary-level reading).
- Verdict: **runtime download only, and read the full terms first.** Shipping raw Pixabay files in an installer is the case the "standalone" rule targets.

#### Wikimedia Commons (search summary, per-file check required)
- Accepted: CC0, CC BY, CC BY-SA (several versions) and public domain. Not accepted: non-commercial (NC), no-derivatives (ND) and fair-use claims. Each file states its licence on its page. Source: [Commons: Reusing content outside Wikimedia](https://commons.wikimedia.org/wiki/Commons:Reusing_content_outside_Wikimedia), [Commons: Licensing](https://commons.wikimedia.org/wiki/Commons:Licensing).
- Verdict: **bundle CC0 and PD files freely; bundle CC BY with a credit line; bundle CC BY-SA only after checking share-alike compatibility with NullWave's own licence** (the app's licence was not checked in this task). Reject NC and ND.

#### Museum open-access collections
- **The Met**: Open Access images are CC0. The Met's pages cite over 492,000 Open Access works (search summary; the fetch returned HTTP 429). An older policy page cites 406,000. Source: [Met Open Access](https://www.metmuseum.org/openaccess), [Met image resources](https://www.metmuseum.org/en/policies/image-resources).
- **Rijksmuseum**: the open data policy waives copyright and database rights under CC0 and is "free to download and reuse without restrictions". Source: [Rijksmuseum data policy](https://www.rijksmuseum.nl/en/data/policy).
- **Smithsonian**: CC0 for the released assets (about 2.8 million 2D and 3D items per the Smithsonian's own 2020 release). Non-CC0 items are marked "usage conditions apply", so each file must be checked. Source: [Smithsonian release](https://www.si.edu/newsdesk/releases/smithsonian-releases-28-million-free-images-broader-public-use), [Creative Commons note](https://creativecommons.org/2020/02/27/smithsonian-releases-2-8-million-images-data-into-the-public-domain-using-cc0/).
- **Art Institute of Chicago**: CC0 claimed from prior knowledge. **Gap**: the fetch returned HTTP 403, so this is unverified here.

#### Bundling recommendation

| Source | Bundle in installer? | Runtime download? | Credit |
|---|---|---|---|
| Met, Rijksmuseum (CC0 items) | Yes | Optional | Not required; credit shown anyway |
| Smithsonian (CC0 items) | Yes, per-item check | Optional | Not required |
| Wikimedia PD and CC0 | Yes | Optional | Recommended |
| Wikimedia CC BY | Yes, with credit | Optional | Required |
| Wikimedia CC BY-SA | Only after licence check | Optional | Required; share-alike |
| NASA (PD) | Yes | Optional | Requested, not required |
| Unsplash | No (verify API rules) | Yes, via API with download trigger | Required by API guidelines |
| Pexels | Avoid unmodified | Yes | Optional |
| Pixabay | No | Only after reading full terms | Optional |

Installer and licence mechanics: the existing `THIRD-PARTY-NOTICES.md` already lists the six paintings with sources. New bundled images need the same entries, and `docs/` or About must show the licence.

### Transitions and rotation

#### Transition options
- **Crossfade** (recommended): two `Image` layers, the incoming layer's `Opacity` animated from 0 to the target over about 600 to 1200 ms. Opacity is composited cheaply. The roadmap's W1 already plans a 400 ms opacity crossfade with two `Image` layers, so reuse it.
- **Ken Burns** (slow zoom or pan): animates `RenderTransform` (scale and translate). It is cheap on the compositor but forces a re-raster of the layer each frame if it is not promoted. Make it a Full-tier option, off in Minimal, and respect OS reduce-motion (roadmap W12).
- **Slide**: animates `RenderTransform` translate. Same cost as Ken Burns. Low value for a background; optional.
- **Instant swap**: no animation. Cheapest, and the only option for Minimal.

#### Interval options
- 30 seconds: too frequent for a background; distracting and wastes decodes.
- 1 minute: acceptable for a demo, too busy for daily use.
- **5 minutes (default)**, 15 minutes, 60 minutes: good range. Roadmap W11 already says 5 to 60 minutes.
- **On track change**: only meaningful with album art (W1). Keep it out of phase 1.
- Also trigger on window restore, and never on a timer while the window is hidden (pause the timer on `Deactivated` or minimise).

#### Performance on Avalonia
- Opacity animation: the cheapest option; no CPU decode per frame.
- Bitmap swap: each swap needs a decode (off UI thread via `Task.Run`, as today) and a texture upload. Pre-decode the next image one interval ahead to avoid a stall. Bitmaps are disposed on the UI thread after the swap.
- Avoid animating `Blur` or `RenderTransform` on large bitmaps in Minimal or on the i3 380M floor machine named in the roadmap.
- I did not measure frame times on Avalonia in this task (gap).

### Resolution and aspect ratio

- **Fit modes**: Fill (cover) is the default and suits most photos. Fit (contain) shows the whole image and leaves bars. Stretch distorts and should not be offered for photos. Tile is not useful for photographs; skip it.
- **Focal point** (roadmap W10) matters more once there are several images with different crops.
- **Multi-monitor**: the app shows one background across windows (Main, Settings, Profile). Decode at the largest window's width (roadmap W4, capped at 3840). Per-monitor images are out of scope.

#### Shipping sizes
- Current decode cap is 1920 px, with the source files at 1600 px. The 1600 px sources are the bottleneck for 1440p and 4K, so new images should be at least 2560 px on the long edge.
- Recommended: ship **2560 px long edge** JPEG at quality 80 to 85 for new images. Resize at runtime with `DecodeToWidth` to the window width (W4). Optionally add a 3840 px variant for 4K users if the download route (phase 4) is used.
- **WebP vs JPEG**: SkiaSharp (which Avalonia uses) decodes WebP, which is commonly 25 to 35 percent smaller than JPEG at similar quality. That is general knowledge, not measured here. Verify that `Bitmap.DecodeToWidth` accepts WebP on Windows and Linux before choosing it.

### Footprint

Estimates (not measured):

- A 2560 px JPEG at quality 82 is roughly 0.6 to 1.0 MB. At 1920 px it is roughly 0.3 to 0.6 MB. The six existing 1600 px files total about 2.4 MiB.
- Six themes with 8 images each (48 images) is about 29 to 48 MB at 2560 px JPEG, or about 15 to 29 MB at 1920 px. WebP would cut this by roughly a third.
- **Installer size**: JPEG and WebP are already compressed, so the installer archive will not shrink them. Every bundled image adds its full size to the download.
- **Velopack delta updates**: a delta carries only changed files. Images that do not change between releases cost nothing in later deltas. Adding new images in one release adds them once.
- **Option to keep the installer small**: ship one or two themes bundled, and download the rest from a signed manifest at runtime (phase 4), with SHA-256 checks.
- **Decoded memory**: see the table above. Peak about 24 MiB at 1920 px (one active layer plus crossfade plus pre-decode). Only one decoded image should be alive per layer.
- **Disk cache**: the runtime download cache should be capped (for example 100 MB) and pruned by LRU, following the existing `PruneWallpaperCache` pattern.

### Attribution UI

- Show a small info icon on the wallpaper gallery card and in the Appearance tab's status line. Tapping it opens a popover with the photographer, source name, licence and a link (text only, with the URL shown). Nothing else appears on the main window.
- Add a "Credits" section to the About tab listing all bundled images, grouped by source, mirroring `THIRD-PARTY-NOTICES.md`.
- Localise the strings in both locale files (`Helpers/Localization/Locales.cs` and `Locales.ru.cs`), following the existing `Scene_*` / `BuiltIn_*` pattern.
- Do not show credits on the main window while the wallpaper is visible. Keep the Appearance surface clean.

### Manifest format

One JSON file per bundled collection, for example `Assets/Wallpapers/manifest.json`. Fields:

```json
{
  "schema": 1,
  "collections": [
    {
      "id": "classic-art",
      "nameKey": "Wallpaper_classic_art",
      "descriptionKey": "Wallpaper_classic_art_Desc",
      "images": [
        {
          "id": "classic-art-01",
          "file": "classic-art/classic-art-01-2560.jpg",
          "width": 2560,
          "height": 1981,
          "theme": "classic-art",
          "author": "Johannes Vermeer",
          "title": "The Milkmaid",
          "year": "c. 1658",
          "licence": "CC0-1.0",
          "sourceUrl": "https://www.metmuseum.org/art/collection/search/..."
        }
      ]
    }
  ]
}
```

Rules:
- `licence` uses an SPDX-like string: `CC0-1.0`, `PD-art`, `PD-NASA`, `CC-BY-4.0`, `CC-BY-SA-4.0`. The app refuses to load an image whose licence is not in an allowed list.
- `sha256` is added for downloaded images (phase 4).
- `oledSafe` (bool) and `orientation` (`landscape` / `portrait`) are added when curated.
- Validation on load: unknown ids fall back to the default scene, sizes are capped, missing files fall back to None (mirrors `WallpaperGuard`).
- Example values above are placeholders showing the shape. Do not treat them as verified images.

### Phased plan

1. **Phase 0 (S): decisions and cleanup.** Correct the "9 scenes / 1.8 MB" figures in `WALLPAPER-ROADMAP.md`. Choose the licence allow-list. Confirm the app licence for CC BY-SA compatibility. Verify the Art Institute and Unsplash API terms in full.
2. **Phase 1 (M): default scene bundled first (D3).** One scene of 3 to 5 CC0 or public-domain images at 2560 px, 5 MB total at most. Add `manifest.json`, a `WallpaperCollection` loader, and a crossfade with a 5-minute interval (W11). Add the attribution popover. Tests: manifest validation, licence allow-list, interval math, decode width table, the 5 MB cap. Which images to use is not selected yet (see Open questions).
3. **Phase 2 (M): remaining themes as catalog entries.** Forest, flowers, space, modern art (PD only), seaside, plus the optional theme. 6 to 8 images each, not bundled: they are served through the phase 4 download (D3). Localisation in both locales. Update `THIRD-PARTY-NOTICES.md` for the default scene; downloaded items carry their attribution in the manifest.
4. **Phase 3 (S): rotation options and motion.** Interval choices 1, 5, 15, 60 minutes. Ken Burns as a Full-tier option. Pause on minimise. Respect OS reduce-motion.
5. **Phase 4 (L): runtime download.** Signed collection index, SHA-256 verified downloads, LRU cache cap, Unsplash and Pexels only if their terms are confirmed for that route. Keeps the installer small.

### Open questions

- Which exact images are chosen? None is selected or verified in this document.
- Does NullWave's own licence allow bundling CC BY-SA images? Not checked here.
- Is WebP decoded by `Bitmap.DecodeToWidth` on all target platforms? Needs a test.
- Real frame cost of crossfade plus Ken Burns on the i3 380M machine: not measured.
- Art Institute of Chicago CC0 status: unverified (fetch 403).
- Whether the existing `Starry Night` exclusive should join the rotation or stay separate.
- How the exclusive unlock interacts with collections (locked items hidden, as today).
- Whether the Minimal tier should disable the slideshow entirely or keep instant swaps.
- Unsplash API terms for bundling: the licence page does not address it, and the API guidelines were read only in summary.

### Sources

- Repository: `Services/System/WallpaperScenes.cs`, `Services/System/WallpaperBuiltIns.cs`, `Services/System/WallpaperService.cs`, `Helpers/Imaging/BitmapCacheService.cs`, `Helpers/Imaging/BitmapPrewarm.cs`, `Helpers/Imaging/ThumbnailCropper.cs`, `Views/Controls/WallpaperLayer.axaml`, `Views/Controls/AppearanceWallpaperView.axaml`, `Models/Settings/Preferences.cs`, `THIRD-PARTY-NOTICES.md`, `docs/WALLPAPER-ROADMAP.md`. Image dimensions measured with System.Drawing.
- [Unsplash License](https://unsplash.com/license)
- [Unsplash API guidelines](https://help.unsplash.com/api-guidelines/unsplash-api-guidelines)
- [Unsplash attribution guideline](https://help.unsplash.com/articles/2511315-guideline-attribution)
- [Unsplash triggering a download](https://help.unsplash.com/api-guidelines/guideline-triggering-a-download)
- [Unsplash hotlinking guideline](https://help.unsplash.com/api-guidelines/guideline-hotlinking-images)
- [Pexels License](https://www.pexels.com/license/)
- [Pixabay Content License summary](https://pixabay.com/service/license-summary/)
- [Wikimedia Commons: Reusing content outside Wikimedia](https://commons.wikimedia.org/wiki/Commons:Reusing_content_outside_Wikimedia)
- [Wikimedia Commons: Licensing](https://commons.wikimedia.org/wiki/Commons:Licensing)
- [The Met: Open Access](https://www.metmuseum.org/openaccess)
- [The Met: Image and data resources](https://www.metmuseum.org/en/policies/image-resources)
- [Rijksmuseum data policy](https://www.rijksmuseum.nl/en/data/policy)
- [Smithsonian: 2.8 million images released (CC0)](https://www.si.edu/newsdesk/releases/smithsonian-releases-28-million-free-images-broader-public-use)
- [Creative Commons: Smithsonian CC0 release](https://creativecommons.org/2020/02/27/smithsonian-releases-2-8-million-images-data-into-the-public-domain-using-cc0/)
- Art Institute of Chicago open access: fetch failed (HTTP 403), not cited.

---

## Research 06: plugin isolation, permissions and a NullWave plugin store

Scope: read-only research. No application source, build file or git state was changed. Code paths are relative to the repo root. Web sources are listed at the end. Items not verified are marked **Gap**.

### Decision

Approved in [research decisions and implementation order](PROJECT.md#research-decisions-and-implementation-order), item D2 (Phase 6):

- Host the store index on GitHub (section 6).
- Run store plugins in an isolated child process that talks over stdin/stdout (section 4 and open question 1), starting with Radio.
- Sign plugins with **Ed25519**, replacing the ECDSA P-256 proposal in `docs/PLUGIN-IMPLEMENTATION-GUIDE.md` (section 7). The implementation guide and roadmap are updated to match.
- Library decided: `BouncyCastle.Cryptography` (MIT) for Ed25519 verification (DECISIONS.md open question 1). Confirm at the start of Phase 6 that .NET 10 has no built-in Ed25519.

### 1. What "NuClear" means in this repo

The term appears as "Nuclear" (the user wrote "NuClear"). The repo settles it: it names the external open-source music player, not anything inside NullWave.

- `docs/PLUGIN-ROADMAP.md:3-4`: "NullWave's provider registry is modelled on [Nuclear](https://github.com/nukeop/nuclear) (`ProviderRegistry.cs`: "Nuclear-style provider registry")."
- `docs/PLUGIN-ROADMAP.md:8-9`: "**Which Nuclear?** The current app is the Tauri + React rewrite on `master` (`player@1.58.0`, SDK `@nuclearplayer/plugin-sdk` 2.12.0, store at `NuclearPlayer/plugin-registry`, 31 plugins)."
- `Services/Plugins/ProviderRegistry.cs:11`: "Nuclear-style provider registry. Tracks which providers are registered..."
- `docs/P2P-RESEARCH.md:100`: "Nuclear (AGPL) ... Do not copy its code (AGPL). https://github.com/nukeop/nuclear"
- `ROADMAP.md:537`, `docs/MASTER-GUIDE.md:249`: "Nuclear comparison and the ordered plan" points to `docs/PLUGIN-ROADMAP.md`.

**Conclusion:** Nuclear = the AGPL open-source music player at github.com/nukeop/nuclear, with its npm plugin SDK and plugin registry. It is a comparison target and an inspiration for the provider registry shape. Nothing in the repo uses "NuClear" for a NullWave component.

**Assumption (low risk):** the user's "NuClear" is a typo for "Nuclear". The repo also does not say whether any Nuclear code was reused. Its licence (AGPL) makes that a compliance question. The repo's own note says not to copy its code.

### 2. Current plugin architecture (file paths)

| Area | Path | Notes |
|---|---|---|
| Bundled plugins (source) | `plugins/NullWave.Plugins.*/` | 20+ folders (AccuWeather, Deezer, Jan, KoboldCpp, LastFm, LibreFm, ListenBrainz, LlamaCpp, LmStudio, MetNorway, MusicBrainz, Ollama, OpenMeteo, OpenWeather, RadioBrowser, WeatherApi, ...). Each has `plugin.json` and a `.csproj`. |
| Shared base | `plugins/Shared/OpenAICompatPlugin.cs` | Shared code for the OpenAI-compatible AI plugins. |
| SDK (Contracts) | `plugins/NullWave.Plugins.Contracts/` | `IPlugin.cs`, `IPluginHost.cs`, `IProvider.cs`, `ProviderInterfaces.cs`, `IRadioProvider.cs`, `IPlaybackEvents.cs`, `PluginManifest.cs`, `PluginSettings.cs`, `ProviderKind.cs`, `ProviderDescriptor.cs`, `ContractsInfo.cs`, `TrackModels.cs`, `LogLevel.cs`, `PluginState.cs`. |
| Host | `Services/Plugins/PluginHost.cs` | `IPluginHost` implementation (one per plugin). |
| Loading | `Services/Plugins/PluginDiscovery.cs` (447 lines) | Manifest parse and validation, version checks, trust check, DLL load, `PluginLoadContext`. |
| Lifecycle | `Services/Plugins/PluginManager.cs` | `DefaultInitTimeout` = 8 s; `InitializeAllAsync`, `ShutdownAllAsync`. |
| Trust | `Services/Plugins/PluginTrust.cs` | SHA-256 fingerprint approval for user plugins. |
| HTTP | `Services/Plugins/PluginHttpHandler.cs` | Domain allowlist, User-Agent, circuit breaker. |
| Settings rules | `Services/Plugins/PluginSettingRules.cs` | Validates values against the field declaration. |
| Providers | `Services/Plugins/ProviderRegistry.cs`, `Services/Plugins/ProviderCaller.cs` | One active provider per kind, persisted. `ProviderCaller` = timeout and try/catch boundary (8 s). |
| Paths | `Helpers/Paths/NullWavePaths.cs:106-110` | `PluginsDir` = `DataDir/plugins` (user); `BundledPluginsDir` = `AppContext.BaseDirectory/plugins`; `PluginRoots` = user first, then bundled. |
| Key store | `Services/Security/KeyStoreService.cs:501-508` | Windows DPAPI, `DataProtectionScope.CurrentUser`. |
| Store (planned) | `docs/PLUGIN-IMPLEMENTATION-GUIDE.md` section 6, `docs/PLUGIN-ROADMAP.md` step 6 | Not built. `Services/Plugins/` has no store service yet. The Store tab is a static preview (`docs/PLUGIN-ROADMAP.md:27`). |
| Docs | `docs/PLUGIN-IMPLEMENTATION-GUIDE.md`, `docs/PLUGIN-PROVIDERS-GUIDE.md`, `docs/PLUGIN-ROADMAP.md`, `SECURITY.md` | `PLUGIN-ROADMAP.md:28` says isolation is "documented in SECURITY.md". **Gap:** `SECURITY.md` was not read for this note. |

**Loading model: in-process.** `PluginDiscovery` loads each DLL into a collectible `AssemblyLoadContext` (`PluginLoadContext : AssemblyLoadContext`, `base(isCollectible: true)`, `PluginDiscovery.cs:427`). The context refuses to load `NullWave.Plugins.Contracts` from the plugin folder, so the host's copy is used. Plugin code runs in the app's process with the app's rights. The context can be unloaded, but that is not isolation. `PluginTrust.cs:12-14` states it plainly: "This is consent and tamper detection, not a sandbox: an approved plugin runs in-process."

**Isolation that exists today:**

| Control | Status |
|---|---|
| Process isolation | None. In-process. |
| Assembly isolation | Collectible ALC plus Contracts forced to host. Not a security boundary. |
| Network | Enforced by the host's HTTP handler only, for `host.Http` and `DownloadToTempAsync`. Plugin code can still open its own sockets (`System.Net`) directly. **Gap:** not tested. Treat as not enforced. |
| Files | None. `readLibrary` and `writeLibrary` are declared; `GetLibraryTracks` returns empty without `readLibrary` (`IPluginHost.cs`). **Gap:** `writeLibrary` enforcement not checked. |
| Processes | `RunProcessAsync` is always refused (`PluginHost.cs:241-245`), even with `executeProcesses`. |
| Secrets | Secret settings go to the DPAPI key store as `Plugin:<id>:<key>`. `GetApiKey`/`SetApiKey` need `accessApiKeys` and a listed name (`PluginHost.cs:113-114`). A plugin can still read the DPAPI store by other means in-process. Note `PluginHost.cs:135` reads `NULLWAVE_LASTFM_SECRET` from the environment for a built-in key name. |
| Fault isolation | `ProviderCaller` (8 s timeout, catch, log) is the intended boundary. Per `docs/PLUGIN-ROADMAP.md:35`, it was not used by callers at v0.6.5; step 1 of v0.6.6 routes calls through it. |
| Trust | User plugins need approval of the declared permissions, bound to a SHA-256 over all files (`PluginTrust.Fingerprint`). Changed files need re-approval. Bundled plugins are trusted by location. |
| Crash/hang | An init timeout (8 s) unloads the plugin. A throwing or hanging provider call is caught only through `ProviderCaller`. A process crash or infinite CPU loop in plugin code takes the app down. |

### 3. Manifest and API (as implemented)

#### 3.1 `plugin.json` (`PluginManifest.cs`, `PluginDiscovery.cs`)

The manifest is a C# record, `PluginManifest(Id, Name, Author, Version, Description, Kinds, BuiltIn, Availability)`, deserialized with `PluginDiscovery.ManifestJsonOptions` (case-insensitive names, `JsonStringEnumConverter`, comments skipped). Record constructor parameters bind to JSON keys by name. Other keys are init properties.

```jsonc
{
  "id": "accuweather",                 // required
  "name": "AccuWeather",               // required
  "version": "1.0.0",                  // required
  "author": "NullWave Team",
  "description": "...",
  "kinds": ["Weather"],                // required, at least one; ProviderKind enum names
  "entryPoint": "Ns.Type, AssemblyName", // required, exactly "Type, Assembly"
  "apiVersion": "1.0",                 // optional; missing = 1.0
  "minHostVersion": "0.6.5",           // optional; major.minor.patch[-prerelease]
  "homepage": "https://...",
  "icon": "...",                       // declared, not validated
  "license": "MIT",                    // declared, not checked
  "enabledByDefault": false,           // default true
  "permissions": {
    "network": true,
    "allowedDomains": ["dataservice.accuweather.com"],
    "readLibrary": false,
    "writeLibrary": false,
    "executeProcesses": false,         // declared; RunProcessAsync always refused
    "accessApiKeys": false,
    "apiKeys": []                      // must not be null
  },
  "settings": [
    { "key": "apiKey", "kind": "Secret", "label": "API key",
      "description": "...", "default": null,
      "min": null, "max": null, "step": null, "options": [] }
  ]
}
```

Settings kinds: `PluginSettingKind { Bool, Number, Text, Url, Secret, Select }`. `Secret` values go to the key store (`PluginSettings.cs`).

Validation (`PluginDiscovery.ValidateManifest`):
- `Id`, `Name`, `Version`, `EntryPoint` required.
- `EntryPoint` must split on `,` into exactly two non-empty parts.
- At least one `Kind`.
- `Permissions` and `Permissions.ApiKeys` not null.
- `MinHostVersion`, if set, must be `int.int.int` with an optional `-prerelease` suffix.

Discovery checks, in order, per directory (`PluginDiscovery.cs`):
1. `plugin.json` exists and parses. Otherwise skipped with a log line.
2. Validation as above.
3. First root that declares an `Id` owns it (`seenIds`). User root is probed before bundled.
4. `AppVersionInfo.Satisfies(AppVersionInfo.Current, MinHostVersion)`, else skipped.
5. `ContractsInfo.IsCompatible(ApiVersion)`, else skipped.
6. Trust: `isTrusted(manifest, dir)`. Untrusted user plugins go to `NeedsApproval` and no code runs.
7. DLL `<dllName>.dll` exists and its full path stays under the plugin folder (boundary-aware prefix check).
8. Load in `PluginLoadContext`, find type, check `IPlugin`, `Activator.CreateInstance`.
9. If disabled, return with `PluginState.Disabled` and no init. Else `InitializeAsync` under the 8 s timeout.

#### 3.2 Versioning

- `ContractsInfo.ApiVersion = "1.0"` (`ContractsInfo.cs`).
- `ContractsInfo.IsCompatible(apiVersion)`: missing or blank = compatible. Otherwise the major must equal the host's and the minor must be less than or equal to the host's. A plugin built for a newer minor is refused.
- `minHostVersion` is checked against `AppVersionInfo.Current` (the app version, not the contracts version).
- The roadmap plans to make `apiVersion` the Contracts version the plugin was built against and to add `icon` and `homepage` (`docs/PLUGIN-ROADMAP.md` section 2.1 table).
- **Gap:** no published compatibility matrix exists. The Contracts package is not on NuGet yet (`docs/PLUGIN-ROADMAP.md:142`).

#### 3.3 `IPlugin` lifecycle (`IPlugin.cs`)

`string Id`, `Name`, `Description`, `PluginState State {get;set;}`, `bool IsEnabled {get;set;}`, `Task<bool> InitializeAsync(IPluginHost host, CancellationToken ct)`, `Task ShutdownAsync(CancellationToken ct)`. `false` from init keeps the plugin loaded in an inactive state (for example, no key yet).

#### 3.4 `IPluginHost` surface (`IPluginHost.cs`, implemented in `PluginHost.cs`)

| Member | Behaviour as documented in code |
|---|---|
| `string HostVersion` | `AppVersionInfo.Current` |
| `PluginManifest Manifest` | the plugin's own manifest |
| `HttpClient Http` | requires `network`; only `allowedDomains` and their subdomains; http/https only; NullWave User-Agent; 15 s timeout; per-host circuit breaker; refusal throws `HttpRequestException` |
| `IPlaybackEvents Events` | `TrackStarted`, `TrackFinished`, `PlaybackPaused`, `PlaybackResumed` (`TrackInfo`) |
| `T? GetSetting<T>(string key)` | stored value, else manifest `default`, else `default(T)`; Secret read from key store |
| `bool SetSetting<T>(string key, T value)` | checked against declaration (range, options, URL scheme); refused returns `false` |
| `event Action<string>? SettingChanged` | raised after any change, including user edits |
| `string? GetApiKey(string keyName)` | needs `accessApiKeys` and the name in `apiKeys` (case-insensitive) |
| `void SetApiKey(string keyName, string? value)` | same rule; `null` deletes |
| `void Log(LogLevel level, string message, Exception? exception = null)` | `Debug`, `Info`, `Warning`, `Error` |
| `void ShowToast(string message, string type = "Info", int durationMs = 3000)` | toast |
| `Task<bool> ConfirmAsync(string title, string message)` | confirmation dialog |
| `void OpenUrl(string url)` | http/https only; others ignored |
| `IReadOnlyList<TrackSnapshot> GetLibraryTracks()` | needs `readLibrary`; empty without |
| `Task<string> DownloadToTempAsync(string url, CancellationToken ct)` | through `Http`; 100 MB cap; plugin deletes the file |
| `Task<ProcessResult> RunProcessAsync(string executable, string[] args, TimeSpan timeout, CancellationToken ct)` | always refused ("Permission denied") |

`Http` also has a handler-level check in `PluginHttpHandler.IsAllowed`: `Network` true, scheme http/https, and `host == domain` or `host.EndsWith("." + domain)`.

#### 3.5 Provider kinds (`ProviderKind.cs`)

`Download, Metadata, Search, PlaylistImport, Radio, Mood, Weather, Scrobble, Lyrics, Discovery`. The enum is persisted by name: append, never rename (file comment). Provider interfaces in `ProviderInterfaces.cs` and `IRadioProvider.cs` include `IDownloadProvider`, `IMetadataProvider`, `IWeatherProvider`, `IScrobbleProvider`, `IMoodProvider`, all inheriting `IProvider` (`Descriptor`). Step 2 of the roadmap moves them to Contracts 1.0 with capability flags.

### 4. Isolation options (.NET)

| Option | What it can enforce | What it cannot enforce | Windows | Linux | Effort |
|---|---|---|---|---|---|
| A. In-process, trust-based (today) | Consent prompt, tamper hash, manifest rules, API-level gates (`GetApiKey`, `OpenUrl`, `Http` domains if the plugin uses `host.Http`) | Any arbitrary code: raw sockets, file reads, reflection into app internals, DPAPI, crashes | Works | Works (ALC is cross-platform) | Done |
| B. `AssemblyLoadContext` with restricted APIs | Assembly isolation, unload, version isolation | Nothing security-relevant. ALC is not a sandbox; the code runs with full trust and can reflect | Same as A | Same as A | Small |
| C. Roslyn analyzer (block forbidden APIs at build time) | Catches obvious misuse in the plugin's source during build (`System.Net.Sockets`, `System.IO` outside allowed paths, `Process`) | Compiled binaries from another source, reflection, P/Invoke, unsafe code. Only useful as a review and CI gate, not as the boundary | Same | Same | Medium |
| D. Separate process, JSON-RPC over stdio or named pipe (`NullWave.PluginHost` child per plugin) | Crash and hang isolation, memory isolation, the host API is the only channel, can be started with a restricted token or job object (Windows) or a seccomp/namespace (Linux) if added later | Process-level permissions are not a full sandbox by default. Child can still do anything the user can do unless OS controls are added | Works. Job objects limit memory and kill on exit; restricted token needs work | Works. cgroups/seccomp/namespaces need work | Large (roadmap says "big job; start with Radio") |
| E. WebAssembly host (Extism.Sdk or Wasmtime .NET) | Strong default isolation: no syscalls, no ambient network or FS unless the host grants imports (WASI or host functions). Memory-safe. Crash-safe | Plugins must compile to WASM. Host functions must be written by NullWave. Language support depends on PDK. Performance overhead | Works | Works | Large. Extism .NET PDK is marked experimental (see Sources) |

**Recommendation.** Keep option A for bundled plugins and for approved local plugins, with the consent prompt. Add D for third-party store plugins, starting with Radio as the roadmap says. It gives real crash isolation, and the host API becomes the only channel. Evaluate E later for pure data plugins (metadata, weather, lyrics), where the host grants only HTTP through host functions. Use C in the store CI as a review aid, not as a security control.

**Gap:** Wasmtime .NET was not researched, so no size or speed numbers are given here. Benchmarks are needed before choosing E.

### 5. Permissions model

The manifest already declares most of the permissions. Proposed list, mapped to what exists:

| Permission | Exists now | Enforced now | Proposed consent text |
|---|---|---|---|
| `network` + `allowedDomains` | yes | `host.Http` and downloads only | "Contacts: <domains>" |
| `readLibrary` | yes | `GetLibraryTracks` | "Reads your library (titles, artists, file paths)" |
| `writeLibrary` | yes | **Gap**: not verified | "Changes your library" |
| `accessApiKeys` + `apiKeys` | yes | `GetApiKey`/`SetApiKey` | "Uses your API key(s): <names>" |
| `executeProcesses` | yes | refused everywhere | "Runs programs on your computer" (out of scope until D) |
| `ui` (toast, confirm) | implicit | not gated | propose gating `ConfirmAsync`/`ShowToast` with a permission flag so store plugins cannot spam |
| `files` (read a chosen folder) | no | no | proposed; needs a file picker that returns a granted path only |
| `events` (playback) | implicit | not gated | propose a flag, shown as "Sees what you play" |

Consent prompt (already exists for user plugins, `PluginTrust.DescribePermissions`): show the publisher, version, the source repo and commit, the list above in plain words, and "Allow" / "Cancel". Store installs show a second prompt when a new version requests a permission that the approved version did not have. The approval is stored with the SHA-256 fingerprint, as today.

### 6. Store design (GitHub-based)

Modelled on the roadmap's step 6 (`docs/PLUGIN-ROADMAP.md:247-259`) and the implementation guide's section 6, with the signing decision set to Ed25519 (D2; see the Decision section above).

**Repo layout: `ZenQuantDev/NullWave-plugins`** (the roadmap's name, to be confirmed):

```
plugins/<id>.json          one manifest entry per plugin (PR-reviewed)
plugins.json               generated index the app fetches (CI output, signed)
plugins.json.sig           Ed25519 signature over plugins.json
schemas/entry.schema.json  JSON Schema for entries
.github/workflows/         validate.yml (PR checks), publish.yml (index + signing)
REVIEW.md                  review checklist (section 8)
```

**Entry fields** (one JSON per plugin):

```json
{
  "id": "lrclib-lyrics",
  "name": "LRCLIB Lyrics",
  "author": "example-author",
  "description": "Synced lyrics from LRCLIB",
  "kinds": ["Lyrics"],
  "version": "1.2.0",
  "apiVersion": "1.0",
  "minHostVersion": "0.6.6",
  "license": "MIT",
  "homepage": "https://...",
  "repoUrl": "https://github.com/author/nullwave-lrclib",
  "sourceCommit": "<40-char sha, pinned>",
  "downloadUrl": "https://github.com/.../releases/download/v1.2.0/plugin.zip",
  "sha256": "<hex of plugin.zip>",
  "signature": "<base64 Ed25519 over the zip SHA-256, from the store key>",
  "permissions": { "network": true, "allowedDomains": ["lrclib.net"], "readLibrary": false },
  "screenshots": ["https://raw.githubusercontent.com/..."],
  "icon": "https://..."
}
```

**Flow:**
1. Author opens a PR adding `plugins/<id>.json` with a pinned `sourceCommit`.
2. `validate.yml` runs the checks in section 8 on the PR.
3. A maintainer reviews the checklist and merges.
4. `publish.yml` checks out `sourceCommit` from the author's repo, builds, runs tests, zips the output (`plugin.zip` with `plugin.json` at the root), computes SHA-256, signs it with the store key from CI secrets, and writes `plugins.json` and the signature. The author does not upload binaries; the store builds them. This is the roadmap's "built from a pinned source commit" rule. Trade-off: the store must support every plugin's build, so keep the template simple.
5. The app fetches `plugins.json` (opt-in "check for plugins" on first visit, host added to `Helpers/NetworkHosts.cs` and `PRIVACY.md`), verifies the signature with the public key compiled into the app, shows the list, and installs by: download, SHA-256 match, signature verify, permission prompt, install, approve.
6. Updates: on startup, store plugins only, opt-in by default in the roadmap. A version that grows permissions needs a new approval.
7. Yank: maintainers remove or mark a version in `plugins.json` (signed). The app disables, not deletes, yanked installs and shows the reason.

**Comparison with other stores** (see Sources):

| Ecosystem | How it publishes | How it verifies | How it updates | Lesson for NullWave |
|---|---|---|---|---|
| VS Code Marketplace | Publisher account, `vsce` publish (PAT or, newer, Trusted Publishing from GitHub Actions) | Marketplace signs each VSIX at publish; VS Code checks at install by default. Verified-publisher badge has a higher bar | Publisher uploads new versions | Sign at publish, check at install. Use GitHub OIDC for CI publishing, not a long-lived token |
| Obsidian community plugins | Developer dashboard that connects GitHub and submits a repo (the older PR-against-JSON list is described as outdated) | Automated review of every version; failing version removed from search within 24 h; manual review aimed at popular and flagged plugins | Each release is re-scanned | Automated review on every version, not just the first |
| Jellyfin plugin repos | A JSON manifest at any URL that lists versions with `sourceUrl`, `checksum`, `targetAbi`; users add the manifest URL | Checksum field; the algorithm and install-time check are not confirmed in the sources | Server polls manifests | Same shape as our `plugins.json`. Repos can be self-hosted, which makes review optional for users |
| HACS (Home Assistant) | PR into the `hacs/default` repo lists the repo; only owner or major contributor may submit; custom repositories also allowed | Automated checks: manifest name, active repo, at least one release, README images, description, topics; GitHub Actions must pass | Releases from GitHub | The "custom repository" escape hatch is useful. Use the same automated checks |
| foobar2000 components | Author distributes components on the foobar2000 site/forum; no central review that the sources found | **Gap**: not researched | Manual | Not researched; do not cite |

### 7. Signing and integrity

- **SHA-256 pinning (must have).** The app already fingerprints user plugins (`PluginTrust.Fingerprint`, SHA-256 over relative path and bytes). For store installs, pin the zip SHA-256 from the signed index. The roadmap says the app refuses a tampered zip or signature (`docs/PLUGIN-ROADMAP.md:259`).
- **Store signature: Ed25519** (decision D2, [research decisions and implementation order](PROJECT.md#research-decisions-and-implementation-order)). Recorded in `docs/PLUGIN-IMPLEMENTATION-GUIDE.md:15`. The roadmap (`docs/PLUGIN-ROADMAP.md:131, 253`) also says Ed25519. The .NET library is not chosen yet. If .NET 10's built-in cryptography lacks Ed25519, use NSec or BouncyCastle (both MIT). See DECISIONS.md open question 1.
- **Authenticode (Windows).** Signing a VSIX for VS Code or Visual Studio uses a public-CA code-signing certificate (Microsoft Sign CLI, Azure Key Vault or local). Authenticode on DLLs is the Windows norm for executables, but it needs a certificate and an annual cost, and it does not help on Linux. Use it later for the NullWave app itself; for store plugins, the store's own Ed25519 signature is simpler.
- **Sigstore / cosign (keyless).** Documented path: `cosign sign-blob --bundle` in GitHub Actions with the GitHub OIDC identity, verified with `cosign verify-blob` against the certificate identity and issuer (Sigstore CI quickstart). Keyless signing is the recommended mode in the Sigstore docs. This gives a public transparency log and no key to rotate. Cost: the verifier needs the Sigstore trust root and a cosign-compatible verifier in the app. **Gap:** current cosign release and the .NET verification story were not confirmed. Sigstore fits the signed-release use case, not the app's own offline check.
- **Minisign.** **Gap:** not researched. Ed25519 is now the chosen scheme (D2), so minisign would be only a format choice. The open item is the .NET library (NSec or BouncyCastle, or the built-in API if it supports Ed25519). See DECISIONS.md open question 1. Minisign would add a dependency, so it is not the default.
- **Key rotation (proposed).** Store public keys as a list in the app, each with a `keyId` and a validity date. `plugins.json` names the `keyId`. Rotation: publish the new key in a release of the app first, then sign with it, then retire the old key after the last app version that trusts it has aged out. Keep the signing key in an offline or HSM-backed place if possible; CI holds only a signing-only key in a protected environment with required reviewers. Revocation: a signed "revoked keyIds" list in the index, checked on each fetch.
- **Threat notes.** A signed index does not make a plugin safe: the signature proves that the store built it, not that the code is benign. The review and CI checks (section 8) and the permission prompt do that job. A compromised author repo changes the build only through a new PR to `plugins/<id>.json`, which is reviewed.

### 8. Review and CI checks

**Automated (GitHub Actions, `validate.yml` on PR):**
1. JSON Schema validation of the entry; `id` unique; `minHostVersion` and `apiVersion` in range.
2. Clone `repoUrl` at `sourceCommit`; the commit must be reachable from the default branch or a tag (pinning check).
3. Build with `dotnet build -c Release` on the pinned commit; run `dotnet test` if a test project exists.
4. Run `PluginDiscovery` validation on the built `plugin.json` (use the existing `PluginManifestTests` logic as a library call, not a copy).
5. Permission diff: compare the built manifest's `permissions` and `settings` with the previous released version. Any added permission marks the PR "needs human review".
6. Licence scan: check the plugin's `LICENSE` and every NuGet package's licence (for example `dotnet list package --include-transitive` plus a licence list). Reject unknown or copyleft-incompatible licences as a policy choice. The repo's own AGPL concern (`docs/P2P-RESEARCH.md:100`) is an example.
7. Static analysis: Roslyn analyzers for forbidden APIs (raw `System.Net.Sockets`, `Process.Start`, `System.Reflection` into `NullWave.*`, `DllImport`). A hit does not block by itself; it requires a justification in the PR.
8. Malware scan options: VirusTotal API on the zip (needs a key; keep out of the repo), or Microsoft Defender scan on the runner (`MpCmdRun`), recorded as a status. Both are optional; neither proves safety.
9. Size and time limits: zip under a fixed cap (for example 20 MB); build under a time limit.
10. Hash and signature: `sha256` of the produced zip is written by CI only; the index is signed only in `publish.yml` after merge.

**Human checklist (`REVIEW.md`):**
- Plugin does what its description says; no hidden network calls outside `allowedDomains`.
- Permissions match what the code uses; nothing declared that is unused, nothing used that is undeclared.
- No obfuscated code, no minified-only sources, no binaries committed in the source repo.
- Secrets handled through `Secret` settings, not hard-coded.
- Licence compatible; attribution present.
- Author identity: a real repo with history, a contact.
- Updates: changelog present; permission growth explained.

### 9. Contributor docs to write

1. `docs/plugins/quick-start.md`: build a plugin from the template in 15 minutes (csproj, `plugin.json`, one provider, one test).
2. `docs/plugins/manifest.md`: every `plugin.json` field from section 3.1, with validation rules and examples.
3. `docs/plugins/permissions.md`: the table in section 5, the consent text, and what is and is not enforced today (write the honest "not enforced" list).
4. `docs/plugins/host-api.md`: every `IPluginHost` member from section 3.4, with the exact limits (15 s, 100 MB, 8 s init).
5. `docs/plugins/providers.md`: each `ProviderKind` with its interface and a sample.
6. `docs/plugins/versioning.md`: `apiVersion` rules (same major, minor not newer), `minHostVersion`, how to bump.
7. `docs/plugins/store-submission.md`: PR steps, pinned commit rule, what CI checks, expected review time (no SLA; say so).
8. `docs/plugins/review-rules.md`: the human checklist in section 8, public so authors can pass it first time.
9. `docs/plugins/security.md`: the trust model (section 2), how to report a vulnerable plugin, and the yank policy.
10. Template repo `ZenQuantDev/nullwave-plugin-template` (or `dotnet new nullwave-plugin`, per the roadmap): csproj referencing `NullWave.Plugins.Contracts`, `plugin.json`, a sample provider, a test using a fake `IPluginHost`. The roadmap also proposes `NullWave.Plugins.Testing` (fake host, manifest validator); that is not built yet.

### 10. Open questions

1. Is an in-process store for v0.6.6 acceptable, given that store plugins would run with full trust? Or should store plugins be limited to Radio providers in D (child process) first?
2. Does `writeLibrary` get enforced anywhere? Not verified.
3. Are direct socket and file calls from plugin code blocked by anything? Not verified; assumed not.
4. Which repo name is final: `ZenQuantDev/NullWave-plugins` (roadmap) or another?
5. Ed25519 or ECDSA P-256? Decided: Ed25519 (D2). Library: BouncyCastle.Cryptography (DECISIONS.md open question 1).
6. Does the Linux build have a key store? DPAPI is Windows-only (`KeyStoreService.cs:501`). The Linux path was not checked.
7. Who holds the store signing key, and how is rotation run? Needs a decision and an owner.
8. Obsidian-style automated review on every version: is there budget for a malware scanner API?
9. Jellyfin checksum algorithm: not confirmed by sources (see section 6).
10. Wasmtime .NET and Extism performance and size: not measured.
11. foobar2000 component distribution: not researched.
12. Should `SECURITY.md` (referenced by the roadmap) be updated with the trust model in section 2? Not read for this note.

### 11. Sources

Repo files (read):
- `plugins/NullWave.Plugins.Contracts/PluginManifest.cs`, `IPluginHost.cs`, `IPlugin.cs`, `ContractsInfo.cs`, `PluginSettings.cs`, `ProviderKind.cs`, `IProvider.cs`, `ProviderInterfaces.cs`, `IPlaybackEvents.cs`, `LogLevel.cs`
- `plugins/NullWave.Plugins.AccuWeather/plugin.json`
- `Services/Plugins/PluginDiscovery.cs`, `PluginTrust.cs`, `PluginHost.cs`, `PluginHttpHandler.cs`, `PluginManager.cs`, `ProviderRegistry.cs`, `ProviderCaller.cs`
- `Helpers/Paths/NullWavePaths.cs`, `Services/Security/KeyStoreService.cs`
- `docs/PLUGIN-ROADMAP.md`, `docs/PLUGIN-IMPLEMENTATION-GUIDE.md`, `docs/MASTER-GUIDE.md`, `docs/P2P-RESEARCH.md`, `ROADMAP.md`

External (search results; pages were not all opened, so treat details as indicative):
- Obsidian, submission and review: https://docs.obsidian.md/Plugins/Releasing/Submit+your+plugin ; https://docs.obsidian.md/community-directory/faq
- Jellyfin plugin manifests: https://jellyfin.org/docs/general/server/plugins/index.html ; https://jellyfin.org/posts/plugin-updates
- HACS default repositories: https://hacs.xyz/docs/publish/start ; https://hacs.xyz/docs/publish/include ; https://experimental.hacs.xyz/docs/publish/include
- VS Code Marketplace signing and publishing: https://code.visualstudio.com/docs/configure/extensions/extension-runtime-security ; https://developer.microsoft.com/blog/security-and-trust-in-visual-studio-marketplace/ ; https://developer.microsoft.com/blog/trusted-publishing-visual-studio-marketplace/ ; https://learn.microsoft.com/visualstudio/extensibility/signing-vsix-packages
- Extism .NET SDK: https://github.com/extism/dotnet-sdk ; https://extism.github.io/dotnet-sdk/index.html
- Sigstore keyless CI signing: https://docs.sigstore.dev/quickstart/quickstart-ci/ ; https://github.blog/security/supply-chain-security/why-were-excited-about-the-sigstore-general-availability/
- Nuclear (comparison target): https://github.com/nukeop/nuclear (linked from `docs/PLUGIN-ROADMAP.md`)

Not researched (gaps): foobar2000 components, Wasmtime .NET, minisign, Roslyn analyzer guidance, VirusTotal and Defender scan terms, current cosign release, Jellyfin checksum algorithm.

---

## 07 - NullWave GitHub-hosted website: research and plan

Status: future idea, not scheduled (maintainer, 2026-12-06). Research and plan kept as material for later. No site, workflow, or application code was created or changed.
Scope: GitHub Pages site for NullWave, fed by the repo, Releases, and Actions. Covers plugin store catalog, release notes and update feed, help/FAQ, showcases, and contributor guide.

Plugin store: `docs/research/06-plugin-store.md` now exists and is the source for the store design (decision D2, Ed25519 signing). This section was first written from `docs/PLUGIN-ROADMAP.md` (Store row, line 76: "JSON registry on GitHub served via jsDelivr ... `NullWave-plugins` registry repo + `plugins.json`") and the NuClear comparison in the same file (NuClear store at `NuclearPlayer/plugin-registry`, 31 plugins, line 9). Reconcile the store parts of this section with `06` where they differ.

### Decision

Approved in [research decisions and implementation order](PROJECT.md#research-decisions-and-implementation-order), item D6 (Phase 5):

- **Site:** Astro Starlight on GitHub Pages, deployed from an Actions artifact (see Build pipeline and Help and i18n).
- **Locales:** English and Russian, using Starlight's built-in locale support. Russian pages are a separate translation effort.
- **Search:** Starlight's built-in search (Pagefind, see Store catalog and search). The Pagefind licence is not verified yet.
- **Release notes:** `release-drafter` (see Release notes and update feed).
- **Generated data:** CI generates a static `updates.json` and a plugin catalog JSON at deploy time. The app reads these files instead of the GitHub API, so it stays under the 60 requests per hour unauthenticated limit (Cost and limits table).
- **Unverified:** the custom domain and HTTPS steps (Hosting limits table). Use `ZenQuantDev.github.io/NullWave/` until they are checked (DECISIONS.md open question 6).

---

### Current state

Repo facts (verified by reading files):

| Item | Path | Notes |
|---|---|---|
| User and operator docs | `docs/README.md`, `docs/INSTALL.md`, `docs/TROUBLESHOOTING.md`, `docs/MASTER-GUIDE.md` | `docs/README.md` is a documentation index with a Contributors section. `TROUBLESHOOTING.md` is the main source for a help/FAQ page. |
| Contributor guide | `CONTRIBUTING.md` (repo root) | Exists. Not yet linked from any site. |
| Plugin docs | `docs/PLUGIN-IMPLEMENTATION-GUIDE.md`, `docs/PLUGIN-PROVIDERS-GUIDE.md`, `docs/PLUGIN-ROADMAP.md` | Source for the plugin author pages. |
| Privacy and licences | `PRIVACY.md` (repo root); compliance commit `d597841` added bundled licence texts, third-party notices, and an About tab link | Candidate pages `/privacy` and `/licenses`. |
| Site or docs generator | None. No `site/` directory, no `docs` site config, no Pages workflow | Greenfield. |
| Workflows | `.github/workflows/ci.yml` (triggers: push to `main`, `release/**`, `feature/**`; PRs to `main`), `.github/workflows/release.yml` (trigger: tags `v*`; `workflow_dispatch` builds artifacts only; the release job runs only on `refs/tags/v`) | No Pages deploy yet. Release notes are not generated from commits yet. |
| Issue templates | `.github/ISSUE_TEMPLATE/bug_report.yml`, `feature_request.yml`, `config.yml` | `config.yml` sets `blank_issues_enabled: false` and links Discussions (`https://github.com/ZenQuantDev/NullWave/discussions`). No plugin-report template yet. |
| CODEOWNERS | `.github/CODEOWNERS` | Exists. |
| Update check | `Services/System/UpdateService.cs` | `RepoUrl = https://github.com/ZenQuantDev/NullWave` (line 39). Installed builds use Velopack `GithubSource(RepoUrl, accessToken: null, prerelease: ...)` (line 56). Builds without an updater (dev, Linux tar.gz) call `https://api.github.com/repos/ZenQuantDev/NullWave/releases?per_page=30` with no token (line 120), 8 s timeout, `User-Agent: NullWave-UpdateCheck`. |
| Version logic | `Services/System/UpdateVersioning.cs`, tests in `tests/NullWave.Tests/UpdateVersioningTests.cs` | `PickLatestRelease` and `IsNewer` are reused by the update check. |
| Changelog rendering | `Helpers/Text/ChangelogParser.cs`, `Views/Controls/ChangelogView.axaml.cs` | In-app changelog. Shows the release-notes format the site should match. |
| Updater package | `Directory.Packages.props`: `Velopack` 1.2.161 | Velopack hosts updates on GitHub Releases (per Velopack docs overview). |
| Release tooling | `release.yml` builds Windows, macOS, Linux (ARM64 and AppImage per commit `6422b05`), and uploads to a GitHub Release on tag | Release assets are the single source of truth for downloads. |

Implications:
- The app already calls the unauthenticated GitHub Releases API. Any site feed that the app reads should be static JSON on Pages, so the app is not limited to 60 requests per hour per IP (see Hosting limits).
- The repo has no Pages workflow, no `site/` folder, and no release-notes automation. Everything in this plan is new.

---

### Hosting limits (table)

Verified on the GitHub Pages limits page (https://docs.github.com/en/pages/getting-started-with-github-pages/github-pages-limits) and the REST rate-limit page (https://docs.github.com/en/rest/using-the-rest-api/rate-limits-for-the-rest-api).

| Limit | Value | Source | Effect on NullWave |
|---|---|---|---|
| Published site size | 1 GB | Pages limits page | Plenty for HTML, JSON, and screenshots if images are sized (see Showcases). |
| Source repo size | 1 GB, recommended | Pages limits page | Keep the site source separate from the app or keep screenshots in a dedicated folder. Do not commit large binaries. |
| Bandwidth | 100 GB per month, soft limit | Pages limits page | Only a concern for large image galleries or many update-feed fetches. Monitor. |
| Builds | 10 per hour, soft limit; does not apply to custom Actions workflows | Pages limits page | Use `actions/deploy-pages` (custom workflow) so the limit does not apply. |
| Deployment timeout | 10 minutes | Pages limits page | Fine for a static build. |
| Rate limiting | HTTP 429 with an HTML body when limited | Pages limits page | The app must treat non-JSON responses as a failed check, not as "no update". |
| Sites per account | One user or organisation site per account | Pages limits page | `ZenQuantDev.github.io` is the user site. Project sites (`/NullWave/`) are separate. Confirm no user site exists before choosing the URL. |
| Usage | Not for businesses, e-commerce, SaaS; no sensitive transactions | Pages limits page | Fine for an open-source project site. No accounts, no payments. |
| GitHub REST API, unauthenticated | 60 requests per hour (primary limit) | REST rate-limit page | The current update check (`api.github.com/.../releases`) uses this. Many users behind one NAT share it. |
| GitHub REST API, authenticated | 5,000 requests per hour | REST rate-limit page | Do not ship a token in the app. Use a static feed instead. |
| Custom domain and HTTPS | Not verified in this session | Gap | Expected: CNAME file, Let's Encrypt certificate, "Enforce HTTPS" toggle. Verify before committing to a domain. |
| Repo visibility | Pages on public repos is free; private repo Pages needs a paid plan | Not verified in this session | Repo is public per the URLs in the code. Confirm in repo settings. |
| Default branch vs `gh-pages` | Modern option: deploy from an Actions artifact with `actions/deploy-pages`; legacy option: publish a `gh-pages` branch | Not verified in this session | Recommend the Actions artifact route: no extra branch, no branch-protection conflict, no commits from the bot. |
| Static only | Pages serves static files; no server code, no database | Pages docs (general knowledge; not re-fetched) | Drives the design: all dynamic data is JSON built at deploy time or fetched from GitHub's API by the browser. |

Update-check arithmetic: if a static feed is read by the app once per launch, a user base of 10,000 launches per day uses about 10,000 requests per day of Pages traffic, about 300,000 per month. At a typical JSON size of a few KB, this stays well inside 100 GB per month (about 1 GB at 3 KB each). Inference, not measured.

---

### Sitemap and data sources

| Page | URL (proposed) | Data source | Build step |
|---|---|---|---|
| Home | `/` | Hand-written; latest version from `releases.json` | Static |
| Install and download | `/install/` | Latest release assets from GitHub Releases API at build time; falls back to `/releases/` | Build-time fetch |
| Changelog and release notes | `/changelog/` | `releases.json` (built from GitHub Releases bodies, which are generated from commits, see Release notes) | Build-time |
| Release feed (RSS) | `/feed.xml` | Same as changelog | Build-time |
| Update feed (app) | `/api/updates.json` (or `/updates.json`) | Latest stable and latest pre-release, with URLs, sha256, and minimum host version | Build-time |
| Help and FAQ | `/help/` and `/help/<topic>/` | `docs/TROUBLESHOOTING.md`, `docs/INSTALL.md` (copied into the site source by the build) | Markdown build |
| Manual | `/guide/` | `docs/MASTER-GUIDE.md` | Markdown build |
| Plugin store (catalog) | `/store/` | `plugins.json` from the `NullWave-plugins` registry repo (or `plugins.json` built on the site from the registry) | Build-time fetch plus client-side search |
| Plugin detail | `/store/<id>/` | Same `plugins.json`; README from the plugin repo | Build-time |
| Showcase | `/showcase/` | `site/showcase/*.yml` or Markdown, with images in `site/public/showcase/` | Static |
| Contributor guide | `/contribute/` | `CONTRIBUTING.md` and `docs/PLUGIN-IMPLEMENTATION-GUIDE.md` | Markdown build; link to plugin template repo |
| Report a plugin | `/report/` | Link to a new GitHub issue form (to be created; see Community) | Static link |
| Privacy | `/privacy/` | `PRIVACY.md` | Markdown build |
| Licences and notices | `/licenses/` | Bundled licence texts and third-party notices from commit `d597841` | Markdown build |
| Roadmap | `/roadmap/` | `ROADMAP.md` (optional) | Markdown build |
| Search | Modal on every page | Pagefind index built from the final HTML | Post-build step |

Language: EN and RU (see Help and i18n). Each page exists in both locales where a translation exists; otherwise the English text is shown.

---

### Build pipeline

Text diagram of the proposed Actions workflow (`.github/workflows/pages.yml`, not created):

```
Trigger: push to main (docs/site paths), release published, plugin registry dispatch, nightly schedule
   |
   v
[1] checkout NullWave (main)                     actions/checkout
[2] fetch releases                               gh api repos/ZenQuantDev/NullWave/releases
     -> site/data/releases.json  (tag, date, body, assets, sha256, prerelease flag)
[3] fetch plugin registry                        raw/jsDelivr URL of plugins.json (pinned SHA)
     -> site/data/plugins.json  (validate: id, version, sha256, downloadUrl, licence)
[4] generate feeds                               script: releases.json -> feed.xml, updates.json
[5] copy docs                                    docs/*.md -> site/content/ (en) ; RU translations
[6] site build                                   Starlight (Astro) or MkDocs Material
[7] search index                                 npx pagefind --site dist
[8] link check and sitemap check                 lychee or built-in link check (proposed)
[9] upload artifact                              actions/upload-pages-artifact
[10] deploy                                      actions/deploy-pages (environment: github-pages)
   |
   v
https://ZenQuantDev.github.io/NullWave/  (or custom domain)
```

Release-notes path (separate workflow, runs on tag):

```
PR merged to main
  -> release-drafter (labels from conventional-commit titles; draft release updated)
tag v0.x.y pushed
  -> release.yml (existing) builds, uploads assets, publishes GitHub Release
  -> release published event triggers pages.yml (steps 2 to 10)
```

Notes:
- Step 2 uses the `GITHUB_TOKEN` in the Action, so the 60 per hour unauthenticated limit does not apply to the build. The app never calls the API from the site.
- Step 3 pins the registry to a commit SHA so a registry edit cannot change the site without review.
- Trigger on `release: published` only; the existing release job already runs on tags.

---

### Store catalog and search

Catalog design (proposed, based on `docs/PLUGIN-ROADMAP.md` lines 76 and 78):
- Registry repo `NullWave-plugins` holds `plugins.json`. Each entry: `id`, `name`, `version`, `kinds`, `permissions`, `licence`, `homepage`, `downloadUrl`, `sha256`, `minHostVersion`. Matches the manifest fields in `PluginManifest` (roadmap line 69).
- Site build validates the file (JSON schema plus SHA-256 format) and rejects the build on failure.
- The app's Store tab reads the same JSON (roadmap line 76 says the network host must be listed in `PRIVACY.md`).
- Install by `downloadUrl` plus `sha256` check (roadmap line 75 already has this for the app side).
- Reference model: Nuclear's registry is consumed through jsDelivr (roadmap line 9 and line 76). jsDelivr serves GitHub files; cache behaviour should be verified before relying on it.

Search options (client-side, no server):

| Option | Licence | Approx. size | How it works | Fit |
|---|---|---|---|---|
| Pagefind | Not verified from the fetched page (the page names no licence; it says it is an independent open-source project created at CloudCannon). Check the repo before adoption. | Index chunked; "under 300kB including the library" for a 10,000-page site; "closer to 100kB" for most sites (pagefind.app) | Post-build indexer; searches run in the browser | Best fit: indexes the built HTML, works with Starlight out of the box (Starlight's search modal uses Pagefind; starlight.astro.build/guides/i18n). Works for the help pages, not for the JSON catalog unless the catalog is rendered to HTML. |
| Lunr.js | MIT (general knowledge; not re-verified) | Index built in advance by a script; size grows with content | Client-side JS index | Use only for the plugin catalog JSON if Pagefind is not used on that page. Needs a build step to create the index. |
| Fuse.js | Apache-2.0 (general knowledge; not re-verified) | No index; fuzzy search over JSON in memory | Client-side JS over the array | Simplest for a catalog of tens of plugins (the roadmap cites 31 plugins for Nuclear). No build step. Weak for long text. |
| No search | n/a | 0 | Category chips only | foobar2000 components page has no search and relies on tag links (see Examples). Acceptable for a small catalog. |

Recommendation: Pagefind for the whole site (help, docs, plugin pages); Fuse.js if the store page needs fuzzy search over plugin names only. Confirm licences before adoption.

---

### Release notes and update feed

Release notes:
- Generate draft notes with release-drafter (ISC licence per its repo page; https://github.com/release-drafter/release-drafter). It drafts notes from merged PRs, groups them by label, and can compute the next version from category rules. An autolabeler adds labels from file globs, branch, title, or body.
- Conventional commits: release-drafter can match PR titles or commits with `conventional: true` and filter by `type`, `scope`, and `breaking`. `include-commits: true` covers individual commits, but label and path conditions only apply to PRs.
- Alternative: GitHub auto-generated release notes (the Releases "Generate release notes" button or `generate_release_notes: true` in the release action). No extra tool; groups by PR labels only if configured. Not verified in this session.
- Recommendation: release-drafter with PR-title conventional-commit labels, because the repo already uses conventional commit titles (recent commits: `feat(compliance)`, `docs(v0.6.6)`, `fix(v0.6.5)`, `build:`).

Update feed:
- Current app behaviour: installed builds use Velopack `GithubSource` (`UpdateService.cs` line 56). Velopack reads update packages from GitHub Releases. Its own docs say updates can be hosted "anywhere static files can be served, eg. cloud file storage, GitHub Releases, and more" (docs.velopack.io overview). Velopack's GitHub source internals (RELEASES file, delta packages) were not verified in this session; the docs page fetched did not cover them.
- Non-Velopack builds call the GitHub API directly (`UpdateService.cs` line 120), 60 requests per hour unauthenticated per IP.
- Proposed: keep Velopack on GitHub Releases (no change to the updater). Add a static `updates.json` on Pages for the non-Velopack check and the site. The app can move its non-Velopack check to that file in a later release. This needs a change in the app, so it is out of scope for the site phase.
- RSS or Atom: `feed.xml` generated at build time from `releases.json`. Standard RSS 2.0 or Atom; both can be generated by a small script. Not verified: which feed reader support matters most.

---

### Help and i18n

Candidates (verified where noted):

| Tool | Licence | Build and runtime | Search | i18n | Notes |
|---|---|---|---|---|---|
| Astro Starlight | MIT (Starlight repo, verified) | Astro, Node (version not stated on the fetched page) | Built in, uses Pagefind; production builds only (verified, starlight.astro.build/guides/i18n) | Built in: `locales` and `defaultLocale`; each locale in its own folder; fallback to default language with a notice (verified) | Best fit: EN and RU with fallback, built-in search, Markdown content. Needs Node. |
| MkDocs Material | MIT (verified, github.com/squidfunk/mkdocs-material) | Python 3.11 or newer (verified) | Built in (search provider not named on the fetched page) | More than 60 languages (verified) | Maintained until end of life on 5 May 2027; the maintainer promotes Zensical as the successor (verified). A risk for a site that should last. |
| Docusaurus | MIT (general knowledge, not fetched) | React, Node | Algolia or local plugins | Built in | Used by Jellyfin (inferred from markup, not stated; see Examples). Heavier than Starlight. |
| Jekyll | MIT (general knowledge, not fetched) | Ruby; GitHub Pages can build it natively | Needs a plugin or client search | Via plugins | Native to GitHub Pages, but a Ruby toolchain is a poor fit for an app project that already uses .NET and Node (Actions only). |

Recommendation: Starlight, because it has the EN/RU fallback and search that the project needs, and it is MIT. Keep the content in Markdown in the repo. Verify the Node version before adopting.

Content mapping:
- `docs/TROUBLESHOOTING.md` to `/help/troubleshooting/`
- `docs/INSTALL.md` to `/help/install/`
- `docs/MASTER-GUIDE.md` to `/guide/`
- RU content: the app already has EN and RU locale files (`Helpers/Localization/Locales.cs` and `Locales.ru.cs`). Site RU pages are a separate translation effort; no RU Markdown exists in `docs/` (verified by listing).

---

### Showcases

- Screenshots: store under `site/public/showcase/`. Limits: Pages total 1 GB, so budget about 2 MB per image and about 60 images before the site is over budget. Resize to 1600 px wide and convert to WebP or AVIF to keep bandwidth low (the 100 GB per month soft limit).
- Format: one Markdown or YAML entry per showcase item (title, screenshot, short text, optional link). Built into a grid with lazy loading.
- Do not host videos on Pages. Link to YouTube or to a GitHub release asset.
- Source of truth for images: the repo, so screenshots can be reviewed in PRs.
- Gap: no existing screenshot folder was located in this session. Check `docs/` and the repo root for existing image assets before creating new ones.

---

### Community and moderation

- A static site cannot store user comments safely: no server, no database, no spam or abuse filter.
- Options:

| Option | Auth | Cost | Notes |
|---|---|---|---|
| No comments; link to Discussions | GitHub account for posting | Free | Already set up: `config.yml` links `https://github.com/ZenQuantDev/NullWave/discussions`. Simplest and safest. |
| Giscus | Commenters authorise the giscus GitHub App through OAuth; they can also comment directly on the Discussion | Free; MIT licence (verified, github.com/giscus/giscus) | Embeds Discussions on each page. Needs Discussions enabled on the repo. Requires commenters to grant the app access. |
| Utterances or other GitHub Issues embeds | GitHub account | Free | Not verified in this session. Issues get noisy. |
| Third-party comment service | Varies | Varies | Privacy and tracking concerns; conflicts with `PRIVACY.md`. Not recommended. |

Recommendation: Discussions link on all pages, plus giscus only on the showcase and help pages if wanted. Check `PRIVACY.md` first because giscus sends visitor data to GitHub.

Malicious plugin reports:
- Add a plugin-report issue form at `.github/ISSUE_TEMPLATE/report_plugin.yml` in the main repo, and link it from `/report/` and from `config.yml`.
- Store plugins: report to the registry repo through a template there. The store page links to that template per plugin.
- The site must not show a "verified" badge unless the registry review rules say so. Not decided.

Trust model to document: the catalog is a list of links plus SHA-256 hashes; the app verifies the hash and asks for approval (roadmap line 75 and the approval flow in commit `e6ee65a`). The site must say that it does not vet plugin code.

---

### Examples compared

Each example below was opened or fetched in this session, unless marked "not fetched".

| Example | What it does well | What to copy or avoid |
|---|---|---|
| Obsidian (help and community plugin directory) | Plugin listing is a web directory (community.obsidian.md). Submission links the GitHub account and reads `manifest.json` from the default branch. Requires root `README.md`, `LICENSE`, `manifest.json`, and a release whose tag matches the manifest version, with `main.js`, `manifest.json`, `styles.css` attached. Review is automatic; install is blocked until errors are fixed. The listing shows an excerpt of the README (verified, docs.obsidian.md). | Copy: tag-matches-version rule, automatic review, README excerpt on the listing. Avoid: the plugin list is not searchable from the site without the web directory. |
| VS Code Marketplace | Central store with search, ratings, and version history. Not static; Microsoft-hosted. Not fetched in this session. | Not a fit: requires a server and an account system. Reference only. |
| Jellyfin docs | Documentation site with a Plugins page and a Plugin Guide for writing plugins (verified, jellyfin.org/docs). Generator not stated; Docusaurus is inferred from the page markup, not confirmed. Translation project is linked (translate.jellyfin.org); the languages list was not found on the page. | Copy: separate "Plugins" and "Plugin Guide" pages for users and authors. Avoid: no store on the docs site. |
| Home Assistant with HACS | HACS publishes integrations from GitHub. Rules (verified, hacs.xyz): one integration per repo; files in `custom_components/NAME/` or `content_in_root` in `hacs.json`; `manifest.json` required fields; brand assets with `icon.png`; GitHub releases preferred, not required (HACS then uses the default branch). The default store list is maintained through PR to `hacs/default` according to general knowledge; not confirmed on the fetched page. | Copy: strict manifest and brand asset rules, which make store listings consistent. Avoid: the store is a separate app inside Home Assistant, so the site is not the store. |
| foobar2000 components page | Plain catalogue: platform filter (Windows 32/64, ARM, macOS), tag cloud, table with Name, Last Update, Description; each entry links to a detail page. No search box; no author field; no download links on the list; no changelog (verified, foobar2000.org/components). | Copy: tag cloud and platform filter; "Last Update" column. Avoid: no search, no author, and no version history on the list. |
| Audacity manual | Not fetched in this session. | Gap. |
| Calibre manual | Not fetched in this session. | Gap. |
| Strawberry Music Player | Separate website, wiki, and forum, not a `docs/` folder (verified, github.com/strawberrymusicplayer/strawberry). Releases distributed through a builds server, openSUSE Build Service, Ubuntu PPAs, source, and Repology. macOS and Windows releases are "currently available to sponsors only" (verified). GPL-3.0. | Copy: a clear list of install channels on the install page. Avoid: sponsor-only builds would conflict with the free-download model; do not copy. |

Summary of patterns:
- Store on a static site with no search: foobar2000 (works for small catalogs).
- Store that is a separate directory with a review rule: Obsidian; apply the tag and manifest rules to the NullWave registry.
- Docs in Markdown with built-in search and locales: Starlight (best match for EN and RU).

---

### Phased plan

Phase 0 - Decisions (no code)
- Choose URL: project site at `ZenQuantDev.github.io/NullWave/` or a custom domain. Verify the custom-domain and HTTPS steps before buying a domain.
- Confirm the repo is public and Pages is enabled with the Actions source.
- Confirm `ZenQuantDev.github.io` user site is free.
- Choose the site generator (recommend Starlight) and confirm Node version.
- Decide on giscus or Discussions link only.

Phase 1 - Static help and downloads
- Starlight site under `site/`, with `docs/` pages copied at build time.
- `/install/`, `/help/`, `/guide/`, `/privacy/`, `/licenses/`, `/contribute/`.
- `pages.yml` with `actions/deploy-pages`. Pagefind search.
- Download links to the GitHub Releases page (no API call at build time yet).

Phase 2 - Release notes and feeds
- release-drafter with conventional-commit labels; autolabeler config.
- `releases.json` built from the GitHub Releases API at build time with `GITHUB_TOKEN`.
- `/changelog/`, `/feed.xml`, `/api/updates.json`.
- Add a `release: published` trigger for `pages.yml`.

Phase 3 - Plugin store catalog (depends on the registry repo)
- Create `NullWave-plugins` registry repo with `plugins.json` and a schema; validation in CI.
- Build `/store/` and `/store/<id>/`; Pagefind or Fuse.js for search.
- Add report template and link from `/report/`.
- App side (out of scope for this site work): the Store tab reads the registry; the network host goes in `PRIVACY.md`.

Phase 4 - Showcase and community
- `/showcase/` with WebP screenshots, budget 2 MB each.
- Giscus or Discussions link on pages.
- Review trust and moderation text against `PRIVACY.md`.

Phase 5 - Localisation
- RU pages for install and help; Starlight fallback shows English for missing pages.

---

### Cost and limits table

| Item | Cost | Limit | Notes |
|---|---|---|---|
| GitHub Pages hosting | Free (public repo) | 1 GB site, 100 GB per month soft bandwidth, 10 builds per hour soft (not for custom Actions) | Verified limits. |
| GitHub Actions minutes | Free for public repos (general knowledge; not re-verified) | Confirm current quota | Pages build runs on each release and push to docs paths. |
| GitHub Releases | Free | Release asset size limit not checked in this session | Existing. |
| GitHub REST API from app | Free | 60 per hour unauthenticated per IP | Current non-Velopack check. Move to static `updates.json`. |
| GitHub REST API from build | Free | 5,000 per hour with `GITHUB_TOKEN` (per repo token, general knowledge; the 5,000 figure is for authenticated requests per the REST page) | Build-time only. |
| Custom domain | Domain cost only | Not verified | Requires DNS CNAME and HTTPS check. |
| giscus | Free, MIT | GitHub Discussions limits apply | Optional. |
| Pagefind | Free (licence to verify) | Index size as above | Client-side. |
| Starlight, Astro, Node | Free | None | Node version to verify. |
| MkDocs Material | Free, MIT | End of life 5 May 2027 (verified) | Not recommended for a long-lived site. |
| jsDelivr (registry) | Free (general knowledge; not verified) | Not verified | Roadmap says Nuclear uses it. Verify cache and limits before depending on it. |

---

### Open questions

1. Is the project site or a custom domain preferred? Who owns DNS?
2. Is `ZenQuantDev.github.io` free and unused?
3. Does the repo have Pages enabled already? (Not checked: this session only read files.)
4. Store registry: separate repo `NullWave-plugins` (as in the roadmap) or a folder inside this repo? Who reviews plugin PRs?
5. Should the app's non-Velopack update check move to the static `updates.json`? That needs an app change and a release.
6. Is a verified badge for plugins wanted? What is the review bar?
7. Is RU content required at launch or after the EN site?
8. Which feed format (RSS 2.0 or Atom) is wanted?
9. Are Audacity and Calibre manuals needed as examples? Not fetched in this session.
10. Pagefind and Lunr.js licences need checking on their repos before adoption.
11. Astro and Starlight Node version requirement and Actions Node version (repo already uses Node 24 actions per commit `6422b05`).
12. Is giscus acceptable given `PRIVACY.md`?

---

### Sources

Verified in this session (fetched):
- GitHub Pages limits: https://docs.github.com/en/pages/getting-started-with-github-pages/github-pages-limits
- GitHub REST rate limits: https://docs.github.com/en/rest/using-the-rest-api/rate-limits-for-the-rest-api
- Pagefind: https://pagefind.app/
- MkDocs Material (repo): https://github.com/squidfunk/mkdocs-material
- Astro Starlight (repo): https://github.com/withastro/starlight
- Starlight i18n guide: https://starlight.astro.build/guides/i18n/
- Obsidian plugin submission: https://docs.obsidian.md/Plugins/Releasing/Submit+your+plugin
- HACS integration publishing: https://hacs.xyz/docs/publish/integration/
- giscus: https://github.com/giscus/giscus
- release-drafter: https://github.com/release-drafter/release-drafter
- Velopack docs overview: https://docs.velopack.io/
- Jellyfin docs: https://jellyfin.org/docs/
- foobar2000 components: https://www.foobar2000.org/components
- Strawberry (repo): https://github.com/strawberrymusicplayer/strawberry

Failed to fetch:
- https://github.com/nicolo-ribaudo/tc39-proposal-structs was a probe URL included by mistake; ignore.
- https://docs.velopack.io/ did not include release-asset details; the Velopack distribution page (`/distributing/overview`, linked from the overview) was not fetched.

Local repo files (read in this session):
- `docs/` listing, `docs/PLUGIN-ROADMAP.md` (lines 9, 21, 27, 69, 75, 76, 78, 86, 87, 124)
- `Services/System/UpdateService.cs` (lines 39, 56, 112-135)
- `.github/ISSUE_TEMPLATE/config.yml`
- `.github/workflows/ci.yml`, `.github/workflows/release.yml` (triggers only)
- `Directory.Packages.props` (Velopack 1.2.161)
- `CONTRIBUTING.md` (exists; not opened)

Not fetched (gaps): Audacity manual, Calibre manual, Velopack GitHub source internals, Pagefind and Lunr.js licence text, Fuse.js licence, GitHub Pages custom-domain and visibility rules, GitHub Actions minute quota.

---

## 08 - Networking, proxy, and download speed research

Status: research and plan only. No application source, build files, or git state were changed.
Scope: how NullWave makes network calls today, what proxy support should look like, and what
can make downloads faster and safer. Citations are marked "verified" when the text was read
during this session. Items marked "from memory" or "unverified" need a check before they are
relied on.

### Decision

Approved in [research decisions and implementation order](PROJECT.md#research-decisions-and-implementation-order), item D7 (Phase 2), with priority fixes P1 and P2:

- **D7:** one proxy configuration for all app HTTP, playlist enumeration and yt-dlp (Proxy design). Proxy credentials go in the OS keystore, never in preferences (Proxy credentials). Diagnostics redaction is hardened (Diagnostics).
- **P1:** move the proxy password out of the preferences JSON into the keystore, and add a redaction test.
- **P2:** route playlist enumeration through the same network args as other yt-dlp calls. Claim verified in code: the enumeration call at `Services/Download/DownloadService.cs:842-850` builds its args and runs yt-dlp without `YtDlpArgs.AppendNetworkArgs` (`Helpers/YtDlpArgs.cs:9`). The other download path adds it at `DownloadService.cs:340`, and the metadata fetcher at `Services/Metadata/YtDlpMetadataFetcher.cs:54`.
- **Diagnostics claim verified by reading:** `Helpers/Diagnostics/DiagnosticsRedactor.cs:172-194` (`IsSecretName`) matches property names only. `YtDlpProxy` matches none of its words, so its value goes through `RedactPaths` alone (`:94` `RedactPreferencesJson`, `:151-161`), which has no rule for `user:pass@`. A redaction test must confirm this before the fix. No test was run in this pass.
- Open items: the aria2c and yt-dlp speed comparison (DECISIONS.md open question 4) and the open questions below.

#### Built in Phase 2 (2026-12-07)

- **Settings:** `Preferences.ProxyMode` (`Off` | `System` | `Custom`, default `System` = previous behaviour), `ProxyUrl` (`scheme://[user@]host:port`, no password), `ProxyBypass` (default `localhost;127.0.0.1;::1`; `,` `;` or space separated; `example.com`, `.example.com`, `*.example.com` match sub-domains). Password in the keystore as `Proxy:ProxyUrl`. On load, a non-empty `YtDlpProxy` becomes `ProxyUrl` with mode Custom (a bare `host:port` gets `http://`), and the `Proxy:YtDlpProxy` keystore password moves to `Proxy:ProxyUrl`. `YtDlpGeoProxy` stays a separate yt-dlp-only field.
- **Schemes (verified):** .NET 10 `SocketsHttpHandler` accepts `http`, `https`, `socks4`, `socks4a`, `socks5`, `socks5h` (its `NotSupportedException` text lists exactly these; checked with a local listener). yt-dlp's requests handler accepts the same six (`_SUPPORTED_PROXY_SCHEMES` in `yt_dlp/networking/_requests.py`; the urllib fallback has no `https`). Anything else is rejected in Settings with a message and never used.
- **App HTTP:** `Services/Network/AppProxy.cs` is an `IWebProxy` installed as `HttpClient.DefaultProxy` in `Program.Main` before any request. Every handler without its own proxy (all `new HttpClient()` in the app, `PluginHttpHandler`'s shared `SocketsHttpHandler`, in-process plugin clients) asks it per request, so settings changes apply without recreating handlers. Off = direct; System = the OS proxy .NET found at start-up; Custom = `WebProxy` address plus `NetworkCredential` from the URL user and keystore password, with the bypass list. Loopback destinations are always direct, so the Ollama / OpenAI-compatible plugins on localhost and the Developer-tab Ollama probe stay direct; remote OpenAI-compatible servers use the proxy. The dev control channel is a named pipe, not HTTP.
- **yt-dlp:** Custom: `--proxy <url>`, or `HTTP(S)_PROXY` env when there is a password (Phase 0). Off: `--proxy ""`, which `YoutubeDL.proxies` turns into `__noproxy__` (verified in `YoutubeDL.py`), so env proxies are ignored too. System: yt-dlp falls back to `urllib.request.getproxies()` (env vars, then the Windows registry `ProxyServer`), which does not evaluate PAC or auto-detect, so on Windows NullWave passes the proxy .NET resolves for `https://www.youtube.com/` when there is one. `yt-dlp -U` now gets the same args.
- **Test connection:** one GET to `https://api.github.com/repos/ZenQuantDev/NullWave/releases?per_page=1` (already contacted by the update check) through the configured proxy; shows OK + latency + source (`none`, `system (host:port)`, `system (direct)`, `custom`) or the error.
- **Redaction:** `ProxyUrl`, `ProxyBypass` and the password stay secret in diagnostics and the dev channel (`list_settings` shows `<hidden>`, `set_setting` refuses them); `ProxyMode` is shown. Live run: `fakepass` was in no file under the test home after migration and two tests.
- **Remaining gaps:** LibVLC playback (radio streams, URL playback) does not use the proxy; the bypass list does not reach yt-dlp (no flag); System mode loses .NET's PAC multi-proxy fail-over (only the first proxy is used) and does not pass system proxy credentials to yt-dlp; SOCKS DNS behaviour not captured (.NET `socks5` already sends the host name to the proxy); no TLS-issuer or yt-dlp `--simulate` check in the Test button.

### Summary

- Proxy support is a single text box (`YtDlpProxy`, plus `YtDlpGeoProxy`) that is passed only to
  yt-dlp. Every direct .NET `HttpClient` (metadata, thumbnails, plugins, update checks, radio)
  ignores it and uses the OS default proxy instead.
- The proxy is not applied to yt-dlp playlist enumeration (`Services/Download/DownloadService.cs:842-850`, verified in code).
  This is a real gap, not just a documentation issue.
- The proxy URL is stored in plain text in the preferences JSON. A URL with embedded
  `user:password@` would be stored unencrypted, and the diagnostics redactor does not match
  the name `YtDlpProxy`.
- Download throughput is mostly decided by yt-dlp, not by NullWave's `HttpClient`. The
  `SocketsHttpHandler` tuning helps only the non-yt-dlp calls, which are small.
- The aria2c option is hard-wired by yt-dlp to 16 connections and 16 splits (verified). NullWave
  adds its own `-x 16 -k 1M -s 16` on top, which duplicates those values.
- No `.part` handling, no HTTP `Range` requests, and no `Retry-After` handling exist in the
  download code. Resume depends on yt-dlp's own behaviour.

### Current network paths

Timeouts and retry policies are as written in the code. "Proxy honoured" means NullWave's own
proxy setting reaches the request. Requests that use the OS default proxy are marked "OS default
only".

| Path | File | Timeout | Retry | Proxy honoured |
|---|---|---|---|---|
| yt-dlp track download | `Services/Download/DownloadService.cs` (`AppendSpeedAndAuthArgsAsync`, about line 338; download run about line 561) | 20 min per run | One retry without cookies on cookie failure (about line 668); 429 detection by stderr text, backoff multiplier up to 8x between playlist tracks | Yes: `--proxy`, `--geo-verification-proxy` via `Helpers/YtDlpArgs.cs`. With aria2c, yt-dlp passes `--all-proxy` (verified in `yt_dlp/downloader/external.py`) |
| yt-dlp playlist enumeration (`--flat-playlist --dump-json`) | `Services/Download/DownloadService.cs` (about line 842) | 5 min | None | **No.** `metaArgs` never calls `YtDlpArgs.AppendNetworkArgs` |
| yt-dlp metadata (`--print` for title, artist, thumbnail, duration) | `Services/Metadata/YtDlpMetadataFetcher.cs` (about line 54) | 15 s | None | Yes |
| YouTube Data API | `Services/Metadata/YouTubeMetadataFetcher.cs` | 8 s, per-host circuit breaker | Circuit breaker, threshold 3, open 15 min (`Helpers/Resilience/CircuitBreaker.cs` defaults) | OS default only |
| Thumbnails | `Services/Metadata/ThumbnailDownloader.cs` | 8 s | Session negative cache for 404 | OS default only |
| Spotify page scrape | `Services/Metadata/MetadataService.cs` (about line 147) | 10 s | None | OS default only |
| Spotify bridge | `Services/Integration/SpotifyBridgeService.cs` | 15 s | None found | OS default only |
| Radio directory | `Services/Radio/RadioBrowserProvider.cs` | 15 s | Tries several hosts in turn | OS default only |
| Plugin `host.Http` | `Services/Plugins/PluginHttpHandler.cs` | 15 s | Circuit breaker per plugin and host | No explicit proxy; `SocketsHttpHandler` default (OS default unless changed) |
| Local AI (Ollama, OpenAI-compatible) | `plugins/NullWave.Plugins.Ollama/OllamaPlugin.cs`, `plugins/Shared/OpenAICompatPlugin.cs` | 5 s quick, infinite for generation | None | Own `HttpClient`; should bypass proxy (see Security) |
| yt-dlp self-update (GitHub API) | `Services/System/DependencyUpdateService.cs` | 8 s | None found | OS default only |
| App update check | `Services/System/UpdateService.cs` | 8 s | None found | OS default only |
| Track detail art lookup | `ViewModels/Library/TrackDetailViewModel.cs` (about line 470) | 8 s | None | OS default only |
| Dev tools probe | `ViewModels/Settings/SettingsViewModel.DevTools.cs` (about line 152) | 2 s | None | OS default only |

Other download-related facts from the code:

- Concurrency: `SemaphoreSlim(2, 5)` in `DownloadService.cs` (about line 137). The setting
  `MaxConcurrentDownloads` defaults to 2 (`Models/Settings/Preferences.cs`) and is clamped to 1..5
  in `UpdateConcurrencyLimit`.
- Playlist throttle: a random delay of 3 to 8 s between tracks without cookies, or 0.6 to 1.8 s
  with cookies, multiplied by the backoff value (1x to 8x) (`GetThrottleDelayMs`, about line 363).
- Rate-limit signal: only the stderr strings `HTTP Error 429` and `Too Many Requests`.
- Proxy settings: `Preferences.YtDlpProxy` and `YtDlpGeoProxy` (`Models/Settings/Preferences.cs`,
  lines 12-13). The UI is in `Views/Settings/DownloadsTab.axaml` (section "NETWORK & PROXY",
  about lines 136-156). It is two text boxes with no validation and no test button.
- The `Settings_PageDesc_Advanced` string says "network, proxy", but the proxy controls live on
  the Downloads tab. This is a labelling inconsistency.
- `ROADMAP.md` (line 349) says "HTTP/SOCKS5 proxy routing for yt-dlp and metadata calls". Only
  yt-dlp calls are covered in code. The placeholder text mentions `socks5://`, which yt-dlp
  accepts (from memory of its README; the fetched README did not show this section).
- `Helpers/NetworkHosts.cs` lists 21 hosts with purpose and whether a key is needed. It is a
  disclosure list, and it does not include the yt-dlp source sites in the way the download
  code uses them (Bandcamp, Audiomack, Archive.org, Mixcloud are listed; SoundCloud and YouTube
  are reached through yt-dlp and are not listed as hosts). This list should be kept in step with
  the proxy work.
- `PRIVACY.md` says NullWave itself does not transmit user data, and that third-party services
  see the user's IP address. The proxy text must not promise more than this (for example, "your
  IP is hidden") unless the proxy actually does that.

### Proxy facts for .NET 10 and yt-dlp

Verified in this session:

- `HttpClientHandler.Proxy` defaults to `null`. When it is `null`, the handler uses the proxy
  settings inherited from the machine's Internet options. If none are set, the request goes out
  directly. A proxy set on the property overrides the Internet options. Local destinations (flat
  names, loopback, same domain suffix) are bypassed. Source:
  [HttpClientHandler.Proxy](https://learn.microsoft.com/en-us/dotnet/api/system.net.http.httpclienthandler.proxy)
- `SocketsHttpHandler` exposes `Proxy`, `UseProxy`, `Credentials`, and `DefaultProxyCredentials`
  (the last is for the default system proxy). Source:
  [SocketsHttpHandler](https://learn.microsoft.com/en-us/dotnet/api/system.net.http.socketshttphandler)
- `HttpClient.DefaultProxy` on Linux reads environment variables. The documented names are
  `HTTP_PROXY` and `HTTPS_PROXY`. If none are set, it uses a "no proxy" instance. Source (search
  snippet, not read in full):
  [HttpClient.DefaultProxy](https://learn.microsoft.com/en-us/dotnet/api/system.net.http.httpclient.defaultproxy)
- Runtime source for the Unix behaviour is in
  [HttpEnvironmentProxy.Unix.cs](https://source.dot.net/System.Net.Http/System/Net/Http/SocketsHttpHandler/HttpEnvironmentProxy.Unix.cs.html)
  (listed, not read). Whether `ALL_PROXY`, lowercase variants, and `NO_PROXY` are honoured by
  .NET is an open question.
- yt-dlp's aria2c downloader passes `--all-proxy <proxy>` (verified in
  [external.py](https://raw.githubusercontent.com/yt-dlp/yt-dlp/master/yt_dlp/downloader/external.py)).
  yt-dlp also fixes the aria2c options to `-x16 -j16 -s16 --min-split-size 1M` (verified). NullWave's
  extra `aria2c:-x 16 -k 1M -s 16` is appended after these.

From memory, not verified this session (check before relying on them):

- yt-dlp's `--proxy` accepts `http`, `https`, `socks4`, and `socks5` URLs, and includes
  credentials in the URL. The README section was not readable in this session.
- .NET has no built-in SOCKS support in `SocketsHttpHandler` or `HttpClientHandler`. A SOCKS
  path needs a custom `ConnectCallback` or a third-party package. No package was checked for
  licence or maintenance.
- Windows system proxy: the Internet options include auto-detect and PAC settings. .NET's
  default path reads these through the same settings as "inherited from Internet options" above.
  Whether WPAD and PAC scripts are evaluated for `HttpClient` needs a test on a machine with a
  PAC file.
- Kerberos and NTLM proxy authentication: `Negotiate` on `ICredentials` is the usual route in
  .NET. Not tested.

### Proxy design

Recommended behaviour, in order of value:

1. One proxy resolver, used by every outbound path. A single function returns the effective
   proxy and its source. The sources are "custom setting", "environment", "system", or "none".
   yt-dlp calls get `--proxy` from the same function. `HttpClient` users get a
   `SocketsHttpHandler` with `Proxy` set from it.
2. Modes: Off (direct, ignores system proxy), System (OS default, which is what .NET does today),
   and Custom (scheme, host, port, optional user and password, bypass list).
3. Bypass list applied to both yt-dlp (`--proxy` is used only for hosts not in the list, so this
   needs a small wrapper, or the list is documented as a limit) and to .NET (`BypassList` on the
   `IWebProxy`). Localhost and LAN addresses should always bypass.
4. Fix playlist enumeration to call `AppendNetworkArgs` like the other yt-dlp calls. This is a
   one-line bug fix and should go first.
5. Keep the existing `YtDlpGeoProxy` field. It is a yt-dlp-only setting and should stay separate.

Open design question: yt-dlp has no bypass flag, so a bypass list for yt-dlp needs either a
per-host decision in NullWave (set `--proxy` only for the source host) or a note in the UI that
the bypass list applies only to NullWave's own calls.

### Settings UI proposal

One section, "Proxy", on the Downloads tab, with the existing text boxes replaced:

- Mode: Off / System / Custom (radio buttons).
- Custom fields, shown only in Custom mode: scheme (http, https, socks5, socks5h), host, port,
  username, password (masked), bypass list (comma-separated; localhost and LAN always bypassed).
- A "Test connection" button. It shows:
  - the effective proxy and its source ("custom", "environment variable", "system", "none"),
    with the password never shown;
  - TCP connect time and TLS handshake time to the proxy;
  - HTTP status and total latency from a fixed connectivity URL (the choice of URL is open);
  - a yt-dlp check: one `--simulate` run on a known public URL through the same proxy.
- Save-time validation: scheme must be one of the four listed; port 1 to 65535; host must not
  contain a path. Errors are shown inline.

### Proxy credentials

- Store the proxy password in the keystore (`Services/Security/KeyStoreService.cs`, the same
  mechanism as API keys in `Services/Security/ConfigService.cs`), under a name such as
  `Proxy:Password`.
- Keep the username and host in preferences if you want them visible. Keeping the username in the
  keystore too is the safer default.
- Never put credentials in the URL that is written to logs or to yt-dlp's command line in logs.
  Build the yt-dlp argument in memory, and log a copy with the credentials removed.
- The `--proxy` argument is visible to other processes in the process list. For yt-dlp, the
  alternative is an environment variable (`HTTP_PROXY` / `HTTPS_PROXY`), which is also readable
  by the same user. Either way, credentials passed to a child process are exposed locally. This
  should be documented in the UI, and a test should show that the URL does not reach the log.

### Speed

What can change speed, and what is verified:

- Most track bytes are fetched by yt-dlp. Changing `HttpClient` settings does not change those
  bytes. The `SocketsHttpHandler` settings that help are for the small API and metadata calls.
- `SocketsHttpHandler` settings verified to exist: `PooledConnectionLifetime` (already set to
  5 min in `PluginHttpHandler`), `PooledConnectionIdleTimeout`, `MaxConnectionsPerServer`,
  `EnableMultipleHttp2Connections`, `EnableMultipleHttp3Connections`. HTTP/2 and HTTP/3 are
  negotiated through ALPN by default on HTTPS. The default for HTTP/3 was not confirmed.
- Shared handler: the non-yt-dlp `HttpClient` instances are static and each makes its own
  handler. Moving them to one shared `SocketsHttpHandler` (as plugins already do) would
  share the connection pool and make proxy settings apply everywhere from one place.
- aria2c (opt-in, `UseAria2c`): splits each file into 16 connections. Verified from the aria2
  manual: `--max-connection-per-server` defaults to 1, `--split` to 5, `--min-split-size` to 20M,
  and `--max-tries` to 5 with `--retry-wait` 0. The manual page fetched did not state a maximum
  for `-x`.
- Cost of splitting: each connection repeats TLS setup and the server-side rate check. For small
  audio files (a few MB), a split download is often slower than one connection. Splitting helps
  mainly on long files and on connections where one TCP stream is capped. No measured numbers
  were found in this session.
- Concurrency: the default of 2 concurrent tracks is conservative. No verified numbers exist for
  safe limits on YouTube or SoundCloud. The 429 detection in NullWave is the only evidence
  available, and it is reactive.
- Rate-limit risk: 16 connections to the same media host is likely to trigger 429 or 403 from
  the CDN. This is an inference from typical CDN behaviour, not measured. Test before enabling
  aria2c by default.

Speed plan (ordered):

1. Fix playlist enumeration to use the proxy (small change).
2. Route `HttpClient` users through one handler with the resolved proxy (medium change, no
   throughput change expected, correctness gain).
3. Measure one aria2c run against one yt-dlp run on the same 10 public tracks, recording wall
   time, 429 count, and failures. Use the result to decide whether aria2c stays opt-in and whether
   the duplicate `-x 16 -k 1M -s 16` should be removed.
4. Leave `MaxConcurrentDownloads` at 2 unless step 3 shows a clear gain with no 429s.

### Resume and retry

- NullWave does not manage `.part` files or HTTP `Range` requests itself (no matches in
  `DownloadService.cs`). Resume after a crash depends on yt-dlp's own partial-file handling.
  This should be tested: kill a download mid-way and check whether it resumes or restarts.
- `If-Range` is an HTTP/1.1 and later mechanism (RFC 9110, section 13.1.5, listed in the table of
  contents; the text was not read in full). It lets a client resume only if the stored validator
  still matches. This matters only if NullWave ever does its own ranged downloads.
- `Retry-After` (RFC 9110, section 10.2.3) can be a number of seconds or an HTTP date. No handling
  was found in the code searched. Adding it helps the GitHub API and metadata calls.
- Exponential backoff with jitter: NullWave's throttle already uses randomised delays
  (`Random.Shared`) and doubles the multiplier on 429 (capped at 8x). There is no exponential
  retry for `HttpClient` calls. The circuit breaker (threshold 3, 15 min open) is the only
  retry-like behaviour for the plugin and YouTube API calls.
- yt-dlp's `--retries`, `--fragment-retries`, and `--socket-timeout` could not be verified from the
  README in this session. NullWave passes none of them, so yt-dlp's own defaults apply.

### Diagnostics

Current state: no proxy diagnostics exist. `DiagnosticsRedactor` removes local paths and values
whose names contain `apikey`, `secret`, `token`, `password`, `credential` and similar.
`ApiKeyRedactionEnricher` removes long key-like strings and `key=value` query credentials.
The name rules are at `Helpers/Diagnostics/DiagnosticsRedactor.cs:172-194`, and the preferences dump is `RedactPreferencesJson` at `:94` (verified by reading).

Gaps to close:

- `YtDlpProxy` is not in the secret-name list. If a user writes `http://user:pass@host:8080`, the
  preferences dump would show it. This needs a test. If it leaks, add `proxy` to the name rules
  and strip `user:pass@` from any URL-shaped value.
- The diagnostics dump should include the proxy mode and source (not the credentials), and the
  result of the last Test connection.

### Security and leaks

- A proxy operator sees the hostname of every request, even when HTTPS is used, because the
  CONNECT request carries the host name. Traffic content is protected by TLS, but metadata such
  as which artists and tracks are requested is visible to the operator.
- DNS leaks: with a SOCKS5 proxy, the client may resolve the host name locally before connecting
  to the proxy, which leaks DNS queries to the local resolver. The variant that sends the host
  name to the proxy is usually named `socks5h` in curl (from memory; the curl manual was
  truncated and did not show this section). yt-dlp's behaviour for `socks5://` versus a remote
  resolve variant must be tested with a DNS capture before the UI promises "no DNS leak".
- Bypass list leak: if the bypass list is empty, yt-dlp and .NET both send everything through the
  proxy, including local AI servers (Ollama, LM Studio) on localhost. The default bypass list
  should include `localhost`, `127.0.0.1`, `::1`, and the LAN ranges.
- TLS interception: a corporate or school proxy can present its own certificate. .NET uses the
  Windows certificate store, so an intercepting root certificate installed there will be trusted.
  yt-dlp uses Python's certificate store, which may differ. The UI should say that an intercepting
  proxy can read traffic, and the test should report the certificate issuer.
- Credentials: the keystore (`KeyStoreService`) is the right place for proxy passwords. Preferences
  JSON is plain text on disk, which is the current state for the proxy field.
- Plugins: the `host.Http` handler does not set a proxy. A plugin that opens its own `HttpClient`
  is outside this design (see `PLUGIN-IMPLEMENTATION-GUIDE.md`). The privacy text already says that
  third-party plugins make their own calls.

### Comparison with other apps

Verified in this session:

- Chrome: the help page fetched (`support.google.com/chrome/answer/96815`) did not cover proxy
  settings. No comparison is given here. Gap.
- qBittorrent: the search results (third-party VPN guides, and a
  [qBittorrent issue on SOCKS5 with NordVPN](https://github.com/qbittorrent/qBittorrent/issues/11735))
  describe a SOCKS5 proxy setting with a separate "use proxy for hostname lookups" checkbox, and
  an option to disable connections not supported by the proxy. The official wiki was not read,
  so these option names are indicative only.

Not researched in this session (gaps):

- Firefox, JDownloader, Motrix, and the yt-dlp option behaviour beyond what is listed above.

### Open questions

1. Does yt-dlp `--proxy` with `socks5://` resolve hostnames remotely? Test with DNS capture.
2. Does .NET honour `ALL_PROXY`, lowercase `http_proxy`, and `NO_PROXY` on Linux? Read
   `HttpEnvironmentProxy.Unix.cs`.
3. Does the default `SocketsHttpHandler` read WinINet PAC and auto-detect settings on Windows?
4. What are the verified safe concurrency and connection limits for YouTube and SoundCloud
   through yt-dlp? No reliable source found in this session.
5. Is the 20-minute yt-dlp run timeout enough for long mixes, and does a stall leave a `.part`
   file that resumes?
6. Should `aria2c` keep the `-x 16 -k 1M -s 16` options, given yt-dlp already sets `-x16 -s16`?
7. Which safe connectivity URL should the Test button use? It must not be a host NullWave does
   not already contact, or it adds a new disclosure.
8. Does the preferences redactor leak `user:pass@` in `YtDlpProxy`? Needs a unit test.
9. Which SOCKS packages exist for .NET, and what are their licences?

### Sources

Read in this session (verified):

- [yt-dlp downloader/external.py (raw)](https://raw.githubusercontent.com/yt-dlp/yt-dlp/master/yt_dlp/downloader/external.py)
  - Aria2cFD passes `--all-proxy`; fixed `-x16 -j16 -s16 --min-split-size 1M`.
- [HttpClientHandler.Proxy (Microsoft Learn)](https://learn.microsoft.com/en-us/dotnet/api/system.net.http.httpclienthandler.proxy)
  - Default `null`; falls back to Internet options; local bypass rules.
- [SocketsHttpHandler (Microsoft Learn)](https://learn.microsoft.com/en-us/dotnet/api/system.net.http.socketshttphandler)
  - Property list: proxy, credentials, HTTP/2 and HTTP/3 multiple-connection flags, pooling.
- [aria2c manual](https://aria2.github.io/manual/en/html/aria2c.html)
  - Defaults for `-x`, `-s`, `-k`, `-m`, `--retry-wait`, `--timeout`, `--all-proxy`.

Seen in search results only (not read in full):

- [HttpClient.DefaultProxy (Microsoft Learn)](https://learn.microsoft.com/en-us/dotnet/api/system.net.http.httpclient.defaultproxy)
- [HttpEnvironmentProxy.Unix.cs (source.dot.net)](https://source.dot.net/System.Net.Http/System/Net/Http/SocketsHttpHandler/HttpEnvironmentProxy.Unix.cs.html)
- [qBittorrent issue 11735](https://github.com/qbittorrent/qBittorrent/issues/11735)

Partly read, key sections missing:

- [yt-dlp README](https://github.com/yt-dlp/yt-dlp/blob/master/README.md): the Network Options and
  concurrency sections were not returned, so `--proxy`, `--socket-timeout`, `--retries`,
  `-N`, and `--limit-rate` are not verified here.
- [RFC 9110](https://www.rfc-editor.org/rfc/rfc9110): only the table of contents was read for
  sections 10.2.3, 13.1.5, 14.3, and 15.3.7.
- [curl manual](https://curl.se/docs/manpage.html): the `--proxy` scheme text was not returned.

Not usable:

- [Chrome proxy help](https://support.google.com/chrome/answer/96815): does not cover proxy settings.

Code read in this repository (paths relative to the NullWave root):

- `Helpers/YtDlpArgs.cs`, `Helpers/NetworkHosts.cs`, `Helpers/Resilience/CircuitBreaker.cs`,
  `Helpers/Diagnostics/DiagnosticsRedactor.cs`, `Helpers/Logging/ApiKeyRedactionEnricher.cs`
- `Services/Download/DownloadService.cs`, `Services/Metadata/YtDlpMetadataFetcher.cs`,
  `Services/Metadata/ThumbnailDownloader.cs`, `Services/Metadata/YouTubeMetadataFetcher.cs`,
  `Services/Plugins/PluginHttpHandler.cs`, `Services/Security/ConfigService.cs`
- `Models/Settings/Preferences.cs`, `Views/Settings/DownloadsTab.axaml`
- `PRIVACY.md`, `ROADMAP.md`

---

## NullWave licence review (2026-12-07)

Question from the maintainer (OPEN-QUESTIONS 4): NullWave started as MIT; make sure it really is MIT, list the problems, suggest fixes.
Not legal advice. Facts below are from the repo (`LICENSE`, `README.md`, `THIRD-PARTY-NOTICES.md`, `Directory.Packages.props`, `git shortlog`).

### Bottom line

**NullWave is not MIT today.** `LICENSE` is titled "MIT License with Attribution", but it is a custom licence: it drops
some MIT permissions and adds conditions MIT does not have. The dependencies are fine with plain MIT. Since the
maintainer is the only contributor (308 commits, one author), switching to plain MIT needs nobody else's consent.

### Problems in `LICENSE`

| # | Problem | Why it matters |
|---|---------|----------------|
| L1 | Clause 2 "No malicious use" (no scamming, scraping, illegal activity, circumventing copyright protection) restricts *how* the software may be used. | Open-source definitions forbid field-of-use restrictions (OSI Open Source Definition #6, FSF freedom 0). With it NullWave is "source-available", not open source and not MIT. GitHub shows it as "Other". Package indexes, distro repos (Fedora, Flathub), and free translation/hosting programs for open-source projects usually check for an OSI licence. |
| L2 | Clause 2 forbids "circumventing copyright protection systems", while NullWave's core feature runs yt-dlp against YouTube. | The licence can be read as forbidding the app's own main use case, which confuses users and weakens the licence. Legality of downloading belongs in `DISCLAIMER.md` and the Downloader Terms, which already cover it. |
| L3 | Vague terms: "scraping or harvesting data without consent", "any illegal activity" (illegal where?). | Unclear conditions are hard to enforce and scare away careful users and contributors. |
| L4 | The grant omits MIT's "merge, publish, sublicense, and/or sell". | Unclear whether commercial use or redistribution in bundles is allowed. |
| L5 | Clause 1 requires modified versions to *visibly* credit "Based on NullWave by ZenQuant". | MIT only requires keeping the copyright and permission notice in copies. A visible-credit rule is an extra condition (badgeware). |
| L6 | `README.md` badge and License section say "MIT with attribution"; `CONTRIBUTING.md` points to the "No malicious features" clause. | Calling a custom licence MIT is misleading; whichever option is chosen, wording must match. |
| L7 | Copyright holder "ZenQuant" is a pseudonym. | Allowed, but if the licence ever has to be enforced, a pseudonym can be harder to tie to a person. Optional: "Copyright (c) 2026 ZenQuant (<legal name>)". Maintainer's choice. |

### Dependencies (checked against plain MIT)

- **OK with MIT:** Avalonia, CommunityToolkit.Mvvm, Material.Icons (MIT; icon data Apache-2.0), QRCoder, Serilog (Apache-2.0), sqlite-net / SQLitePCLRaw, SkiaSharp, HarfBuzzSharp, Velopack, BouncyCastle.Cryptography (MIT), ppy.SDL3-CS (MIT), SDL3 (zlib), Inter font (OFL-1.1). All permissive: keep their notices (already done in `THIRD-PARTY-NOTICES.md` and `LICENSES/`).
- **LGPL-2.1 (libvlc, LibVLCSharp, TagLibSharp):** fine with an MIT app because they are dynamically linked and replaceable; the notices already explain this and link exact source. Keep it that way: never merge their code into NullWave's own source or statically link them.
- **User-installed tools:** yt-dlp (Unlicense), FFmpeg (LGPL or GPL depending on build), aria2c (GPL-2.0). Not bundled, run as separate programs: no effect on NullWave's licence. If any is ever bundled, add its licence text and, for GPL builds, a source offer.
- **Paintings:** public domain (van Gogh, Hokusai, Monet, Turner); Earthrise is a NASA photo (public domain in the US). Recorded in the notices.
- **Store and community plugins:** carry their own licences; `DISCLAIMER.md` already says so.
- **Reuse from Nuclear (AGPL-3.0):** not allowed under MIT. Copying its code would force NullWave to become AGPL. Ideas and behaviour may be reimplemented; code may not be copied.

### Open items found while checking

1. `LICENSES/components/SDL-3.5.0.txt` and `ppy.SDL3-CS-2026.1002.1.txt` were written by hand (the package ships no licence file). Replace with the upstream texts before release.
2. The Inter font revision and the package-level MIT vs embedded OFL relationship are still marked "unverified" in the notices.

### Options

**A. Plain MIT (recommended).** Standard MIT text, unchanged. Then:
- Move the "no malicious use" wishes to `DISCLAIMER.md` / `CONTRIBUTING.md` as a non-binding *acceptable-use statement* (a request, not a licence condition).
- Protect the *name and logo* instead of restricting use: add a short trademark note ("NullWave" name and logo may not be used for modified versions without permission; forks must rename). This is how Firefox and others keep forks from passing as the original, and it gives the attribution effect clause 1 was aiming for, without breaking MIT.
- Fix README badge/text and `CONTRIBUTING.md` wording.
- Past releases stay under the old terms; new commits are MIT.

**B. Keep the restrictions.** Then stop calling it MIT: name it plainly as a source-available licence ("NullWave License"), fix the README badge, accept that it is not open source (no OSI-only programs, harder for distros). Not recommended: the restrictions bind honest users, not bad actors.

**C. Copyleft (GPL-3.0 or AGPL-3.0).** Forks must stay open; could reuse Nuclear (AGPL) code under AGPL. A bigger change in direction; only if keeping forks open matters more than permissive reuse.

### Decision needed from the maintainer

A, B or C. If A: legal name in the copyright line or not, and whether to add the trademark note.

### Decision (2026-12-07)

Option A: plain MIT, copyright "ZenQuant" (a pseudonym is fine; no registration is needed, copyright exists automatically). The acceptable-use request and the name/logo note moved to `DISCLAIMER.md`; README, CONTRIBUTING and the About link updated.

---

## Media keys, YouTube mixes, SDL licence texts, wallpaper sources (2026-12-07)

Research for v0.6.6. Not legal advice. Facts checked against the repo, the local NuGet cache, live yt-dlp runs and the linked pages on 2026-12-07.

### 1. Media keys and OS media controls

#### What the code already has

- `ViewModels/Playback/PlayerViewModel.cs`: `PlayPauseCommand`, `NextTrackCommand`, `PreviousTrackCommand`, `StopCommand`, `CurrentTrack` (`Track.AlbumArtPath` is a local file path for the cover), `State` (`PlaybackState.Stopped/Playing/Paused`), `Position` (0..1 fraction, seek goes through `_playback.Seek(frac)`).
- `Services/Audio/PlaybackService.cs`: `Position`/`Duration` as `TimeSpan`, `Seek(float)`, events `StateChanged`, `PositionChanged`, `DurationDiscovered`.
- `Helpers/UI/Keymap.cs`: in-window shortcuts only (`Space`, `N`, `P`, ...). Nothing reaches the app when another window has focus. No WndProc hook, no D-Bus code exists yet.
- Build: single `net10.0` TFM; CI builds and tests on `windows-latest` **and `ubuntu-latest`**; Linux release packages are built on Ubuntu runners (`.github/workflows/ci.yml`, `release.yml`). Anything that only builds on Windows breaks CI.

#### Windows: System Media Transport Controls (SMTC)

Once a desktop app owns an SMTC instance for its HWND, Windows routes the hardware media keys to it even when the app is not focused, and the volume/media flyout shows title, artist and cover. So SMTC replaces any media-key hook; no `RegisterHotKey` needed.

Options checked:

| Option | TFM change? | Builds on Linux CI? | Verdict |
|---|---|---|---|
| Switch to `net10.0-windows10.0.19041.0` (projected `Windows.Media.*` types from `Microsoft.Windows.SDK.NET.Ref`) | Yes: multi-target `net10.0;net10.0-windows10.0.19041.0`, pick TFM per RID in `build-release.ps1`, tests project too | Yes with `EnableWindowsTargeting=true` | Works, but doubles build matrix, every SMTC file needs `#if WINDOWS`, and adds `Microsoft.Windows.SDK.NET.dll` (about 25 MB untrimmed) to the Windows output. Too costly for ~10 API calls. |
| `Microsoft.Windows.CsWinRT` 2.3.1 (MIT) in embedded mode (`CsWinRTEmbedded=true`, `CsWinRTIncludes=Windows.Media;Windows.Storage.Streams;Windows.Foundation`) | No, embedded mode supports `net5.0+`/`netstandard2.0` ([docs/embedded.md](https://github.com/microsoft/CsWinRT/blob/master/docs/embedded.md)) | **No**: projection is generated at build time by `cswinrt.exe` (Windows-only) from Windows SDK metadata. Would need the generated sources checked in. | Workable only with checked-in generated code (thousands of lines). Not worth it. |
| NuGet wrappers: `LibSMTC` 1.1.0, `Dubya.WindowsMediaController` 2.5.6, `Playhead` 1.0.4 ([NuGet search](https://www.nuget.org/packages?q=SystemMediaTransportControls)) | `LibSMTC` targets `net8.0-windows10.0.19041` / net472 ([nuget](https://www.nuget.org/packages/LibSMTC)); Dubya and Playhead are *consumers* of other apps' sessions (`GlobalSystemMediaTransportControlsSessionManager`), not publishers | n/a | None fits: all need a Windows TFM, low downloads, single maintainers. |
| **Raw COM via `[GeneratedComInterface]` + `RoGetActivationFactory`** | No | Yes (plain C#, no Windows build tooling) | **Recommended.** Zero dependencies, trimming/AOT-safe, ~250-350 lines in one file. |
| `RegisterHotKey(VK_MEDIA_PLAY_PAUSE, ...)` / `WM_APPCOMMAND` | No | Yes | Fallback only: no flyout, no cover, and `RegisterHotKey` steals the keys from other players. `WM_APPCOMMAND` only arrives while focused. |

Interop path (documented: [ISystemMediaTransportControlsInterop::GetForWindow](https://learn.microsoft.com/en-us/windows/win32/api/systemmediatransportcontrolsinterop/nf-systemmediatransportcontrolsinterop-isystemmediatransportcontrolsinterop-getforwindow), [desktop SMTC](https://learn.microsoft.com/en-us/previous-versions/windows/desktop/mediatransport/isystemmediatransportcontrols); reference C# ports: [AdamBraden/WindowsInteropWrappers](https://github.com/AdamBraden/WindowsInteropWrappers/blob/master/CoreWindowInterop/SystemMediaTransportControlsInterop.cs), [datasone/MPVMediaControl](https://github.com/datasone/MPVMediaControl/blob/master/MPVMediaControl/SystemMeidaTransportControlsInterop.cs)):

1. HWND: `TopLevel.GetTopLevel(mainWindow)!.TryGetPlatformHandle()!.Handle`.
2. `WindowsCreateString("Windows.Media.SystemMediaTransportControls")` -> `RoGetActivationFactory(hstr, IID_ISystemMediaTransportControlsInterop {DDB0472D-C911-4A1F-86D9-DC3D71A95F5A})` (combase.dll).
3. `interop.GetForWindow(hwnd, IID_ISystemMediaTransportControls {99FA3FF4-1742-42A6-902E-087D41F965EC})`.
4. On `ISystemMediaTransportControls` (IInspectable vtable): `put_IsEnabled`, `put_IsPlayEnabled`, `put_IsPauseEnabled`, `put_IsNextEnabled`, `put_IsPreviousEnabled`, `put_PlaybackStatus`, `get_DisplayUpdater`, `add_ButtonPressed`, `UpdateTimelineProperties`, plus `ISystemMediaTransportControls2.add_PlaybackPositionChangeRequested` for seek from the flyout.
5. `DisplayUpdater`: `put_Type(Music)`, `get_MusicProperties` -> `put_Title`/`put_Artist`/`put_AlbumTitle`, `put_Thumbnail(RandomAccessStreamReference.CreateFromStream(stream))` where `stream` comes from the synchronous Win32 `CreateRandomAccessStreamOnFile(AlbumArtPath, FileAccessMode.Read, IID_IRandomAccessStream, out ptr)` (shcore.dll), then `Update()`. This avoids `StorageFile` async plumbing.
6. Event handlers are small managed COM objects implementing the parameterised `TypedEventHandler<...>` IIDs (compute with the WinRT pinterface algorithm or copy from the SDK's `windows.media.h`; verify, do not guess).

Wiring: one `Services/System/MediaControlsService.cs` (`OperatingSystem.IsWindows()` -> SMTC, `IsLinux()` -> MPRIS), subscribed to `PlayerViewModel` `PropertyChanged` (`CurrentTrack`, `State`) and calling the existing commands on button presses (marshal to `Dispatcher.UIThread`). Keymap stays as is.

#### Linux: MPRIS2 over D-Bus

- `Avalonia.Desktop` 12.1.4 -> `Avalonia.FreeDesktop` 12.1.4 already depends on **`Tmds.DBus.Protocol` 0.94.1 (MIT)**; it is in the local cache (`%USERPROFILE%\.nuget\packages\tmds.dbus.protocol\0.94.1`) and already ships in every build. Latest on NuGet is 0.95.2. Adding `<PackageVersion Include="Tmds.DBus.Protocol" Version="0.94.1" />` + a `PackageReference` costs zero extra bytes. It is NativeAOT/trim compatible ([protocol docs](https://github.com/tmds/Tmds.DBus/blob/main/docs/protocol.md)). Do not use the older reflection-based `Tmds.DBus` package.
- Server side: implement `IPathMethodHandler` for path `/org/mpris/MediaPlayer2`, `connection.AddMethodHandler(...)`, reply via `context.CreateReplyWriter(sig)` / `context.Reply(...)`, then `RequestName("org.mpris.MediaPlayer2.nullwave")` on `Connection.Session`.
- Minimal surface ([MPRIS spec](https://specifications.freedesktop.org/mpris/latest/)):
  - `org.mpris.MediaPlayer2`: `Raise`, `Quit`; props `CanQuit`, `CanRaise`, `HasTrackList=false`, `Identity="NullWave"`, `DesktopEntry`, `SupportedUriSchemes=[]`, `SupportedMimeTypes=[]`.
  - `org.mpris.MediaPlayer2.Player`: `Play`, `Pause`, `PlayPause`, `Stop`, `Next`, `Previous`, `Seek(x offsetUs)`, `SetPosition(o trackId, x posUs)`, `OpenUri(s)` (no-op); props `PlaybackStatus`, `Metadata` (`mpris:trackid` as object path e.g. `/org/nullwave/track/<guid-no-dashes>`, `mpris:length` µs, `mpris:artUrl` = `file://` + `AlbumArtPath`, `xesam:title`, `xesam:artist` (array), `xesam:album`), `Position` (µs, polled, never in `PropertiesChanged`), `Rate=1`, `MinimumRate`, `MaximumRate`, `Volume`, `CanGoNext`, `CanGoPrevious`, `CanPlay`, `CanPause`, `CanSeek`, `CanControl=true`; signal `Seeked(x)`.
  - `org.freedesktop.DBus.Properties`: `Get`, `GetAll`, `Set` (Volume only) and the `PropertiesChanged` signal on track/state change.
  - `org.freedesktop.DBus.Introspectable`: return the XML (`context.ReplyIntrospectXml`).
- If no session bus (headless, some AppImage sandboxes): log once and skip.

**Recommendation:** Windows: raw-COM SMTC via `[GeneratedComInterface]` + `RoGetActivationFactory` + `ISystemMediaTransportControlsInterop.GetForWindow` (no package, stays `net10.0`, builds on Linux CI); fallback none needed. Linux: MPRIS2 with `Tmds.DBus.Protocol` 0.94.1 (MIT, already shipped via Avalonia.FreeDesktop). Both behind one `MediaControlsService` that observes `PlayerViewModel`.

### 2. YouTube mix (`list=RD...`) import

Code: `Services/Download/DownloadService.cs` `DownloadPlaylistCoreAsync` adds `--playlist-end 50` and a toast when `YouTubeListLink.IsMix(url)`.

How yt-dlp handles mixes (source: `_extract_inline_playlist` in [yt_dlp/extractor/youtube/_tab.py](https://github.com/yt-dlp/yt-dlp/blob/master/yt_dlp/extractor/youtube/_tab.py)): it pages the `next` endpoint, yielding only videos after the last seen id, and **stops when a page returns no videos or no new videos**. So a mix is finite from yt-dlp's view; there is no page cap. It is a lazy generator, so `--playlist-end N` stops paging early.

Live runs, yt-dlp 2026.12.06, `--flat-playlist`, metadata only:

| URL | Entries | Time |
|---|---|---|
| `watch?v=A7AiISHcA8A&list=RDEMCjA7Hc1Wj8mWb37dxTLPrQ` (artist mix "Mix - Baby Jane") | 115 (`playlist_count` 115, all unique) | 7.7 s |
| `watch?v=A7AiISHcA8A&list=RDA7AiISHcA8A` (video mix) | 535 on one run, 544 on the next (all unique) | ~27 s |
| `watch?v=dQw4w9WgXcQ&list=RDdQw4w9WgXcQ&start_radio=1` | 502 | ~27 s |
| video mix with `--playlist-end 50` / `200` | 50 / 200 | 5.0 s / 11.3 s |

Findings: artist (`RDEM`) mixes end near ~100-120; video (`RD<id>`) mixes run to ~500+, and the count changes between runs (YouTube generates it). More than 50 can be fetched; the only cost is time (~1 s per ~20 entries) and the download queue size. `RDMM` (My Mix) needs cookies.

Picker design: when `IsMix`, show a small choice before import: **25 / 50 (default) / 100 / 200 / All**. Pass `--playlist-end N`; for "All" omit it and keep the existing 5-minute metadata timeout. Toast text becomes "YouTube Mix: importing first N tracks" (or "all tracks, can be 500+"). Remember the last choice in preferences only if asked; otherwise always default to 50.

**Recommendation:** keep 50 as default, add a 25/50/100/200/All picker that maps to `--playlist-end` (All = no flag, warn "can be 500+ tracks").

### 3. SDL licence files

The other files in `LICENSES/components/` have **no header line**: they are the upstream text verbatim (CRLF in the working tree, LF in the index). The two files now follow that.

- `LICENSES/components/SDL-3.5.0.txt`: there is no `release-3.5.0` tag (latest release tag is `release-3.4.22`). ppy/SDL3-CS tag `2026.1002.1` pins submodule `External/SDL` at commit `ea7a2dabfd1ab6b0a5720568ffd207f5825e47f1`, whose `SDL_version.h` says 3.5.0. Replaced with [LICENSE.txt at that commit](https://github.com/libsdl-org/SDL/blob/ea7a2dabfd1ab6b0a5720568ffd207f5825e47f1/LICENSE.txt). Changes: wording was already identical; upstream whitespace restored (the two blank lines after the copyright line and after "subject to the following restrictions:" contain two spaces, "not required." has a trailing space, and a final empty line was added).
- `LICENSES/components/ppy.SDL3-CS-2026.1002.1.txt`: replaced with [LICENCE at tag 2026.1002.1](https://github.com/ppy/SDL3-CS/blob/2026.1002.1/LICENCE) (British spelling filename). Changes: removed the invented "MIT License" title line; copyright line is now `Copyright (c) 2024 ppy Pty Ltd <contact@ppy.sh>.`; the body is re-wrapped to upstream's 80-column lines. Wording of the grant and disclaimer is unchanged.

`THIRD-PARTY-NOTICES.md` rows still point to these paths; no change needed there.

**Recommendation:** keep the files as now replaced; note in `THIRD-PARTY-NOTICES.md` (optional) that SDL is a pre-release 3.5.0 build from commit `ea7a2da`, not a tagged release.

### 4. Wallpaper sources

Sources whose images can be bundled or served from an MIT app's catalog:

| Source | Licence | Policy |
|---|---|---|
| NASA (images.nasa.gov) | US government work, not copyrighted; no NASA logos/insignia, no implied endorsement, care with identifiable people | [NASA images and media guidelines](https://www.nasa.gov/nasa-brand-center/images-and-media/) |
| The Met Open Access | CC0 for objects marked Public Domain (`isPublicDomain` in the API) | [Met image resources](https://www.metmuseum.org/policies/image-resources) |
| National Gallery of Art (US) | CC0 for open-access images | [NGA open access](https://www.nga.gov/open-access-images.html) |
| Art Institute of Chicago | CC0 for public-domain works (`is_public_domain`) | [AIC open access](https://www.artic.edu/open-access/open-access-images) (API is behind Cloudflare, not verified by script) |
| Smithsonian Open Access | CC0 for items marked CC0 | [si.edu/openaccess](https://www.si.edu/openaccess) |
| US National Park Service | NPS-made photos are public domain (check each credit line; some are from contractors) | [NPS disclaimer](https://www.nps.gov/aboutus/disclaimer.htm) |
| Wikimedia Commons (PD / CC0 files only) | Per file; licence is the uploader's claim, re-check the file page | [Reusing content](https://commons.wikimedia.org/wiki/Commons:Reusing_content_outside_Wikimedia) |

Unsplash and Pexels: **not suitable** for a redistributed catalog.

- [Unsplash License](https://unsplash.com/license): grants a licence "to download, copy, modify, distribute, perform, and use images from Unsplash for free", but forbids "Compiling images from Unsplash to replicate a similar or competing service." A downloadable wallpaper catalog is arguably exactly that. (Old "(Unsplash)" files on Commons marked CC0 date from Unsplash's pre-2017 CC0 era; avoid them anyway to stay clear.)
- [Pexels License](https://www.pexels.com/license/): "Don't redistribute or sell the photos and videos on other stock photo or wallpaper platforms." This names wallpaper platforms directly.

Candidates (two per theme; licences read from the source API or file page on 2026-12-07, nothing downloaded):

| Theme | Image | Licence | Source page |
|---|---|---|---|
| forest | Spruce forest at Holma (4864x3648) | CC0 | https://commons.wikimedia.org/wiki/File:Spruce_forest_at_Holma.jpg |
| forest | Forest north Euboea Greece (5596x3437) | CC0 | https://commons.wikimedia.org/wiki/File:Forest_north_Euboea_Greece.jpg |
| city | Brooklyn Bridge night lighted 1982 (4700x3676) | Public domain | https://commons.wikimedia.org/wiki/File:Brooklyn_Bridge_night_lighted_1982.jpg |
| city | International Commerce Centre on Victoria Harbour, Hong Kong (3500x2045) | CC0 | https://commons.wikimedia.org/wiki/File:International_Commerce_Centre_on_Victoria_Harbour.jpg |
| sea | Pacifica Pier Waves (6000x4000) | CC0 | https://commons.wikimedia.org/wiki/File:Pacifica_Pier_Waves_(33440674255).jpg |
| sea | Northern coast Crete rocks waves detail (4592x2759) | CC0 | https://commons.wikimedia.org/wiki/File:Northern_coast_Crete_rocks_waves_detail.jpg |
| mountains | Nez Perce Peak and Grand Teton (4032x2060) | Public domain | https://commons.wikimedia.org/wiki/File:Nez_Perce_Peak_and_Grand_Teton.jpg |
| mountains | Marmolada, Italy (3904x2604) | CC0 | https://commons.wikimedia.org/wiki/File:Marmolada,_Italy.jpg |
| art | Hokusai, The Great Wave off Kanagawa (Met 45434) | CC0 (`isPublicDomain: true`) | https://www.metmuseum.org/art/collection/search/45434 |
| art | Van Gogh, Wheat Field with Cypresses (Met 436535) | CC0 (`isPublicDomain: true`) | https://www.metmuseum.org/art/collection/search/436535 |
| space | Earthrise, Apollo 8 (AS08-14-2383) | NASA, public domain | https://images.nasa.gov/details/as08-14-2383 |
| space | The Blue Marble, Apollo 17 (AS17-148-22727) | NASA, public domain | https://images.nasa.gov/details/as17-148-22727 |

Store the source URL and licence per image in the wallpaper manifest (`Services/System/WallpaperManifest.cs`) so credits can be shown even where not required.

**Recommendation:** build the catalog only from NASA, Met/NGA/AIC/Smithsonian open access, NPS and PD/CC0 Commons files; exclude Unsplash and Pexels (both licences forbid this use); start with the 12 candidates above after a final per-file licence check.

---

## Free images for the wallpaper catalog (12-Dec-2026)

Goal: images that can be bundled or downloaded by NullWave with no licence risk. Rule: **public domain or CC0 only**,
each image with its source URL and licence in the manifest (`Assets/Wallpapers/manifest.json`, schema 1). "Free to use"
licences with their own terms (Unsplash, Pexels, Pixabay) are left out on purpose.

### What is bundled now (checked in `manifest.json`)

Six images, about 2.4 MB: Great Wave (Hokusai), Impression Sunrise (Monet), Starry Night over the Rhône and The Starry
Night (van Gogh), The Fighting Temeraire (Turner), Earthrise (NASA, Apollo 8). Every entry has a Wikimedia Commons
`sourceUrl` and a licence field ("Public domain"; Earthrise "Public domain (NASA work)").

- All four painters died more than 100 years ago. The reproductions are flat photos of 2D works, which carry no new
  copyright in the US. Some other countries treat museum photos differently; this is a small risk, not zero.
- Gap: 5 of 6 are paintings and there is **no nature or city photography**, which is what most users expect in a
  "wallpaper" gallery. Only Earthrise is a photo.

### Sources that fit the rule

| Source | Licence | Notes |
|---|---|---|
| The Met Open Access | CC0 | JSON API with high-resolution JPEGs for public-domain works; over 400,000 images. Verified from [the Met's API page](https://www.metmuseum.org/perspectives/met-collection-api-2). |
| Cleveland Museum of Art Open Access | CC0 | About 30,000 images, with an API. Verified from [Creative Commons' 2019 post](https://creativecommons.org/2019/01/23/cleveland-museum/). |
| NASA images | Generally not copyrighted in the US | Do **not** use images of identifiable people for commercial purposes, never use NASA logos, and skip images marked with a third-party copyright holder. [NASA media guidelines](https://www.nasa.gov/multimedia/guidelines/index.html). |
| Wikimedia Commons | Per file | Only files tagged public domain or CC0, never "CC BY" (attribution would have to ship in the UI) or "CC BY-SA". Check each file page. |
| Art Institute of Chicago, Rijksmuseum | Believed CC0 for public-domain works | **Not verified** in this pass (the search found nothing). Read their terms before using. |

### Sources to avoid

- **Unsplash:** its own licence, not CC0 (it left CC0 in 2017). It forbids compiling photos to replicate a similar or competing
  service, and a downloadable catalog is close to that. See [Unsplash's help page](https://help.unsplash.com/en/articles/2612331-why-can-t-i-compile-photos-from-unsplash-to-replicate-a-similar-or-competing-service).
- **Pexels, Pixabay:** own licences, not read in this pass. Treat as excluded until someone reads them.

### Suggested categories (the maintainer picks)

Nature and landscape paintings (Hudson River school, Turner, Hiroshige prints), Japanese woodblock prints, space (NASA/ESA
public-domain frames), abstract and pattern art, night skies, seascapes. This fills the missing "nature" gap without photos from
sites with their own terms.

### Next steps (not done)

1. Pick about 40 candidates from the Met and Cleveland APIs, filter on `isPublicDomain` and the CC0 flag, and write each into a
   catalog manifest with title, author, year, licence, source URL and a SHA-256 (the `WallpaperCatalog` download core already
   checks hash and size).
2. Look at each image at wallpaper size: dark enough for readable text, no signatures or museum labels, no people's faces from NASA.
3. Decide hosting: GitHub Pages limits (about 1 GB site, 100 MB per file) are enough for 40 images at about 1.5 MB each.

---

## 12. Ideas from other open-source players (12-Dec-2026)

Source: a research report the maintainer pasted on 12-Dec-2026 ("From Concept to Code: A Blueprint for NullWave
v0.6.6 Inspired by Leading Open-Source Music Players", also saved as a PDF in the maintainer's Downloads folder).
It compares PommeBar, now-playing-taskbar-widget, YesPlayMusic, Mochy Music and pear-desktop, and also mentions
Bòcan, Mineradio, PlayStatus, SpotMenu and nullPlayer.

**How far to trust it.** The report cites numbered sources that were not checked here, and it mixes in apps outside
the five named ones. Treat each line as an idea to look at, not as a fact about those apps. Where this file says what
NullWave already has, that was checked against this repo on 12-Dec.

This is an ideas list. Nothing here is committed to v0.6.6. Items that need a decision go to
[maintainer answers 2026 12 07](PROJECT.md#maintainer-answers-2026-12-07); the audio ones extend [audio system what exists and the v066 plan](PLANS.md#audio-system-what-exists-and-the-v066-plan).

### 1. Audio

| Idea (seen in) | NullWave today | Verdict |
|---|---|---|
| True gapless playback (Bòcan) | No gapless. Near-gapless preload is planned (A6), not built: it cannot be checked without listening. | Keep A6. Needs a listening test on Windows. |
| Lossless formats FLAC / ALAC / WAV / OPUS (Mochy, YesPlayMusic) | LibVLC plays them. "Bit-perfect" output is not claimed. | Nothing to build. Note: the output is DirectSound on Windows. |
| 10-band equalizer with presets (Bòcan, YesPlayMusic) | Equalizer with presets and a preamp exists. | Done. |
| ReplayGain / loudness (Bòcan) | Built 12-Dec: "Level loud tracks" (ffmpeg scan, equalizer preamp). Dev-mode only for now. | Hand test, then show it. |
| Binaural crossfeed, bass boost, stereo expander, limiter (Bòcan) | None. | **New idea D1.** LibVLC has no crossfeed filter; it would need a custom filter or a different engine. Research first. |
| Native spatial audio (Mochy) | None. | Not planned. Out of reach with LibVLC. |
| GPU visualizers: spectrum, oscilloscope, cascade (Bòcan, nullPlayer) | None. There is no audio level tap (blocks wallpaper W13 too). | Already A8 in the audio roadmap. Order: level tap, then spectrum bars, then the rest. |
| Smarter crossfade (Mochy "Crossmix") | Crossfade 1-12 s with an equal-power curve (`FadeCurve`, tested). | Done. Skip key and tempo matching. |

### 2. Plugins

| Idea (seen in) | NullWave today | Verdict |
|---|---|---|
| Sandboxed plugins with approved permissions (YesPlayMusic, QuickJS) | Plugins are .NET assemblies that run with full rights. `plugin.json` permissions are shown to the user and limit the `host` services, but are **not a sandbox** (PLUGIN-AUTHORING-GUIDE). | Known gap. A real sandbox means a separate process; large. Keep the signed store and the clear permission text as the safety story. |
| Backend modules per service (Mochy `CatalogBackend`) | Provider plugins routed by `ProviderRegistry`. | Same idea, already built. The discovery and playlist-import interfaces are the open part. |
| Plugin menu items and event handlers (pear-desktop) | Host API has settings, HTTP rules and playback events. | Menu or panel contributions from a plugin: **new idea D2**, needs a contract change. |
| CSS themes (pear-desktop) | Colours, fonts, wallpaper and a "look" file (`LookFile`) that can be saved and shared. | Covered by looks. A full style override is not planned: it would let a file break the layout. |

### 3. UI and UX

| Idea (seen in) | NullWave today | Verdict |
|---|---|---|
| Cover-flow or record-shelf album browser (YesPlayMusic, Mineradio) | List and grid views only. | **New idea D3**, v0.7.0 at the earliest. It touches the main window. Maintainer's call. |
| Three-pane Albums / Tracks / Artists browser (Bòcan) | Artist grouping exists. | Not planned. |
| Live "Up Next" queue (Bòcan) | Queue updates live, drag to reorder works. | Done. |
| One Now Playing hub with lyrics, queue and related songs (YesPlayMusic, PlayStatus) | Lyrics panel, queue panel and details panel are separate. | Idea D4: show "related songs" in the details panel. Small. |
| Accessibility first: full keyboard, no focus traps, screen reader (Bòcan) | Keymap, command palette, single-letter shortcut switch (WCAG 2.1.4). Icon-only buttons take their tooltip as the accessible name (`Helpers/AccessibleNames.cs`). | Mostly done. Left: a real screen-reader pass with NVDA or Narrator (not tried), and focus-trap checks. |
| Metadata "Deep Dive" from MusicBrainz and Wikipedia, cached a week (Bòcan) | Artist info comes from provider plugins (Last.fm, Deezer, MusicBrainz) with a cache. | A single "Deep Dive" view is **idea D5**: reuse the existing providers. |

### 4. Desktop integration

| Idea (seen in) | NullWave today | Verdict |
|---|---|---|
| SMTC on Windows, MPRIS on Linux (most of the five) | Built, on by default. SMTC verified live; MPRIS checked on Fedora. | Done. |
| Taskbar or menu-bar companion widget (PommeBar, SpotMenu, PlayStatus) | None. | **Idea D6**, separate small app or a mini-player window. Large; not for 0.6.6. A mini-player window inside NullWave is the cheap version. |
| Scrobbling with an offline queue (PlayStatus) | Last.fm and ListenBrainz with a retry backlog. Last.fm is off by default (needs a Pro key from 2026-12-11). | Done. |
| URL-scheme automation, e.g. `playpause` (PlayStatus) | `nullwave://` links exist for pairing and imports only. | Idea D7: `nullwave://play`, `pause`, `next`. Cheap, but it lets any web page trigger playback: needs a confirm setting. |
| Discord presence (Mochy) | Not built (ROADMAP "OS Integration"). | Stays in the later list. |

### 5. Unusual features

| Idea (seen in) | NullWave today | Verdict |
|---|---|---|
| Weather-based mood queue (Mineradio, Open-Meteo) | Mood Mix with weather plugins (Open-Meteo, MET Norway, AccuWeather, WeatherAPI). | Done: NullWave already has this. |
| AI agent control through an MCP server (YesPlayMusic) | The `nullwave-dev` MCP server drives dev builds (DEV-CONTROL.md). It is a developer tool, off in release builds. | A user-facing local API is **idea D8**: privacy and security work first (token, localhost only). Not for 0.6.6. |
| Phone reads the library over the local network (Bòcan) | Open question R8 (Subsonic/OpenSubsonic). | Same item. |

### 6. What this adds to the plan

New ideas, none started: D1 crossfeed and extra DSP, D2 plugin menu or panel contributions, D3 cover-flow browser,
D4 related songs in the details panel, D5 one "Deep Dive" artist view, D6 mini-player or taskbar widget,
D7 `nullwave://` playback commands, D8 local control API.

Suggested order if the maintainer wants them: a screen-reader pass (NVDA or Narrator),
A8 level tap then a spectrum visualizer, D5, D4, D6 (mini-player), D1, D7, D2, D3, D8.

---

## 13. Plugin sandboxing: analysis and plan (12-Dec-2026)

Written after three read-only reviews: the plugin code, the project docs and threat model, and the outside options.
The outside part came from memory, not live searches. Every version, date and API detail in section 3 is unverified;
check it before building on it.

### 1. Where we are

- **In-process plugins** (all 18 bundled ones, and user folders after the approval prompt) run with the app's rights.
  A collectible `AssemblyLoadContext` isolates types, not security. A plugin can read files, open sockets, start
  processes, and call DPAPI as the same Windows user, which reaches every stored key.
- **Through the host API** a plugin is limited: `allowedDomains` on `host.Http`, key access only for declared names in a
  per-plugin namespace, `readLibrary` gating, `RunProcessAsync` always refused. Direct code bypasses all of it.
- **A child-process path exists** for store plugins (`NullWave --plugin-host <dir>`, JSON lines over stdio, 1 MiB cap,
  `NULLWAVE_*` removed, no keys or library). It covers crashes, hangs and memory, and it only supports **Radio** plugins.
  The store key is real (the private half is with the maintainer), but no index is published, so it has never run against a real index.
- Decisions already made: D2 (store plugins in a child process, Ed25519), D13 (unverified installs after a warning),
  bundled plugins stay in-process and trusted. The store accepts Radio plugins only (policy in `PluginStore`).

### 2. Findings that shape the design

1. A proxy that checks domains is policy, not enforcement, while the child can open its own sockets.
2. The real hole is the same-user key store. Only an OS boundary closes it, so the host API alone cannot.
3. No call is hot. Plugins never see audio. Scrobbles run once per track, metadata is bursty but network-bound. The
   latency of a JSON-RPC hop does not matter.
4. All 18 bundled plugins use only `host.Http`, settings and keys, so one RPC surface covers them all. Ollama also reads
   `OLLAMA_HOST` and probes `PATH`, which would move to a host call.
5. Gaps in the child host today: no child-to-app calls (keys, `SetSetting`, toast, confirm), no cancellation or progress
   messages, only a Radio proxy, synchronous properties (`IsConnected`, `AccountName`, `State`) need snapshots,
   one process per plugin would mean 18 runtimes, and `GetLibraryTracks` would exceed the 1 MiB cap.

### 3. Options (outside research, unverified)

| Option | Security | Effort | Notes |
|---|---|---|---|
| In-process (today) | none | done | |
| Child process only | crash isolation, API policy | have it for Radio | |
| Child + OS confinement | Windows: good with AppContainer; Linux: bwrap or Landlock; macOS: weak | medium, then per OS | **chosen** |
| WebAssembly (Wasmtime, Extism) | strongest | high; C# authors get an experimental toolchain | later, optional |
| Embedded JS or Lua (Jint) | medium | low | wrong fit for existing C# plugins |

`AssemblyLoadContext`, AppDomains and code access security are not boundaries in modern .NET.

### 4. Plan, in stages

| Stage | What | Status |
|---|---|---|
| 0 | Say honestly what is and is not enforced (SECURITY, store docs, permission screen). | docs updated 12-Dec |
| 1 | **Windows Job Object** around the child: dies with the app, no other processes, 1 GiB memory ceiling. `Services/Plugins/Store/ChildJob.cs`, tested. | **built 12-Dec** |
| 2 | **HTTP through the app (built 12-Dec):** the child sends requests over the pipe (`PluginRpc.cs`); the app applies allowedDomains, redirects, proxy and circuit breaker; 512 KB bodies. Still to do: keys, `SetSetting`, toast and confirm calls, cancel and progress messages, a proxy for every provider kind with cached `IsConnected`, `AccountName`, `Descriptor`. Store plugins are Radio-only, so these wait for a consumer. | HTTP done, rest not started |
| 3 | **Windows AppContainer (built 12-Dec):** `AppContainerProcess.cs`, started suspended, in the job; one profile per plugin; rights granted on the app folder (ALL APPLICATION PACKAGES) and the plugin folder. A once-per-run probe decides the tier (`ChildLauncher`); if it fails, plugins run in the job only, and the log says so. Tested: the child reads no other file, cannot connect even to 127.0.0.1, cannot spawn. | built |
| 4 | Linux: `bwrap --unshare-net` when present, else Landlock; else run unconfined and say so. macOS: unconfined and labelled until a signed helper exists. | not started |
| 5 | Move one bundled network-only plugin (ListenBrainz) to the child as the proof, then decide the rest. Bundled plugins may stay in-process. | not started |
| 6 | Optional WASM tier. | later |

Rules for every stage: the UI shows the real tier per plugin ("confined", "partly confined", "not confined") and never
claims network enforcement unless the child cannot open sockets. A dev flag runs plugins in-process for debugging.

### 4b. Measured on 12-Dec (Windows 11, .NET 10, throwaway app in a scratch folder)

The stage 3 unknown was whether the .NET runtime runs under these limits. It does:

| Child started with | Runtime starts | Read a user file | Write a user folder | Network |
|---|---|---|---|---|
| Low integrity level (restricted copy of the user token) | yes | allowed | denied | allowed |
| AppContainer, no capabilities | yes, once the app folder is granted read to `ALL APPLICATION PACKAGES` | **denied** | denied | **denied** |

So Low integrity alone would not protect the key store (reads still work, and DPAPI decrypts as the same user).
AppContainer does: the child sees only what the app grants. The plugin folder needs an ACL grant at install time; the
.NET install under Program Files was readable without one. Not yet tested: stdin/stdout pipes into an AppContainer
child (handle inheritance is expected to work), the installed (self-contained or framework-dependent) layout, Windows 10,
and an antivirus. The test app is not kept in the repo.

### 4c. Stage 3 result (12-Dec)

Under test the child ran in an AppContainer via `dotnet NullWave.dll --plugin-host`; stdin/stdout through inherited anonymous
pipes works, and the three handles are the only ones passed (handle list). Not yet checked: the installed layout with
`NullWave.exe` under `%LOCALAPPDATA%` (Velopack), a .NET install outside Program Files, Windows 10, antivirus. Each of
them falls back to the job tier, never to nothing, and the log line says which tier is in use. The plugin row shows the tier (built 12-Dec, Settings > Integrations); the install-approval screen does not yet.

### 5. What stage 1 does and does not do

Does: the child cannot start another process, cannot commit more than 1 GiB, and is killed when NullWave exits or
crashes. Checked by a test with a hostile fixture (it fails when the job is switched off).
Does not: limit files, the key store, or the network. Do not describe it as a sandbox.
Known small gap: the child runs a few milliseconds before it is placed in the job; plugin code is loaded only when
`init` arrives, after that.

### 6. Open points for the maintainer

- One process per plugin or one shared per trust tier (cost of 18 runtimes against isolation between plugins).
- Whether the store stays Radio-only until stage 3.
- Whether bundled plugins should ever leave the process (they are first-party and signed by being bundled).
- Who holds the store signing key (still unset).

## 14. Online search and import (17-Dec-2026)

Idea: search several sources from inside NullWave and add tracks in a couple of clicks. Already on the roadmap for
v0.7.0+ ("Multi-source search plugin", `IMusicSearchProvider`).

### What we already have

- `yt-dlp` is bundled and updated by the app. `SpotifyBridgeService` already searches with `ytsearch1:`.
- A download queue, the Add box for links, duplicate detection, source badges, the Ctrl+K palette (library only).
- The plugin manifest accepts a `Search` kind, but there is no interface for it yet (`docs/PLUGINS.md`).

### Measured here (yt-dlp 2026.12.12, one query, one run)

| Search | Result |
| ------ | ------ |
| `ytsearch5:` with `--flat-playlist` | title, uploader, length, link in about 3 s; no key |
| `scsearch5:` with `--flat-playlist` | the same in about 5 s; the first hit was a **30-second preview** |
| Bandcamp | yt-dlp has no Bandcamp search |

### Sources

| Source | Search without a key | Notes |
| ------ | -------------------- | ----- |
| YouTube (yt-dlp) | yes | can hit the "not a bot" check; covered by yt-dlp updates, not guaranteed |
| SoundCloud (yt-dlp) | yes | hide or mark previews (30 s); official API keys need a paid Artist Pro account (secondary sources) |
| YouTube Data API | user's key | daily search limit is small; sources disagree on the exact cost, so keep it optional |
| Bandcamp | no official public search | only scraping, which may break its terms: keep "paste a link" |
| Jamendo | free client id | Creative Commons music, legal to download; terms need reading before use |
| Internet Archive, Audius | not checked | candidates for legal sources |
| Deezer, iTunes | not checked here | useful for clean titles and covers, not for full tracks |

### Other projects

- **Nuclear** (the closest): every source is a plugin (streaming, metadata, lyrics, playlists, dashboard), with a
  plugin store. AGPL-3.0, so take ideas only, never code (NullWave is MIT).
- **Muffon**: merges several sources and metadata services; AGPL-3.0.
- **Moosync**: local files plus YouTube and Spotify in one playlist; GPL-3.0.

### Suggested design

1. A "Search online" view, or a second tab in Ctrl+K: one box, results appear per source as each answers.
2. A row shows title, artist, length, source badge, and "Already in library" when it is.
3. Two actions: **Add** (keeps the link, streams) and **Download**; multi-select for several at once. Both reuse the
   existing add and download paths.
4. Ranking: push "official audio" and matching length up; mark previews, live versions and covers.
5. First version: YouTube and SoundCloud through yt-dlp, built in, no keys. Then turn it into the `Search` plugin
   interface so other sources are plugins (store plugins need child RPC first).

Built (17-Dec, hidden until v0.7.0): Ctrl+K "Search online" opens a dialog that searches YouTube and SoundCloud, with
Add / Download for several rows. Left: run it in the app (incl. Linux), ranking, live and cover marks, a mix-split offer
for long results, and the `Search` plugin interface.

Later: preview before adding, "find a better version" for a dead link, search for a whole album, paste a track list and
match it.

Risks: search is slower than paste (seconds), results change with yt-dlp updates, downloading may be against a site's
terms (the README and DISCLAIMER already say this is the user's responsibility).

Not checked: Nuclear's search interface code and screens, result quality over many queries, Linux.

Sources: [Nuclear](https://github.com/nukeop/nuclear),
[Nuclear overview](https://hysenlabs.com/projects/nukeop-nuclear),
[SoundCloud API access issue](https://github.com/soundcloud/api/issues/628),
[YouTube quota overview](https://dev.to/pikacho/youtube-api-quota-in-2026-what-10000-units-buy-and-how-to-get-more-data-3j4e),
[Jamendo API](https://developer.jamendo.com/v3.0/docs),
[open-source client list](https://github.com/chayotic/Open-Source-Music-Streaming-Apps).

## 15. Song recognition (17-Dec-2026)

Goal: hear what plays (PC output or microphone), name it, and send it to the online search so it can be added in one click.

**Bottom line:** no option is free, needs no key, is clean on terms and also works on a short clip from the middle of a song. The first version below gives up "free and keyless" to stay clean on terms.

### Recognition options

| Option | Short clip of unknown song | Cost and key | Licence / risk |
|---|---|---|---|
| AcoustID + Chromaprint | No | Free for open-source apps | Built for whole files |
| Shazam protocol (SongRec, ShazamIO) | Yes | Free, no key | Unofficial, terms risk |
| AudD | Yes | 300 free, then paid; own token | Official API |
| ACRCloud | Yes | 14-day trial, then paid; own project | Official API |
| ShazamKit | Yes | Apple developer setup | No Windows or Linux |
| Self-hosted fingerprinting | Only songs you indexed | Free | Cannot name new songs |

- **AcoustID:** "designed for identifying full audio files"; noisy phone recordings are not the intended use ([FAQ](https://acoustid.org/faq)). A clean capture starting mid-song should fail too (inferred, not tested). It could still serve the "audio fingerprint duplicates" item for local files.
- **SongRec:** [GPL-3.0](https://github.com/marin-m/SongRec), sends only a fingerprint to Shazam. NullWave is MIT, so its code cannot be copied or ported in. No takedown found (unverified that none happened).
- **ShazamIO:** [MIT, reverse-engineered API](https://github.com/shazamio/ShazamIO), Python. [shazamio-core](https://github.com/shazamio/shazamio-core) releases up to 2.0.0 contain GPL code from SongRec.
- **Shazam terms:** [Apple Media Services terms](https://www.apple.com/legal/internet-services/itunes/us/terms.html) list Shazam as a Service and say "You may access our Services only using Apple's software". Whether Apple enforces this against unofficial clients is unverified.
- **AudD:** [300 free requests](https://docs.audd.io/llms.txt), usable within 14 days, no card; then [$5 a month for 1,000, extra $0.005 each](https://audd.io/). A public `test` token allows 10 a day and must not ship in the app. Standard uploads are [up to 10 MB](https://docs.audd.io/).
- **ACRCloud:** [14-day trial without a card](https://docs.acrcloud.com/tutorials/recognize-music), then pay per use; rates and trial caps sit behind the login. A small ongoing free allowance is reported [by Audile](https://github.com/aleksey-saenko/MusicRecognizer) (unverified).
- **ShazamKit:** [Apple platforms](https://developer.apple.com/shazamkit) and an [Android library](https://developer.apple.com/shazamkit/android/) only.
- **Self-hosted:** [SoundFingerprinting](https://github.com/addictedcs/soundfingerprinting) (.NET, MIT), [Panako](https://github.com/JorenSix/Panako) (AGPL), [Olaf](https://github.com/JorenSix/Olaf) (C, licence not checked). All match against your own index, so they do not solve this feature.

### What similar apps do

- [Mousai](https://github.com/SeaDve/Mousai) (Linux, GPL-3.0): microphone or desktop audio, uses AudD; logging in to AudD gives more tries.
- [Audile](https://github.com/aleksey-saenko/MusicRecognizer) (Android, GPL-3.0): AudD, ACRCloud or Shazam; own AudD token, or a heavily limited keyless mode.
- [SongRec](https://github.com/marin-m/SongRec): microphone and command line (`recognize`, `--json`); Linux first, Windows only by building it.

### Capturing audio

- **Windows output:** [WASAPI loopback](https://learn.microsoft.com/en-us/windows/win32/coreaudio/loopback-recording) records the whole system mix, shared mode only; protected content may be blocked.
- **Windows library:** [NAudio `WasapiLoopbackCapture`](https://github.com/naudio/NAudio/blob/master/Docs/WasapiLoopbackCapture.md) (new dependency; marked obsolete in NAudio 3, unverified). ffmpeg has [no WASAPI input](https://trac.ffmpeg.org/ticket/9408) (ticket state not re-checked).
- **SDL3** (already a dependency, `ppy.SDL3-CS`): records microphones. Its [monitor hint](https://wiki.libsdl.org/SDL3/SDL_HINT_AUDIO_INCLUDE_MONITORS) works with the PulseAudio driver only and must be set before SDL starts. Windows loopback in SDL3 was not confirmed.
- **Linux output:** record the default sink's [monitor source](https://wiki.debian.org/audio-loopback), for example `pactl get-default-sink`, then `ffmpeg -f pulse -i <sink>.monitor -t 12 clip.wav`. Should also work on PipeWire through pipewire-pulse (command unverified; needs `pactl` and an ffmpeg with PulseAudio).
- **Microphone:** SDL3 on both systems, or the default capture device with the same tools as above.
- Loopback also hears NullWave itself and notification sounds.

### Privacy

- AudD receives the **recorded audio**. SongRec and Shazam send a fingerprint. AudD's retention period is not stated in the pages read (unverified).
- Shazam also receives the [IP address with the fingerprint](https://www.apple.com/legal/privacy/data/en/music-recognition/).
- A microphone picks up speech in the room. Record only on a button press, show that it is recording, keep the microphone opt-in, delete the clip afterwards, and name the service in the privacy notes.

### Recommended first version

1. A "Recognise" button, hidden until the user adds their **own AudD token**. Store it with `KeyStoreService`, send it in the POST body, keep it out of logs.
2. Record about 12 seconds (length unverified, tune by testing) of **PC output** by default; microphone as a second, opt-in choice.
3. Windows: NAudio loopback and microphone. Linux: ffmpeg with the PulseAudio monitor or default source.
4. Put "artist title" into the existing online search and let the user pick and add. No automatic download.
5. Handle "no match", silence, bad token and used-up quota with clear messages.

**Not in the first version:** built-in Shazam protocol, continuous listening, recognition history, ACRCloud (needs host, key, secret and request signing), local fingerprint index.

**Decision for the maintainer:** if "free and keyless" matters more than terms risk, the only route found is the Shazam protocol. It would conflict with the Apple clause quoted above, and GPL code could not be bundled; an optional user-installed SongRec on Linux is the narrowest form of it.

## 16. Music for the game you are playing (17-Dec-2026)

Idea: NullWave notices the running game and offers a fitting playlist (say, a calm mix for a 3-hour ACC drive),
later maybe with an in-game overlay. Nothing here is built. **(unverified)** marks what no source or check confirmed.

### How Discord and Steam know

- **Discord** has a public list of games with executable names per OS
  ([unofficial docs](https://discord-userdoccers.pages.dev/resources/game)). It answered without a key here; ACC is in it
  as `win64/ac2-win64-shipping.exe`, Steam id 805550. The exact matching rules are not published **(unverified)**.
  The list is undocumented by Discord and we found no licence to reuse it: do not ship or depend on it.
- **Steam** knows its own launches. On Linux it wraps the game in a `reaper` process and sets `SteamAppId` in the game's
  environment ([compat tool interface](https://gitlab.steamos.cloud/steamrt/steam-runtime-tools/-/blob/0cc0c2cea1234ece877629343a0955fd2606fbb8/docs/steam-compat-tool-interface.md)).

### Detection options

| Way | How | Notes |
|---|---|---|
| Steam, Windows | `HKCU\Software\Valve\Steam`, value `RunningAppID` | The value exists on a Windows PC with Steam (0 when no game runs). Behaviour during a game not tested. Not a documented API. |
| Steam, Linux and Proton | read `SteamAppId` from `/proc/<pid>/environ` ([used by VN Presence](https://jayng9663.github.io/blog/p/vn-presence/)) | Works for native and Proton per the doc above. Flatpak Steam or NullWave may block it **(unverified)**. `~/.steam/registry.vdf` with `RunningAppID` is **(unverified)**. |
| Steam names | `libraryfolders.vdf`, `appmanifest_<id>.acf` | [Gameloop.Vdf](https://github.com/shravan2x/Gameloop.Vdf) (MIT) parses them; reading just `name` may not need a package. |
| Epic | `C:\ProgramData\Epic\EpicGamesLauncher\Data\Manifests\*.item` ([reader](https://docs.rs/crate/game-detector/0.2.1/source/src/epic_games.rs)) | Gives install folders; match the running process path. |
| GOG, Windows | registry keys under `GOG.com\Games` **(unverified)** | Same path matching. |
| Heroic, Linux | `installed.json` under Heroic's `legendary` and `gog_store` folders ([1](https://github.com/DavidoTek/ProtonUp-Qt/pull/271), [2](https://docs.rs/crate/ludusavi/0.18.0/source/src/scan/launchers/heroic.rs)) | Lutris not checked. |
| Anything else | user picks a running program once | Process list only; no shared database needed. |

### Game genres without a key

- **Wikidata**: data is [CC0](https://www.wikidata.org/wiki/Wikidata:Data_access); a game is found by Steam id (property
  P1733); genre is P136 and requests should carry a plain app User-Agent **(both from memory)**. Coverage not measured. Best choice.
- **Steam store `appdetails`**: returns genres with no key, but is undocumented and rate limited (about 200 calls per
  5 minutes, community figure, **unverified**). The [Web API terms](https://steamcommunity.com/dev/apiterms) do not name
  it, so whether they cover it is unclear. Avoid at first.
- IGDB and RAWG need keys **(from memory)**: left out, per the free and keyless rule.

### From game to mood

1. The user's own choice for that game (a mood or a playlist), saved and never overwritten.
2. Otherwise a small genre table: racing to energetic, puzzle or simulator to calm, horror to dark, story RPG to
   melancholic. These are guesses, so show the reason ("Racing, so: energetic") and let one click change it.
3. Later: learn from what gets played and skipped while each game runs, stored locally. Plain counts are enough.

The same game can want different moods (a long endurance drive against a sprint), so the user's choice beats genre. `MoodPlaylistService.GenerateAsync` takes a location and reads the weather, so it needs a new entry point that takes a mood and reuses the ranking behind it.

### Telemetry (later)

- ACC publishes shared memory pages `acpmf_physics`, `acpmf_graphics`, `acpmf_static`
  ([pyaccsharedmemory](https://libraries.io/pypi/pyaccsharedmemory)). It could tell a long
  race from a hotlap or a pause **(field details unverified)**. Read only, no injection.
- Under Proton a [bridge program](https://github.com/gotzl/pyacc) or [simapi](https://spacefreak18.github.io/simapi/simd_usage)
  is needed to see those pages from Linux. One reader per game: worth it only if people ask.

### Overlay options

| Option | Reach | Ban risk and cost |
|---|---|---|
| Always-on-top mini player | borderless or windowed games; usually not exclusive fullscreen ([FAQ](https://www.th.gl/faq/overlay-not-visible-fullscreen)) | No injection, so the lowest risk **(no vendor guarantee)**. New window: `MiniPlayerView` today is the bottom bar of the main window. |
| Xbox Game Bar widget | Windows only | Must be a [UWP app](https://learn.microsoft.com/en-us/gaming/game-bar/overview) published [through the Store](https://learn.microsoft.com/en-us/gaming/game-bar/guide/distribution): a second app. |
| DLL injection | also exclusive fullscreen | Anti-cheat may block the DLL or the game ([EAC report](https://learn.microsoft.com/en-us/answers/questions/5840101/easy-anti-cheat-untrusted-system-file-globalrootde)); [VAC](https://developer.valvesoftware.com/wiki/Valve_Anti-Cheat) restricts injected code and [its bans are permanent](https://help.steampowered.com/faqs/view/571A-97DA-70E9-FF74). **Do not do this.** |

Media keys and the Windows and Linux media controls already let players skip tracks without any overlay.

### Privacy

- Off by default, with one switch and a plain sentence on what is read.
- Read only what is needed: the Steam app id first. The process list is never stored or logged; diagnostics leave
  game names out.
- Choices and play counts stay on the PC and can be cleared. No game data goes to Last.fm, ListenBrainz or cloud AI.
- A genre lookup sends a game id to Wikidata, so say so in PRIVACY and give it its own switch.

### Similar projects

- [PlayniteSound](https://github.com/joyrider3774/PlayniteSound) (MIT): music per game event inside the Playnite
  launcher. Borrow the idea of a per-game choice with a fallback.
- [Playnite](https://github.com/JosefNemec/Playnite) (MIT): its library add-ons cover Steam, Epic and GOG; a reference for
  where each store keeps installs.
- [game-detector](https://docs.rs/crate/game-detector/0.2.1/source/src/steam.rs) and
  [gamekit](https://pkg.go.dev/github.com/ApolloF/gamekit): other languages, ideas only; licences not checked.
- No player that suggests a playlist from the running game turned up in one search (not proof that none exists).

### Recommended first version (hidden until v0.7.0)

1. Opt-in, **Steam only**: `RunningAppID` on Windows, `SteamAppId` on Linux, checked about every 15 seconds.
2. A quiet in-app notice: "Playing X. Start a calm mix?" with Play, Change and Never for this game. Never switch or
   interrupt music by itself.
3. The user picks a mood or playlist per game; the pick is remembered. No genre lookup needed yet.
4. Test the game-to-choice logic with a fake detector; try detection with a real game on Windows and Linux.

Then, in order: Wikidata genre defaults, Epic, GOG and manual programs, learning from listening, always-on-top mini
player, ACC telemetry. No injection.

## 17. Voice search and accessibility (17-Dec-2026)

Read-only research. Nothing was run in the app and no screen reader was tried. "(unverified)" means no source was checked.

### A. Offline speech-to-text

| Option | Licence | Model size (English / Russian) | Platforms | Verdict |
|---|---|---|---|---|
| [Whisper.net](https://github.com/sandrohanea/whisper.net) (whisper.cpp) | MIT; [ggml models](https://huggingface.co/ggerganov/whisper.cpp) MIT | one multilingual file: tiny 75, base 142, small 466 MiB; base q5 57, small q5 181 | Windows and Linux x64 | **Use this** |
| [Vosk](https://alphacephei.com/vosk/models) | Apache 2.0 ([NuGet](https://www.nuget.org/packages/Vosk) too) | small: 40 MB / 45 MB; big: 1.8 GB each | Windows and Linux x64 (unverified) | Fallback |
| [Windows.Media.SpeechRecognition](https://learn.microsoft.com/en-us/windows/uwp/ui-input/speech-recognition) | part of Windows | none to ship | Windows only | No |
| System.Speech (SAPI) | part of Windows | none to ship | Windows only; no Russian recogniser (unverified) | No |

- Whisper.net 1.9.1 needs AVX, AVX2, FMA and F16C on x86/x64; older CPUs need the `Whisper.net.Runtime.NoAvx` package. It accepts a GBNF grammar.
- Russian support comes from the multilingual models (not the `.en` ones). Accuracy on artist names, or English names spoken inside Russian, is untested: try base q5 and small q5 on real library names before choosing.
- Vosk is small and streams partial results, but needs one model per language, and its NuGet package was last updated in May 2022. Small Russian error rates are 12-32% depending on the test set.
- Windows: free dictation goes to an online service and needs a network. [Voice Access](https://support.microsoft.com/en-us/topic/set-up-voice-access-9fc44e29-12bf-4d86-bc4e-e9bb69df9a0e) is a system tool, not an API, and does not list Russian. Neither API helps Linux.

**Push-to-talk design (proposal)**
- Off by default. Turning it on asks before downloading the model, with the size shown; pin the file's SHA-256.
- Hold a rebindable key (a new `KeyAction` in `Helpers/UI/Keymap.cs`; needs key-up handling) or hold a mic button beside search. Offer press-to-start, press-to-stop too, for people who cannot hold.
- Window focus only, no global hotkey. No wake word, no always-open mic.
- Capture 16 kHz mono with SDL3, already a dependency (`ppy.SDL3-CS`; [recording API](https://wiki.libsdl.org/SDL3/SDL_OpenAudioDeviceStream), unverified in this app). Keep audio in memory; never write or log it.
- Pause or duck playback while listening. Cap a take at about 10 s; Escape cancels.
- Put the text in the search box, editable. Search only; spoken commands can come later.
- Show a visible "listening" state and announce it with `AutomationProperties.LiveSetting`.
- Add the model and library licences to the notices, and one line about the microphone to the privacy text.

### B. Accessibility: what the platform gives

- Avalonia [documents](https://docs.avaloniaui.net/docs/app-development/accessibility) UI Automation on Windows and AT-SPI2 on Linux (new in [12.0](https://avaloniaui.net/blog/avalonia-12)). The app is on 12.1.4.
- **Linux is not dependable yet.** [#22697](https://github.com/AvaloniaUI/Avalonia/issues/22697) (open, reported on 12.1.5, Fedora 45 with GNOME 51): Orca ignores Avalonia apps, even on X11; the [fix](https://github.com/AvaloniaUI/Avalonia/pull/22705) is still a draft. [#22696](https://github.com/AvaloniaUI/Avalonia/issues/22696) (open): the Wayland backend exposes nothing (NullWave does not opt into it). The latter page also says a missing-main-window bug on X11 (#22376) was fixed in 12.1.5, so 12.1.4 likely has it too (inferred). Do not claim Linux screen-reader support.
- A tooltip is only help text, [not the name](https://raw.githubusercontent.com/AvaloniaUI/Avalonia/12.1.4/src/Avalonia.Controls/Automation/Peers/ControlAutomationPeer.cs). `Helpers/AccessibleNames.cs` already copies it into the name for buttons.
- A button whose content is a panel [does not collect the panel's text](https://raw.githubusercontent.com/AvaloniaUI/Avalonia/12.1.4/src/Avalonia.Controls/Automation/Peers/ContentControlAutomationPeer.cs) into its name.

**WCAG 2.2 for desktop** ([WCAG2ICT](https://www.w3.org/TR/wcag2ict-22/), an informative W3C note)

| Point | Meaning here |
|---|---|
| 1.4.3 / 1.4.11 contrast | 4.5:1 text; 3:1 large text and the parts needed to see a control |
| 1.4.4 resize text | 200%, or what the platform's text-size setting offers |
| 2.1.1 / 2.1.2 keyboard | everything works by keyboard; no traps |
| 2.1.4 character keys | single-letter shortcuts can be turned off or changed (see "Keyboard-only navigation and shortcuts", 3.4) |
| 2.4.7 / 2.4.11 focus | visible, and not hidden behind overlays or toasts |
| 2.5.7 dragging | a non-drag way to do every drag |
| 2.5.8 target size | 24x24 device-independent units, or enough spacing |
| 4.1.2 / 4.1.3 | name, role, value; status messages are announced |
| 2.3.3 motion (AAA) | animations can be reduced |

### Repo check (XML scan of 60 tracked .axaml files; runtime names not verified)

| Finding | Count | Examples |
|---|---|---|
| Custom slider `WaveSeekBar`: no focus or key handling, no peer of its own (nor in its base [RangeBase](https://raw.githubusercontent.com/AvaloniaUI/Avalonia/12.1.4/src/Avalonia.Controls/Primitives/RangeBase.cs)) | 10 uses; seek and volume have global keys, the 8 settings sliders have none found | `Views/Settings/AudioTab.axaml:33`, `:110` (EQ), `AppearanceWallpaperView.axaml:179` |
| Buttons with panel content and no name or tooltip: likely read as the panel's class name | 53 | `Views/Controls/PlaylistsView.axaml:140-169` (sort), `SidebarView.axaml:362` |
| `ToggleSwitch` with no name (label is a separate text) | 34 of 57 | `FileBrowserView.axaml:106`, `:110`; `OnboardingWindow.axaml:501` |
| `ComboBox` with no name | 26 of 33 | `PlaylistsView.axaml:96`, `FileBrowserView.axaml:114` |
| `TextBox` with no name | 40 of 48 (36 have placeholder text) | `TrackDetailView.axaml:275` |
| `ProgressBar` / `ListBox` with no name | 11 of 11 / 8 of 9 | `DownloadManagerView.axaml:68`, `QueueView.axaml:112` |
| `Image` with no name (some are decorative) | 22 of 23 | `LyricsView.axaml:90` |
| Live regions, headings, landmarks | 0 / 0 / 0 | toasts and download progress are likely silent |
| Explicit button size under 24 | 2 | `AppearanceWallpaperView.axaml:114`, `TrackDetailView.axaml:248` |

- Icon-only buttons are in good shape: of 130 buttons without visible text, 29 are named, 95 get the tooltip and 3 have text set in code.
- The text-size buttons are named only "S", "M", "L" (`Views/Settings/AppearanceTab.axaml:338-344`).
- Focus: one 2 px ring on every control (`Themes/ControlStyles.axaml`, "KEYBOARD FOCUS ADORNMENTS"), but it uses the raw accent. The default `#4E9BFF` is 2.82:1 on white, so the Light theme ring (and accent slider thumbs) fail 3:1.
- Contrast (static `Colors.axaml` values only): dark muted text is 4.20:1 on `ColorElevated` and 3.69:1 on `ColorHover`, below 4.5 (which views put muted text there was not checked). Borders and slider grooves are 1.5-1.7:1, which matters where they are the only sign of a control. Accent text is computed to meet 4.5:1. Wallpapers not measured.
- Text size: the app's Small/Medium/Large is 92-110%, far short of 200%; no code reading the Windows text-size setting was found.
- High contrast: the wallpaper hides, but there is no high-contrast palette (only Dark and Light dictionaries).
- Reduced motion: followed on Windows; `Helpers/Platform/SystemMotion.cs` always says "on" on Linux.
- Dragging: the queue has Alt+Up/Down. Sidebar playlist reordering by drag needs a keyboard or menu route checked.

### Tasks, in order

1. Teach `AccessibleNames` to join a panel button's `TextBlock` texts (fixes the 53); name S, M, L.
2. Make `WaveSeekBar` focusable, with arrow, Page, Home and End keys and a range-value automation peer. One fix covers all 10 uses.
3. Name switches, combo boxes, text boxes and lists (`AutomationProperties.Name`, or `LabeledBy` pointing at the existing label). Add a headless test that fails on an unnamed control.
4. Set `LiveSetting="Polite"` on toasts, track changes and download status.
5. Pass with Narrator and NVDA on Windows, keyboard only, every window: tab order, traps, sidebar reorder.
6. Draw the focus ring with `BrushAccentText` (at least 5:1 by design); fix the muted-text pairs and the two small buttons.
7. Larger text steps (up to 200%) and check layouts, normal and maximised.
8. Linux: move to Avalonia 12.1.5 or later, retest Orca once #22705 lands, and read the desktop's animation setting.
9. Voice search: prototype Whisper.net, measure English and Russian accuracy and delay, then build the design above.

Built 17-Dec (after this research): tasks 1, 2 and 6's focus ring, names for every control on the Settings tabs (with a
test), and announced toasts. Then names for the lists, switches, boxes and progress bars in the rest of the app. Not tried
with Narrator. Left: images, muted-text colour pairs, the two small buttons, larger text, Linux.

## 18. Several audio outputs at once (17-Dec-2026)

Question: play through several devices (say 3 Bluetooth and 2 wired) in sync, or different music on each.
Nothing is built or tried. Today NullWave plays through one chosen device (`PlaybackService.SetOutputDevice`, on the
two crossfade players; the picker is held back until v0.7.0).

### What is possible

| Goal | Possible | How good |
|---|---|---|
| Different music on different devices | Yes | Reliable: each extra "zone" is its own player set to its own device |
| Same music on several wired devices | Yes | Close, after a delay setting per device; drift has to be corrected |
| Same music on wired and Bluetooth together | Partly | Bluetooth adds its own delay (reports of 200-500 ms on one headset) that differs per device and may change |
| Three Bluetooth devices on one adapter | Uncertain | Shared bandwidth; stutter likely. A second USB adapter may help |

Sample-exact sync cannot be promised. In one room a small offset is heard as an echo.

### Ways to play the same music

1. **The system does it.** Windows 11 [Shared Audio](https://techcommunity.microsoft.com/blog/windowsosplatform/share-the-moment-listen-together-with-shared-audio/4522401):
   two Bluetooth LE Audio devices on supported PCs, nothing for NullWave to do. Linux: a PipeWire or PulseAudio
   combined output; NullWave could list it like any device. Reports of
   [Bluetooth bandwidth and sync trouble](https://gitlab.freedesktop.org/pipewire/pipewire/-/issues/2401) remain.
2. **One player per device**, started together (as [vlc-sync-play](https://github.com/cardinalby/vlc-sync-play) does with
   VLC). Quick to try, but the players drift apart. A prototype only.
3. **Decode once, copy to every device**: LibVLC audio callbacks feeding one SDL3 stream per device (SDL3 is already a
   dependency), each with a delay slider and small speed corrections for drift. The real solution, and a large one: LibVLC
   no longer handles device, volume or mute on that path, so crossfade, volume and mute have to work there too.
   Whether the equalizer still applies with callbacks is unverified.

LibVLC has no built-in way to send one stream to several devices
([closest upstream ticket](https://code.videolan.org/videolan/vlc/-/issues/19984)).

### How it would fit NullWave

1. **Zones first** (different music): a "Play on another device" action on a playlist. One plain extra player with its own
   device, queue, volume and stop button. No crossfade, no scrobbling, media keys stay with the main player.
2. **Then a throwaway test** of way 3 with two devices, to hear the sync before any interface is designed.
3. **Then "Play on several devices"** in Settings > Audio: ticked devices, a delay slider each, a test click to line them
   up. Off by default; the normal path stays as it is.

Hidden until v0.7.0 or later. Needs real hardware to test.
