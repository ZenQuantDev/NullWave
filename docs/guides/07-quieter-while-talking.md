# Guide 07: Quieter while friends talk

> **For agentic workers:** REQUIRED SUB-SKILL: superpowers:subagent-driven-development or superpowers:executing-plans, task by task. Read [the shared rules](README.md) first; they are part of every task.

**Built on 26-Dec-2026, hidden. What differs from the text below:**

- Built before the owner tried Discord's own "Attenuation": **if that is good enough, this feature can go.**
- The app names come from the list of processes; no process is opened.
- Switched on with no app chosen, it picks Discord.
- Gaps of up to 0.3 s still count as talking.
- The next song starts as quiet as the last one ended, when it follows within 2 s. After a pause the music comes back at full volume for about half a second.
- Tried with a quiet tone from another program, not with a real call. The limit of 0.02 is a first guess: **the owner has to try it in Discord.**

**Goal:** The music goes down while someone talks in a chosen app (Discord), and comes back after. Windows only.

**Architecture:** `AppSoundLevels` reads how loud the chosen apps are, ten times a second. `DuckRule` (pure) turns that into a factor. `PlaybackService` multiplies the user's volume with it.

**Tech Stack:** Windows Core Audio through raw calls. No new package, no network.

**Spec:** [NEXT-FEATURES.md, part 7](../NEXT-FEATURES.md#7-quieter-while-friends-talk).

## Constraints of this feature

- The user's volume, the volume control and the saved volume never change.
- Louder than the limit for 150 ms: to 30 % in 0.2 s. Silent for 1.5 s: back in 0.8 s.
- Runs only while music plays, the switch is on and at least one app is chosen.
- It reads levels only. It never opens a game's process and never records sound.

## Review Focus

1. The user moves the volume while the music is lowered: the slider must not jump, and the new volume counts. (Task 2)
2. A crossfade starts while the music is lowered: the new song must not start loud. (Task 2)
3. The switch is turned off, or Discord closes, while the music is lowered: it comes back. (Task 1, 3)
4. Discord plays on another device (headset), the music on speakers. (Task 3)
5. The PC sleeps or the sound device is unplugged during a reading: no crash. (Task 3)

## First step: is it needed?

- [ ] The owner tries Discord > Settings > Voice & Video > **Attenuation** for one evening. It lowers all other apps, also the game. **Good enough: this guide is closed.**
- [ ] If not: a throwaway program prints Discord's level ten times a second during a real call, with someone talking, typing noise, a join sound and silence. From it: the limit (first guess 0.02 of 1.0) and whether noise suppression gives true silence. Write the numbers into Task 1.

---

### Task 1: The rule

**Files:** Create `Services/Audio/DuckRule.cs`; Test `tests/NullWave.Tests/DuckRuleTests.cs`

**Interfaces, produced:**

```csharp
/// <summary>Loudness of the chosen apps in, factor for the music out (1 = untouched). No clock and no Windows in here.</summary>
public sealed class DuckRule(float limit = 0.02f, float low = 0.3f)
{
    public float Next(float peak, TimeSpan now);
    public void Reset();
}
```

- [ ] **Step 1: Failing tests** (`Run(peak, ms)` calls `Next` every 100 ms and returns the last factor)

```csharp
[Fact] public void A_click_does_nothing()          { Run(0.5f, 100); Assert.Equal(1f, Run(0f, 2000)); }
[Fact] public void Talking_lowers_the_music()      => Assert.Equal(0.3f, Run(0.5f, 500), 2);
[Fact] public void Short_pauses_do_not_pump()      { Run(0.5f, 500); Assert.Equal(0.3f, Run(0f, 1400), 2); }
[Fact] public void After_silence_it_comes_back()   { Run(0.5f, 500); Assert.Equal(1f, Run(0f, 2500), 2); }
[Fact] public void It_never_jumps()
{
    // no step is larger than the 0.2 s way down allows
    var last = 1f;
    for (var t = 0; t < 5000; t += 100)
    {
        var f = _rule.Next(t < 1500 ? 0.5f : 0f, TimeSpan.FromMilliseconds(t));
        Assert.InRange(Math.Abs(f - last), 0, 0.36f);
        last = f;
    }
}
[Fact] public void A_long_gap_between_readings_ends_untouched() { Run(0.5f, 500); Assert.Equal(1f, _rule.Next(0f, TimeSpan.FromMinutes(10))); }
```

- [ ] **Step 2: Implement** with the time of the last loud reading and a straight line towards the goal. **Step 3:** 6 passed.

---

### Task 2: The factor in the player

**Files:** Modify `Services/Audio/PlaybackService.cs`; Test `tests/NullWave.Tests/PlaybackDuckTests.cs`

**Interfaces, produced:** `float Duck { get; set; }` (0.1 to 1, start 1), `private int Effective => (int)Math.Round(_targetVolume * _duck)`

- [ ] **Step 1: List every use** of `_targetVolume` (`grep -n _targetVolume`; 25-Dec-2026: setter and getter, `PushVolume`, the pushes at start and resume, `VolumeShare`, both lines in `FadeVolumeAsync`, the end of `CrossfadeToAsync`, one log line). A value that goes **to VLC** uses `Effective`. A value that goes **back to the app** uses `_targetVolume`. `VolumeShare` divides by `Effective`.
- [ ] **Step 2: Failing tests** (engine not started, so no sound device is needed): `Volume` returns what was set, also with `Duck = 0.3`; `Duck` is limited to 0.1-1; `Effective` (internal) is 24 for volume 0.8 and factor 0.3.
- [ ] **Step 3: Implement.** The getter returns `_targetVolume / 100f` **whenever `_duck < 1`**; otherwise as today, because it also reports a volume that was changed outside. The setter of `Duck` pushes to the active player only when no fade runs; a fade reads the new value at its next step (every 32 ms).
- [ ] **Step 4:** All playback and crossfade tests pass unchanged.

---

### Task 3: How loud the apps are

**Files:** Create `Services/Audio/AppSoundLevels.cs`, `Services/Audio/VoiceDucker.cs`; Modify `Models/Settings/Preferences.cs`, `MainViewModel.Integration.cs`; Test `tests/NullWave.Tests/VoiceDuckerTests.cs`

**Interfaces, produced:**

- `interface IAppSoundLevels : IDisposable { IReadOnlyList<string> Apps(); float Peak(IReadOnlySet<string> apps); }` (names are exe names without a path, lower case)
- `VoiceDucker(IAppSoundLevels levels, PlaybackService player, PreferencesService prefs, TimeProvider clock) : IDisposable`, `void Update(PlaybackState state)`
- `Preferences`: `bool DuckForVoice` (false), `List<string> DuckApps` (empty)

- [ ] **Step 1: Failing tests** with fake levels: not playing, switched off, no app chosen or hidden = `Peak` is never called; turned off while lowered = `Duck` is 1 at once; a reading that throws = `Duck` goes back to 1, and the next try is after 5 s.
- [ ] **Step 2: Implement Windows.** `IMMDeviceEnumerator` > all active output devices > `IAudioSessionManager2` > sessions > `IAudioMeterInformation.GetPeakValue`. List of sessions every 5 s, levels every 100 ms, on one background thread. NullWave's own session is skipped. The app's name comes from the session's process id with `PROCESS_QUERY_LIMITED_INFORMATION`; a process that does not allow it is left out. On Linux `VoiceDucker` is not made.
- [ ] **Step 3:** Expected: tests pass. By hand: processor use in Task Manager with it on, expected under 0.5 %.

---

### Task 4: The card, documents, full check

- [ ] Card in Settings > Audio (Windows only): switch, and a list "Which apps?" from `Apps()` with Discord, TeamSpeak, Mumble, Teams and Zoom first, others below "Also making sound now". One line when Discord is chosen: "If Discord's own Attenuation is on, the music is lowered twice."

| Key | English | Russian |
|---|---|---|
| `Settings_Audio_Duck_Title` | Quieter while friends talk | Тише, когда говорят друзья |
| `Settings_Audio_Duck_Desc` | Lowers only the music, not your game, while a chosen app makes sound. | Приглушает только музыку, а не игру, пока выбранное приложение издаёт звук. |
| `Settings_Audio_Duck_Apps` | Which apps? | Какие приложения? |
| `Settings_Audio_Duck_Discord` | If Discord's own Attenuation is on, the music is lowered twice. | Если в Discord включено приглушение, музыка станет тише дважды. |

- [ ] `PRIVACY.md`: "This reads only how loud an app is. Nothing is recorded." `GUIDE.md`: one paragraph with the Discord setting.
- [ ] By hand, about an hour: a real call with a game; volume change, pause, crossfade and a song change while someone talks.
- [ ] [The checks at the end](README.md#checks-at-the-end-of-every-feature). Proposed commit: `feat: quieter music while friends talk (Windows)`

## Not in this plan

Linux (PipeWire), voice chat inside a game (cannot be told from the game), settings for limit and times, lowering other apps.
