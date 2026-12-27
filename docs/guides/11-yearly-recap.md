# Guide 11: Yearly recap

**State:** built on 26-Dec-2026, **hidden**. **Not shown to users before 0.8.0**, because the phone's plays are missing until then. Design: [NEXT-FEATURES.md, part 11](../NEXT-FEATURES.md#11-yearly-recap). It needs the [song history](01-song-history.md) in a released version as early as possible.

**Open and unverified**
- Tried with made-up plays (Russian light, English dark, Georgian, Japanese, long names). Not tried: a song with a cover on the picture, the other themes, Linux.
- When 0.8.0 writes the phone's plays into the same table: remove "on this PC", test with rows from both, then show it.

## What it does

A card at the top of the profile's Activity tab: top songs and artists, minutes, days, song of each month, busiest day, longest streak, discovery, comeback; a picture to share and "Make a playlist" (top 50). It says "Your <year>" in December and January (January means the year before), else "So far this year". No message or window by itself.

## Where the code is

`Services/Library/RecapBuilder.cs` (pure), `ViewModels/Profile/RecapViewModel.cs`, `Views/Controls/RecapView.axaml`, `RecapPicture.axaml`, `Helpers/Imaging/ControlPicture.cs` (shared with the profile card), `Views/Windows/ProfileWindow.axaml`. Tests `RecapBuilderTests.cs`, `RecapViewModelTests.cs` (`The_page_loads`: a fault there would break the whole profile window for everyone).

## Rules and reasons

- Under 50 music plays: no recap, one line with the reason.
- Ranked by plays, seconds break a tie. The year is that of the saved day key, not of the UTC time.
- Counts from the later of 1 January and the first play ever saved, and says so. Minutes, days and busiest day come from the saved plays; only the streak comes from the listening segments (empty with the streak off, and they include radio).
- A song that exists counts under its name of today, a removed one under its saved name. Guests count for the main artist. A song added this year counts as a discovery, even if the whole library was added then.
- The picture has only what the page shows: no profile id, no paths.

## Built differently from the plan

"Minutes" and "Days with music" are two headings with a number (no plural forms needed). The picture is shown small on the page. The logo is drawn with `LogoMark`.

## Not built

Comparing with friends, video, monthly recap, sharing by link, plays from before 0.7.2.
