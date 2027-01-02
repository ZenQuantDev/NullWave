# Guide 08: Full-screen player

**State:** built on 26-Dec-2026, **hidden**. Design A, cover and lyrics (owner). [NEXT-FEATURES.md, part 8](../NEXT-FEATURES.md#8-full-screen-player).

**Open and unverified**
- Open: a choice of backgrounds.
- Not tried: an upright screen, a second screen, a real gamepad, 4K, reduced effects, the screen time-out, 30 minutes of memory use.
- **When shown to everyone:** add `KeyAction.NowPlaying` (default `F`, `Shortcut_NowPlaying`) with its `KeymapTests`, and `GUIDE.md`.

## What it does

A page over the whole window in full screen with cover, lyrics and controls (also shuffle, 10 s skips, repeat, and since 02-Jan-2027 mute and volume). Opened by a button on the player bar or the command palette; closed by Esc, F11, Alt+Enter or its button, which gives the window back its old state. Controls and pointer hide after 3 s without movement. Covers and songs fade; the sung lyric line glows. The screen stays on while it is open and music plays.

## Where the code is

- `Views/Controls/NowPlayingView.axaml`, `Views/MainWindow.NowPlaying.cs` (`OpenNowPlaying`, `CloseNowPlaying`)
- `Helpers/UI/NowPlayingLayout.cs` (form and cover size), `Helpers/UI/IdleHider.cs`, `Services/System/KeepAwake.cs`
- `ViewModels/Playback/LyricsViewModel.cs` (`IsShownElsewhere` loads lyrics without the side panel), `Views/Controls/LyricsView.axaml.cs` (`IsStage`)
- Tests `NowPlayingLayoutTests.cs`, `IdleHiderTests.cs`, `KeepAwakeTests.cs`, `LyricsTests.cs`

## Rules and reasons

- No keyboard shortcut while hidden: it would show in Help and occupy `F`.
- While it is open, only playback, volume and closing work from keyboard and gamepad; the layers below are hidden so Tab cannot reach them.
- After Tab or the gamepad moved the focus, the controls stay until a click.
- Always white on dark, also in the light theme. The soft background is a very small copy of the cover, stretched (cheaper than a blur).
- On the Minimal effects level (picked on battery) there is no motion and no background.

## Not built

A choice of designs, the queue on this page, a second window on another screen, visual effects.
