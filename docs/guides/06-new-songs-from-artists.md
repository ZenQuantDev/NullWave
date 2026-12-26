# Guide 06: New songs from your artists

> **For agentic workers:** REQUIRED SUB-SKILL: superpowers:subagent-driven-development or superpowers:executing-plans, task by task. Read [the shared rules](README.md) first; they are part of every task.

**Corrections of 26-Dec-2026** (they win over the text below; why: [PLAN-0.7.2.md](../PLAN-0.7.2.md)):

- "In the library" is asked only for kind `single`. For an album it would hide a new album whose title song the user has.

**Built on 26-Dec-2026, hidden, with MusicBrainz instead of Deezer** (the Deezer plugin itself was removed the same day). [Deezer's terms](https://developers.deezer.com/termsofuse) (read on 26-Dec-2026) allow access only to developers Deezer approved, and no own database of its content. MusicBrainz needs no key and is already in the app. **What differs from the text below:**

- Contracts 1.4: `FindArtistsAsync(name, limit, ct)` and `GetReleasesAsync(artistId, DateOnly since, ct)`; null means "no answer". `ArtistHit` has `About` (country, kind) instead of a picture and fans. MusicBrainz plugin 1.1.0.
- Live, remix, compilation, DJ mix and demo releases are left out, and so are releases with only a year. "(Taylor's Version)" counts as new.
- One button "Listen or add" (opens the online search) instead of two that would do the same.
- The button is on the artist's page, the "New" card on the Artists page.
- Following shows nothing at that moment, only what comes out later. Stopping takes one click and forgets what was found.
- An artist without an answer is asked again an hour later, not the next day. Three silent answers in a row end the round: MusicBrainz is often busy (503).
- A cover that is not there yet at the first look is not looked for again.
- **Open for the owner:** follow a few real artists for some weeks, small and Georgian ones too.

**Goal:** A "New" list with fresh releases of artists the user chose, each with "Listen" and "Add".

**Architecture:** The Deezer plugin answers two new questions (which artists have this name, what did this artist release). `ReleaseFilter` (pure) keeps what is really new. `ArtistWatchService` asks once a day and saves what was shown.

**Tech Stack:** plugin contracts, sqlite-net, `OnlineSearch`. No new package, no new address (`api.deezer.com` is known).

**Spec:** [NEXT-FEATURES.md, part 6](../NEXT-FEATURES.md#6-new-songs-from-your-artists). **Default until the owner answers:** at most 50 artists.

## Constraints of this feature

- Nothing is downloaded by itself.
- With the Deezer plugin off, the feature is off and says why.
- Two requests a second at most, one round a day, 60 s after the start.
- A release counts as new when its date is on or after the day of following and at most 60 days old.

## How the plugin part is done

A new plugin **kind** would need a new class for every combination in `StoreProviders.cs`, because a store plugin's class is chosen by its exact set of kinds. So this uses **a new flag and methods with an empty default** on the interface that exists. Old plugins keep working without a change, and `Capabilities` already travels from the plugin's process to the app.

`ContractsInfo.ApiVersion` goes from 1.3 to **1.4**, once, together with `TrackDetails.Duration` of [guide 09](09-album-version.md). The Deezer plugin becomes **1.1.0**. Version 1.0.0 is packed and signed in `artifacts/store/` and goes out with 0.7.1: do not change that package. The owner signs and publishes the new one.

## Review Focus

1. Two artists with one name: following the wrong one. The user sees picture and name before the first check. (Task 4)
2. Anniversary and deluxe editions of old albums: the first test artist had only these. (Task 2)
3. Deezer sends dates like `0000-00-00`. (Task 1)
4. The Deezer plugin is off, or an old one without the new methods: no error, a clear line. (Task 3)
5. An album with 20 songs of which the user has 3 as singles. (Task 2: shown as one album)

## First step: 20 of the owner's artists

- [ ] A throwaway script asks `https://api.deezer.com/search/artist?q=<name>&limit=5` and `https://api.deezer.com/artist/<id>/albums?limit=50` for the 20 most played artists, 1 request a second. **The names go to Deezer: ask the owner first**, or use 20 public names of the same kind (small, Georgian, Russian, big).

Write down: right artist first (yes or no), newest date, how many "new" ones are re-releases, answer code when asked too fast. **Fewer than 14 of 20 right: stop** and look at MusicBrainz, which has dates but asks for one request a second.
- [ ] Read Deezer's terms for this use and write the result into the design. Not allowed: the feature ends here.

---

### Task 1: Contracts and the Deezer plugin

**Files:** Modify `plugins/NullWave.Plugins.Contracts/ProviderInterfaces.cs`, `TrackModels.cs`, `ContractsInfo.cs`, `plugins/NullWave.Plugins.Deezer/DeezerPlugin.cs` and its `plugin.json`, `Services/Plugins/Store/PluginHostProcess.cs`, `StoreProviders.cs`, `docs/PLUGINS.md`; Test `tests/NullWave.Tests/ProviderPluginsTests.cs` (`Deezer_live_shapes_parse`), `tests/NullWave.Tests/StoreProviderKindsTests.cs`

**Interfaces, produced:**

```csharp
// MetadataCapabilities
Releases = 32

// TrackModels.cs
public sealed record ArtistHit(string Id, string Name) { public string? ImageUrl { get; init; } public long? Listeners { get; init; } }
/// <param name="Kind">"album", "ep" or "single", as the source says.</param>
public sealed record ReleaseInfo(string Id, string Title, DateOnly Date, string Kind) { public string? CoverUrl { get; init; } }

// IMetadataProvider, with default bodies, called only when Capabilities has Releases
Task<IReadOnlyList<ArtistHit>> FindArtistsAsync(string name, int limit, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<ArtistHit>>([]);
Task<IReadOnlyList<ReleaseInfo>> GetReleasesAsync(string artistId, int limit, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<ReleaseInfo>>([]);
```

- [ ] **Step 1: Failing tests:** `ParseReleases` with a saved answer of the first step: three entries, one with `0000-00-00` (left out), one without a cover. `ParseArtists` with two of the same name. An artist id that is not a number makes no request.
- [ ] **Step 2: The plugin's process.** New lines in `AnswerAsync`: `"artists"` and `"releases"`. In `StoreProviders.cs` the two methods with `CallAsync`, answers cleaned like the others (`WebUrl` for pictures, entries without id or title dropped, at most 100). Test in `StoreProviderKindsTests`: a plugin made with contracts 1.3 (without the methods) answers with an empty list.
- [ ] **Step 3:** `--filter "FullyQualifiedName~ProviderPluginsTests|FullyQualifiedName~StoreProviderKinds"`. Expected: all pass.

---

### Task 2: What is really new

**Files:** Create `Services/Library/ReleaseFilter.cs`; Test `tests/NullWave.Tests/ReleaseFilterTests.cs`

**Interfaces, produced:** `static IReadOnlyList<ReleaseInfo> ReleaseFilter.Fresh(IEnumerable<ReleaseInfo> releases, DateOnly followedSince, DateOnly today, IReadOnlySet<string> seenIds, Func<string, bool> inLibrary)`

- [ ] **Step 1: Failing tests**

```csharp
[Theory]
[InlineData("New Song", true)]
[InlineData("Album (10th Anniversary Edition)", false)]
[InlineData("Album (Deluxe)", false)]
[InlineData("Song - Remastered 2011", false)]
[InlineData("Song (Live at Wembley)", false)]
[InlineData("Live Forever", true)]            // the word is part of the title
[InlineData("Karaoke Queen", true)]
[InlineData("Song (Karaoke Version)", false)]
public void Editions_are_not_new(string title, bool shown) => Assert.Equal(shown, Fresh(title, daysAgo: 3).Count == 1);

[Theory]
[InlineData(60, true)] [InlineData(61, false)]   // days old
public void Old_releases_are_left_out(int daysAgo, bool shown) => Assert.Equal(shown, Fresh("S", daysAgo).Count == 1);
```

Also: before the day of following, already seen, in the library, the same title twice (single and album: one line), and a date in the future (shown: "comes on …" is not built, so it is left out until its day).

- [ ] **Step 2: Implement.** The words (*remaster, anniversary, deluxe, edition, live, karaoke, instrumental, outtakes, remix, sped up, slowed*) count only inside brackets or after " - ". Newest first.
- [ ] **Step 3:** Expected: all pass.

---

### Task 3: Following and asking

**Files:** Create `Models/Records/FollowedArtistRecord.cs` (both records), `Services/Database/DatabaseService.Artists.cs`, `Services/Library/ArtistWatchService.cs`; Modify `DatabaseService.cs`, `MainViewModel.Integration.cs`; Test `tests/NullWave.Tests/ArtistWatchTests.cs`

**Interfaces, produced:**

- Tables `FollowedArtists` (`ArtistKey` key, `Name`, `SourceId`, `long SinceUtcMs`, `long LastCheckedUtcMs`) and `SeenReleases` (`ReleaseId` key, `ArtistKey`, `Title`, `Kind`, `Date` as `yyyy-MM-dd`, `CoverUrl`, `int State`: 0 new, 1 dismissed, 2 added)
- `ArtistWatchService(DatabaseService, LibraryService, Func<IMetadataProvider?> source, TimeProvider, TimeSpan? pause = null)`: `const int MaxArtists = 50`, `Task<IReadOnlyList<ArtistHit>> FindAsync(string name, ct)`, `bool Follow(string artistKey, ArtistHit hit)` (false at 50), `void Unfollow(string artistKey)`, `Task CheckDueAsync(ct)`, `IReadOnlyList<SeenReleaseRecord> New()`, `void SetState(string releaseId, int state)`, `event Action? Changed`

- [ ] **Step 1: Failing tests** with a fake provider that counts its calls: once in 24 hours per artist; the 51st artist is refused; an error for one artist does not stop the others and is tried again next day; no provider with `Releases`: no call; dismissed ones do not come back; hidden: no call.
- [ ] **Step 2: Implement.** `source` = the active metadata provider with the flag, else any working one with it (`MetadataLookup.Working` shows how). Calls through `ProviderCaller`. `inLibrary` uses `TrackNormalizer.IdentityKey(title, artist)`.
- [ ] **Step 3:** Expected: all pass.

---

### Task 4: What the user sees

- [ ] **Artist page:** button "Tell me about new songs". It opens a small dialog with up to 5 found artists (picture, name, number of fans); the user picks one or "None of these". When followed, the button says "Following".
- [ ] **The list:** a card on top of the artist view, only when something is new: cover, title, artist, date, "Listen", "Add", "Not interested". No new main page.
- [ ] **Listen and Add** open the existing online search with "artist title" (`MainWindow.OpenOnlineSearch(vm, query, onAdded)`); `onAdded` sets the state to 2. Hits are not chosen by themselves in version 1.

| Key | English | Russian |
|---|---|---|
| `Artist_Watch` | Tell me about new songs | Сообщать о новых песнях |
| `Artist_Watching` | Following | Вы следите |
| `Artist_Watch_Pick` | Which one do you mean? | Кого вы имеете в виду? |
| `Artist_Watch_None` | None of these | Никого из них |
| `Artist_Watch_Full` | You follow 50 artists. Stop following one first. | Вы следите за 50 исполнителями. Сначала уберите кого-нибудь. |
| `Artist_Watch_NoSource` | Turn on the Deezer plugin to use this. | Чтобы это работало, включите плагин Deezer. |
| `Artist_New` | New from your artists | Новое от ваших исполнителей |
| `Artist_New_Hide` | Not interested | Не интересно |

---

### Task 5: Documents and the full check

- [ ] `PRIVACY.md`, at Deezer: "If you follow an artist, NullWave asks Deezer about that artist's releases about once a day." `NetworkHosts`: the purpose text of `api.deezer.com`.
- [ ] `docs/PLUGINS.md`: contracts 1.4, the flag and both methods. `NEXT-FEATURES.md`: state.
- [ ] [The checks at the end](README.md#checks-at-the-end-of-every-feature). Proposed commit: `feat: new releases of artists you follow (plugin contracts 1.4)`

## Not in this plan

Downloading by itself, choosing the best hit by length (comes with guide 09), concerts, a release calendar, MusicBrainz as a second source.
