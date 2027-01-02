# Owner's list, 24-Dec-2026: what is still open

> Record of that day. What to test now is in [HOME-TESTS.md](HOME-TESTS.md), the state of today in [HANDOFF.md](HANDOFF.md).

What the maintainer asked for on 24-Dec-2026 after looking at the website and testing 0.7.1. Everything else on the list was built and checked by Claude; **the maintainer has not yet said it is done.**

## Built, with a limit

- **Website (W1 to W5, S1, S2, S6):** more detailed drawings (house, Santa, tree, every section's own land), seasons, special days and the days of Georgia ([SITE-SEASONS.md](SITE-SEASONS.md)). Looked at in Firefox only. The owner should look at the Georgian drawings. Dark Reader support was tested with the extension's engine, not with the installed extension.
- **DeepWiki (W6):** linked on the site. It is written by AI, so nothing is copied from it. A `.devin/wiki.json` to steer it was not made.
- **App (A1, A2, A4, A5, A6, A9, A10):** drag in playlists and sidebar (order after a restart not tried), grouped settings (Updates, Help, About, Maintenance not looked at afterwards), plugin page, API key fields only with their plugin, artist photos, offline test in a Sandbox.
- **Search (A3):** listening failed because YouTube refuses direct stream addresses (403). Fixed, not tried by clicking.
- **Local AI (A7):** Ollama, LM Studio, llama.cpp, KoboldCpp and Jan tried for real. One is active; Ollama is the default, LM Studio second.
- **Fixed on the way (S3 to S5):** window title bar off screen on small screens, link lost when closing during a lookup, quick logo clicks, skipped songs with shuffle and crossfade; a switch for copied links (Settings > General; links with a password are refused). Not checked: the update to a real release, the dock icon on GNOME by eye.

## Waits for the maintainer

- **Plugins out of the package (W7):** the list is signed, without Deezer (01-Jan-2027). Published after 0.7.1 is public; the plugins leave in 0.7.3 ([HANDOFF.md](HANDOFF.md)).
- **Fingerprints (A8):** saved on disk, "Identify by sound" built and hidden. Register NullWave at acoustid.org/new-application (free); never tried with the real service.
- **Windows to look at (A11):**
  - [ ] Playlist and Queue: drag one song, then several.
  - [ ] Sidebar: press the pencil and drag in Filters, Sources, Folders and Playlists. Restart: is the order still there?
  - [ ] Settings: General, Downloads, Integrations (both tabs), API keys, Smart features, and in short Updates, Help, About, Maintenance.
  - [ ] Search online (Ctrl+K): listen to a YouTube result.
  - [ ] Profile: photos of the top artists.
  - [ ] "Choose your plugins" (`dotnet run -p:BundlePlugins=false` with an empty `NULLWAVE_HOME`; full only after the list is published).
  - [ ] The same windows in Russian and in the compact density.
  - [ ] Website: every page in Light, Dark and True black, on the phone, and with Dark Reader on.
