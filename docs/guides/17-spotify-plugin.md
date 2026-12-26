# Guide 17: Spotify as a plugin

> **For agentic workers:** REQUIRED SUB-SKILL: superpowers:executing-plans, task by task. Read [the shared rules](README.md) first.

**State: dropped by the owner on 26-Dec-2026.** [Guide 19](19-spotify-playlists-file.md) replaces it: playlists from Spotify's data file, without a plugin. This page stays for the reasons.

**Advice after a second look (26-Dec-2026): do not build this.** Every user would need Premium and their own Client ID, Spotify songs may never join the queue, crossfade, equalizer or statistics, and Spotify can change the rules at any time. What people really want is their playlists in NullWave, and that works without an account link: Spotify gives everybody, also free accounts, [a copy of their data](https://support.spotify.com/us/article/understanding-your-data/) with the names of the songs in each playlist. NullWave reads that file, matches it with the library and offers to find the rest: guide 19.

**Goal:** With their own Spotify account, the user sees their Spotify playlists in NullWave, sees which of those songs they already have, and controls the Spotify app from NullWave.

**Visible:** hidden, `DevMode.ShowFutureFeatures`. Whether it can ever be shown to everyone depends on the first open question.

## What Spotify allows

Read on 26-Dec-2026. The [policy](https://developer.spotify.com/policy) applies to new developers now, to existing ones from 7 January 2027.

| Wish | Allowed? |
|---|---|
| Read your own playlists and liked songs | yes |
| Control the Spotify app (play, pause, next, volume) | yes, needs Premium |
| Take the names in your own playlists into NullWave | yes, the user's own playlist data is the exception to "no transfer to another service" |
| Play Spotify inside NullWave | only with Spotify's [Web Playback SDK](https://developer.spotify.com/documentation/web-playback-sdk), which needs a browser. Not planned |
| Spotify songs and your own files in one queue, crossfade, equalizer, own transitions | **no**: no mixing with another service, no altering |
| Download or record | **no** |
| Use the data for AI playlists or statistics | **no** |
| Keep the data for ever | **no**: only as long as needed, and deleted within 5 days after "Disconnect" |

So Spotify gets **its own card and page**, never a place in the queue, the recap, the song history or the AI features.

**The app at Spotify.** NullWave cannot ship one Client ID for everyone: the free "Personal tier" is for up to 5 people, and more needs a [registered business](https://developer.spotify.com/blog/2026-12-08-updates-to-spotify-for-developers). So each user makes their own app at developer.spotify.com and pastes the Client ID. There is no secret (PKCE).

## Design

**Plugin** `plugins/NullWave.Plugins.Spotify`, off by default, `allowedDomains`: `accounts.spotify.com`, `api.spotify.com`; image server `i.scdn.co` (check which hosts really come back). Permissions: network, `accessApiKeys` with `Spotify:ClientId` (exists) and `Spotify:RefreshToken` (new). `Spotify:ClientSecret` is not needed and can go.

**Contracts 1.5**, three additions. The owner signs them.

| Addition | Why the plugin cannot do it alone |
|---|---|
| `IPluginHost.SignInAsync(Func<string, string> authorizeUrl, CancellationToken)` → the answer's query, or null | Opens the browser and waits on `http://127.0.0.1:<port>/callback` for at most 5 minutes. Spotify [refuses `localhost`](https://developer.spotify.com/documentation/web-api/concepts/redirect_uri). Only the host may open a port |
| `IAccountPlaylistsProvider`: list of playlists, songs of one | `IPlaylistImportProvider` reads a link and skips songs without a playable link |
| `IRemotePlayerProvider`: state, play, pause, next, previous, volume, devices | there is nothing like it |

**What the user sees**

- Settings > Integrations: Client ID, "Connect", "Disconnect", and a short how-to with the address to enter at Spotify.
- A page "Spotify" with the playlists. Each song: in the library or not. "Make a playlist from what I have" makes a normal NullWave playlist from the user's own files. Each song has "Open in Spotify".
- A card with what Spotify plays, with cover, link and the Spotify logo (required), and the buttons. Starting it pauses NullWave, and the other way round.
- "Disconnect" deletes the token and everything saved at once.

**Limits.** The state is asked every 5 s only while the card is on screen, else never. `429`: wait as long as `Retry-After` says; `QUOTA_EXCEEDED`: stop for the day and say so. Search gives at most 10 hits, so it is not used. `/me` does not say any more whether the account has Premium: a refused "play" tells it.

**The old link import.** `SpotifyBridgeService` reads a public Spotify page and looks the song up on YouTube. That does not go through Spotify's API, but Spotify's [user guidelines](https://www.spotify.com/us/legal/user-guidelines/) forbid reading its pages by a program, and it does not fit the policy that a user accepts with their own Client ID. With the plugin on, it should be switched off or the owner decides.

## Tasks

1. **Sign-in in the host** with a made-up server: right answer, wrong `state`, denied, nobody answers, port busy, the window closed meanwhile.
2. **The plugin with recorded answers** (no account needed): new token before the old one ends, a refused token means "connect again", pages of 100 songs, a removed song, a local file in a playlist, `429`, `QUOTA_EXCEEDED`, no internet.
3. **Playlists page**: match with `SongLinks.Match` (built for [library sync](14-library-sync.md)).
4. **Player card.**
5. `PRIVACY.md`, `Helpers/NetworkHosts.cs`, `DISCLAIMER.md`, the how-to in `GUIDE.md`.
6. **With the real account:** the list below.

Tasks 1 to 5 need no account. **Start the free months only when they are done**, or the time runs out while nothing can be tried.

## The day the trial starts

- [ ] Can the app be made with a trial account? Reports say the owner of an app needs Premium; whether a trial counts is not written anywhere.
- [ ] Connect, close NullWave, open it: still connected.
- [ ] Own playlists, one with a local file, one made by a friend, "Liked songs".
- [ ] Play, pause, next, volume with the Spotify app on this PC and on the phone. No app open: a clear message.
- [ ] Disconnect: the token is gone, also in Spotify's list of apps after "Remove access".
- [ ] A reminder in the calendar two days before the end of the trial: it becomes a paid plan by itself.

## Open questions for the owner

1. **May every user bring their own Client ID?** The policy says nothing about it. Ask in Spotify's developer forum before this is shown to anyone. For the owner alone, the Personal tier is meant for exactly this.
2. The old link import with the plugin on: off (proposal) or as it is?
3. Is controlling Spotify worth it, or are the playlists enough? The playlists alone need no "play" permission.

**Not checked:** how long a refresh token lives (Spotify wrote about it on 18-Jun-2026, not read); the real quota, which is not published; anything against the real service.
