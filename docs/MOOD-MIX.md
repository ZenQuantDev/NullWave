# Smart Sorting / Mood Mix

Mood Mix turns the current weather and time of day into a ranked playlist from the local library.

## Pipeline

`Weather + time of day` → `Last.fm community tags` → `library candidate filter` → `local AI ranking` → `playlist`

## Components

- `WeatherService` obtains optional weather context.
- `WeatherMoodMap` maps weather and time context to mood tags.
- `LastFmEnrichmentService` retrieves community tags for mood matching.
- `MoodPlaylistService` filters library candidates and creates the Mood Mix playlist.
- `LocalAIService` performs local ranking and playlist selection.
- `HardwareDetector` checks whether a local model is practical on the current machine.

## Optional services

OpenWeather is optional. A missing API key disables weather-based mood hints; it does not crash the
app or prevent normal library and playlist operations.

Ollama is the local AI host. Hardware detection considers available RAM, AVX/AVX2 CPU support, and
NVIDIA or AMD GPU information where available. Model fallback is allowed when a configured model is
missing, subject to the fallback settings exposed by the app.

## Playlist behavior

AI Playlists persist as real playlists in the library under the `AI Playlists` folder.

The smart-playlist definitions are:

- **Recently Added** — tracks in the last 30 days.
- **Most Played** — tracks ordered by play activity.
- **Forgotten Favorites** — favorites that have not received recent plays.

## Troubleshooting

### Empty mood playlist

Check that the library has playable candidates, then verify provider status and Last.fm
enrichment. Weather mood hints can be unavailable while local music-based Mood Mix remains usable.

### Ollama connection refused

Start Ollama and confirm its local host and port are reachable from the app. Then verify that the
configured model exists or allow the app to use its supported model fallback.

### Weather unavailable

Add an OpenWeather key through Settings if weather context is desired. If the key is missing or
weather lookup fails, Mood Mix continues without weather mood hints.

### Missing Last.fm enrichment

Missing tags reduce mood ranking quality. Confirm Last.fm provider configuration and network
availability; the app may still rank the filtered library with locally available metadata.
