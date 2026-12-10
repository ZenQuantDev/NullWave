# Wallpaper system: what exists and the v0.6.6 plan

Background layer behind the whole app: Main, Settings and Profile windows. This document
records what is shipped (v0.6.5), the gaps, and an ordered plan. It replaces the "Wallpaper
parked items" row in MASTER-GUIDE §6 and the wallpaper part of `docs/archive/IDEAS.md`.

See also: [research/05-wallpaper-scenes.md](research/05-wallpaper-scenes.md) for the multi-image scene plan (themes, licensing, manifest, phases).

> **Status (v0.6.6, not yet released):** W1–W8 are built, with tests (`WallpaperRulesTests`, `WallpaperAppearanceTests`, `LookFileTests`).
> Known limits: a custom image over 5 MB is left out of an exported look (no re-encode); Auto's weather check needs a weather integration and a location.

---

## 1. What is done

### 1.1 Styles

| Style | What it is | Source |
|---|---|---|
| **None** | Plain theme background | – |
| **AccentGlow** | Soft glow in the current accent colour | `WallpaperLayer.axaml` |
| **Scene** | 9 vector scenes drawn in XAML from the accent/duotone palette: aurora (default), horizon, spotlight, duotone, dusk, forest, seaside, bloom, abstract. 7 have a *lite* variant for the Minimal effects tier; spotlight and dusk are OLED-safe | `WallpaperScenes.cs`, `WallpaperLayer.axaml` |
| **BuiltIn** | 6 paintings shipped as assets (1600 px, about 1.8 MB together): Great Wave, Impression Sunrise, Starry Night over the Rhône, Fighting Temeraire, Earthrise (OLED-safe), and the exclusive Starry Night | `WallpaperBuiltIns.cs`, `Assets/Art/*` |
| **Custom** | Your own PNG/JPEG/WebP (format sniffed from the bytes, max 25 MB), copied into the art cache; older imports are pruned | `WallpaperImport.cs`, `WallpaperService.PruneWallpaperCache` |

### 1.2 Controls (Settings → Appearance → Background Scenes)

- Opacity (percent), Softness 0–5 (= blur 0–50), Fit: Fill (cover) / Fit / Stretch.
- Gallery of scenes and built-ins, a status label ("Scene: Aurora"), a True Black warning for
  scenes that aren't OLED-safe.
- 4 appearance presets set the theme, accent, density, font, scene and opacity together
  (Oxeye Classic, Midnight OLED, Studio Light, Focus Minimal) (`ThemeService.AppearancePresets`).
- Easter egg: tapping the version number unlocks lore, a signature accent, then the exclusive
  Starry Night (`WallpaperBuiltIns.RewardFor`).

### 1.3 Engine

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

### 1.4 Tests

`WallpaperAppearanceTests`, `WallpaperBuiltInTests` (every built-in ships), `WallpaperSceneTests`,
`SceneDefinitionTests`, `CustomCoverTests` (cache cleanup keeps the wallpaper),
`PreferencesServiceTests`.

### 1.5 Known gaps (checked 2026-12-10)

Built in v0.6.6 since this list was first written: recent images (8 kept), decode width from the window,
high-contrast handling, album art as background.

Still open:
- Scenes are hand-written XAML: adding one means editing `WallpaperLayer.axaml` and both locale files; users
  can't make their own.
- `EffectsTier.Full` exists but nothing uses it.

---

### 1.6 Added in v0.6.6 (Phase 7, decision D3)

- Attribution manifest for the bundled paintings: `Assets/Wallpapers/manifest.json`; credit line under the Appearance controls, source URL in its tooltip.
- Painting rotation (`WallpaperRotation` preference, off by default): 1/5/15/60 minutes or on track change, gallery order, locked exclusive skipped, 800 ms crossfade (none at Minimal tier), skipped while minimized or hidden. This covers the built-ins part of W11.
- `WallpaperCatalog`: verified download core only. No catalog repository exists, so nothing is fetched. Still to do: catalog fetch and UI, cache cap, licence allow-list, signing.

---

## 2. What can be implemented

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

## 3. v0.6.6 plan, step by step

### Step 1 — Quick wins (S each): W4, W3, W5

- **W4**: `WallpaperService` gets the target width from the largest open window
  (`Bounds.Width × RenderScaling`), rounded to 480 px steps to avoid re-decoding on every resize,
  capped at 3840. `DecodeWidthForBlur` takes it as input. Test: width math table.
- **W3**: keep up to 8 files `wallpaper-<hash>.<ext>` instead of one; prune oldest beyond 8.
  "Recent" row in the gallery with remove buttons. Prefs: `RecentWallpapers` list. Cache cleanup
  keeps all of them (extend `IsTrackArtCache` test).
- **W5**: read `ContrastPreference` at start and on `ColorValuesChanged`; when High, force
  `HasActiveWallpaper` false and show a one-line note in Appearance. Close the IDEAS.md item.

### Step 2 — Album art becomes a wallpaper (M): W1

- New style `NowPlaying`. Source: the playing track's cached art (`AlbumArtService` cache path);
  fallback to the previous style when the track has none.
- Decode with the same blur/width path; swap with a 400 ms opacity cross-fade (two `Image`
  layers); throttle to one decode per track change; skip when the art path is unchanged.
- Radio: station logo, or keep the previous image.
- Reuse the same component for the Now Playing panel (`BlurredArtBackground`, ROADMAP 🔄) so
  there is one implementation.
- Tests: style normalization (no art → fallback), throttle, cache-key reuse.

### Step 3 — Colour from the music (S–M): W2

- `ArtColorExtractor`: downsample the art to 32×32, quantize, pick the most saturated
  population-weighted colour, clamp lightness for contrast against the theme.
- Optional setting "Accent follows the music" (off by default); applies a temporary accent
  through `ThemeService` without overwriting the saved accent; reverts when playback stops.
- Tests: extractor on fixed images (pure function), revert on stop.

### Step 4 — Readability and auto mode (M): W7, W6

- **W7**: after each decode, compute mean luminance and contrast against the theme's text colour
  on a 64×64 sample; raise the scrim opacity until contrast ≥ 4.5:1 (cap 85%). Pure function
  with table tests.
- **W6**: `Auto` style with rules: time of day (dawn → horizon, day → aurora, dusk → dusk,
  night → spotlight on OLED), optional weather overlay when OpenWeather is enabled (rain →
  seaside, clear → bloom). Evaluate every 15 min and on weather change; never during a manual
  preview.

### Step 5 — Looks (M): W8

- `.nwlook` file (JSON, versioned): theme mode, accent, duotone pair, density, font scale,
  wallpaper style/scene/built-in id, opacity, softness, fit, optional custom image as base64
  (≤ 5 MB after re-encode).
- Settings → Appearance: Export look / Import look (import shows a preview and applies on
  confirm). Validate everything on import (unknown ids fall back, sizes capped).
- Later: looks become a store item type (PLUGIN-ROADMAP §2.3 "Themes").

### Later (v0.7+)

W9 scenes as data (prerequisite for user/plugin scenes), W10 focal point, W11 slideshow, W12 Full
tier effects (with a MotionScale preference that respects OS reduce-motion), W13 audio-reactive
scenes (after AUDIO-ROADMAP A8), W14 per-page wallpaper.

---

*Sources: `Services/System/Wallpaper*.cs`, `Helpers/Theming/Wallpaper*.cs`,
`Views/Controls/WallpaperLayer.axaml`, `ViewModels/Settings/SettingsViewModel.Wallpaper.cs`,
`Services/System/ThemeService.cs`, `Models/Settings/EffectsTier.cs`, `docs/archive/IDEAS.md`,
MASTER-GUIDE §6, ROADMAP phases "Now Playing" and 28–29.*
