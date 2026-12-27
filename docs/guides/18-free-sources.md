# Guide 18: Free sources instead of paid ones

**State:** built on 26-Dec-2026 (approved by the owner), **visible to everyone**. It repairs what Last.fm's change broke.

**Open and unverified**
- **The owner signs** MusicBrainz 1.2.0 and Last.fm 1.0.1 for the store.
- Not checked: the owner's own artists, small and Georgian artists beyond three, ListenBrainz over thousands of songs, the price of AccuWeather, the profile's photo tooltip by hand, a run over a large library.

## What it does

Everything Last.fm gave for lookups now comes from free sources without a key. Since 1 December Last.fm lookups need Pro; sending plays with an existing key stays free (only a new key needs Pro). Last.fm stays as an optional plugin.

| Last.fm gave | Now from | Measured on 26-Dec-2026 (public artists and songs) |
|---|---|---|
| Tags | MusicBrainz plus ListenBrainz | 19 of 20 songs |
| Biography | Wikipedia | 26 of 30 artists |
| Artist photo, with credit | Wikipedia / Wikimedia Commons | 21 of 30 |
| Similar artists | ListenBrainz | 25 of 26 |
| Listener count | none without an account | line stays hidden |

Also fixed: no Spotify link worked (Spotify sends a page without title under a browser's name, so NullWave now asks under its own). An album or playlist link says that only single songs work.

## Where the code is

`Services/Integration/WikipediaBio.cs`, `MetadataLookup.cs`; `plugins/NullWave.Plugins.MusicBrainz/ListenBrainzData.cs` (plugin 1.2.0); `AppVersionInfo.UserAgent`; `ArtistDetails.ImageCredit` / `ImagePage`. Tests `WikipediaBioTests.cs`, `ArtistInfoMergeTests.cs`, `ArtistCacheTests.cs`, `ProviderPluginsTests.cs`.

## Rules that still apply

- A photo without a readable licence is not shown; credit and picture always travel together (most are CC BY or CC BY-SA).
- Send only artist and title. New hosts go into `Helpers/NetworkHosts.cs` and `PRIVACY.md`.
- An answer from ListenBrainz never sets album, cover or length (it named a cover version's album once). It only keeps the title and artist asked for.
- A missing or failing free source changes nothing and shows no message.
- MusicBrainz tags are CC BY-NC-SA: free for a free app. **If NullWave ever earns money, ask MetaBrainz first.**
- `labs.api.listenbrainz.org` is experimental and may lose an address; then everything works as before.
- Wikimedia allows far fewer requests to a User-Agent without a contact address, so ours has one.
- Not suitable: TheAudioDB (paid for apps), Deezer (terms), ListenBrainz "popular", "radio" and `metadata/lookup` (need a token).

## Decided while building

| Decision | Why |
|---|---|
| No own pause after a 429 | the plugin host already holds requests back |
| Similar artists get 1.5 s, MusicBrainz 6 of the app's 8 s | measured about 0.5 s for similar |
| Similar artists are kept when a later answer has none; that answer is asked again after 10 minutes | MusicBrainz was busy five times in a row in 1 of 6 tries |
| Plugins are always built into their own folder (`NullWave.csproj`) | dev tools ran old plugin copies |

Keys that nothing used (Spotify id and secret, SoundCloud) were removed from the code; a saved one stays in the key store until "Delete API keys".
