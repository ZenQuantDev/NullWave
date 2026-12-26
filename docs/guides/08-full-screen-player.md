# Guide 08: Full-screen player

> **For agentic workers:** REQUIRED SUB-SKILL: superpowers:subagent-driven-development or superpowers:executing-plans, task by task. Read [the shared rules](README.md) first; they are part of every task.

**Corrections of 26-Dec-2026** (they win over the text below; why: [PLAN-0.7.2.md](../PLAN-0.7.2.md)):

- Design **A** (owner). No first step with pictures.
- **No `KeyAction` while the feature is hidden:** it would show in Help and occupy `F`. Only a button and a palette entry, both with `ShowFutureFeatures`. When it is shown to everyone: add `KeyAction.NowPlaying`, default `F`, `Shortcut_NowPlaying`, and the tests of Task 2.
- F11 and Alt+Enter close the page as Esc does.
- The page keeps the window state it found, `Maximized` too, in its own field, not in `_lastNonFullscreenState`.

**Built on 26-Dec-2026, hidden.** Differences from the text below: `Views/MainWindow.NowPlaying.cs` opens and closes it, and the page is made new each time. The layers below are hidden (`MainLayer.IsVisible`), not disabled: Tab cannot reach them and nothing is drawn. `NowPlayingLayout` (with tests) decides form and cover size. Covers do not go through `BitmapCacheService`: it counts pictures, not megabytes. `LyricsView.IsStage` in place of `ShowHeader`: only the lines, white, in the view's `FontSize`. The gamepad needed no code: Back sends Escape. No `IdleHider.SetHeld` for menus: the page has none.

**Goal:** A page only for the playing song, over the whole screen, for a TV, a second screen or the sofa.

**Architecture:** `NowPlayingView` is one more layer in `RootPanel` of the main window, above everything but toasts and the gamepad hints. It uses the player's and the lyrics' view models that exist, so nothing is loaded or played twice.

**Tech Stack:** Avalonia 12. No new package, no network.

**Spec:** [NEXT-FEATURES.md, part 8](../NEXT-FEATURES.md#8-full-screen-player). **Default until the owner answers:** design A.

## Constraints of this feature

- The main window keeps its look. F11 and Alt+Enter keep their meaning.
- Controls and pointer disappear after 3 s without movement, never while a control has the keyboard focus.
- Closing gives the window back the state it had: normal, maximized or already full screen.
- Reduced effects (`EffectsTierResolver.Shared.Current == EffectsTier.Minimal`): no blur, no movement.

## Review Focus

1. Lyrics load only while the side panel is open: here they must load without opening it. (Task 1)
2. The window was already full screen (F11) when the page opened: Esc must not leave full screen. (Task 2)
3. Esc also clears the search and closes menus: the page must get it first. (Task 2)
4. The song ends and nothing follows, or radio without a cover plays. (Task 3)
5. A cover of 480 x 360 on a 4K screen. (Task 3)

## First step: the design

- [ ] Three still pictures (A, B, C from the design) with one of the owner's covers, dark and light, at 1920 x 1080. The owner picks. The tasks below are for A. **For B:** the lyrics take the whole width, the cover is only the blurred back. **For C:** no lyrics, clock at the side, back = wallpaper or scene. Everything outside Task 3 stays the same.

---

### Task 1: Lyrics load for a second place

**Files:** Modify `ViewModels/Playback/LyricsViewModel.cs`; Test `tests/NullWave.Tests/LyricsTests.cs`

**Interfaces, produced:** `bool IsShownElsewhere { get; set; }`; private `bool Wanted => IsOpen || IsShownElsewhere`

- [ ] **Step 1: Failing tests** (in the class `LyricsPanelTests` of that file, made like the ones there)

| Test | Checks |
|---|---|
| `Lyrics_load_for_the_full_screen_page_without_opening_the_panel` | set the flag, set a track: state `Lines`, `IsOpen` is false |
| `The_line_moves_for_the_full_screen_page` | `SetPosition` changes `CurrentIndex` |
| `Closing_both_stops_loading` | both false: a new track is not asked for |

- [ ] **Step 2: Implement.** The four places that ask `IsOpen` (track change, `RefreshIfNoSource`, `SetPosition`, and the setter's load) ask `Wanted`. Loading starts only when `Wanted` goes from false to true. `IsOpen` alone still moves the right panel.
- [ ] **Step 3:** `--filter "FullyQualifiedName~LyricsPanelTests|FullyQualifiedName~LyricsServiceTests"`. Expected: all pass.

---

### Task 2: Opening, closing, keys, gamepad

**Files:** Create `Views/Controls/NowPlayingView.axaml(.cs)`; Modify `Views/MainWindow.axaml` (after the `DockPanel`, before `ToastOverlayView`), `Views/MainWindow.axaml.cs`, `Helpers/UI/Keymap.cs` (`KeyAction`, `Defaults`), `Views/GamepadRouter.cs`, `Views/Controls/MiniPlayerView.axaml` (one button), both `Locales`; Test `KeymapTests`, `GamepadRouterTests`

**Interfaces, produced:** `KeyAction.NowPlaying`, default key `F` in the main window (check in `KeymapTests` that it is free and that it does not fire while a text box has the focus); on `MainWindow`: `void OpenNowPlaying()`, `void CloseNowPlaying()`, `bool IsNowPlayingOpen`

- [ ] **Step 1: Failing tests:** the new shortcut has a default, a text and no conflict; Back on the gamepad with the page open calls close and not Escape.
- [ ] **Step 2: Implement.**
  - Opening: remember `WindowState`, set `FullScreen`, show the layer, `Lyrics.IsShownElsewhere = true`, move the focus to play/pause. Closing: the reverse, focus back to where it was.
  - The view is created at the first opening, not at the start.
  - In the key handler the open page comes first: Esc closes it, before `ClearSearch`. Space, arrows, next and previous go on working through `RunShortcut`.
  - `GamepadRouter.Apply` Back and `Move`: while the page is open they stay inside it.
  - The layers below get `IsEnabled="False"` while it is open, so Tab cannot reach them.
- [ ] **Step 3:** By hand: open from normal, maximized and F11, close with Esc, F, the button and the gamepad. The window is as before, also on a second screen.

---

### Task 3: The page (design A)

**Files:** `NowPlayingView.axaml(.cs)`

- [ ] **Layout.**

| Window | Cover | Lyrics |
|---|---|---|
| wide, with lyrics | left, half of the width, at most 60 % of the height | right |
| wide, without lyrics, or radio | middle | none |
| narrower than 900 or upright | top, at most 40 % of the height | below |

  Set as style classes on the root in the code-behind (`SizeChanged`), as other adaptive views do.
- [ ] **Cover:** `AsyncImage.SourcePath="{Binding Player.AlbumArtPath}"`, at most twice its own size in pixels; behind everything the same picture, blurred and darkened (small decode, `DecodeWidth` 64, so the blur costs little). No cover: the placeholder of `MiniPlayerView` (`ArtPlaceholderKind`).
- [ ] **Text over the back:** a dark layer of at least 60 %, so white text keeps 4.5:1 on a white cover, also in the light theme.
- [ ] **Lyrics:** `LyricsView` itself with the class `large` and without its header row (one new property `ShowHeader`, default true). Do not copy it.
- [ ] **Controls:** `WaveSeekBar`, times, previous, play/pause, next, close; same bindings as `MiniPlayerView`. At least 44 x 44. Names for screen readers.
- [ ] **OLED:** `PixelShiftBehavior.IsEnabled="True"` on the content.
- [ ] **By eye:** 1280 x 720, 1366 x 768, 1920 x 1080, 3440 x 1440, upright, Windows text size 150 %, light, dark, black, Russian, very long title, radio, audiobook, no song.

---

### Task 4: Hiding the controls and keeping the screen on

**Files:** Create `Helpers/UI/IdleHider.cs`; Modify `Services/System/KeepAwake.cs`, `NowPlayingView.axaml.cs`; Test `tests/NullWave.Tests/IdleHiderTests.cs`, `KeepAwakeTests.cs`

**Interfaces, produced:**

- `IdleHider(TimeProvider clock, TimeSpan delay)`: `void Moved()`, `void SetHeld(bool held)` (a control has the keyboard focus, or a menu is open), `bool Hidden`, `event Action? Changed`
- `KeepAwake`: constructor for tests `internal KeepAwake(Action<bool, bool> apply)` (system, screen); `void Update(bool enabled, PlaybackState state, bool screen = false)`

- [ ] **Step 1: Failing tests**

```csharp
[Fact] public void The_screen_stays_on_only_while_the_page_is_open_and_music_plays()
{
    var calls = new List<(bool, bool)>();
    var awake = new KeepAwake((system, screen) => calls.Add((system, screen)));
    awake.Update(false, PlaybackState.Playing);                 // switch off, page closed
    awake.Update(false, PlaybackState.Playing, screen: true);   // page open
    awake.Update(false, PlaybackState.Paused, screen: true);
    awake.Update(true, PlaybackState.Playing);                  // only the existing switch
    Assert.Equal([(true, true), (false, false), (true, false)], calls);
}
```

`IdleHider`: hidden after 3 s, not at 2.9 s; movement shows it again; held: never hidden; released: 3 s from then. A pointer that moved less than 3 px does not count (a table shakes).

- [ ] **Step 2: Implement.** The existing test gets the new constructor form. Windows: add `ES_DISPLAY_REQUIRED` (0x2). Linux: `org.freedesktop.ScreenSaver.Inhibit`, which is used today, already keeps the screen on; `screen` changes nothing there.
- [ ] **Step 3:** By hand: the screen's time-out at 1 minute, page open and playing for 3 minutes, then paused.

---

### Task 5: Texts, documents, full check

| Key | English | Russian |
|---|---|---|
| `Player_NowPlaying` | Full-screen player | Плеер на весь экран |
| `Shortcut_NowPlaying` | Full-screen player | Плеер на весь экран |
| `NowPlaying_Close` | Close | Закрыть |

- [ ] Command palette: `PaletteActions`. `GUIDE.md`, `NEXT-FEATURES.md`.
- [ ] Memory and processor for 30 minutes with the page open: no growth, about the same use as the main window.
- [ ] [The checks at the end](README.md#checks-at-the-end-of-every-feature). Proposed commit: `feat: full-screen player with cover and lyrics`

## Not in this plan

Choosing between designs in the settings, the queue on this page, a second window on another screen, visual effects that move with the music.
