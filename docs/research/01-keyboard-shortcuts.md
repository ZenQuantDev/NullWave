# Keyboard-only navigation and shortcuts (research)

Snapshot: 6-Dec-2026, branch `dev/v0.6.6`. Read-only audit of the code plus web research. Nothing in the application
was changed. Items marked **(unverified)** were not confirmed against a primary source or by running the app.

## Decision

Approved in [DECISIONS.md](DECISIONS.md), item D1 (Phase 1):

- Single-letter shortcuts (`N`, `P`, `M`) stay on by default.
- A global switch turns single-letter shortcuts off (WCAG 2.1.4, section 3.4).
- A user-editable `keymap.json` (section 5) holds the bindings. Phase 1 also adds the Help tab listing of all shortcuts.

Section 4 is the proposed keymap and follows this decision. Open question 7 in DECISIONS.md (key-to-code mapping) is still open.

## 1. Current state

Bottom line: NullWave has a small set of window-level keys in one handler. Playback has keys, but there are no
global media keys, no keyboard reorder in the queue, no library-tab or settings-tab keys, and the Help tab lists only
part of what exists. Nothing is remappable.

### 1.1 Where keys are handled

| File (lines) | Scope | What it binds |
|---|---|---|
| `Views/MainWindow.axaml.cs:282-325` (`OnKeyDown`, wired at `Views/MainWindow.axaml:18`) | Main window, bubbling | `Esc` clears global search when it has focus. `Ctrl+L` focuses and selects search. `Alt` (either side) or `F10` toggles the menu bar. `Ctrl+B` collapses the sidebar. `F11` or `Alt+Enter` toggles fullscreen. `F3` toggles the perf overlay. Then, unless focus is in a text input (`IsWithinTextInput`): `Space` play/pause, `Left`/`Right` seek, `M` mute, `N` next, `P` previous. |
| `Views/SettingsWindow.axaml.cs:45-48` | Settings window | `F3` only. |
| `Views/ProfileWindow.axaml:51-54` and `Views/ProfileWindow.axaml.cs:57-69` | Profile window | `KeyBinding` `Ctrl+S` (manual save) and `Ctrl+E` (copy share string). Code-behind `F3`, `Esc`. |
| `Views/OnboardingWindow.axaml.cs:189-199` | Onboarding | `Enter` (next), `Escape` (back, not on the last step). |
| `Views/Dialogs` `CreateFolderDialog.axaml.cs:19-22`, `CreatePlaylistDialog.axaml.cs:19-22` | Dialogs | `Enter` confirms, `Esc` cancels. These are the only confirm/cancel keys found. |
| `Views/Controls/TrackListView.axaml.cs:196-210` | Library list | `Delete` removes the selected track(s), or calls bulk remove when several are selected. Skipped when focus is in a text input. |
| `Views/Controls/QueueView.axaml.cs:54-61` | Queue list | `Delete` removes the selected queue entry. Reorder exists only as drag and drop (`OnQueueItemDrop`, lines 86-95). |
| `Views/FileBrowserView.axaml.cs:132-175` | File browser | `Enter` opens, `F5` refreshes, `Alt+Up` goes up one folder. Path editor: `Enter` commits, `Esc` cancels. |
| `Views/Menus/TrackMenu.cs:86-87`, `Views/Controls/QueueView.axaml.cs:50` | Context menus | Show the text `Del` as a label only. No `InputGesture` or `HotKey` is attached, so the menu item does not fire from the key. |

Searches with no hits in `*.cs` and `*.axaml` (whole repo, excluding `bin`): `RegisterHotKey`, `GlobalHotKey`,
`NHotkey`, `SystemMediaTransport`, `Tmds.DBus`, `MPRIS`, `MediaPlayPause`, `VolumeUp`, `HotKeyManager`, `AccessKey`.
The only `KeyBinding` elements are the two in `ProfileWindow.axaml`.

Media keys and SMTC are on the roadmap, not built: `docs/AUDIO-ROADMAP.md:66,90` (Windows SMTC via WinRT interop,
Linux MPRIS via Tmds.DBus, "planned for v0.7.0") and `ROADMAP.md:32,586`.

### 1.2 What the Help tab tells users

`Views/Settings/HelpTab.axaml:103-132` shows six entries: Space, N / P, arrows (seek), M, Ctrl+B, Alt (menu bar).
Labels come from `Helpers/Localization/Locales.cs:225-231` and `Locales.ru.cs:205-211` (English and Russian only).

Not listed although they work: `Ctrl+L`, `F10`, `F11`, `Alt+Enter`, `F3`, `Delete`, `Ctrl+S` / `Ctrl+E` (profile),
`Enter` / `Esc` in dialogs, `Alt+Up` in the file browser.

### 1.3 Framework

- `Directory.Packages.props:9-12`: Avalonia 12.1.4, Avalonia.Desktop, Fluent theme 12.1.4. The user's "Avalonia 12" is confirmed.
- Key handling uses bubbling `KeyDown` on the window. Child controls see keys first. A child that sets `Handled`
  stops the window handler. This is a risk for `Space` and arrow keys on focused buttons or lists. **(unverified:
  whether `Button` and `ListBox` consume `Space` and arrows before the window sees them. Needs a manual test.)**

### 1.4 Focus and tab order

- I did not inspect `TabIndex`, `IsTabStop`, `Focusable`, or `FocusAdorner` usage in detail. They appeared in a count
  search (for example `Themes/ControlStyles.axaml`, `Views/CreatePlaylistDialog.axaml`) but I did not read those hits.
  **(unverified)**
- No `AccessKey` (mnemonic) use was found, so Alt+letter menu access is absent.
- `Esc` clears search only when `GlobalSearchBox` is focused (`MainWindow.axaml.cs:286`). Elsewhere `Esc` does nothing.
- No code moves focus between the sidebar, the list, and the player. Keyboard users rely on Tab order alone.

## 2. Gaps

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

## 3. Conventions

### 3.1 Desktop players and power-user apps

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

### 3.2 Media keys

- **Windows SMTC.** [Microsoft Learn](https://learn.microsoft.com/en-us/uwp/api/windows.media.systemmediatransportcontrols) states that UWP apps using `MediaPlayer`
  are integrated with SMTC automatically. Desktop apps that do not use `MediaPlayer` must get an SMTC instance
  themselves and listen for `ButtonPressed`, `PlaybackPositionChangeRequested`, and related events. The page does not
  cover the desktop interop route (`GetForWindow` via `ISystemMediaTransportControlsInterop`) **(unverified; from prior knowledge)**.
  Inference: NullWave uses LibVLCSharp, not `Windows.Media.Playback.MediaPlayer`, so it gets no automatic SMTC.
- **Linux MPRIS.** The MPRIS spec page at `specifications.freedesktop.org/mpris` returned 404 in this pass. The
  `org.mpris.MediaPlayer2.Player` methods (`PlayPause`, `Next`, `Previous`, `Seek`, `Volume`) are from prior knowledge **(unverified)**.
- Hardware media keys are not global shortcuts. They go to the app that owns the SMTC session, so SMTC is the path.
  No `RegisterHotKey` is needed for them **(inference)**.

### 3.3 Global hotkeys (Windows)

From [RegisterHotKey](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-registerhotkey):

- Modifiers are `MOD_ALT`, `MOD_CONTROL`, `MOD_SHIFT`, `MOD_WIN`, plus `MOD_NOREPEAT` (Vista and later).
- `WM_HOTKEY` goes to the window or thread that registered the key.
- Registration fails if the combination is already registered by another app.
- Combinations with the Windows key are reserved for the OS.
- `F12` is reserved for the debugger and should not be registered.
- Default OS keys such as `PrintScreen` can be overridden while one of the app's windows is in the foreground.

Recommendation: do not ship any global hotkeys by default. A user who wants "play/pause from any app" can opt in,
and the default should only use SMTC (see section 3.2).

### 3.4 Accessibility: WCAG 2.1.4 Character Key Shortcuts (Level A)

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

### 3.5 Layout and reserved keys

- On Windows, AltGr is delivered as `Ctrl+Alt`. A `Ctrl+Alt+<letter>` binding can fire when a user types a character
  on AltGr layouts (Polish, German, Hungarian). Avoid `Ctrl+Alt` bindings. **(known behaviour; not sourced in this pass)**
- `F10` and `Alt` are menu keys on Windows. `F1` is help. `F3`, `F5`, `F11` are app-defined in Explorer and browsers.
- Browser and OS reserved keys (`Ctrl+N`, `Ctrl+W`, `Ctrl+Tab` in some hosts) are avoided by the proposed keymap where
  possible. **(unverified against all platforms)**

### 3.6 Cheat-sheet and palette UX

- "Press `?` or `F1`" opens a cheat sheet. VS Code uses `Help > Keyboard Shortcut Reference` for the same purpose.
  Recommendation: `F1` (no conflict in NullWave), and the cheat sheet is generated from the same keymap table, so it
  cannot drift.
- Command palette: `Ctrl+Shift+P` is the VS Code choice on Windows and Linux (sourced). Sublime and Raycast were not checked.
  Decided (2026-12-11): NullWave uses `Ctrl+K` for search; the R6 palette takes the same key.

## 4. Proposed keymap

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

## 5. Settings and storage design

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

## 6. Open questions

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

## 7. Sources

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
