# Guide 18: Free sources instead of paid ones

> **For agentic workers:** REQUIRED SUB-SKILL: superpowers:executing-plans, task by task. Read [the shared rules](README.md) first.

**State:** **built on 26-Dec-2026**. The owner approved it the same day. What differs from the plan: "Decided while building" at the end.

**Goal:** Everything Last.fm gave NullWave comes from free sources, without a key and without an account.

**Architecture:** No new plugin. The Wikipedia lookup, which already gives the biography, also gives a photo with its credit. The MusicBrainz plugin also asks ListenBrainz (same foundation, MetaBrainz) for tags and similar artists. Last.fm stays as an optional plugin.

**Tech stack:** .NET 10, Avalonia 12, xUnit. No new package.

**Visible:** for everyone. It repairs what Last.fm's change broke; it is not a new feature.

## What was checked (26-Dec-2026)

**Last.fm.** Since 1 December, lookups need the key owner to have Pro. [Scrobbling does not](https://support.last.fm/t/api-keys-will-require-pro-from-1st-december/121030): an existing key keeps sending plays for free. Only making a **new** key needs Pro. NullWave's texts say that scrobbling needs Pro, which is wrong.

| Last.fm gave | Free replacement | Key | Result with public artists and songs |
|---|---|---|---|
| Tags of a song | MusicBrainz (today) **plus ListenBrainz** | no | 20 songs: 16 have tags today, 19 with both. MusicBrainz said "busy" to 31 of 48 requests, ListenBrainz to none |
| Biography | Wikipedia (today) | no | 26 of 30 artists |
| Artist photo | **Wikipedia** | no | 21 of 30 artists, 2 more pictures were only a logo or a signature |
| Similar artists | **ListenBrainz** | no | 25 of the 26 artists MusicBrainz answered for |
| Cover, album, length | MusicBrainz and Cover Art Archive (today) | no | unchanged |
| Sending plays | ListenBrainz, Libre.fm (both exist); Last.fm with an old key | free account | not tried again |
| Number of listeners | none without an account | - | the line stays hidden |

**Not suitable**

| Service | Why |
|---|---|
| [TheAudioDB](https://www.theaudiodb.com/docs_terms_of_use.php) | free key only for development; an app in an app store needs a paid plan |
| Deezer | its terms allow only approved developers (removed) |
| ListenBrainz "popular songs", "radio" and `metadata/lookup` | [need a token](https://blog.metabrainz.org/2025/12/11/we-cant-have-nice-things-because-of-ai-scrapers/) since December 2025 |
| fanart.tv, Discogs | their terms could not be opened; not needed |

**Rules of the free sources**

- [Wikimedia](https://www.mediawiki.org/wiki/Wikimedia_APIs/Rate_limits): 200 requests a minute with a User-Agent that has a contact address, else **10**. NullWave's has none today. A photo without any User-Agent is refused (403, tried), and `UrlGuard.CreateImageClient` sends none.
- Photos are mostly CC BY or CC BY-SA: author and licence must be shown.
- [Tags of MusicBrainz](https://musicbrainz.org/doc/About/Data_License) are CC BY-NC-SA: free for a free app, with credit. If NullWave ever earns money, ask MetaBrainz first.
- `labs.api.listenbrainz.org` is experimental and may lose an address. Then everything works as today.

**Other services with a key:** all optional, and each has a keyless one next to it.

| Key | Without it |
|---|---|
| YouTube Data API (free) | yt-dlp does the same |
| OpenWeather, WeatherAPI.com (free plans), AccuWeather (price not checked) | Open-Meteo, MET Norway |
| AcoustID (free, non-commercial) | only for "Identify by sound", hidden |
| SoundCloud, Spotify | saved, but nothing uses them: Task 4 |

## Global constraints

- Only branch `dev/v0.7.2`. No commit.
- Nothing is sent that is not sent today to MusicBrainz or Wikipedia: artist and title. New receivers: `listenbrainz.org`, `wikimedia.org`. Both go into `Helpers/NetworkHosts.cs` and `PRIVACY.md`.
- A photo without a readable licence is not shown.
- An answer from ListenBrainz never sets album, cover or length: for "Get Lucky" it named a cover version's album.
- A missing or failing free source changes nothing else and shows no message.

## Review focus

1. Two artists with one name: no photo of the wrong person. → Task 1, `A_page_without_music_gives_no_photo`
2. The picture is a signature or a logo. → Task 1, `A_drawing_is_not_a_photo`
3. MusicBrainz is busy for the whole 8 seconds: the tags from ListenBrainz must still arrive. → Task 2, `A_busy_MusicBrainz_does_not_lose_the_tags`
4. The song was only found by ListenBrainz: "Find the album version" must not take it for "length known". → Task 2, `A_song_without_a_length_counts_as_unknown`
5. Offline: the saved photo still has its credit. → Task 1, `The_credit_is_saved_with_the_artist`

---

### Task 1: Artist photos from Wikipedia

**Files:** Modify `Services/Integration/WikipediaBio.cs`, `Services/Integration/MetadataLookup.cs`, `Helpers/AppVersionInfo.cs`, `Helpers/UrlGuard.cs`, `plugins/NullWave.Plugins.Contracts/TrackModels.cs` and its `CHANGELOG.md`, `Services/Plugins/Store/StoreProviders.cs`, `ViewModels/Library/TrackDetailViewModel.cs`, `Views/Controls/TrackDetailView.axaml`, `ViewModels/Profile/UserProfileViewModel.Stats.cs` and its view, both `Locales`, `Helpers/NetworkHosts.cs`, `PRIVACY.md`. Test: `WikipediaBioTests.cs`, `ArtistInfoMergeTests.cs`, `ArtistCacheTests.cs`

**Interfaces, produced:**
- `ArtistDetails.ImageCredit` and `ArtistDetails.ImagePage`, both `string?`, "Since 1.4" (1.4 is not published yet)
- `static string AppVersionInfo.UserAgent`: `NullWave/<version> (+https://github.com/ZenQuantDev/NullWave)`; used by `WikipediaBio` and `UrlGuard.CreateImageClient`
- `static Task<ArtistDetails?> WikipediaBio.FetchAsync(string artist, CancellationToken ct)`
- `internal static WikiPage? WikipediaBio.Pick(string json, string artist)`, `internal sealed record WikiPage(string Bio, string? PhotoFile, string? PhotoUrl)`
- `internal static (string Credit, string Page)? WikipediaBio.ReadCredit(string json)`
- `MetadataLookup`: `bioFallback` becomes `Func<string, CancellationToken, Task<ArtistDetails?>>? wikipedia`

**Requests:** the existing one gets `|pageimages`, `piprop=name|thumbnail`, `pithumbsize=500`, `pilicense=free`. With a photo, a second one to `commons.wikimedia.org`: `prop=imageinfo`, `iiprop=extmetadata|url`, `iiextmetadatafilter=Artist|LicenseShortName`. For Cyrillic names the titles also end in ` (группа)`, ` (певец)`, ` (певица)`, ` (рэпер)`, ` (музыкант)`; without them "Кино" is not found.

**Credit:** `Artist` without HTML, at most 80 characters, then the licence: `Jane Doe, CC BY-SA 4.0`. No author: only the licence. No licence: null, so no photo. `Page` is `descriptionurl`.

- [x] **Failing tests**

| Test | Checks |
|---|---|
| `The_page_gives_text_and_photo` | `Pick` on a saved answer: bio, file name, 500 px address |
| `A_page_without_music_gives_no_photo` | the football league page: null |
| `A_drawing_is_not_a_photo` | file `Nujabes_sig.svg`: bio yes, photo null |
| `The_credit_names_author_and_licence` | `<a href="…">Jane Doe</a>` and `CC BY 2.0` → `Jane Doe, CC BY 2.0` |
| `Without_a_licence_there_is_no_credit` | null |
| `The_photo_of_a_source_wins_and_keeps_its_own_credit` | a source with a photo and Wikipedia: the source's photo, and not Wikipedia's credit |
| `Wikipedia_fills_a_missing_photo_even_if_a_source_has_a_long_text` | bio from the source, photo and credit from Wikipedia |
| `The_credit_is_saved_with_the_artist` | `SaveArtistInfo`, `SavedArtistInfo`: credit and page are there |
| `Requests_name_NullWave_and_an_address` | `CreateImageClient` and the Wikipedia client send `AppVersionInfo.UserAgent` |

- [x] **Implement.** The credit always travels with its picture: `Merge` takes `ImageUrl`, `ImageCredit` and `ImagePage` from one source.
- [x] **Show it.** A small line under the artist's photo, also on the cards of further artists; a click opens the page (`ShellHelper.OpenUrl`). On the profile page it is the tooltip of the photo.

| Key | English | Russian |
|---|---|---|
| `Detail_Artist_PhotoCredit` | Photo: {0} | Фото: {0} |
| `Detail_Artist_PhotoCredit_Tip` | Open the page of this photo | Открыть страницу этой фотографии |

- [x] **Try it** in a scratch folder with public songs: Daft Punk, Кино, NF, Nujabes; light, dark, Russian, then offline.

### Task 2: Tags and similar artists from ListenBrainz

**Files:** Create `plugins/NullWave.Plugins.MusicBrainz/ListenBrainzData.cs`; Modify `MusicBrainzPlugin.cs`, its `plugin.json` (1.2.0; `allowedDomains` also `api.listenbrainz.org`, `labs.api.listenbrainz.org`), `Helpers/NetworkHosts.cs`, `PRIVACY.md`. Test: `ProviderPluginsTests.cs`, `VersionPicker` tests

**Interfaces, produced** (all `internal`, in `ListenBrainzData`):
- `Task<TrackDetails?> FindSongAsync(string title, string artist, CancellationToken ct)`: title, artist and tags only
- `Task<IReadOnlyList<string>> SimilarArtistsAsync(string artistId, CancellationToken ct)`: at most 6, best first; empty on any failure
- `static string? ParseLookup(JsonElement root, string title, string artist)`: the recording's id; null when the names differ
- `static IReadOnlyList<string> ParseTags(JsonElement root, string recordingId)`
- `static IReadOnlyList<string> ParseSimilar(JsonElement root)`

**Requests:** `labs…/acr-lookup/json?artist_credit_name=&recording_name=`, then `api…/1/metadata/recording/?recording_mbids=&inc=artist+tag+release`. Similar: `labs…/similar-artists/json?artist_mbids=&algorithm=session_based_days_7500_session_300_contribution_5_threshold_10_limit_100_filter_True_skip_30`. After a 429 the app's plugin host already waits (Retry-After, circuit breaker per address), so the plugin has no pause of its own.

**Which tags:** those of the song; if none, of its album; if none, of the artist. Inside one group, real genres (`genre_mbid`) first, then by votes.

**Which answer:** both are asked at the same time. MusicBrainz gets at most 6 of the app's 8 seconds.

| MusicBrainz | ListenBrainz | Result |
|---|---|---|
| song with tags | anything | MusicBrainz, as today |
| song without tags | tags | MusicBrainz with those tags |
| busy or nothing | song | title, artist, tags; **no** album, cover or length |
| busy or nothing | nothing | null, as today |

- [x] **Failing tests**

| Test | Checks |
|---|---|
| `Tags_come_from_the_song_then_the_album_then_the_artist` | three saved answers |
| `Genres_come_before_other_tags` | "seen by me" with 9 votes after "techno" with 2 |
| `A_song_with_another_name_is_not_taken` | `ParseLookup`: null |
| `A_song_without_tags_gets_them_from_ListenBrainz` | album, cover and length are still MusicBrainz's |
| `A_busy_MusicBrainz_does_not_lose_the_tags` | the made-up server answers 503 all the time: tags within 7 s, no album |
| `ListenBrainz_never_names_album_cover_or_length` | all three null |
| `Six_similar_artists_best_first` | from 8 with mixed scores |
| `A_failing_ListenBrainz_changes_nothing` | 500 and broken JSON: the answer is MusicBrainz's |
| `A_song_without_a_length_counts_as_unknown` | `VersionPicker.CountAsync` with an answer without `Duration`: unknown, not a video (the code does this already; the test keeps it so) |

- [x] **Implement.**
- [x] **Measure** once with the 20 songs of the check above: at least 19 with tags. **Result (26-Dec-2026): 19 of 20**, only "Искала" by Земфира has none anywhere; every answer within 5.6 s.
- [x] **Try it:** "Get tags again" with about 20 public songs; the "Fans also like" list of three artists.

### Task 3: True texts about Last.fm

**Files:** `plugins/NullWave.Plugins.LastFm/LastFmPlugin.cs` and `plugin.json` (1.0.1), both `Locales`, `README.md`, `docs/GUIDE.md`, `docs/PROJECT.md`, `PRIVACY.md`. No change in behaviour: after 5 refused lookups the plugin already stops asking and keeps sending plays.

| Where | English | Russian |
|---|---|---|
| `Settings_ApiKeys_LastFm_Desc` | An existing key sends your plays for free. Tags, photos and biographies need Last.fm Pro; NullWave gets them without a key from MusicBrainz, ListenBrainz and Wikipedia. | Существующий ключ отправляет прослушивания бесплатно. Для тегов, фото и биографий нужен Last.fm Pro; NullWave берёт их без ключа из MusicBrainz, ListenBrainz и Wikipedia. |
| `Settings_Help_Api_LastFm_Desc` | Sends the songs you play to Last.fm, free with a key you already have. A new key needs Last.fm Pro once. Free without Pro: ListenBrainz and Libre.fm. | Отправляет прослушанные песни в Last.fm, бесплатно с уже существующим ключом. Для нового ключа один раз нужен Last.fm Pro. Бесплатно и без Pro: ListenBrainz и Libre.fm. |

- [x] **Failing test** in `ProviderPluginsTests`: `Refused_lookups_do_not_stop_the_plays`: 403 for every lookup, 200 for `track.scrobble`; after 6 lookups `ScrobbleAsync` is still true.
- [x] Change the texts; `LocalizationCoverageTests` and `DocsTruthTests` pass.

### Task 4: Clear up what nothing uses

**Files:** `Services/Security/ConfigService.cs`, `ViewModels/Settings/SettingsViewModel.ApiKeys.cs`, `ViewModels/Settings/SettingsViewModel.cs` (the three `ShowKey` lines), `Services/System/StartupDiagnosticsService.cs`, `ViewModels/Tools/TrackInputViewModel.cs`, `Services/Integration/SpotifyBridgeService.cs`, both `Locales`, `docs/GUIDE.md`

- [x] Remove `GetSpotifyClientId`, `GetSpotifyClientSecret`, `GetSoundCloudClientId`, the three properties without a field in the settings, and "SoundCloud" and "Spotify:ClientId" from the start log. A key somebody saved years ago stays in the key store until "Delete API keys".
- [x] A Spotify album or playlist link says "not found on YouTube" today, which is wrong. **Failing test** `An_album_link_is_named_as_such`: `SpotifyBridgeResult.IsList` is true for the saved album page. Then the message `Spotify_OnlySongs`: "NullWave can only look up single Spotify songs." / «NullWave находит только отдельные песни из Spotify.»
- [x] `docs/GUIDE.md`: Spotify needs no key; the two start log lines about SoundCloud and Spotify go.

## After the last task

Full test run, Debug and Release without warnings, the state in [PLAN-0.7.2.md](../PLAN-0.7.2.md), `CHANGELOG` `[Unreleased]`, a patch. The owner signs MusicBrainz 1.2.0 and Last.fm 1.0.1 for the store.

## Decided while building

| Decision | Why | If it is wrong |
|---|---|---|
| No own 10-second pause after a 429 | the plugin host already holds requests back, per address | a few refused requests more |
| ListenBrainz knows the song but no tags: no answer | an answer without tags would stop the second try with title and artist swapped | none; it is as before |
| Its answer keeps the title and artist that were asked for | it is only trusted for tags | a spelling is not corrected while MusicBrainz is busy |
| The similar artists get 1.5 seconds, MusicBrainz 6 | the app waits 8 seconds in all; measured about 0.5 s | the list is missing until the next try |
| Similar artists are kept when a later answer has none, and such an answer is asked again after 10 minutes | MusicBrainz was busy five times in a row in 1 of 6 tries | old similar artists stay |
| **Spotify links are asked under NullWave's own name** | found while trying it: under the old browser name Spotify sends a page without title and artist, so **no** Spotify link worked, not even a single song | Spotify may change this at any time |
| `NullWave.csproj`: plugins are always built into their own folder | the dev tools (`launch`) ran old copies of the plugins | only the dev build is touched |

## Not checked

The owner's own artists (no names were sent), small and Georgian artists beyond three, how ListenBrainz behaves during a run over thousands of songs, the price of AccuWeather.
