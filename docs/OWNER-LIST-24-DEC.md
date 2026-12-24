# Owner's list, 24-Dec-2026

Everything the maintainer asked for after looking at the website and testing 0.7.1. One place to follow the work.
Work goes on `dev/v0.7.1`; website-only changes can also go to `dev/v0.7.0`. Nothing is committed until the maintainer says so.

State: `[ ]` open, `[~]` started, `[b]` built and checked by Claude, `[?]` waits for the maintainer. The maintainer decides what is done.

## Website
- [b] W1. House: more detailed, or remove it. Redrawn (`site/scenes/cabin.svg`).
- [b] W2. Flying Santa: more detailed, or remove it. Redrawn in `site/decor.js`.
- [b] W3. Christmas tree: a star on top, not a circle.
- [b] W4. The other backgrounds: every section of the front page and every other page has its own land with a drawing.
- [b] W5. Dark Reader: the site switches to its own dark look and asks the extension to leave it alone. Tested with the extension's engine, not with the installed extension or others.
- [b] W6. DeepWiki: linked on the site. It is written by AI, so nothing is copied from it. `.devin/wiki.json` could steer it (not made).
- [?] W7. All plugins on the website and in the store, out of the NullWave package. Built: signed list of 19, "Choose your plugins" window, one switch (`BundlePlugins`). Waits for: publishing the list with 0.7.1 (`artifacts/store/PUBLISH.md`).

## App
- [b] A1. Playlist: dragging a song shows what happens (like the queue). Tried with a real mouse in the Sandbox.
- [b] A2. Sidebar: change the order inside every box. An entry never leaves its box. Tried with a real mouse; not tried: the order after a restart.
- [b] A3. Search: listening failed because YouTube refuses direct stream addresses (403); "radio" was a shortcut in the code. Fixed; not tried by clicking.
- [b] A4. Settings: boxes grouped on every page. Not looked at after grouping: Updates, Help, About, Maintenance.
- [b] A5. Plugin page: installable plugins look like the installed ones. Publishing stays a pull request to `NullWave-plugins` plus the maintainer's signature.
- [b] A6. API key fields only when their plugin is installed.
- [b] A7. Local AI: Ollama, LM Studio, llama.cpp, KoboldCpp and Jan tried for real. One active, Ollama the default, LM Studio second.
- [?] A8. Fingerprints: saved on disk, "Identify by sound" built. Waits for: the maintainer registers NullWave at acoustid.org/new-application (free). Hidden until then; never tried with the real service.
- [b] A9. Profile: photos of the top artists.
- [b] A10. Without internet: tested in a Sandbox without network, everything opened. Artist photos and texts are in the `art` folder and stay available.
- [?] A11. Windows to look at, below.

## Windows to look at (A11)
- [ ] Playlist and Queue: drag one song, then several.
- [ ] Sidebar: press the pencil and drag in Filters, Sources, Folders and Playlists. Restart: is the order still there?
- [ ] Settings: General, Downloads, Integrations (both tabs), API keys, Smart features, and in short Updates, Help, About, Maintenance.
- [ ] Search online (Ctrl+K): listen to a YouTube result.
- [ ] Profile: photos of the top artists.
- [ ] "Choose your plugins" (`dotnet run -p:BundlePlugins=false` with an empty `NULLWAVE_HOME`; full only after the list is published).
- [ ] The same windows in Russian and in the compact density.
- [ ] Website: every page in Light, Dark and True black, on the phone, and with Dark Reader on.

## Second request, 24-Dec-2026 (after an accidental shutdown; nothing was lost)
- [b] S1. Website: much more detail, like the cabin and Santa, for: lighthouse, radio tower, all houses, train and wagons, camp fire and tent, people, animals and the rest. Looked at in Light, Dark and True black, with snow and on a phone size, in Firefox only.
- [b] S2. The website follows all seasons, holidays and important dates. Plan and state: `docs/SITE-SEASONS.md`. Built 24-Dec-2026, looked at in Firefox only.
- [b] S6. Days of Georgia on the website, with researched dates (`docs/SITE-SEASONS.md` 3b). The owner should look at the drawings.
- [b] S3. Tests of 0.7.0 asked for by the Fedora session. Windows and the two Linux VMs are done (24-Dec-2026): AppImage and tar.gz start and play, install source, tray and menu (KDE), keyring locked, opened and reset, a real SoundCloud set with Stop and a second import. Small findings went to the Fedora session: wrong length of some MP3 files until they are played, "1 plays", and a message that says "Settings > Advanced" (the page is "Maintenance"). Not checked: the update to a real release, the dock icon on GNOME by eye.
- [b] S4. Found during S3 and fixed in 0.7.1: window title bar off-screen on small screens; link lost when closing during the lookup; quick clicks on the logo; songs skipped in a shuffled library with crossfade (from the Fedora session).
- [b] S5. Copied links: switch in Settings > General, links with a password in them are refused.
