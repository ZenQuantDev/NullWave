# Guide 17: Spotify as a plugin

**State: dropped by the owner on 26-Dec-2026. Not built.** [Guide 19](19-spotify-playlists-file.md) replaces it: playlists from Spotify's data file, without a plugin.

## Why it was dropped

- Every user would need Spotify Premium and their own app (Client ID) at Spotify; NullWave cannot ship one for everyone without a [registered business](https://developer.spotify.com/blog/2026-12-08-updates-to-spotify-for-developers).
- Spotify's [policy](https://developer.spotify.com/policy) forbids mixing its songs with your files (queue, crossfade, equalizer), downloading, and using its data for AI or statistics, and it can change.
- What people want is their playlists in NullWave, and [Spotify's data copy](https://support.spotify.com/us/article/understanding-your-data/) gives that, also to free accounts.

## Still worth knowing

The old single-link import (`Services/Integration/SpotifyBridgeService.cs`) reads a public Spotify page. Spotify's [user guidelines](https://www.spotify.com/us/legal/user-guidelines/) forbid reading its pages by a program. It was not decided whether to change that.
