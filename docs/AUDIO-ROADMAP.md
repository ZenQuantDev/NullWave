# Audio system: what exists and the v0.6.6 plan

How NullWave plays sound: the engine, transitions, the audiobook and radio extras, and what an
"expanded audio system" can add. This doc records what is shipped (v0.6.5), the gaps, and an
ordered plan. It replaces the "Equalizer and normalization" row in MASTER-GUIDE §6 and the
"Advanced Audio" item in ROADMAP Phase 29.

---

## 1. What is done

### 1.1 Engine (`Services/Audio/PlaybackService.cs`, 845 lines)

- **LibVLC** through LibVLCSharp, with a bundled, plugin-pruned VLC on Windows (system VLC on
  Linux). It starts lazily after the first frame (`WarmUpAsync`, `EnsureReady`); if VLC is
  missing, `EngineError` explains why and the UI stays usable.
- Options: `--no-video --quiet`, and `--aout=directsound` on Windows. VLC's default output on
  Windows is WASAPI; DirectSound was picked in `d4a940a` along with the dual-player crossfade.
- **Two long-lived `MediaPlayer`s** (active + standby) that swap roles on crossfade.
  Transitions are generation-guarded, and native disposal is delayed (fixes a PipeWire segfault
  on Linux).
- Volume is VLC's 0–100 linear scale, applied to both players during a crossfade.
- Events: position, state, track finished, duration discovered, buffering, stream failed,
  playback failed, radio metadata.
- `CanOpenLocal` checks a file before playing, so a missing or unreadable file fails cleanly.

### 1.2 Transitions

- **Fade on pause/resume**: on by default, 300 ms (`FadeAndPauseAsync`, `FadeAndResumeAsync`).
- **Crossfade**: off by default, 1–12 s (`CrossfadeToAsync`). It fades in 32 ms steps with a
  quadratic curve. Fade out is `1 − p²` and fade in is `p²`, so the summed amplitude stays
  constant, but the sum of power dips by about 3 dB mid-fade. Equal-power curves avoid that
  dip (A4).

### 1.3 Queue and navigation (`PlaybackNavigator.cs`)

- Sequential, shuffle (with its own history), repeat. The queue can be locked, and queue entries
  are removed exactly.
- Audiobook chapter next/previous.

### 1.4 Audiobooks and radio

- Audiobooks: playback speed (saved as `AudiobookPlaybackRate`; VLC keeps the pitch), resume
  from position, chapter navigation. Music always plays at 1.0×.
- Sleep timer: 15–60 min, or "end of chapter", with a 1.5 s fade-out.
- Radio: ICY now-playing metadata, `RadioStreamHealer` re-resolves dead streams, and the curated
  catalog plus the Radio Browser plugin supply stations.

### 1.5 Settings → Audio

Download format and quality, concurrent downloads, fade on pause, crossfade. There are no
playback-sound settings beyond these.

### 1.6 Tests

`PlaybackServiceLazyInitTests`, `PlaybackNavigatorSequentialTests`,
`PlaybackNavigatorShuffleTests`, `RadioStreamHealerTests`, `RadioBrowserParseTests`. The
crossfade timing and fade curves have no unit tests: they live inside `PlaybackService` and
need the native players.

### 1.7 Known gaps (checked 2026-12-10)

Built in v0.6.6 since this list was first written: equalizer, ReplayGain, output-device choice, mono, equal-power
crossfade, OS media keys (SMTC and MPRIS) and lyrics.

Still missing:
- No gapless playback: albums recorded as one take get a short gap between tracks.
- No loudness scanner for files without ReplayGain tags.
- No visualizer and no audio level available to the UI (blocks wallpaper W13).
- No balance control.

---

## 2. What can be implemented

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

## 3. v0.6.6 plan, step by step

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
  - Phase 2 (the loudness scanner) slipped.
- **Step 4 is mostly done.**
  - Devices are listed with a refresh button, and the device applies live on both players.
  - A saved device that is gone stays in the list as "Saved device (not connected)" rather than showing a toast.
  - The WASAPI evaluation is not done.
- **Step 5 is partly done.**
  - The smart crossfade rule is `AudioSettings.ContinuesAlbum`: no crossfade into the next track of the same album. Audiobooks and radio were already skipped.
  - Near-gapless preload is not done.
- **Step 6 is half done.**
  - Mono is set live through the player's stereo mode (libvlc channel 7), checked on every position update. The `mono` audio filter was dropped: VLC 3 never loads it inside a media player (found on Fedora, 2026-12-11), so `libmono_plugin.dll` is no longer needed.
  - The equalizer stays loaded and neutral when off (flat, VLC's +12 dB preamp), because changing the audio-filter list restarts the output and cuts about half a second. The preamp sent to VLC is the shown preamp plus 12 dB.
  - **Balance is dropped.** VLC 3 has no balance filter. Faking one with `remap`/stereo-widen would change the sound rather than pan it, so we don't ship a slider that misbehaves.

### Step 1 — Clean base (S): A4

- Move the fade math into `Services/Audio/FadeCurve.cs` (`Gain(progress, fadingIn)`); add an
  equal-power option and make it the crossfade default (keep quadratic for pause fades, which
  sound right).
- Tests: endpoints 0/1, monotonic, `out² + in² ≈ 1` at every step.

### Step 2 — Equalizer (M): A1

- Prefs: `EqualizerEnabled`, `EqualizerPreset` (VLC preset index or `Custom`),
  `EqualizerPreamp`, `EqualizerBands` (10 floats, −20…+20 dB).
- `PlaybackService.ApplyEqualizer(settings)` builds one `Equalizer`, sets it on **both** players
  (so crossfades keep the sound), and is re-applied when a player is re-created.
- UI: Settings → Audio → "Sound" section: toggle, preset ComboBox (localized names), 10 vertical
  sliders with live update, and a Reset button. Optionally a small EQ button in the full player.
- Tests: preset → bands mapping, clamping, prefs round-trip; engine fake receives the
  equalizer on both players.

### Step 3 — Volume leveling (M): A2

- Prefs: `ReplayGainMode` Off / Track / Album (default Track), `ReplayGainPreamp` (−6…+6 dB),
  `ReplayGainFallbackDb` for untagged files.
- Apply through LibVLC start options. They are global, so changing them needs an engine restart:
  restart only between tracks, or tell the user "applies from the next track".
- Phase 2 (can slip): background `LoudnessScanner` (ffmpeg `ebur128`, low priority, one at a
  time, pauses during playback on the Minimal tier) writes `TrackGainDb` to the DB (migration)
  and sets it per media with `:audio-replay-gain-default` or by volume offset. This fixes loud
  vs quiet YouTube downloads, the most common mismatch in a downloaded library.
- Tests: option builder per mode; scanner output parser on a captured ffmpeg log.

### Step 4 — Output device (S–M): A3

- Enumerate devices on open of Settings → Audio and on `AudioDevice` change events; ComboBox
  with "System default" first. Save the device id; at start, if it is missing, fall back to the
  default and show a one-time toast.
- Revisit `--aout=directsound`: test WASAPI against the crossfade (two players) on Windows. If
  it is stable, switch (lower latency, better device switching); otherwise document why we stay.
- Tests: fallback logic with a fake device list.

### Step 5 — Smoother albums (S–M): A5, A6

- Smart crossfade rule as a pure function (`ShouldCrossfade(current, next, prefs)`) with tests.
- Near-gapless: when crossfade is off or skipped, preload the next file in the standby player
  around 2 s before the end and swap on `EndReached`; measure the remaining gap and record it
  here.

### Step 6 — Accessibility (S): A7

- Mono toggle and balance slider in Settings → Audio; applied between tracks; explained in the
  setting text. Whitelist the needed VLC filter DLLs first (see A7) and extend the release
  script's must-survive check so a later prune cannot drop them silently.

### Later (v0.7+)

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
