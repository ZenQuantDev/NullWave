# NullWave.Plugins.Contracts changelog

The API version is in `ContractsInfo.ApiVersion`. A minor version only adds members, so a plugin built for 1.x runs on a host with an equal or newer 1.y.

## 1.2
- `IPlaylistImportProvider` (`CanImport`, `ImportAsync`) with `ImportedPlaylist` and `ImportedTrack`.
- `IDiscoveryProvider` (`GetRecommendationsAsync`).

## 1.1
- `ILyricsProvider` with `Lyrics`, `LyricsKind` and `LyricsLine`.

## 1.0
- `IPlugin`, `IPluginHost`, `IProvider`, `IRadioProvider`, `PluginManifest`, settings, playback events, `TrackInfo`.
