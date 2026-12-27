# Guide 06: New songs from your artists

**State:** built on 26-Dec-2026 with **MusicBrainz**, **hidden**. Design: [NEXT-FEATURES.md, part 6](../NEXT-FEATURES.md#6-new-songs-from-your-artists).

**Open and unverified**
- **The owner:** follow a few real artists for some weeks, small and Georgian ones too.
- Tried with public artists: the question which one is meant, two real releases, "Not interested", "Listen or add". Not tried: dark, Russian, small artists.
- Left as it is: no battery check (one request per artist a day).

## What it does

The artist's page has "Tell me about new songs". You pick which artist is meant (up to 5 hits, with country and kind). A "New" card on the Artists page lists releases that came out after you followed, with "Listen or add" (opens the online search) and "Not interested". Nothing is downloaded by itself.

## Where the code is

- `Services/Library/ArtistWatchService.cs` (`MaxArtists` 50), `ReleaseFilter.cs` (pure, `MaxDays` 60)
- `Models/Records/FollowedArtistRecord.cs`, `Services/Database/DatabaseService.Artists.cs`
- `ViewModels/Library/ArtistWatchViewModel.cs`, `Views/Dialogs/ArtistPickDialog.axaml`
- Plugin contracts 1.4: `FindArtistsAsync`, `GetReleasesAsync(artistId, since)`, flag `MetadataCapabilities.Releases`; null means "no answer". Implemented by `plugins/NullWave.Plugins.MusicBrainz` (now 1.2.0)
- Tests `ArtistWatchTests.cs`, `ArtistWatchViewModelTests.cs`, `ReleaseFilterTests.cs`

## Rules and reasons

- A release counts as new when dated on or after the day of following, at most 60 days old. Future dates wait for their day.
- Left out: live, remix, compilation, DJ mix, demo, releases with only a year, and editions such as remaster or anniversary. "(Taylor's Version)" counts as new.
- "In the library" is asked only for singles, or a new album would be hidden because you have its title song.
- With the plugin off, the feature says to turn it on.
- An artist without an answer is asked again an hour later; three silent answers in a row end the round (MusicBrainz is often busy). "Try again" is offered in the question.
- Stopping takes one click and forgets what was found. A missing cover is not looked for again.

## Built differently from the plan

The plan used Deezer. [Deezer's terms](https://developers.deezer.com/termsofuse) allow only approved developers, so the Deezer plugin was removed (owner, 26-Dec-2026). 0.7.0 and 0.7.1 still have it: the owner takes it out of the signed store list before that is published with 0.7.1.

## Not built

Downloading by itself, choosing the best hit by length, concerts, a calendar, a second source.
