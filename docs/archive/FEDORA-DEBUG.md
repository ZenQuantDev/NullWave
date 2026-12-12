# Fedora debugging brief (written 2026-12-11)

> Overview of everything done afterwards (packaging, output device, shutdown signals, what is left): [LINUX-HANDOFF.md](../LINUX-HANDOFF.md).
>
> Done: the results, measurements and fixes are in [FEDORA-DEBUG-LOG.md](../FEDORA-DEBUG-LOG.md). The hypotheses below for bugs 1 and 3 were tested; the cause was an output restart, not a stall until a seek.

For a Claude Code session on the Fedora laptop. It is self-contained: read it first, then `docs/INSTALL.md`
and `docs/DEV-CONTROL.md`.

## What this is
NullWave: a .NET 10 / Avalonia music app. Branch `dev/v0.6.6`. Audio goes through LibVLC.
Machine: Fedora Linux 45 Workstation, x64, .NET 10.0.13, system VLC 3.0.24, laptop with Intel Iris Xe.

## Rules from the user (follow strictly)
- Do not commit or push until the user says so. Later: one commit per topic, no Co-Authored-By or AI lines.
- Never open `.env`, never read or print API keys or the identity key.
- Test on a scratch data folder. `~/NullWaveDev` is real data: ask before using it, and delete nothing there.
- Never kill a NullWave the user started.
- Smallest change that works, reuse existing helpers, prefer free keyless providers.
- Do not change the look of the main window unless asked. Use only real text and features.
- After each change: `dotnet build`, then `dotnet test tests/NullWave.Tests`.
- Answer shortly. End with what was not checked and what is risky.

## Start from the pushed branch
Run `git pull` on `dev/v0.6.6` first. The Windows work of 2026-12-11 (effects tier choice, artist info, lyrics and
queue animations, quieter logs, CI changes) is committed there, so everything in this repo is current. The audio
code was not touched by that work. Windows-side open items are in `docs/PROJECT-STATE.md` ("Open after 2026-12-11").

## Setup
1. `dotnet build` and `dotnet test tests/NullWave.Tests` first. Note any Linux-only failure.
2. `.mcp.json` already offers the `nullwave-dev` tools (launch, click, screenshot, logs). They are **untested on
   Linux**: if they fail, that is a finding. Fall back to `dotnet run --dev --home /tmp/nw-test`.
3. The equalizer and Mono controls only exist in dev mode (`--dev`).
4. Test audio: generated test tracks are silent. Copy one or two files from `~/Music` into the scratch folder
   (read the originals only) and import the copies. Use the Lofi radio stream for the radio case.
5. Logs: `<data folder>/logs`. Start-up showed `yt-dlp → not found`, so install yt-dlp before testing downloads.
6. For audio logs, temporarily replace `--quiet` with `-vv` in `AudioSettings.EngineArgs` (revert afterwards).

## Bugs the user reported (do these first)
1. Turning the equalizer on drops the audio completely until seeking back a couple of seconds.
2. With the equalizer on, the audio is quieter.
3. Toggling Mono audio drops the audio the same way.

### Code
- `Services/Audio/PlaybackService.cs`: `ApplyEqualizer` / `ApplyEqualizerNow` (about lines 114-149), applied to
  both players.
- `Services/Audio/AudioSettings.cs`: `EngineArgs` adds `--audio-filter=mono` **only when the engine starts**.
- `ViewModels/Shell/MainViewModel.Integration.cs`: `ApplyLiveAudioSettings` (equalizer is off while Mono is on).
- `ViewModels/Settings/SettingsViewModel.Audio.cs`: the toggles.

### Bug 2: cause confirmed in VLC 3.0 source
- `modules/audio_filter/equalizer.c`: output = `preamp_gain * (0.25 * input + bands)`. 0.25 is -12 dB, and the
  module's default preamp is **+12 dB** to make up for it.
- `lib/audio.c`: `libvlc_audio_equalizer_new` starts at preamp **0 dB**.
- NullWave passes the user's preamp (default 0), so a flat equalizer plays about 12 dB quieter.
- Fix to try: `eq.SetPreamp(Math.Min(20f, 12f + userPreamp))`. Keep the preamp shown to the user unchanged.
  Check flat on/off by ear and for clipping with boosted presets. Add a small test for the mapping.

### Bugs 1 and 3: hypothesis, not proven
VLC 3 sets the player's whole `audio-filter` list when an equalizer is set or unset, which rebuilds the filter
chain on a running output. On Linux the output seems to stay silent until a seek flushes it. Mono at toggle time
only does something live if an equalizer had been set (it is then unset), which is the same path.

Check, in this order:
- Reproduce with `-vv` and read what VLC logs at the moment of the toggle.
- Which audio output VLC picked (PulseAudio or PipeWire), and whether `--aout=pulse` behaves differently.
- Whether it also happens with the equalizer enabled **before** pressing play, and on Windows.
- Possible fix: after set/unset on a playing player, re-set the current position (a tiny seek). Live radio
  cannot seek: it may need a restart of the stream. Slider moves call this repeatedly, so do it only on on/off.
- Mono alone, set before start: does it actually produce mono? And toggling it with no equalizer ever set does
  nothing until restart: the UI does not say so.

## Then test everything else
Use `docs/V0.6.6-MANUAL-TESTS.md`. On Linux check especially:
- Playback: local files, radio, crossfade, ReplayGain, output device switch, speed, sleep timer.
- MPRIS media keys and the desktop media widget.
- Downloads after installing yt-dlp (ffmpeg is installed, JS runtime is node).
- Drag and drop, file browser, tray/close, wallpapers, theme switching, Wayland vs X11 oddities.
- Pairing with the Windows PC (needs both on the same commit; see below).

### Seen in the user's Fedora log, worth checking
- `[SecretService] secret-tool availability check failed (exit 2)`: where are keys stored then, and does the user
  get told? Do not print key values.
- `PlaybackService.Play took 1625 ms: stop=1623ms` when leaving a radio stream (also 696 ms). Is it on the UI thread?
- UI stalls: 559 ms at start, 418 ms opening Profile, 250 ms opening Settings.
- `Classic Vinyl HD` was marked **Dead** right after Radio Browser timed out. Suspicion: a provider timeout is
  treated as a dead station.
- `Local file tags read` repeats several times for the same files (Baby Jane "Air", Dr. Dre, PASTEL GHOST "IRIS"):
  duplicate library entries, or the same file read again?
- `[EFFECTS] gpu=Unknown`: on Linux only the GPU vendor is read, never a name.
- Your log was from the commit before the log clean-up; after the pull, the MusicBrainz stack-trace spam, the
  "Registered plugin" lines and the key-access lines should be gone. If they are not, say so.

## Pairing test (later, once both machines have the same commit)
Host: Profile → Sharing, allow pairing, copy a fresh invite, keep that page open (the Allow prompt is only there).
Joiner: paste within 5 minutes, Join, compare the 6-digit codes, Allow. Fedora's default firewall zone usually
leaves port 53318 reachable; check `firewall-cmd` if it fails. Pairing exchanges names and the profile card only.

## Report back
For each bug: reproduced or not, the cause with the log lines, the fix or proposed diff, and what was not tested.
