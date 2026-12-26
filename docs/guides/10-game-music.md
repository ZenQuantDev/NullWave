# Guide 10: Music that learns your game

> **For agentic workers:** REQUIRED SUB-SKILL: superpowers:subagent-driven-development or superpowers:executing-plans, task by task. Read [the shared rules](README.md) first; they are part of every task.

**Corrections of 26-Dec-2026** (they win over the text below; why: [PLAN-0.7.2.md](../PLAN-0.7.2.md)):

- A toast has one button: "Play". "Never for this game" is only on the settings card.

**Built on 26-Dec-2026, hidden. What differs from the text below:**

- Built without the first step. Tried with the Steam value set by hand, **not with a real running game, and not on Linux: open for the owner.**
- Steam's number counts only while Steam runs: after a crash the number can stay behind.
- A chosen playlist that was deleted falls back to the learned list.
- "Never" stops the offers; the plays still remember the game.
- The number of days per song is dropped: the list ranks by plays.
- The offer stays 30 s. Forgetting a game asks first and also deletes its settings.
- Without the song history the card only says that it is needed; there is no button.

**Goal:** NullWave notices a running Steam game, learns what the user plays with it, and offers that music.

**Architecture:** `IGameDetector` says which game runs. The song history gets the game's number with each play. `GameMix` (pure) makes a list from those plays. `GameWatcher` offers it once per start of a game.

**Tech Stack:** registry on Windows, `/proc` on Linux, sqlite-net. No new package, no network.

**Spec:** [NEXT-FEATURES.md, part 10](../NEXT-FEATURES.md#10-music-that-learns-your-game), detection in [research 16](../RESEARCH.md#16-music-for-the-game-you-are-playing-17-dec-2026). **Needs:** [guide 01](01-song-history.md); better with [guide 05](05-system-notifications.md). **Default until the owner answers:** music may start by itself, but only for games the user ticked.

## Constraints of this feature

- Opt-in. Off: no reading of the registry or of processes, no timer.
- Never interrupts music that plays. At most one offer per start of a game.
- No window over the game, nothing inside the game's process (anti-cheat).
- Names and numbers of games stay in the database: not in logs, not in support bundles, not in profile sharing.
- Learned after at least 20 plays on 3 different days in the same game. The mix has 30 songs.

## Review Focus

1. The game ends or crashes: Steam's value goes back to 0, and later plays must not count for it. (Task 1)
2. Steam runs a tool as a "game" (Wallpaper Engine 431960, SteamVR 250820): offering music for a wallpaper is wrong. (Task 1)
3. The user already listens when the game starts: nothing may change. (Task 4)
4. The history is switched off: say so in the settings, do not learn silently nothing. (Task 5)
5. A backup or support bundle must not show which games are played. (Task 2: the backup contains the history and says so; the support bundle does not)

## First step: the value during a game

- [ ] With the owner, for one native Windows game and, on the laptop, one Proton game: write down `RunningAppID` (Windows) and `SteamAppId` in `/proc/*/environ` (Linux) every 5 s: before, in the launcher, in the game, 1 minute after. Also what is there while only Wallpaper Engine runs. If the value stays 0 on Windows during a game, look at `HKCU\Software\Valve\Steam\Apps\<id>\Running` instead **(memory)**.

---

### Task 1: Which game runs

**Files:** Create `Services/Games/IGameDetector.cs`, `SteamGames.cs`; Test `tests/NullWave.Tests/SteamGamesTests.cs`

**Interfaces, produced:**

```csharp
public sealed record RunningGame(string Id, string Name);          // Id "steam:805550"
public interface IGameDetector { RunningGame? Current(); }
/// <param name="appId">Steam's number of the running game, 0 for none. Reads the registry or /proc in the app, a value in tests.</param>
public sealed class SteamGames(Func<int> appId, Func<IEnumerable<string>> libraryFolders) : IGameDetector
{
    internal static string? NameFrom(string manifest);              // the "name" line of appmanifest_<id>.acf
    internal static IReadOnlyList<string> FoldersFrom(string vdf);  // the "path" lines of libraryfolders.vdf
}
```

- [ ] **Step 1: Failing tests:** 0 gives null; a number with a manifest in the second library folder gives its name; no manifest gives "Steam game 805550"; the tools 431960, 250820 and 228980 give null; a name with quotes (`\"`) is read right; Windows paths with `\\` in the `.vdf` are read right.
- [ ] **Step 2: Implement** without a parser package: one regular expression for `"key" "value"` lines. Linux: only processes of the same user; an `environ` that may not be read is skipped. A folder list is read again only when the number changes.
- [ ] **Step 3:** Expected: all pass on Windows and Linux.

---

### Task 2: The history knows the game

**Files:** Modify `Models/Records/PlayRecord.cs`, `Services/Database/DatabaseService.History.cs`, `Services/Library/LibraryService.Listening.cs` (where `RecordPlay` writes the row); Test `PlayHistoryTests.cs`

**Interfaces, produced:** `PlayRecord.GameId` (`string?`, indexed); `LibraryService.CurrentGame` (`Func<string?>?`, null by default); `List<(Guid TrackId, int Plays, int Days)> GetGamePlays(string gameId)`; `void ForgetGame(string gameId)` (sets the column to null)

- [ ] **Step 1: Failing tests:** a play during a game has the id; without a detector null; a database made with guide 01's table opens and its old rows have null; `ForgetGame` keeps the rows.
- [ ] **Step 2: Implement.** sqlite-net adds the column in `CreateTable`. The game is taken when the play **counts** (after 30 s), so a song started just before the game belongs to it.
- [ ] **Step 3:** Check that the support bundle does not contain the database or this column.

---

### Task 3: The mix

**Files:** Create `Services/Games/GameMix.cs`; Test `tests/NullWave.Tests/GameMixTests.cs`

**Interfaces, produced:** `static IReadOnlyList<Track>? GameMix.Make(IReadOnlyList<(Guid TrackId, int Plays, int Days)> plays, int differentDays, Func<Guid, Track?> find, int seed)`; null = not learned yet

- [ ] **Step 1: Failing tests:** 19 plays: null; 20 plays on 2 days: null; 20 on 3 days: a list; at most 30 songs; a removed song is left out; a song with `SkipCount > PlayCount` is left out; radio and audiobooks are left out; the same seed gives the same order.
- [ ] **Step 2: Implement:** the 30 most played, then shuffled with the seed, so it is not the same order every evening.

---

### Task 4: Offering and starting

**Files:** Create `Services/Games/GameWatcher.cs`, `Models/Records/GameRecord.cs`; Modify `MainViewModel.Integration.cs`, `Preferences.cs`; Test `tests/NullWave.Tests/GameWatcherTests.cs`

**Interfaces, produced:**

- Table `Games`: `Id` (key), `Name`, `long LastSeenUtcMs`, `string? PlaylistId` (the user's own choice), `bool StartByItself`, `bool Never`
- `GameWatcher(IGameDetector, DatabaseService, Func<bool> isPlaying, TimeProvider) : IDisposable` with `event Action<GameOffer>? Offered`; `record GameOffer(string GameId, string GameName, Guid? PlaylistId, IReadOnlyList<Track> Mix, bool Start)`
- `Preferences.GameMusic` (`bool`, false)

- [ ] **Step 1: Failing tests** (`FakeTimeProvider`, a fake detector)

| Test | Checks |
|---|---|
| `One_offer_per_start` | the same game for an hour: 1 offer; ended and started again: a second one |
| `A_short_gap_is_the_same_start` | null for 30 s (level loading, launcher): no second offer |
| `Never_is_never` | `Never`: no offer |
| `Playing_music_is_left_alone` | `isPlaying` true: no offer; stops during the game: still none |
| `The_users_choice_wins` | `PlaylistId` set: offered instead of the mix, also when nothing is learned |
| `Only_a_ticked_game_starts_by_itself` | `Start` equals `StartByItself` |
| `Off_reads_nothing` | switch off or hidden: `Current()` is never called |

- [ ] **Step 2: Implement.** A look every 30 s; the game must be there for two looks, and gone for four looks to count as ended. An offer without `Start` is a toast with "Play" and "Never for this game", and a system notification when guide 05 is built (`important`). With `Start` it plays at once and shows the toast.

---

### Task 5: The card, documents, full check

- [ ] Card in Settings > Audio or General with the switch, then the list of seen games: name, choice (Learned mix, a playlist, Never), the tick "Start with the game", and "Forget this game". When the song history is off: "Needs the song history" with a button to it.

| Key | English | Russian |
|---|---|---|
| `Settings_Games_Title` | Music for your games | Музыка для ваших игр |
| `Settings_Games_Desc` | NullWave sees which Steam game runs and learns what you play with it. This stays on your PC. | NullWave видит, какая игра Steam запущена, и запоминает, что вы под неё слушаете. Это остаётся на вашем ПК. |
| `Settings_Games_Start` | Start with the game | Включать вместе с игрой |
| `Settings_Games_Learning` | Still learning: {0} of 20 plays | Пока учится: {0} из 20 |
| `Settings_Games_Forget` | Forget this game | Забыть эту игру |
| `Games_Offer` | Your music for {0}? | Ваша музыка для {0}? |
| `Games_Never` | Never for this game | Никогда для этой игры |

- [ ] `PRIVACY.md`: which value is read, that the name and number stay in the library database, and that backups contain them. `GUIDE.md`.
- [ ] By hand: one real game on Windows, one Proton game on the laptop; full screen and window; game music and NullWave together.
- [ ] [The checks at the end](README.md#checks-at-the-end-of-every-feature). Proposed commit: `feat: music that learns your Steam games, opt-in`

## Not in this plan

Epic, GOG, Heroic; moods by genre (research 16); lowering the music in the game; anything drawn over the game.
