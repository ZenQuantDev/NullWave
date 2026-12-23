# Plans: audio, wallpaper, scenes, settings, P2P

> Merged from separate files on 14-Dec-2026. Contents:

- [Audio system: what exists and the v0.6.6 plan](#audio-system-what-exists-and-the-v066-plan)
- [Wallpaper system: what exists and the v0.6.6 plan](#wallpaper-system-what-exists-and-the-v066-plan)
- [Scenes as data](#scenes-as-data)
- [Settings cleanup plan (v0.6.6)](#settings-cleanup-plan-v066)
- [P2P research (v0.6.6)](#p2p-research-v066)

---

## Audio system: what exists and the v0.6.6 plan

How NullWave plays sound: the engine, transitions, the audiobook and radio extras, and what an
"expanded audio system" can add. This doc records what is shipped (v0.6.5), the gaps, and an
ordered plan. It replaces the "Equalizer and normalization" row in MASTER-GUIDE §6 and the
"Advanced Audio" item in ROADMAP Phase 29.

---

### 1. What is done

#### 1.1 Engine (`Services/Audio/PlaybackService.cs`, 845 lines)

- **LibVLC** through LibVLCSharp, with a bundled, plugin-pruned VLC on Windows (system VLC on
  Linux). It starts lazily after the first frame (`WarmUpAsync`, `EnsureReady`); if VLC is
  missing, `EngineError` explains why and the UI stays usable.
- Options: `--no-video --quiet`, and `--aout=directsound --file-caching=200` on Windows. VLC's default output on
  Windows is WASAPI; DirectSound was picked in `d4a940a` along with the dual-player crossfade.
- **Two long-lived `MediaPlayer`s** (active + standby) that swap roles on crossfade.
  Transitions are generation-guarded, and native disposal is delayed (fixes a PipeWire segfault
  on Linux).
- Volume is VLC's 0–100 linear scale, applied to both players during a crossfade.
- Events: position, state, track finished, duration discovered, buffering, stream failed,
  playback failed, radio metadata.
- `CanOpenLocal` checks a file before playing, so a missing or unreadable file fails cleanly.

#### 1.2 Transitions

- **Fade on pause/resume**: on by default, 300 ms (`FadeAndPauseAsync`, `FadeAndResumeAsync`).
- **Crossfade**: off by default, 1–12 s (`CrossfadeToAsync`). It fades in 32 ms steps with a
  quadratic curve. Fade out is `1 − p²` and fade in is `p²`, so the summed amplitude stays
  constant, but the sum of power dips by about 3 dB mid-fade. Equal-power curves avoid that
  dip (A4).

#### 1.3 Queue and navigation (`PlaybackNavigator.cs`)

- Sequential, shuffle (with its own history), repeat. The queue can be locked, and queue entries
  are removed exactly.
- Audiobook chapter next/previous.

#### 1.4 Audiobooks and radio

- Audiobooks: playback speed (saved as `AudiobookPlaybackRate`; VLC keeps the pitch), resume
  from position, chapter navigation. Music always plays at 1.0×.
- Sleep timer: 15–60 min, or "end of chapter", with a 1.5 s fade-out.
- Radio: ICY now-playing metadata, `RadioStreamHealer` re-resolves dead streams, and the curated
  catalog plus the Radio Browser plugin supply stations.

#### 1.5 Settings → Audio

Download format and quality, concurrent downloads, fade on pause, crossfade. There are no
playback-sound settings beyond these.

#### 1.6 Tests

`PlaybackServiceLazyInitTests`, `PlaybackNavigatorSequentialTests`,
`PlaybackNavigatorShuffleTests`, `RadioStreamHealerTests`, `RadioBrowserParseTests`. The
crossfade timing and fade curves have no unit tests: they live inside `PlaybackService` and
need the native players.

#### 1.7 Known gaps (checked 2026-12-10)

Built in v0.6.6 since this list was first written: equalizer, ReplayGain, output-device choice, mono, equal-power
crossfade, OS media keys (SMTC and MPRIS) and lyrics.

Still missing:
- Near-gapless: built 14-Dec (starts the next track 0.4 s early), hidden; listened to by the maintainer 19-Dec: most of it works.
- Loudness scanner for files without ReplayGain tags: built 14-Dec (`LoudnessScanner`), hidden; listened to by the maintainer 19-Dec: most of it works.
- No visualizer and no audio level available to the UI (blocks wallpaper W13).
- No balance control.

---

### 2. What can be implemented

Ordered by value for effort. S ≈ an evening, M ≈ a weekend, L ≈ a week+. "VLC" means LibVLC
already provides the feature and the work is mostly settings and UI.

| # | Feature | How | Size |
|---|---|---|---|
| A1 | **10-band equalizer + presets** | VLC: `LibVLCSharp.Shared.Equalizer` (18 built-in presets, preamp, 10 bands), `MediaPlayer.SetEqualizer` on both players | M |
| A2 | **ReplayGain / loudness normalization** | VLC: `--audio-replay-gain-mode=track|album`, `--audio-replay-gain-preamp`, `--audio-replay-gain-default` read RG tags. For untagged downloads, compute loudness once with ffmpeg `loudnorm`/`ebur128` (ffmpeg is already found for yt-dlp) and store it per track | M (tags) + M (analysis) |
| A3 | **Output device picker** | VLC: `MediaPlayer.AudioOutputDeviceEnum`, `SetOutputDevice` on both players; remember by device id and fall back to the default when it is gone | S–M |
| A4 | **Equal-power crossfade + curve test** | Pull the curve into a pure `FadeCurve` helper (`cos`/`sin` of `p·π/2`), unit-test it | S |
| A5 | **Smart crossfade** | Skip crossfade inside an album (same album and consecutive track numbers) and for audiobooks; optional silence trim from the ffmpeg analysis | S–M |
| A6 | **Gapless (near-gapless)** | Preload the next track in the standby player and start it from the `EndReached` look-ahead (about 50 ms before the end); true sample-accurate gapless is impossible with two separate VLC players | M |
| A7 | **Mono, balance** | VLC: `--audio-filter=` `mono`; balance through channel mixing (or the stereo-widen filter at a negative setting). Both need a player restart, so apply them between tracks. **Add `libmono_plugin.dll` (and `libremap_plugin.dll` for balance) to the `audio_filter` whitelist in `build-release.ps1`**: the bundled VLC prunes them today | S |
| A8 | **Level/spectrum tap** (for a visualizer and wallpaper W13) | Option 1: precompute a loudness envelope and waveform per track with ffmpeg (offline, cheap, also gives the waveform seek bar from MASTER-GUIDE §6). Option 2: VLC `SetAudioCallbacks` gives PCM but replaces the output, so it needs our own output (NAudio/OpenAL); too big for now. **Go with option 1** | M |
| A9 | **Waveform seek bar** | Uses A8's peaks; drawn in the seek bar | S (after A8) |
| A10 | **Media keys + OS now-playing** (SMTC/MPRIS) | Windows: `Windows.Media.SystemMediaTransportControls` through WinRT interop; Linux: MPRIS over D-Bus (Tmds.DBus). Already planned for v0.7.0; could be pulled forward, since it is the most common complaint about desktop players | M–L |
| A11 | **Playback speed for music + pitch** | VLC keeps pitch by default (scaletempo); expose 0.5–2× for music too, and add a "Nightcore" toggle that changes the pitch with the speed (`--no-audio-time-stretch`) | S |
| A12 | **Per-track volume / gain offset** | Stored per track and applied on top of A2; a context-menu entry | S (after A2) |
| A13 | **Output: WASAPI exclusive / bit-perfect** | VLC `--aout=wasapi --wasapi-exclusive`(?); it cannot be combined with EQ/RG/crossfade and is hard to support. **Not recommended** before 1.0 | L |
| A14 | **DSP plugins** | An `IAudioEffect` plugin kind needs a PCM path we own (see A8 option 2). **Not before an out-of-process host** | L |

---

### 3. v0.6.6 plan, step by step

Each step lands with tests, docs (CHANGELOG, this file, README features) and EN/RU strings.

**Status (2026-12-08):**
- **Step 1 is done.** `FadeCurve.Ease`; crossfades use equal power and pause fades stay quadratic.
- **Step 2 is done.** `AudioSettings` presets are NullWave's own dB values, not VLC preset indexes.
  - The equalizer is applied live on both players and kept for a player that starts later.
  - Settings → Audio → Sound has the controls.
  - The optional EQ button in the full player is not built.
- **Step 3, phase 1, is done.** The default is **Track**. VLC would play untagged files at −7 dB, so their gain is set to 0 dB. While audio settings are held back, ReplayGain stays off.
  - It is a start option, so changes apply at the next app start, and the setting says so.
  - `ReplayGainFallbackDb` is not added; untagged files play unchanged.
  - Phase 2 (the loudness scanner) was built 14-Dec.
- **Step 4 is mostly done.**
  - Devices are listed with a refresh button, and the device applies live on both players.
  - A saved device that is gone stays in the list as "Saved device (not connected)" rather than showing a toast.
  - The WASAPI evaluation is not done.
- **Step 5 is partly done.**
  - The smart crossfade rule is `AudioSettings.ContinuesAlbum`: no crossfade into the next track of the same album. Audiobooks and radio were already skipped.
  - Near-gapless was built 14-Dec as an early start of the next track (not a standby-player preload).
- **Step 6 is half done.**
  - Mono is set live through the player's stereo mode (libvlc channel 7), checked on every position update. The `mono` audio filter was dropped: VLC 3 never loads it inside a media player (found on Fedora, 2026-12-11), so `libmono_plugin.dll` is no longer needed.
  - The equalizer stays loaded and neutral when off (flat, VLC's +12 dB preamp), because changing the audio-filter list restarts the output and cuts about half a second. The preamp sent to VLC is the shown preamp plus 12 dB.
  - **Balance is dropped.** VLC 3 has no balance filter. Faking one with `remap`/stereo-widen would change the sound rather than pan it, so we don't ship a slider that misbehaves.

#### Step 1 — Clean base (S): A4

- Move the fade math into `Services/Audio/FadeCurve.cs` (`Gain(progress, fadingIn)`); add an
  equal-power option and make it the crossfade default (keep quadratic for pause fades, which
  sound right).
- Tests: endpoints 0/1, monotonic, `out² + in² ≈ 1` at every step.

#### Step 2 — Equalizer (M): A1

- Prefs: `EqualizerEnabled`, `EqualizerPreset` (VLC preset index or `Custom`),
  `EqualizerPreamp`, `EqualizerBands` (10 floats, −20…+20 dB).
- `PlaybackService.ApplyEqualizer(settings)` builds one `Equalizer`, sets it on **both** players
  (so crossfades keep the sound), and is re-applied when a player is re-created.
- UI: Settings → Audio → "Sound" section: toggle, preset ComboBox (localized names), 10 vertical
  sliders with live update, and a Reset button. Optionally a small EQ button in the full player.
- Tests: preset → bands mapping, clamping, prefs round-trip; engine fake receives the
  equalizer on both players.

#### Step 3 — Volume leveling (M): A2

- Prefs: `ReplayGainMode` Off / Track / Album (default Track), `ReplayGainPreamp` (−6…+6 dB),
  `ReplayGainFallbackDb` for untagged files.
- Apply through LibVLC start options. They are global, so changing them needs an engine restart:
  restart only between tracks, or tell the user "applies from the next track".
- Phase 2 (can slip): background `LoudnessScanner` (ffmpeg `ebur128`, low priority, one at a
  time, pauses during playback on the Minimal tier) writes `TrackGainDb` to the DB (migration)
  and sets it per media with `:audio-replay-gain-default` or by volume offset. This fixes loud
  vs quiet YouTube downloads, the most common mismatch in a downloaded library.
- Tests: option builder per mode; scanner output parser on a captured ffmpeg log.

#### Step 4 — Output device (S–M): A3

- Enumerate devices on open of Settings → Audio and on `AudioDevice` change events; ComboBox
  with "System default" first. Save the device id; at start, if it is missing, fall back to the
  default and show a one-time toast.
- `--aout=directsound` stays (measured 22-Dec-2026): `mmdevice` (WASAPI) and `waveout` play to the end, but both players
  then share one volume, which breaks the crossfade. DirectSound drops the end of a song, as long as the file buffer:
  1000 ms (default) 1.04-1.09 s, 300 ms 0.35-0.39, 200 ms 0.25-0.29, 100 ms 0.15-0.19, 0 ms 0.05-0.10. Under full CPU
  load 200 ms had no more timing warnings than 1000 ms; 0 ms had four times as many. So: 200 ms.
- Tests: fallback logic with a fake device list.

#### Step 5 — Smoother albums (S–M): A5, A6

- Smart crossfade rule as a pure function (`ShouldCrossfade(current, next, prefs)`) with tests.
- Near-gapless: when crossfade is off or skipped, preload the next file in the standby player
  around 2 s before the end and swap on `EndReached`; measure the remaining gap and record it
  here.

#### Step 6 — Accessibility (S): A7

- Mono toggle and balance slider in Settings → Audio; applied between tracks; explained in the
  setting text. Whitelist the needed VLC filter DLLs first (see A7) and extend the release
  script's must-survive check so a later prune cannot drop them silently.

#### Later (v0.7+)

A8 loudness envelope/waveform (with A9 waveform seek bar and wallpaper W13), A10 media keys and
OS now-playing (already in the v0.7.0 plan; pull forward if launch feedback asks for it), A11
music speed/nightcore, A12 per-track gain. Not planned: A13 exclusive mode, A14 DSP plugins.

---

*Sources: `Services/Audio/PlaybackService.cs`, `Services/Audio/PlaybackNavigator.cs`,
`ViewModels/Playback/PlayerViewModel*.cs`, `Views/Settings/AudioTab.axaml`,
`Models/Settings/Preferences.cs`, `Services/Download/DownloadService.cs` (ffmpeg detection),
ROADMAP phases 29–30, MASTER-GUIDE §6. Bundled VLC check (`build-release.ps1` whitelist): `equalizer`,
`gain`, `normvol`, `scaletempo`(`_pitch`), `wasapi`/`mmdevice`/`directsound` are kept; `mono` and
`remap` are pruned. ReplayGain is handled in VLC's audio output core (no plugin). WASAPI exclusive
(marked "?") is unverified.*

---

## Wallpaper system: what exists and the v0.6.6 plan

Background layer behind the whole app: Main, Settings and Profile windows. This document
records what is shipped (v0.6.5), the gaps, and an ordered plan. It replaces the "Wallpaper
parked items" row in MASTER-GUIDE §6 and the wallpaper part of `docs/archive/IDEAS.md`.

See also: [research 05 multi image wallpaper scenes 3 to 10 photos per scene](RESEARCH.md#research-05-multi-image-wallpaper-scenes-3-to-10-photos-per-scene) for the multi-image scene plan (themes, licensing, manifest, phases).

> **Status (v0.6.6, not yet released):** W1–W8 are built, with tests (`WallpaperRulesTests`, `WallpaperAppearanceTests`, `LookFileTests`).
> Known limits: a custom image over 5 MB is left out of an exported look (no re-encode); Auto's weather check needs a weather integration and a location.

---

### 1. What is done

#### 1.1 Styles

| Style | What it is | Source |
|---|---|---|
| **None** | Plain theme background | – |
| **AccentGlow** | Soft glow in the current accent colour | `WallpaperLayer.axaml` |
| **Scene** | 9 vector scenes drawn in XAML from the accent/duotone palette: aurora (default), horizon, spotlight, duotone, dusk, forest, seaside, bloom, abstract. 7 have a *lite* variant for the Minimal effects tier; spotlight and dusk are OLED-safe | `WallpaperScenes.cs`, `WallpaperLayer.axaml` |
| **BuiltIn** | 10 pictures shipped as assets (1600 px, about 3.8 MB together): Great Wave, Impression Sunrise, Starry Night over the Rhône, Fighting Temeraire, Earthrise (OLED-safe), four winter pictures (23-Dec-2026), and the exclusive Starry Night | `WallpaperBuiltIns.cs`, `Assets/Art/*` |
| **Custom** | Your own PNG/JPEG/WebP (format sniffed from the bytes, max 25 MB), copied into the art cache; older imports are pruned | `WallpaperImport.cs`, `WallpaperService.PruneWallpaperCache` |

#### 1.2 Controls (Settings → Appearance → Background Scenes)

- Opacity (percent), Softness 0–5 (= blur 0–50), Fit: Fill (cover) / Fit / Stretch.
- Gallery of scenes and built-ins, a status label ("Scene: Aurora"), a True Black warning for
  scenes that aren't OLED-safe.
- 4 appearance presets set the theme, accent, density, font, scene and opacity together
  (Oxeye Classic, Midnight OLED, Studio Light, Focus Minimal) (`ThemeService.AppearancePresets`).
- Easter egg: tapping the version number unlocks lore, a signature accent, then the exclusive
  Starry Night (`WallpaperBuiltIns.RewardFor`).

#### 1.3 Engine

- `WallpaperService` singleton, prefs are the source of truth, views bind with `x:Static`.
- Blur is baked at decode time: higher softness decodes a smaller image
  (`DecodeWidthForBlur`, 1920 px cap), so blur costs no GPU per frame.
- Decodes are debounced and generation-guarded, skip work when path and width are unchanged, and
  dispose old bitmaps after the swap.
- `WallpaperGuard`: falls back to None when the custom file is missing (one toast), validates
  scene/built-in ids, decides what a preset does with the wallpaper.
- `WallpaperChromeSync` sets a `wallpaper-active` class on each window so panels switch to
  translucent chrome with readability floors only while a wallpaper is visible.
- Effects tiers (`EffectsTier`: Minimal / Standard / Full): Minimal hides the animated scene
  layers. Full is reserved and unused.
- v0.6.5 fixes: "Clear thumbnails" no longer deletes the imported wallpaper; scenes follow
  accent colour changes.

#### 1.4 Tests

`WallpaperAppearanceTests`, `WallpaperBuiltInTests` (every built-in ships), `WallpaperSceneTests`,
`SceneDefinitionTests`, `CustomCoverTests` (cache cleanup keeps the wallpaper),
`PreferencesServiceTests`.

#### 1.5 Known gaps (checked 2026-12-10)

Built in v0.6.6 since this list was first written: recent images (8 kept), decode width from the window,
high-contrast handling, album art as background.

Still open:
- Scenes are hand-written XAML: adding one means editing `WallpaperLayer.axaml` and both locale files; users
  can't make their own.
- `EffectsTier.Full` exists but nothing uses it.

---

#### 1.6 Added in v0.6.6 (Phase 7, decision D3)

- Attribution manifest for the bundled paintings: `Assets/Wallpapers/manifest.json`; credit line under the Appearance controls, source URL in its tooltip.
- Painting rotation (`WallpaperRotation` preference, off by default): 1/5/15/60 minutes or on track change, gallery order, locked exclusive skipped, 800 ms crossfade (none at Minimal tier), skipped while minimized or hidden. This covers the built-ins part of W11.
- `WallpaperCatalog`: verified download core only. No catalog repository exists, so nothing is fetched. Still to do: catalog fetch and UI, cache cap, licence allow-list, signing.

---

### 2. What can be implemented

Ordered by value for effort. S ≈ an evening, M ≈ a weekend, L ≈ a week+.

| # | Feature | Why | Size |
|---|---|---|---|
| W1 | **Album-art background** (new style `NowPlaying`) | Most requested idea; the art cache and blurred decode already exist | M |
| W2 | **Album-art accent** (dominant colour of the playing track tints accent/scenes, optional) | Scenes are accent-driven, so they come alive with the music for free | S–M |
| W3 | **Wallpaper history** (keep the last 8 custom images, pick again) | Removes the "import again" friction | S |
| W4 | **Decode width from the window** (window width × DPI, capped at 3840) | Sharp on 1440p/4K; memory stays bounded | S |
| W5 | **High-contrast suppression** | Accessibility; Avalonia 12's `PlatformSettings.GetColorValues().ContrastPreference` may now provide the missing API (verify on Windows and Linux) | S |
| W6 | **Auto mode** (time of day / weather / system theme) | Uses OpenWeather and the scenes already present | M |
| W7 | **Readability guard, phase B** (sample image luminance, raise the scrim when text contrast would fall under 4.5:1) | Bright paintings at high opacity hurt readability | M |
| W8 | **Saved and shared looks** (`.nwlook` JSON: theme, accent, duotone, density, wallpaper settings, optional embedded image) | Users can back up and share setups; base for theme packs in the store | M |
| W9 | **Scenes as data** (JSON layers: gradients, blobs, stars, with accent tokens; rendered by one `SceneRenderer`) | New scenes without XAML edits; lets looks and plugins ship scenes | L |
| W10 | **Focal point** for Fill mode (drag to choose which part stays visible) | Portraits and off-centre art | S–M |
| W11 | **Slideshow** (folder or the built-ins, interval 5–60 min, cross-fade) | Variety without effort | M |
| W12 | **Full tier effects**: slow parallax and drift on scenes, live acrylic panels | Uses the reserved tier; off on battery and Minimal | M |
| W13 | **Audio-reactive scenes** (glow/brightness follows the music level) | Needs the level tap from AUDIO-ROADMAP A8; Full tier only | M (after A8) |
| W14 | **Per-page wallpaper** (e.g. playlist cover behind its playlist page) | Nice, not essential | M |

Not recommended: video/GIF wallpapers (CPU and battery cost on the i3 380M floor machine, and the
same effect is available with W12 at a fraction of the cost).

---

### 3. v0.6.6 plan, step by step

#### Step 1 — Quick wins (S each): W4, W3, W5

- **W4**: `WallpaperService` gets the target width from the largest open window
  (`Bounds.Width × RenderScaling`), rounded to 480 px steps to avoid re-decoding on every resize,
  capped at 3840. `DecodeWidthForBlur` takes it as input. Test: width math table.
- **W3**: keep up to 8 files `wallpaper-<hash>.<ext>` instead of one; prune oldest beyond 8.
  "Recent" row in the gallery with remove buttons. Prefs: `RecentWallpapers` list. Cache cleanup
  keeps all of them (extend `IsTrackArtCache` test).
- **W5**: read `ContrastPreference` at start and on `ColorValuesChanged`; when High, force
  `HasActiveWallpaper` false and show a one-line note in Appearance. Close the IDEAS.md item.

#### Step 2 — Album art becomes a wallpaper (M): W1

- New style `NowPlaying`. Source: the playing track's cached art (`AlbumArtService` cache path);
  fallback to the previous style when the track has none.
- Decode with the same blur/width path; swap with a 400 ms opacity cross-fade (two `Image`
  layers); throttle to one decode per track change; skip when the art path is unchanged.
- Radio: station logo, or keep the previous image.
- Reuse the same component for the Now Playing panel (`BlurredArtBackground`, ROADMAP 🔄) so
  there is one implementation.
- Tests: style normalization (no art → fallback), throttle, cache-key reuse.

#### Step 3 — Colour from the music (S–M): W2

- `ArtColorExtractor`: downsample the art to 32×32, quantize, pick the most saturated
  population-weighted colour, clamp lightness for contrast against the theme.
- Optional setting "Accent follows the music" (off by default); applies a temporary accent
  through `ThemeService` without overwriting the saved accent; reverts when playback stops.
- Tests: extractor on fixed images (pure function), revert on stop.

#### Step 4 — Readability and auto mode (M): W7, W6

- **W7**: after each decode, compute mean luminance and contrast against the theme's text colour
  on a 64×64 sample; raise the scrim opacity until contrast ≥ 4.5:1 (cap 85%). Pure function
  with table tests.
- **W6**: `Auto` style with rules: time of day (dawn → horizon, day → aurora, dusk → dusk,
  night → spotlight on OLED), optional weather overlay when OpenWeather is enabled (rain →
  seaside, clear → bloom). Evaluate every 15 min and on weather change; never during a manual
  preview.

#### Step 5 — Looks (M): W8

- `.nwlook` file (JSON, versioned): theme mode, accent, duotone pair, density, font scale,
  wallpaper style/scene/built-in id, opacity, softness, fit, optional custom image as base64
  (≤ 5 MB after re-encode).
- Settings → Appearance: Export look / Import look (import shows a preview and applies on
  confirm). Validate everything on import (unknown ids fall back, sizes capped).
- Later: looks become a store item type (PLUGIN-ROADMAP §2.3 "Themes").

#### Later (v0.7+)

W9 scenes as data (prerequisite for user/plugin scenes), W10 focal point, W11 slideshow, W12 Full
tier effects (with a MotionScale preference that respects OS reduce-motion), W13 audio-reactive
scenes (after AUDIO-ROADMAP A8), W14 per-page wallpaper.

---

*Sources: `Services/System/Wallpaper*.cs`, `Helpers/Theming/Wallpaper*.cs`,
`Views/Controls/WallpaperLayer.axaml`, `ViewModels/Settings/SettingsViewModel.Wallpaper.cs`,
`Services/System/ThemeService.cs`, `Models/Settings/EffectsTier.cs`, `docs/archive/IDEAS.md`,
MASTER-GUIDE §6, ROADMAP phases "Now Playing" and 28–29.*

---

## Scenes as data

A scene is a small JSON file. Put it in the `scenes` folder of the data folder (Settings > Appearance > "Open scenes folder"); it shows in the wallpaper gallery. A file that is wrong is skipped and logged.

```json
{ "id": "mine", "name": "My scene", "oledSafe": false, "background": "#05070D",
  "layers": [
    { "type": "gradient", "color": "accent", "color2": "accent2", "angle": 0, "opacity": 0.5 },
    { "type": "radial", "color": "accent", "x": 0.5, "y": 1.1, "size": 0.9, "opacity": 0.35 },
    { "type": "blobs", "color": "accent2", "count": 6, "size": 0.35, "seed": 3, "drift": 0.8, "reactive": 0.6, "full": true },
    { "type": "stars", "color": "#FFFFFF", "count": 140, "size": 1.4, "seed": 7, "drift": 0.3 }
  ] }
```

- `id`: 2-32 characters, lowercase letters, digits, `-` or `_`, starting with a letter. Must not match a built-in scene.
- Colours: `accent`, `accent2` (follow the theme) or `#RRGGBB` / `#AARRGGBB`.
- Layer types: `gradient`, `radial`, `blobs`, `stars`. At most 12 layers, 40 blobs, 400 stars, 64 KB a file.
- `full: true` draws that layer only when effects are not Minimal.
- `drift` (0..1) moves it slowly when "Slow scene motion" is on; `reactive` (0..1) makes its opacity follow the music level when "Scenes react to the music" is on. Both are off on Minimal effects (Auto effects picks that on battery) and while the window is minimized; motion is also off when Windows animations are off. New files show after you press "Open scenes folder" or pick a gallery filter.

---

## Settings cleanup plan (v0.6.6)

Status: done (committed on dev/v0.6.6). Kept as the record of why.
Design pages: plan https://claude.ai/artifact/QkPiHRSUtn7ibdqHb7ut8D, reviewed plan https://claude.ai/artifact/G6qoWdHVdpETn2yKuBEEJJ

### Done before this plan (uncommitted, verified)
- Plugin fixes + step 3b: 12 new bundled plugins (LM Studio, llama.cpp, Jan, KoboldCpp, AccuWeather, WeatherAPI, Open-Meteo, MET Norway, ListenBrainz, Libre.fm, MusicBrainz, Deezer). Only Open-Meteo and MusicBrainz on by default (`enabledByDefault`).
- Provider Routing moved from Integrations to General.
- Last check: build 0 warnings / 0 errors, `dotnet test tests/NullWave.Tests` 1009/1009.

### Findings (checked in code)
- `Preferences.AutoFetchMetadata` has no reader. Automatic lookups start in 4 places:
  - track added: `MainViewModel.Integration.cs` `Input.TrackAdded` -> `_enrichment.EnrichAsync`
  - playlist download: same file, `onTrackReady` -> `EnrichAsync`
  - startup: `StartPluginDependentWork` -> `BackfillAsync`, only when `AutoGenerateMoodPlaylist` is on (hidden coupling)
  - cover art: `DownloadService` -> `AlbumArtService.GetArtPathAsync` -> `TryLastFmAsync`
- Manual backfills: Maintenance "Clear thumbnails" and "Force metadata re-sync" (`MainViewModel.Maintenance.cs`).
- On-demand lookups (stay on): artist info in track details (`TrackDetailViewModel` ~393), pasted Last.fm URL (`MetadataService.FetchLastFmUrlAsync`).
- `UseLocalAI` is real: Mood Mix uses AI ranking vs tags only (`MainViewModel.Integration.cs:758`).
- Start/Stop AI button (`ToggleAIServiceAsync`) only sets a label and pauses the health ping.
- Concurrent downloads control in Audio, Downloads and onboarding (one pref).
- Scrobbling spread over: General switch (`ScrobbleToLastFm`, gates all scrobblers), Last.fm account block in API Keys, routing.
- Mislabels: "AI Metadata Cleaning" (`AutoCleanMetadata`, rule-based), Smart weather banner (OpenWeather only), `Settings_PageDesc_Audio` mentions scrobbling, Last.fm-only texts (Force re-sync, Help), Ollama-only Smart Features text, Download Model shown for backends that cannot pull.
- Other duplicates: backups in two Maintenance sections, data/logs folder + restore DB in Help and Maintenance, Experimental vs Force All (both only feed `ShowAdvancedFeatures`).

### Plan
1. Switch "Automatic online lookups" (same pref `AutoFetchMetadata`):
   - off: `EnrichAsync` returns early; `BackfillAsync(manual: false)` returns early; `TryLastFmAsync` skips.
   - Maintenance buttons call `BackfillAsync(manual: true)`.
   - startup backfill moved out of the Mood Mix branch; Mood Mix still starts after it.
   - switching on starts one backfill.
   - source thumbnails, embedded tags, on-demand lookups unaffected.
2. General tab card "Metadata and scrobbling": lookups switch, scrobbling switch, threshold, list of enabled scrobble services with status + Connect/Disconnect (Last.fm account block moved here from API Keys; keys stay in API Keys; ListenBrainz links to its token setting). Provider Routing right below. Existing styles: `section-label`, `settings-card`, `help-btn`, primary/ghost buttons.
3. "Use local inference" -> "Use AI for Mood Mix". Start/Stop -> "Check connection". Hide Download Model when the backend cannot pull.
4. Wording fixes listed above, EN + RU. Onboarding uses the same title/text.
5. Duplicates: remove concurrent downloads from Audio; merge backup sections; trim Help copies.
6. Docs: PRIVACY.md, ARCHITECTURE/tracker notes.

### Checks
- Before and after: build, `dotnet test tests/NullWave.Tests`, app run with scratch `NULLWAVE_HOME` and a log scan for ERR/WRN.
- New tests: off skips enrichment, on runs it, manual backfill runs either way; EN/RU locale test.

### Decisions (2026-12-06)
- Keep "Experimental features" in General; move "Force all features" to Dev Tools.
- Move Auto-play next and Skip penalty to Audio; Download on add to Downloads.
- App launch allowed for checks (scratch `NULLWAVE_HOME`).
- Work split: back-end gate + tests, settings UI + locales, then docs and a final review.

### Progress
- Item 1 (lookups gate): done by back-end agent. 5 new tests in `tests/NullWave.Tests/AutoFetchMetadataTests.cs`; build clean, 1014/1014.
- Items 2-5 (settings UI + locales): done. Build clean, 1014/1014, app start log clean. Stale strings fixed (weather help, experimental-hidden text, AI ready text). Start/Stop is now `CheckAIConnectionAsync`.
- Known small gaps: Download Model visibility refreshes only on AI status change (not on routing change); 16px empty gap in the scrobble card when no extra scrobbler is enabled.
- P2P research: done, see `docs/P2P-RESEARCH.md` (no network P2P code exists yet; identity, signed badges, share strings only).

### Next: dev tooling (approved 2026-12-06, in this order)
1. Headless view tests (Avalonia.Headless.XUnit): render every settings tab, fail on binding errors.
2. `--dev`: route Avalonia binding errors to the Serilog log so log scans catch them.
3. Dev control channel, only with `--dev`/`NULLWAVE_DEV=1`: current-user-only named pipe, JSON commands: state, navigate, get/set_setting (no secrets), import_url, play/pause/next/seek, search/list_tracks, invoke (command by name), click/scroll (AutomationId), screenshot (PNG), logs, wait_idle. Destructive commands only with a scratch NULLWAVE_HOME.
4. Startup flags: `--home <dir>`, `--page <Page[/Tab]>`, `--seed N`, `--screenshot <png> --exit`.
5. `tools/NullWave.DevMcp`: stdio MCP server (ModelContextProtocol C# SDK) forwarding to the pipe; dev-only, not shipped.

### Dev tooling progress (2026-12-06)
- Items 1-2 done: `tests/NullWave.Tests/SettingsViewBindingTests.cs` (15 tests, headless, every settings tab + onboarding); `Helpers/Logging/AvaloniaBindingLogSink.cs` logs `[Binding]` warnings in dev mode (verified live; LogToTrace does not replace it).
- Items 3-4 done: `Services/DevControl/*`, `Helpers/DevMode.cs`, `docs/DEV-CONTROL.md`, 24 tests. Live-tested: all commands, `--home/--page/--seed/--screenshot/--exit`. Build clean, 1053/1053.
- Item 5 done: `tools/NullWave.DevMcp` (ModelContextProtocol 2.4.1, 26 tools incl. `launch`), `tests/NullWave.Tests/DevMcpPipeClientTests.cs` (4 tests). Live-tested over stdio MCP. Docs: `docs/DEV-CONTROL.md` "MCP server". 1057/1057.
- Found by the binding sink (pre-existing; no longer in the code when checked on 2026-12-11): `TrackListView.axaml:176/223` and `PlaylistsView.axaml:245/274` bind `Player.CurrentTrack.Id` while nothing plays (null), 10 `[Binding]` warnings per run.

### Overnight run rules (maintainer, 2026-12-07)
- Scope: everything decided in `docs/research/DECISIONS.md`, in order: Phase 2 proxy, Phase 3 P2P foundation, Phase 4 streaks, Phase 6 plugin store, Phase 7 wallpapers, then gamepad (D8). The website (D6) is out of scope.
- On a failed phase: keep its changes, write the problem here, continue with the next phase if it does not depend on it.
- Allowed: small real downloads from `docs/TEST-LINKS.md` into a scratch `NULLWAVE_HOME`; new MIT/Apache/BSD NuGet packages that the decisions name (listed in the report).
- No commits or pushes.
- When all phases are done and verified: `shutdown /s /t 600` (cancel with `shutdown /a`).
- Power: switched to the "Power saver" plan at 01:10 for the night. At wrap-up (03:50) restore Balanced: `powercfg /setactive 381b4222-f694-41f0-9685-ff5bb260df2e`. The maintainer's own `shutdown /s /t 10800` fires at about 04:04; no extra shutdown needed.

### Morning report (night of 2026-12-07)
Nothing is committed. Final build: 0 errors, 0 warnings, 1239/1239 tests. Work finished about 02:10.

| Phase | State | Not verified / missing |
|-------|-------|------------------------|
| 1 Keyboard | Done | Space and seek with real audio; "Open keymap file" click |
| 2 Proxy | Done | A real working or authenticated proxy; LibVLC playback ignores the proxy |
| 3 P2P groundwork | Done | Two real PCs, Linux, firewall prompt; no reconnect after pairing |
| 4 Streaks | Done | Audible playback end to end, radio buffering |
| 6 Plugin store | Core only | No key, index repo or download UI (see `docs/PLUGIN-STORE.md`) |
| 7 Wallpapers | Done, catalog core only | No catalog repo; crossfade and on-track-change not watched live |
| Gamepad | Done, off by default | No physical controller; Linux/ARM64 at runtime; the new "Enter plays the focused row" has no test or live run |

Fixed by review: plugin HTTP redirects now stay inside `allowedDomains` (test `A_redirect_is_followed_only_to_an_allowed_host`).
Checked, not a bug: window close is ignored while the first-run or "What's new" dialog is open; without them the app exits cleanly.
New package: BouncyCastle.Cryptography 2.6.2 and ppy.SDL3-CS 2026.1002.1.
Real downloads NOT tested: the app first asks to accept the Downloader Terms, and that acceptance is yours to give. The radio-mix test link correctly opened the "import the mix?" dialog.
Also before release: compare the two hand-written licence texts for SDL and SDL3-CS in `LICENSES/components` with upstream.

#### Please decide
1. Pairing: add a "Allow this device?" prompt with a matching code on both screens? Today whoever sees the invite first can pair. (Recommended: yes)
2. Streaks start at 0 (no usable history), so an old "On a Streak" badge can disappear. OK?
3. Streak repair rule "no freeze used in the last 7 days" was dropped, because with it repair could never apply. OK?
4. The 52 questions in `docs/OPEN-QUESTIONS.md`.
5. May I accept the Downloader Terms in throwaway test folders, so real downloads can be tested?

---

## P2P research (v0.6.6)

> The current plan is in [PAIRING.md](PAIRING.md) (23-Dec-2026). The research below is still the source for the details.

Snapshot: 6-Dec-2026, branch `dev/v0.6.6`. Read-only audit of the code plus web research. Items marked
**(unverified)** were not confirmed against a primary source or by running code.

> **Update 11-Dec-2026.** Section 1 describes the code of 6-Dec. Since then device pairing was built
> (`Services/P2P/`: `PeerNode`, `PeerProtocol`, `PairingInvite`): TLS 1.3 with pinned public-key hashes, a one-time
> token in a 5-minute invite, a 6-digit code on both screens, an Allow prompt on the host, throttling after 5 failures,
> port 53318. Only names and signed profile cards are exchanged; track sharing is not built. Invites accept local,
> link-local and 100.64.0.0/10 (Tailscale) addresses and carry up to four, tried in turn. Not yet tested between two
> real machines. Plans for what comes next are in [nullwave project state](PROJECT.md#nullwave-project-state).

### 1. What exists today

Bottom line: NullWave has **no networking P2P code at all**. There is no listener, socket, discovery, transport,
or `nullwave://` OS handler. What exists is an offline identity (one P-256 key per install), signed badges,
and copy-paste share strings. "P2P" in the UI means "a string you paste".

| Component | Files | State | Gaps |
|---|---|---|---|
| Install identity (P-256 ECDSA key, `NW-XXXX-XXXX-XXXX` fingerprint) | `Services/System/IdentityService.cs` (namespace `NullWave.Services.Security`), stored via `Services/Security/KeyStoreService.cs` | Working | The fingerprint is a 48-bit truncation. The key is bound to the machine and user (DPAPI, Secret Service, or a derived key), so it cannot move to another device. No rotation and no export. On a failed init `_key` stays null and `Sign` throws NRE. |
| Signed badges (v2 canonical `v2\|KeyId\|type\|fp\|issued\|exp\|issuer`) | `Models/Profile/SignedBadge.cs`, `Helpers/Sharing/TrustedKeys.cs`, `Helpers/Badges/*`, `Assets/Badges/badges.catalog.json`, `tools/BadgeIssuer/Program.cs`, `ViewModels/Profile/UserProfileViewModel.Stats.cs:145-215` | Working, local only | Badges bind to the 48-bit fingerprint, not the full key. Nothing can prove to another peer that a badge belongs to them, because profile payloads carry neither a public key nor a signature. The issuer takes its private key on the CLI. |
| Profile share string `NW1.` + base64url(deflate(JSON)), also as `nullwave://p/...` and a QR code | `Services/Integration/ProfileShareService.cs`, `Models/Profile/ProfileSharePayload.cs`, `Helpers/Sharing/ShareLink.cs`, `ViewModels/Profile/UserProfileViewModel.Commands.cs:136-188`, `Views/Windows/ProfileWindow.axaml.cs:29-55` | Working (copy, paste, QR, taste overlap, "queue matching tracks") | **Unsigned and unauthenticated.** Anyone can claim any name, code, or badge list. There is no expiry and no version negotiation beyond `V`. Size limits are good: 16 KB input and 128 KB after decompression. |
| Public code `NW-XXXX-XXXX` (40 bits from SHA-256(fingerprint)) | `ProfileShareService.cs:26-36` | Working | Cannot be verified: it derives from the fingerprint, but the payload carries no public key. |
| Track share link `nullwave://{fingerprint}/track/{guid}` | `ShareLink.cs:19-36`, `TrackDetailViewModel.cs:317-339`, `Helpers/Platform/ClipboardHelper.cs:16-21` | UI only / dead end | Nothing resolves it: pasting one shows "coming soon" (`TrackInputViewModel.cs:262-268`, `ProfileWindow.axaml.cs:156-162`). The GUID is a local DB id, useless to anyone else. |
| `EnableTrackSharing` preference ("coming soon" toggle) | `Models/Settings/Preferences.cs:66`, `ProfileWindow.axaml:717` | Partially wired | `IsTrackSharingEnabled` is never bound, so the Share Link button shows whatever the toggle says. |
| `nullwave://` OS scheme registration | none (the `ShareLink.cs:11` comment says "when P2P lands") | Missing | There is no registry key, `.desktop` `x-scheme-handler`, or single-instance argument forwarding. |
| QR | `QRCoder` 1.8.1 (`Directory.Packages.props:20`) | Working (generate only) | No scanning, which is fine: phones scan the code and the desktop displays it. |
| Roadmap | `docs/MASTER-GUIDE.md:382` ("Campfire (LAN shared queue): needs pairing code and threat model first"), `ROADMAP.md:389,570` | Plan only | No design doc existed before this file. |

**Tests:** 27 facts cover the offline parts.
- `BadgePinningTests` (10): trusted key, tamper, unknown key, expiry, binding.
- `IdentityAndBadgeTests` (5): attacker key, malformed signature, binding, canonical format, fingerprint format.
- `IdentityAndSharingTests` (5): round trip, deflate bomb, oversize input, regenerated identity, unique codes.
- `ProfileShareTests` (3): bomb, size limit, garbage input.
- `TrackShareTests` (4): URI round trip and rejection cases.

No tests cover networking, because no networking code exists.

### 2. Risks found in current code

None of these is exploitable over the network today, because nothing listens. They matter once P2P ships.

1. **Fingerprint truncated to 48 bits.** `Services/System/IdentityService.cs:60-65` keeps 12 hex characters of SHA-256(SPKI). Badges bind to that string (`SignedBadge.cs:66-71`). Grinding a P-256 key whose truncated fingerprint collides with a target's takes about 2^48 key generations. That is costly but within reach of rented GPUs **(estimate, unverified)**. Any P2P authentication must pin the full SHA-256 of the SPKI or the certificate, never this display string. New badges should bind to the full hash, with v3 canonical carrying `fp256`.
2. **Profile payloads are unsigned.** `ProfileShareService.cs:38-111` and `UserProfileViewModel.Commands.cs:143-155`: `Badges`, `Code`, and `Name` are free text. Today the guest's badges are not rendered: `ProfileWindow.axaml` shows only the overlap. Rendering them later without a signature would let anyone show "Founder". The fix is to add `PubKey` and `Sig` (ECDSA over the canonical JSON) and embed the `SignedBadge` objects themselves, so the receiver runs `IsValidFor(fp(PubKey))`.
3. **Identity key at rest uses a guessable fallback key.** `KeyStoreService.cs:40-52` falls back to `LegacyDerivedProtector`. That key is `SHA256(machine-id:username:nullwave-keystore-v1)` (`:101-107`, `:511-520`), and both inputs are readable by any local process. This applies on Linux without Secret Service and on Windows if DPAPI is unavailable. Once a peer is trusted for remote control or sync, stealing `keys.enc` means impersonating the device. Mitigation: show a warning in this mode, and mark the P2P identity as "weak" so pairing requires re-confirmation.
4. **Silent clipboard read on Profile open.** `Views/Windows/ProfileWindow.axaml.cs:37` parses any `NW1.` text and auto-imports it (`:50`). Size is bounded, so it is not a DoS, but it is unsolicited input and a privacy surprise. It is also the first thing an attacker-controlled payload hits. Keep it, but never auto-act beyond display.
5. **The Share Link button ignores the toggle and leaks identity into logs.** `Views/Controls/TrackDetailView.axaml:213` is always visible, and `TrackDetailViewModel.cs:327-331` uses `?? "unknown-peer"` (dead code, since `Fingerprint` is never null) and logs the full link, fingerprint included, at Information level. `ClipboardHelper.cs:20` does respect the toggle. **(Check whether `LogRedactor` covers `NW-` ids, unverified.)**
6. **Identity init failures are swallowed.** At `IdentityService.cs:54-57`, a corrupt PKCS#8 leaves `_key` null and `Fingerprint` empty. `Sign`/`ExportPublicKey` (`:67-68`) then throw NRE. Callers must guard this before any P2P handshake.
7. **The badge issuer key travels via argv.** `tools/BadgeIssuer/Program.cs:19` `--key <base64-pkcs8>` ends up in shell history and in process listings. This is already tracked in MASTER-GUIDE.md:389.
8. **Threats to design out up front.** No current code has these, because no current code exists.
   - Open ports bound to `0.0.0.0` with no authentication. Nuclear's remote does this (`dev:remote` binds 0.0.0.0).
   - Path traversal from the `fileName` on transfers. LocalSend's spec leaves sanitizing to implementers.
   - Replay of control commands.
   - Impersonation via mDNS names. A TXT record is not proof of identity.
   - Unbounded JSON or frames.
   - Windows Firewall prompts.
   - `HttpListener` on a wildcard prefix needs an admin `urlacl`, so do not use it.

### 3. Options

#### 3.1 LAN discovery
- **Recommended: Haukcode.Mdns** (MIT, pure managed, no dependencies, net8.0+, v1.1.24 updated 10-Nov-2026). See https://www.nuget.org/packages/Haukcode.Mdns and https://github.com/HakanL/Haukcode.Mdns. Advertise `_nullwave._tcp` with TXT records `v=1`, `fp=<full sha256 b32>`, and `port`. The TXT data is a hint only; authenticate after connecting.
- Fallback: a UDP multicast announce in the LocalSend style needs only BCL `UdpClient`. LocalSend uses 224.0.0.167:53317 plus an HTTP "scan every IP" fallback. See https://github.com/localsend/protocol. It is about 50 lines and needs no dependency.
- Avoid: Makaretu.Dns.Multicast and its forks (last release 0.27/0.38 in 2024, fragmented forks): https://www.nuget.org/packages/Makaretu.Dns.Multicast.New/
- Manual entry and QR (an `ip:port` + fingerprint URI) as the always-works path. Phones then need no discovery at all.

#### 3.2 Transport and encryption
- **Recommended: BCL `TcpListener` + `SslStream` (TLS 1.3)** with a self-signed certificate generated from the **existing IdentityService P-256 key** via `CertificateRequest`. Peers pin `SHA-256(cert SPKI)`, which is the full fingerprint. KDE Connect and Syncthing use the same model: Syncthing's device ID is SHA-256(cert DER) in base32, and KDE Connect pins the stored certificate. See https://docs.syncthing.net/dev/device-ids.html and https://docs.rs/crate/kdeconnect-proto/0.2.0/source/src/transport/tls.rs.
  - No new dependency, no admin rights, and it works on Windows and Linux.
  - Gotcha (from memory, **unverified on .NET 10**): on Windows, an ephemeral certificate made with `CopyWithPrivateKey` may need a PFX round trip (`X509CertificateLoader.LoadPkcs12(cert.Export(Pfx))`) before SChannel will use it as a server certificate.
- For a phone browser remote: phones cannot pin a self-signed certificate. Options are plain HTTP on the LAN with a pairing token, which LocalSend also offers as an HTTP mode, or HTTPS with a one-time "accept certificate" step. Plain HTTP + a session token + a short-lived pairing code is the pragmatic choice. Keep it read-mostly and rate-limited.
- Web server: a raw `TcpListener` mini-handler is enough for a few JSON routes. `HttpListener` needs a urlacl for non-localhost bindings on Windows (https://www.awise.us/2006/04/10/httplistener-and-url-acls.html). Kestrel works without admin but pulls in the ASP.NET Core shared framework, which grows the self-contained publish size **(size not measured)**.
- `System.Net.Quic`: msquic ships with .NET on Windows, but Linux needs the `libmsquic` package (https://learn.microsoft.com/en-us/dotnet/fundamentals/networking/quic/quic-overview). That makes it a poor fit for an AppImage. Skip it unless NAT traversal lands.
- Noise: Noise.NET (Metalnem, MIT, last release 2018, libsodium native dependency): https://www.nuget.org/packages/Noise.NET/. Torann (newer, rev. 34, early release): https://www.nuget.org/packages/Torann. Neither adds anything over TLS with pinning for this app. Avoid.

#### 3.3 NAT traversal (internet, not LAN)
- **Recommended: do not build it yet.** All the useful features below work on the LAN or by copy-paste. When needed:
- **iroh** (Rust, MIT/Apache-2.0, 1.x stable, QUIC + hole punching + relay fallback): https://github.com/n0-computer/iroh. The C# binding is **unofficial** `N0.IrohNet` 0.101.x (https://www.nuget.org/packages/N0.IrohNet/), a native library per RID. Its compatibility with iroh 1.x is unverified. The public relays are run by n0, so self-hosting is needed to avoid depending on a third party.
- **SIPSorcery** WebRTC data channels (ICE/STUN, pure C#), v10.0.17: https://www.nuget.org/packages/SIPSorcery. The license is BSD-3 plus a use-prohibition clause, which makes it not OSI-clean. **Excluded by decision (D5 in `docs/research/DECISIONS.md`).** Signalling still needs a server or copy-paste SDP.
- **dotnet-libp2p** (Nethermind): QUIC is in preview (1.0.0-preview.51), hole punching is "help wanted", and circuit relay is in progress. Not ready: https://www.nuget.org/packages/Nethermind.Libp2p.Protocols.Quic/1.0.0-preview.51
- STUN-only probing with Stun.Net 10.0.10 (https://packages.nuget.org/packages/Stun.Net) can tell you the NAT type, but hole punching still needs a rendezvous server. TURN always needs a server, which conflicts with "free, keyless".

#### 3.4 Pairing and authentication UX
- **Recommended: QR or copy-paste of an invite** `nullwave://pair?h=<ip:port>&fp=<sha256>&t=<one-time token>`, built with the existing `QRCoder` and `ShareLink`. The scanner pins `fp`, and `t` proves who is initiating. Fallback: show an **SAS**, 6 digits derived from SHA-256(fpA‖fpB‖nonces), on both screens. The user confirms they match, as KDE Connect does with a hash over both public keys. Store trusted peers as full SPKI hashes in the keystore.
- PAKE (CPace/SPAKE2) would allow typing a short code without a QR, but .NET has no maintained implementation (OPAQUE.NET is a 0.1.2-alpha; https://www.nuget.org/packages/opaque.net/). Skip it. The SAS gives the same MITM resistance with ECDH from the BCL (`ECDiffieHellman`).
- Replay protection: per-session nonce + a monotonically increasing counter on control messages, and reject anything stale. TLS already covers this on the native transport.

#### 3.5 Sync (playlists, library metadata)
- **Recommended for v1: no CRDT.** Use last-writer-wins per item, with a `(deviceId, lamport)` stamp, plus tombstones. Playlists are small and edited by one person on their own devices.
- If collaborative live editing is ever needed:
  - **YjsSharp**: MIT, pure C#, net8/net10, wire-compatible with Yjs 13.6 (https://www.nuget.org/packages/YjsSharp). It is new; maturity is unverified.
  - **YDotNet**: binds Yrs, needs native binaries (https://github.com/y-crdt/ydotnet).
  - **ycs**: stale since 2023 (https://github.com/yjs/ycs).
  - **Automerge**: only a Windows-only binding exists (https://www.nuget.org/packages/Automerge.Windows.CSharp). Avoid.
- Match tracks across devices by `(normalized title, artist, duration ±2 s)`, plus a content hash if present. Never by local GUID.

#### 3.6 Synced playback (listening party)
- Model it on Snapcast: continuous clock-offset estimation (NTP-style ping/pong), audio chunks timestamped in server time, and drift corrected by small rate adjustments instead of seeks. Typical deviation is under 1 ms: https://github.com/snapcast/snapcast. For NullWave, peers playing **their own copy** of the same track with a shared "start at T, position P" plus periodic correction is far simpler than streaming the audio. A ±50 ms target is enough for a party.

#### 3.7 What similar apps do
| App | Discovery | Auth | Notes |
|---|---|---|---|
| LocalSend v2 | UDP multicast 224.0.0.167:53317, HTTP scan fallback | HTTPS with self-signed cert, fingerprint = SHA-256(cert), optional PIN | REST `prepare-upload`/`upload` with session id + per-file token. The spec leaves filename sanitizing to implementers. https://github.com/localsend/protocol |
| KDE Connect | UDP broadcast on 1716, TCP 1714-1764 | TLS, self-signed, CN = device id, pinned certificate, verification key from both public keys | https://docs.rs/crate/kdeconnect-proto/0.2.0 |
| Syncthing | Local multicast + global discovery over HTTPS | Device ID = SHA-256(cert); relays see IDs but not data | https://docs.syncthing.net/users/security |
| Nuclear (AGPL) | none | none: the remote binds 0.0.0.0 | Phone remote "Nuclear Jam"; an MCP server. Do not copy its code (AGPL). https://github.com/nukeop/nuclear |
| Snapcast | n/a | n/a | Reference for synced playback. |

### 4. Feature ideas that fit NullWave

| Feature | What | Effort | Depends on |
|---|---|---|---|
| Signed profile cards | Add `PubKey` + `Sig` to `ProfileSharePayload` (V=2) and embed the `SignedBadge` objects. The receiver shows "verified" badges via `IsValidFor`. Offline, no networking. | S | Fix risk #1 (full-hash binding for new badges) |
| Register `nullwave://` | Windows HKCU `Software\Classes\nullwave` and a Linux `.desktop` `x-scheme-handler`, with single-instance argument forwarding. Makes profile links one-click. | S-M | Velopack install hooks **(unverified hook API)** |
| Playlist share string | `NW1.`-style payload of `(title, artist, duration)` plus an optional source URL, signed like profiles. The importer matches against the local library and offers downloads for misses. Works over chat, no networking. | S | Signed cards (reuses the code) |
| LAN remote from phone | Phone browser opens `http://<ip>:<port>` from a QR code. Small web UI: play/pause/next, volume, queue view, search the library. Pairing token in the QR, off by default, bound only to private-range interfaces, rate-limited. | M | Mini HTTP handler on `TcpListener`, Haukcode.Mdns (optional), Firewall UX |
| Library and playlist sync between own devices | Desktop to desktop over TLS with pinned SPKI. Syncs playlists, favorites, play counts, ratings (LWW + tombstones). Files are not synced (optional later, with strict filename sanitizing and a target root jail). | L | Transport, pairing, a portable identity decision (risk #3: the key is per-machine, so a "device group" is needed, not a shared key) |
| Campfire / listening party | Host shares a queue. Guests on the LAN add tracks and play in sync (each plays its own copy, or the host streams to guests who lack the file). | L | Transport, pairing, clock sync, track matching |
| Send a track to a friend on the LAN | LocalSend-style one-shot file push with accept prompt, size cap, sanitized name, and sha256 check. Could also **interop with LocalSend** by speaking its v2 protocol. | M | Transport, filename jail |
| Internet friend sync | Same as above, across NAT. | L+ | iroh or WebRTC, a relay, abuse handling. Defer. |

### 5. Recommended order

1. **Hygiene (S):**
   - Bind the Share Link button to `IsTrackSharingEnabled`, or hide it until links resolve.
   - Stop logging the full link.
   - Guard the null `_key`.
   - Move the badge issuer key to a file or environment variable.
   - Add a full SHA-256 fingerprint property next to the display one.
2. **Signed profile cards + playlist share strings (S):** all offline. Reuses `IdentityService`, `ProfileShareService`, and `QRCoder`. Add tests for tamper, wrong key, and badge-not-yours.
3. **`nullwave://` scheme registration + single-instance forwarding (S-M).**
4. **LAN remote control (M):** first real listener. Settles the listener, firewall, pairing-token, and threat-model pattern (MASTER-GUIDE "Campfire" prerequisite). No new dependency if discovery is QR-only. Add Haukcode.Mdns afterwards.
5. **Desktop-to-desktop TLS transport + QR/SAS pairing + trusted-peer store (M),** then **own-device sync (L)** on top.
6. **Campfire / listening party (L).**
7. **NAT traversal (L+):** only if users ask. Evaluate iroh via FFI or another MIT/Apache-2.0 WebRTC library at that point (SIPSorcery is excluded, D5).

---

## Paired devices: access levels and Tailscale (18-Dec-2026)

> The current plan is in [PAIRING.md](PAIRING.md) (23-Dec-2026). This section is kept for its details.

Maintainer wish (18-Dec): three kinds of access for a paired device, and finish everything about them.

| Level | What a device may do | Built? |
|---|---|---|
| Read only | See the profile card (`get_profile`) and `hello`. | Yes, the only level today (`Services/P2P/PeerNode.cs`). |
| Ask every time | play, pause, next, previous. The host asks "Allow?" on each command; no answer in 60 s is Deny. | Host side and tests yes (19-Dec). Picker hidden until v0.7.0. |
| Full control | The same without asking. Library sync later. | Host side and tests yes (19-Dec). Picker hidden until v0.7.0. |

**Done:** pairing with a one-time invite and a 6-digit code shown on both screens, host must Allow within 60 s; TLS 1.3 with the
full public-key hash pinned; the listener is off at every start; an invite works once and expires; the invite carries up to four
addresses (LAN and Tailscale `100.64.0.0/10`), tried in turn; failed attempts throttle the address. LAN pairing was checked by
hand. Tailscale pairing is ticked in TESTING.md section 3, while PROJECT.md still says it was not tried between two real machines: confirm which is true.

**Built 19-Dec:** `PairedDevice.Access`, `control` message (whitelist play, pause, next, previous), host checks the level and logs each command, `PeerSession.SendCommandAsync`, per-device picker on the Devices page (visible only with `--dev`), Remove already revokes. Not built: the guest-side remote buttons (v0.7.0), volume, library sync.

**Original plan (kept for reference):**

1. One field per paired device: `Access` = ReadOnly (default) / Ask / Full, shown and changed on the Devices page, saved with the pairing.
2. A small command set after the handshake (`status`, `play`, `pause`, `next`, `previous`, `volume`) that checks the level first. Ask
   shows an Allow/Deny toast on the host and times out as Deny. Every command is logged without secrets.
3. Revoke: one button removes a device and its pin.
4. Tests: a ReadOnly device is refused a command, Ask without an answer is Deny, Full works, a revoked device is refused.

**From Tailscale, worth doing (v0.7.0):**

- Detect it: an address in `100.64.0.0/10` on a local interface, or `tailscale status --json` when the command exists. Show
  "Tailscale connected" on the Devices page.
- Find devices without copy and paste: list the peers from `tailscale status --json` and try the NullWave port on each. This is
  the "pairing without copy and paste" idea in PROJECT.md. The pinned key still decides trust, never the peer name.
- Optional: `tailscale whois <ip>` to show which Tailscale user owns a connecting address. Informational only.
- Do not use Tailscale Funnel (it opens a service to the whole internet).

**Not planned:** a relay for people with no VPN (cost and privacy; see R7 in PROJECT.md).

## Roadmap leftovers: how to build them and how to test them (19-Dec-2026)

Features are frozen for 0.6.6; these are for 0.6.7 / 0.7.0 unless noted. "Foundation" says what already exists in the repo.

| # | Leftover | How to build | Tests | Foundation now |
|---|---|---|---|---|
| 1 | **Notifications router and native toasts** (Phase 25) | `NotificationRouter.Decide` picks the sinks; `ToastService.Show` asks it, then calls an `INativeToastSink` (Windows: `Microsoft.Toolkit.Uwp.Notifications` or a tray balloon; Linux: `org.freedesktop.Notifications` over D-Bus; macOS later). Window focus comes from `Window.IsActive`. Add a "Native notifications" switch next to the three type switches, off by default. | Unit: the router table (done). Unit: `ToastService` with a fake sink sees one call per route. Manual: unfocus the window, trigger Test toast. | `Services/System/NotificationRouter.cs` and `NotificationRouterTests.cs`, not wired. |
| 2 | **Audit user actions for toasts** (Phase 9) | List every `RelayCommand` in `ViewModels/` that writes a file, changes the library or talks to the network and does not show a toast or an `[ACTION]` log. Decide per command: toast only if the result is not visible on screen. | A test that scans the command list (reflection over `[RelayCommand]` methods) against an allow-list file, so a new silent command fails the build until someone decides. | Nothing yet; `[ACTION]` logging exists in `NullActionLogger`. |
| 3 | **Unverified plugin install, with warning and no-liability agreement** | In the install-from-zip flow, when the plugin is not store-signed, show a dialog: what it can reach (network hosts from its manifest), "runs inside NullWave" or "confined" (already shown in Settings > Integrations), and a hold-to-confirm Accept (same control as Wipe). Store the accepted manifest hash in prefs so it is asked once per version. | Unit: the hash is stored and a changed manifest asks again; a signed plugin never asks. UI smoke: the dialog opens and No is the default. | `StoreSafety.ConsentKey` (id + manifest hash, 19-Dec). Install-from-zip, the confinement text and hold-to-confirm exist. |
| 4 | **Plugin store and GitHub Pages** (0.7.0) | Pages project site `zenquantdev.github.io/NullWave/` serves `index.json` (signed), plugin zips from Releases. Add the hosts to `NetworkHosts.cs` and `PRIVACY.md` the day the store ships; refuse an index whose version number is lower than the saved one (rollback protection). | Existing docs-truth test covers hosts vs PRIVACY. New: rollback refused; bad signature refused; a zip whose hash differs from the index is refused. | `StoreSignature.cs`, `StoreSafety.IsRollback` (needs a signed "Serial" in the index), signing notes in PLUGINS.md. The key question (placeholder or real) is open. |
| 5 | **Paired-device remote** (0.7.0) | Guest side: a "Remote" card on the Devices page that calls `PeerSession.SendCommandAsync`; show "Denied" and "Waiting for the other device" states. Later: volume, library sync. | Host side is covered (`P2PTests`). Add a view-model test with a fake session for the three outcomes. Manual: two machines, all three access levels. | Access levels, `control` message and the host prompt; `RemoteControl.SendAsync` maps a send to Done, Denied or Unreachable (19-Dec). |
| 6 | **Tailscale detection and peer list** (0.7.0) | Detect an address in `100.64.0.0/10` on a local interface; optionally read `tailscale status --json` and try the port on each peer. Pinned key still decides trust. | Unit: address detection from a fake interface list; JSON parse of a saved `status --json`. Manual: two machines on one tailnet. | Invite carries the Tailscale address; `Tailscale.FindLocalAddress` and `Tailscale.ParsePeers` (19-Dec, `FoundationTests`), not wired. |
| 7 | **Hear the hidden audio features** | Near-gapless and the loudness scanner are built and were listened to by the maintainer 19-Dec: most of it works. Still worth one close listen: an album recorded as one take with each on and off, and track levels with Level loud tracks. | `GaplessTests`, `LoudnessScannerTests` exist; add an ffmpeg test with a generated sine file (`FfmpegFact` attribute exists) that scans to a known LUFS. | Both built, behind `DevMode.ShowV07Features`. Whether to show them in 0.6.6 is the maintainer's call. |
| 8 | **Linux path identity, MPRIS, first Fedora run** | No code; run [HOME-TESTS.md](HOME-TESTS.md) Fedora part and [LINUX.md](LINUX.md) sections 4 and 7. | Ubuntu CI already runs the path tests. | Checklist. |
| 9 | **Signing and a post-build smoke launch** | Add a release.yml step that unzips each Windows artifact and runs `NullWave.exe --dev --home <tmp>` then `ping` and `exit` through the dev channel. Signing needs a certificate (Windows) and a Developer ID (macOS): maintainer decision and cost. | The step itself is the test. | `NullWave.DevMcp --smoke` runs in CI. |
| 10 | **README screenshots** | `dotnet run --project tools/NullWave.DevMcp -- --screenshots <folder>` (your dev data; see below). | Look at the pictures; the run fails on any dev-channel error. | `tools/NullWave.DevMcp/ScreenshotRun.cs`. |

### README screenshots (how to run)

Since 23-Dec-2026 the README uses seven WebP pictures of a library with CC0 music and covers (rules: DESIGN-SYSTEM.md section 7). The steps below are the older way with your own data.

Seeded "Dev Seed" rows make poor pictures, so use your own dev data (`~/NullWaveDev`, the one `dotnet run -- --dev` opens), which holds real music with covers:

1. Close your NullWave and set the wallpaper scene you want.
2. Run `dotnet run --project tools/NullWave.DevMcp -- --screenshots docs/screenshots-new`. The tool backs your library and settings up first, changes only the theme and window size, and puts the theme back. Add `--home <folder>` to use a scratch folder instead.
3. It writes `library`, `appearance` and `profile` in `-dark` and `-light` (1400x860), then puts the theme back. Pick the best, move them to `docs/screenshots/`.
4. Look at the pictures before publishing: your dev data may show real track names or paths.

## Storage: why SQLite, and what a replacement must keep (18-Dec-2026)

NullWave stores the library, playlists and listening history in one SQLite file (`library.db`, through `sqlite-net-pcl`,
`Services/Database`). This is a decision, not an accident: the app is local-first, works offline, is portable and
promises that Backup, Restore and Wipe cover everything it keeps. A server database (Postgres, MySQL) would break those
promises, so it is not an option for the shipped app.

What leaks SQLite today, and would have to be replaced together:
- FTS5 full-text search (`DatabaseService.Fts.cs`), which the search box and `ai:` queries depend on.
- WAL mode, VACUUM and the schema version table (`Migrations`), plus the pre-upgrade copy of the file.
- Backup and encrypted backup, which copy the database file (`DatabaseService.Backup.cs`, `EncryptedBackup.cs`).
- The record classes in `Models/Records` and `PlaylistFolderRecord`, which carry SQLite attributes.

Protection against an accidental switch:
- `StorageBoundaryTests` fails the build if a file outside `Services/Database` and the record classes uses the SQLite
  library. Keep it green; do not widen its allow list to get a change through.
- v0.7.0 plan: put the library, playlist and listening operations behind an interface (for example `ILibraryStore`),
  keep SQLite as the only shipped implementation, and run one shared test suite against any implementation. A new
  store must pass it, keep offline use, backup and restore, wipe, and FTS-quality search.
