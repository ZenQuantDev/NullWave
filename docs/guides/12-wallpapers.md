# Guide 12: Downloadable wallpapers

**State:** **only the code is built** (26-Dec-2026), hidden and without use. There is no repository and no address (`WallpaperCatalog.CatalogUrl` is still `catalog.invalid`), so the card does not appear. Design: [NEXT-FEATURES.md, part 12](../NEXT-FEATURES.md#12-downloadable-wallpapers).

**Pictures:** the owner chose **39** on 26-Dec-2026 (all of [these 40](https://claude.ai/artifact/GopDGyRfdU4aGvk4kJVhw6) except number 15, Daubigny, "Sunset on the River Oise"; list also in [RESEARCH.md](../RESEARCH.md#wallpaper-sources)). Files, previews, `SOURCES.md` and the unsigned list are in `Desktop\NullWave-wallpapers` on the laptop (66 MB).

## Still to do

- [ ] **The owner** makes the repository (proposal: `NullWave-wallpapers`), signs `wallpapers.json` with `-KeyFile` and publishes. The list already names that address; with another name, change it before signing. Pictures lie in `pictures/`, each preview beside its picture.
- [ ] Check the real address and its redirects, then set `CatalogUrl`.
- [ ] `Helpers/NetworkHosts.cs` (purpose of the real hosts), `PRIVACY.md` (what is loaded and when), credits in the repository's `SOURCES.md`.
- [ ] By hand: slow network, offline, 1366 x 768 and 4K, every picture once behind the real window, light and dark.

**Not checked:** whether `plugins/store/Sign-StoreList.ps1` signs a list without `plugins` as it is.

## What exists

Under the built-in pictures: "Download more" with previews, a filter Dark / Bright / Good for OLED, download and set, remove. Tried with a made-up signed list in a throwaway copy.

Code: `Services/System/WallpaperCatalogClient.cs`, `WallpaperCatalog.cs` (`Prune`, `MaxCacheBytes`), `WallpaperManifest.cs`, `ViewModels/Settings/WallpaperStoreViewModel.cs`, `Views/Controls/AppearanceWallpaperView.axaml`. Tests `WallpaperCatalogClientTests.cs`, `WallpaperPhase7Tests.cs`.

## Rules and reasons

- Only public domain or CC0 (no Unsplash, Pexels, Pixabay); no faces of people from today, no logos. Title, artist and source always visible.
- The list is signed with the plugin store's key and carries `"Kind": "wallpapers"`, so the plugin list cannot be used in its place. An older or changed list is refused; the last good one stays.
- Every picture: https, at most 8 MB, size and SHA-256 checked. At most 300 MB of downloads, oldest first; the one in use and the slideshow's pictures are never removed.
- The signing key is only named by its path. Never open, copy or print it.
- Downloads go to `wallpaper-catalog` in the data folder (so "Wipe everything" removes them).

## Built differently from the plan

The list loads on a click, not when the page opens; all small previews load, four at a time. Removed downloads are deleted, not recycled (they can be downloaded again). Leaving the page closes the list. The paintings were cut 1.5 % on every side (scans show the frame), not to 16:9.

## Not planned

Pictures from other users, a new picture every day, search in museum catalogs, moving wallpapers.
