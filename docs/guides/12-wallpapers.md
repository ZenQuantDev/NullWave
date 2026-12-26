# Guide 12: Downloadable wallpapers

> **For agentic workers:** REQUIRED SUB-SKILL: superpowers:subagent-driven-development or superpowers:executing-plans, task by task. Read [the shared rules](README.md) first; they are part of every task.

**The code is built (26-Dec-2026), hidden and without a use:** there are no pictures, no repository and no address yet (`CatalogUrl` is still `catalog.invalid`), so the card does not appear. The owner chose 39 pictures (Task 1, step 2). The full-size files, their previews, `SOURCES.md` and the unsigned list are in `Desktop\NullWave-wallpapers` on the laptop (66 MB). Still open, with the owner: the repository and signing the list. **What differs from the text below:**

- The list is loaded on a click, not when the page opens. All small previews of the list load, four at a time.
- The wallpaper in use cannot be removed. Removed downloads are deleted, not put into the recycle bin: they can be downloaded again.
- The downloads may take 300 MB; the oldest go first.
- Tried with a made-up signed list on this PC only. Not checked: whether `Sign-StoreList.ps1` signs a list without `plugins` as it is.

**Goal:** A gallery of free paintings and space photos in the wallpaper settings; one click downloads and sets one.

**Architecture:** A signed list in its own repository. `WallpaperCatalogClient` fetches and checks it like the plugin store's list. `WallpaperCatalog.DownloadAsync` (finished) gets the picture. The existing gallery shows both kinds.

**Tech Stack:** `StoreSignature` (Ed25519), `HttpClient`, the existing wallpaper code. No new package.

**Spec:** [NEXT-FEATURES.md, part 12](../NEXT-FEATURES.md#12-downloadable-wallpapers), sources in [RESEARCH.md](../RESEARCH.md#wallpaper-sources). **Default until the owner answers:** Claude suggests 40 pictures, the owner picks.

## Constraints of this feature

- Only public domain or CC0. Not Unsplash, Pexels or Pixabay. No people's faces from today, no logos.
- Nothing is loaded before the gallery is opened.
- The list is signed; an older or changed list is refused. Every picture: https, at most 8 MB, size and SHA-256 checked.
- Downloaded pictures: at most 300 MB. The one that is set and those of the slideshow are never removed by themselves.
- Title, artist and source are always visible.
- The signing key is only named by its path (`-KeyFile`). Never open, copy or print it.

## Review Focus

1. Somebody changes the list on the server, or sends an old one: refused, the last good one stays. (Task 2)
2. No network, or the list is down: the user's own and built-in pictures still work, one line says why. (Task 4)
3. The user leaves the page in the middle of a download. (Task 4: it is cancelled, no half file)
4. The limit is reached while the set wallpaper is the oldest. (Task 3)
5. Light text on a bright picture. (Task 1: `Theme` in the list; Task 4: the existing dimming applies)

---

### Task 1: The pictures (with the owner)

- [ ] **Step 1:** 40 candidates from The Met, Cleveland, Chicago, the National Gallery of Art and NASA; the 12 in RESEARCH.md first. At least 2560 px wide, dark or calm enough for text, no signature or frame in the picture. One page in the scratchpad: preview, title, artist, year, licence, link, how it looks behind NullWave's window.
- [x] **Step 2:** The owner picked 39 on 26-Dec-2026: all except number 15 (Daubigny, Sunset on the River Oise). Shown on [this private page](https://claude.ai/artifact/GopDGyRfdU4aGvk4kJVhw6) (made on 26-Dec-2026; the same 40 are listed in [RESEARCH.md](../RESEARCH.md#wallpaper-sources)).
- [x] **Step 3** (26-Dec-2026, read from the catalogues' own data, not by eye on each page): for each picked one: open the museum's own page once more, save the licence line, the date and the link in a table `SOURCES.md` of the new repository. No clear licence: out.
- [x] **Step 4** (26-Dec-2026; not cut to 16:9, but 1.5 % off every side of the paintings, because the scans show the frame): Files: JPEG, at most 3840 px wide, at most 3 MB, cut to 16:9 only where nothing important is lost; preview 320 px. File names as `SafeFileName` allows.

---

### Task 2: The signed list

**Files:** Create `Services/System/WallpaperCatalogClient.cs` (beside `WallpaperCatalog.cs`); Modify `WallpaperCatalog.cs`, `WallpaperManifest`; Test `tests/NullWave.Tests/WallpaperCatalogClientTests.cs`

**Interfaces.** Consumes: `StoreSignature.Verify(data, signature, publicKey)`, `StoreSafety.IsRollback(saved, incoming)`, `PluginStoreClient.FetchIndexAsync` as the pattern. Produces:

- `WallpaperManifest` gets `long Serial`; `WallpaperImage` gets `string? PreviewFile`, `string? PreviewSha256`
- `WallpaperCatalogClient(HttpClient http, string cacheDir, string listUrl, string publicKey)`: `Task<WallpaperManifest?> LoadAsync(CancellationToken ct)` (the last good list from disk when the network fails, null when there is none), `Task<string?> PreviewAsync(WallpaperImage image, CancellationToken ct)`

- [ ] **Step 1: Failing tests** (own key pair made in the test, a handler that answers from memory; see `PluginStoreClientTests`)

| Test | Checks |
|---|---|
| `A_signed_list_is_read_and_kept` | second `LoadAsync` with the network off gives the same list |
| `A_changed_list_is_refused` | one byte differs: the kept list, or null |
| `An_older_list_is_refused` | `Serial` 5 after 6 |
| `Too_long_answers_are_refused` | list over 1 MB, signature over 1 KB |
| `Entries_that_are_not_https_or_have_no_hash_are_left_out` | the others stay |

- [ ] **Step 2: Implement.** Same public key as the plugin store, so there is one key to protect. **Different content must not be exchangeable:** the wallpaper list has `"Kind": "wallpapers"`, the client refuses a list without it, and a test feeds the plugin list to this client.
- [ ] **Step 3: Signing tool:** `tools/NullWave.StoreSign` can sign any file (`StoreSignTool.Run`); check that `Sign-StoreList.ps1` takes another file name, otherwise add a parameter.

---

### Task 3: The limit

**Files:** Modify `WallpaperCatalog.cs` (remove the `shortcut:` comment); Test `tests/NullWave.Tests/WallpaperPhase7Tests.cs`

**Interfaces, produced:** `static void WallpaperCatalog.Prune(string dir, long maxBytes, IReadOnlySet<string> keep)`, `const long MaxCacheBytes = 300 * 1024 * 1024`

- [ ] **Step 1: Failing test:** four files of 100 bytes with different times, limit 250, the oldest in `keep`: the second and third oldest go.
- [ ] **Step 2: Implement:** oldest `LastWriteTimeUtc` first; setting a picture touches its time. Runs after a download. Downloads are stored in their own folder under the data folder, not in the cache that `PruneWallpaperCache` empties.

---

### Task 4: The gallery

**Files:** Modify `ViewModels/Settings/SettingsViewModel.Wallpaper.cs` (`GalleryItems`, `WallpaperGalleryItem`, `IsWallpaperCatalogUnavailable`), the appearance page, both `Locales`

- [ ] A section "Download more" under the built-in pictures: previews with title and artist, a filter Dark / Bright / Good for OLED. Click: progress on the picture, then it is set. Downloaded ones have a tick and "Remove". Previews load only for visible items, at most 4 at once; leaving the page cancels all.
- [ ] While `IsAvailable` is false or the feature is hidden the section is not there (today's test `Placeholder_catalog_is_not_available` stays until the address is real).

| Key | English | Russian |
|---|---|---|
| `Wallpaper_More` | Download more | Скачать ещё |
| `Wallpaper_More_Desc` | Free paintings and space photos. The list is loaded when you open this page. | Свободные картины и фото космоса. Список загружается, когда вы открываете эту страницу. |
| `Wallpaper_Dark` / `Wallpaper_Bright` / `Wallpaper_Oled` | Dark / Bright / Good for OLED | Тёмные / Светлые / Для OLED |
| `Wallpaper_Offline` | The list could not be loaded. Your own pictures still work. | Не удалось загрузить список. Ваши картинки по-прежнему доступны. |
| `Wallpaper_Remove` | Remove download | Удалить загруженное |

---

### Task 5: Publishing, documents, full check

- [ ] **The owner** makes the repository (proposal: `NullWave-wallpapers`), signs `wallpapers.json` with `-KeyFile`, publishes. The list already names the address of that repository; with another name, change it before signing. The pictures lie in `pictures/`, each preview beside its picture. Pictures from GitHub's raw address or a release; check the real address and its redirects, then set `CatalogUrl`.
- [ ] `NetworkHosts`: the purpose of `raw.githubusercontent.com` (and `objects.githubusercontent.com` or `github.com`, whatever the redirect really uses). `PRIVACY.md`: what is loaded and when. `LICENSES` or the repository's `SOURCES.md`: credits.
- [ ] By hand: slow network, offline, 1366 x 768 and 4K, every picture once behind the real window in the light and dark theme.
- [ ] [The checks at the end](README.md#checks-at-the-end-of-every-feature). Proposed commit: `feat: free paintings and space photos as wallpapers`

## Not in this plan

Pictures from other users, a new picture every day, search in the museums' own catalogs, moving wallpapers.
