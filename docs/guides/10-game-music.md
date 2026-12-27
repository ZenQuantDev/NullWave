# Guide 10: Music that learns your game

**State:** built on 26-Dec-2026, **hidden**, opt-in. Design: [NEXT-FEATURES.md, part 10](../NEXT-FEATURES.md#10-music-that-learns-your-game), detection in [research 16](../RESEARCH.md#16-music-for-the-game-you-are-playing-17-dec-2026).

**Open and unverified**
- Detection worked with a real start of tModLoader on Windows and of Terraria on Fedora (27-Dec-2026). Not tried: Proton games, "Start with the game" with a real start, offering over full screen.
- Games outside Steam are not detected.
- When shown: `GUIDE.md`, `PRIVACY.md` (which value is read; names stay in the library database, backups contain them).

## What it does

With "Music for your games" on (a card in Settings > General), NullWave notices a running Steam game, remembers which game each counted play belongs to, and once per game start offers that music ("Play"). After 20 plays on 3 different days it makes a mix of the 30 most played. Per game you can pick a playlist, "Never", "Start with the game", or "Forget this game".

## Where the code is

- `Services/Games/SteamGames.cs` (`IGameDetector` is declared there), `GameMix.cs`, `GameWatcher.cs`
- `Models/Records/GameRecord.cs`, `PlayRecord.GameId`, `Services/Database/DatabaseService.Games.cs`
- `ViewModels/Settings/GameMusicViewModel.cs`, `ViewModels/Shell/MainViewModel.Games.cs`
- Tests `SteamGamesTests.cs`, `GameMixTests.cs`, `GameWatcherTests.cs`, `GameMusicViewModelTests.cs`

## Rules and reasons

- Off or hidden: no registry or process reading, no timer.
- Never interrupts music that plays; one offer per game start; a short gap (loading, launcher) is the same start. No window over the game, nothing inside its process (anti-cheat).
- Only a ticked game starts music by itself.
- Game names and ids stay in the database: not in logs, support bundles or profile sharing.
- Steam's number counts only while Steam runs (it can stay after a crash). Tools such as Wallpaper Engine and SteamVR are ignored.
- "Never" stops the offers, but plays still remember the game. Forgetting asks first and deletes the game's settings.
- A deleted chosen playlist falls back to the learned mix. Without the song history the card only says it is needed.
- The toast stays 30 s and has one button; "Never" is on the card.

## Not built

Epic, GOG, Heroic; moods by genre; lowering music in the game; anything drawn over the game.
