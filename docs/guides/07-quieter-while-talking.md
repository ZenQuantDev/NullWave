# Guide 07: Quieter while friends talk

**State:** built on 26-Dec-2026, **hidden**, **Windows only**. **Implemented, not properly verified** (owner). Design: [NEXT-FEATURES.md, part 7](../NEXT-FEATURES.md#7-quieter-while-friends-talk).

**Open and unverified**
- **Never run with a real Discord call.** Tried with a quiet tone from another program (down, back after 1.5 s, no measurable load). The limit 0.02 is a first guess.
- Not tried: two sound devices, unplugging, sleep.
- **Owner decision:** it was built before trying Discord's own "Attenuation" (Settings > Voice & Video). If that is good enough, this feature can go.
- Left as it is: some Windows sound objects are released late.
- When shown: `GUIDE.md` with the Discord setting, and the privacy line "only how loud an app is; nothing is recorded".

## What it does

A card in Settings > Audio: a switch and "Which apps?" (with no choice it picks Discord). While a chosen app makes sound, only NullWave's music goes to 30 % (after 150 ms, in 0.2 s); after 1.5 s of silence it comes back in 0.8 s. Gaps up to 0.3 s still count as talking.

## Where the code is

`Services/Audio/DuckRule.cs` (pure), `AppSoundLevels.cs`, `VoiceDucker.cs`; `PlaybackService.Duck` and `Effective`; `ViewModels/Settings/VoiceDuckViewModel.cs`, `ViewModels/Shell/MainViewModel.VoiceDuck.cs`, `Views/Settings/AudioTab.axaml`. Tests `DuckRuleTests.cs`, `VoiceDuckerTests.cs`, `VoiceDuckViewModelTests.cs`.

## Rules and reasons

- Your volume, its slider and the saved volume never change.
- Levels only: no sound is recorded, no process is opened (names come from the process list).
- Runs only while music plays, with the switch on and an app chosen.
- The next song starts as quiet as the last ended when it follows within 2 s. After a pause the music is at full volume for about half a second.

## Not built

Linux (PipeWire), voice chat inside a game, settings for limit and times.
