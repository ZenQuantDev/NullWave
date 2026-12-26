# NullWave.Plugins.Contracts changelog

The API version is in `ContractsInfo.ApiVersion`. A minor version only adds members, so a plugin built for 1.x runs on a host with an equal or newer 1.y.

## 1.4
- `TrackDetails.Duration`: the song's length.
- `ArtistDetails.ImageCredit` and `ImagePage`: author and licence of the picture, and its web page.
- `MetadataCapabilities.Releases` with `IMetadataProvider.FindArtistsAsync` and `GetReleasesAsync` (`ArtistHit`, `ReleaseInfo`): new releases of an artist. Both have an empty default, so older plugins keep working.

## 1.3
- `allowsHost` on a setting: the plugin may contact the server whose address the user types there, besides `allowedDomains`.
- `IPluginHost.Http` has no time limit for plugins of the kind `Mood`: a local model can take minutes. Use the cancellation token.

## 1.2
- `IPlaylistImportProvider` (`CanImport`, `ImportAsync`) with `ImportedPlaylist` and `ImportedTrack`.
- `IDiscoveryProvider` (`GetRecommendationsAsync`).

## 1.1
- `ILyricsProvider` with `Lyrics`, `LyricsKind` and `LyricsLine`.

## 1.0
- `IPlugin`, `IPluginHost`, `IProvider`, `IRadioProvider`, `PluginManifest`, settings, playback events, `TrackInfo`.
