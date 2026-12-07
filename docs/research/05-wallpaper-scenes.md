# Research 05: Multi-image wallpaper scenes (3 to 10 photos per scene)

Status: research only. No application source, assets, build files or git state were changed, and no images were downloaded or committed.
Companion roadmap: [WALLPAPER-ROADMAP.md](../WALLPAPER-ROADMAP.md).

## Decision

Approved in [DECISIONS.md](DECISIONS.md), item D3 (Phase 7):

- **Bundled:** one default scene of 3 to 5 CC0 or public-domain images, 5 MB at most in total, so first run works offline. This is phase 1 of the plan below.
- **Catalog:** the full 48-image catalog is served by runtime download, cached on disk (LRU cap, see Footprint), with attribution metadata (see Attribution UI and Manifest format). This is phase 4 below.
- **Decided (D3 updated):** keep all six bundled paintings (about 2.4 MiB) as the default offline scene; track licence and attribution metadata per image.

## Premise check

The request described "5 single-image scenes". The code shows something different:

- **9 vector scenes** are drawn in XAML (`Services/System/WallpaperScenes.cs`, `Views/Controls/WallpaperLayer.axaml`). None of them uses an image.
- **6 bundled paintings** are the image wallpapers (`Services/System/WallpaperBuiltIns.cs`). Five are always available and one (Starry Night) is an exclusive unlocked by the easter egg. The "5 single-image" set is most likely the five non-exclusive built-ins.

This document treats the image set as the target and leaves the 9 XAML scenes alone.

## Current state

### Image assets (read with System.Drawing, dimensions measured)

| Built-in id | File | Pixels | Format | File size | Notes |
|---|---|---|---|---|---|
| greatwave | `Assets/Art/great-wave.jpg` | 1600 x 1075 | JPEG | 416 KB | Hokusai, PD |
| impression | `Assets/Art/impression-sunrise.jpg` | 1600 x 1240 | JPEG | 288 KB | Monet, PD |
| starryrhone | `Assets/Art/starry-rhone.jpg` | 1600 x 1240 | JPEG | 793 KB | van Gogh, PD |
| temeraire | `Assets/Art/temeraire.jpg` | 1600 x 1188 | JPEG | 217 KB | Turner, PD |
| earthrise (OLED-safe) | `Assets/Art/earthrise.jpg` | 1600 x 1600 | JPEG | 101 KB | NASA/Apollo 8, PD |
| starrynight (exclusive) | `Assets/Art/starry-night.jpg` | 1600 x 1267 | JPEG | 686 KB | van Gogh, PD |

Total for the six: about 2.4 MiB (2,560,862 bytes). `WALLPAPER-ROADMAP.md` §1.1 says "about 1.8 MB", which is stale. The `banner.png`, `oxeye_daisy_*.png` and `social-preview.png` files are branding, not wallpapers.

### Settings and selection

- Preferences (`Models/Settings/Preferences.cs`): `WallpaperStyle` (None / Custom / AccentGlow / Scene / AlbumArt), `WallpaperPath` (custom image), `WallpaperSceneId` (default `aurora`), `WallpaperBuiltInId`, `WallpaperOpacity` (default 40), `WallpaperBlur` (softness 0 to 5), `WallpaperFit` (Fill / Fit / Stretch), `UnlockedExclusiveWallpapers`.
- UI: `Views/Controls/AppearanceWallpaperView.axaml`, hosted by `Views/Settings/AppearanceTab.axaml`. Style chips, a gallery of scenes and built-ins, opacity and softness sliders, fit chips. The AlbumArt chip is disabled ("soon").
- The gallery hides locked exclusives entirely (`WallpaperBuiltIns.Visible`).

### Loading and decoding

- `Services/System/WallpaperService.cs` owns the single `Image` (a `Bitmap`) bound by `WallpaperLayer`.
- Decode target width: `DecodeWidthForBlur(blur)` returns 1920 for blur 0, and `max(160, 1920 / (1 + blur/10))` otherwise (`MaxDecodeWidth = 1920`). Blur is therefore baked into a smaller decode, not applied on the GPU.
- Decodes run in `Task.Run`, so they are off the UI thread. They use `Bitmap.DecodeToWidth(stream, width)`, a 150 ms debounce, and a generation counter. Old bitmaps are disposed via `Dispatcher.UIThread.Post(..., Background)`.
- `WallpaperGuard.ShouldSkipDecode` skips work when path and width are unchanged.
- The wallpaper path does **not** use `BitmapCacheService`. That cache (LRU, 800 entries, 4 concurrent decodes, key `path@width`) serves thumbnails and covers. `BitmapPrewarm` uploads 48 px textures in batches of 24 on the UI thread at background priority. `ThumbnailCropper` trims letterboxing in a copied file with SkiaSharp and is not used for wallpapers.
- Memory per decoded image is roughly `width * height * 4` bytes (BGRA8, CPU side), and Skia may hold a similar GPU texture:

| Decode width | 16:9 size | Decoded RAM | Notes |
|---|---|---|---|
| 1920 | 1920 x 1080 | ~7.9 MiB | current cap |
| 1920 | 1920 x 1280 (3:2) | ~9.4 MiB | |
| 2560 | 2560 x 1440 | ~14.1 MiB | |
| 3840 | 3840 x 2160 | ~31.6 MiB | 4K, W4 in roadmap |

Crossfade with two layers holds two decodes at once. A pre-decoded next image adds a third, so the peak is about 24 MiB at 1920 px and about 95 MiB at 3840 px. Those figures are arithmetic, not measured on this machine.

## Themes and curation

Six themes plus one optional extra, each with 3 to 10 images. Candidate searches only. No specific image has been verified or selected.

| Theme | Search terms | Candidate source types | Licence note |
|---|---|---|---|
| Forest | "forest canopy", "old growth woodland", "misty pine forest" | Wikimedia Commons photos (check each file); Smithsonian/NASA landscapes are rare | Photo licences vary; prefer CC0 or CC BY |
| Flowers | "still life flowers", "water lilies", "botanical illustration" | Met Open Access and Rijksmuseum paintings and prints (CC0); Wikimedia botanical plates | Paintings are PD if artist died before ~1955 (check) |
| Space | "Earth from orbit", "Hubble nebula", "Apollo lunar surface" | NASA image library and Wikimedia (NASA works are generally PD, check per file) | NASA credit requested, not required |
| Modern art | "Kandinsky composition", "Mondrian", "Malevich" | Wikimedia and museum CC0 sets for works in PD | Most 20th-century art is still in copyright (US and EU); bundle only works PD in both |
| Classic art | "Vermeer", "Rembrandt landscape", "Caspar David Friedrich" | Met, Rijksmuseum, Art Institute of Chicago (CC0 per its policy, not verified here) | Strong PD and CC0 pool |
| Seaside | "coastline at dusk", "lighthouse", "Turner harbour", "Hokusai waves" | Wikimedia photos (CC BY/BY-SA common); PD marine paintings | Photos need attribution |
| Optional: night sky or architecture | "Milky Way", "gothic cathedral interior" | NASA, Wikimedia, Met | As above |

Curation rules to adopt:

- Target 6 images per theme for phase 1, growing to 10 later. Keep one landscape and one portrait-orientation option for fit modes.
- Reject images with visible text, logos, people in close-up (privacy) or trademarks.
- Flag bright images as not OLED-safe (the existing `oledSafe` field).

## Licensing and bundling

Verification of each claim is noted below. Where a fetch failed, it is marked as a gap.

### Unsplash
- Licence (fetched): images "can be downloaded and used for free". Selling "without significant modification" is prohibited, and so is compiling images "to replicate a similar or competing service". Attribution is not required, though it is "appreciated". The licence page has no hotlinking rules. Source: [Unsplash License](https://unsplash.com/license).
- API Guidelines (search summary, not a full fetch): apps must attribute Unsplash and the photographer with a link to their profile, must hotlink the API `urls` and trigger the `download_location` endpoint when a user chooses an image. Source: [Unsplash API guidelines](https://help.unsplash.com/api-guidelines/unsplash-api-guidelines), [attribution](https://help.unsplash.com/articles/2511315-guideline-attribution), [triggering a download](https://help.unsplash.com/api-guidelines/guideline-triggering-a-download), [hotlinking](https://help.unsplash.com/api-guidelines/guideline-hotlinking-images).
- Verdict: **do not bundle.** The licence itself allows it, but the API rules are written for hotlinked, API-driven use. Bundling a copy would be outside what they describe, so treat it as unverified. Runtime download through the API is the safe path, with attribution and the download event.

### Pexels
- Licence (fetched): free to use and modify. Attribution is not required. Prohibited: redistributing on other stock or wallpaper platforms, and selling unaltered copies (for example as a print or on a product) without modifying them. Apps are not named as prohibited, and "your website, blog or app" appears among permitted uses. Source: [Pexels License](https://www.pexels.com/license/).
- Verdict: **runtime download preferred.** Bundling unmodified copies in a wallpaper app sits close to the "wallpaper platform" and "unaltered copy" prohibitions. Re-encoding to a new size may count as modification; that is a judgement call for the maintainer.

### Pixabay
- Content Licence (fetched summary): free use, no attribution required. Prohibited: selling or distributing content "on a Standalone basis", meaning with "no creative effort applied", and in "substantially the same form". The full terms were not fetched (the summary says only the full Content License is binding). Source: [Pixabay licence summary](https://pixabay.com/service/license-summary/) (fetch returned HTTP 403 for the full terms, so this is a summary-level reading).
- Verdict: **runtime download only, and read the full terms first.** Shipping raw Pixabay files in an installer is the case the "standalone" rule targets.

### Wikimedia Commons (search summary, per-file check required)
- Accepted: CC0, CC BY, CC BY-SA (several versions) and public domain. Not accepted: non-commercial (NC), no-derivatives (ND) and fair-use claims. Each file states its licence on its page. Source: [Commons: Reusing content outside Wikimedia](https://commons.wikimedia.org/wiki/Commons:Reusing_content_outside_Wikimedia), [Commons: Licensing](https://commons.wikimedia.org/wiki/Commons:Licensing).
- Verdict: **bundle CC0 and PD files freely; bundle CC BY with a credit line; bundle CC BY-SA only after checking share-alike compatibility with NullWave's own licence** (the app's licence was not checked in this task). Reject NC and ND.

### Museum open-access collections
- **The Met**: Open Access images are CC0. The Met's pages cite over 492,000 Open Access works (search summary; the fetch returned HTTP 429). An older policy page cites 406,000. Source: [Met Open Access](https://www.metmuseum.org/openaccess), [Met image resources](https://www.metmuseum.org/en/policies/image-resources).
- **Rijksmuseum**: the open data policy waives copyright and database rights under CC0 and is "free to download and reuse without restrictions". Source: [Rijksmuseum data policy](https://www.rijksmuseum.nl/en/data/policy).
- **Smithsonian**: CC0 for the released assets (about 2.8 million 2D and 3D items per the Smithsonian's own 2020 release). Non-CC0 items are marked "usage conditions apply", so each file must be checked. Source: [Smithsonian release](https://www.si.edu/newsdesk/releases/smithsonian-releases-28-million-free-images-broader-public-use), [Creative Commons note](https://creativecommons.org/2020/02/27/smithsonian-releases-2-8-million-images-data-into-the-public-domain-using-cc0/).
- **Art Institute of Chicago**: CC0 claimed from prior knowledge. **Gap**: the fetch returned HTTP 403, so this is unverified here.

### Bundling recommendation

| Source | Bundle in installer? | Runtime download? | Credit |
|---|---|---|---|
| Met, Rijksmuseum (CC0 items) | Yes | Optional | Not required; credit shown anyway |
| Smithsonian (CC0 items) | Yes, per-item check | Optional | Not required |
| Wikimedia PD and CC0 | Yes | Optional | Recommended |
| Wikimedia CC BY | Yes, with credit | Optional | Required |
| Wikimedia CC BY-SA | Only after licence check | Optional | Required; share-alike |
| NASA (PD) | Yes | Optional | Requested, not required |
| Unsplash | No (verify API rules) | Yes, via API with download trigger | Required by API guidelines |
| Pexels | Avoid unmodified | Yes | Optional |
| Pixabay | No | Only after reading full terms | Optional |

Installer and licence mechanics: the existing `THIRD-PARTY-NOTICES.md` already lists the six paintings with sources. New bundled images need the same entries, and `docs/` or About must show the licence.

## Transitions and rotation

### Transition options
- **Crossfade** (recommended): two `Image` layers, the incoming layer's `Opacity` animated from 0 to the target over about 600 to 1200 ms. Opacity is composited cheaply. The roadmap's W1 already plans a 400 ms opacity crossfade with two `Image` layers, so reuse it.
- **Ken Burns** (slow zoom or pan): animates `RenderTransform` (scale and translate). It is cheap on the compositor but forces a re-raster of the layer each frame if it is not promoted. Make it a Full-tier option, off in Minimal, and respect OS reduce-motion (roadmap W12).
- **Slide**: animates `RenderTransform` translate. Same cost as Ken Burns. Low value for a background; optional.
- **Instant swap**: no animation. Cheapest, and the only option for Minimal.

### Interval options
- 30 seconds: too frequent for a background; distracting and wastes decodes.
- 1 minute: acceptable for a demo, too busy for daily use.
- **5 minutes (default)**, 15 minutes, 60 minutes: good range. Roadmap W11 already says 5 to 60 minutes.
- **On track change**: only meaningful with album art (W1). Keep it out of phase 1.
- Also trigger on window restore, and never on a timer while the window is hidden (pause the timer on `Deactivated` or minimise).

### Performance on Avalonia
- Opacity animation: the cheapest option; no CPU decode per frame.
- Bitmap swap: each swap needs a decode (off UI thread via `Task.Run`, as today) and a texture upload. Pre-decode the next image one interval ahead to avoid a stall. Bitmaps are disposed on the UI thread after the swap.
- Avoid animating `Blur` or `RenderTransform` on large bitmaps in Minimal or on the i3 380M floor machine named in the roadmap.
- I did not measure frame times on Avalonia in this task (gap).

## Resolution and aspect ratio

- **Fit modes**: Fill (cover) is the default and suits most photos. Fit (contain) shows the whole image and leaves bars. Stretch distorts and should not be offered for photos. Tile is not useful for photographs; skip it.
- **Focal point** (roadmap W10) matters more once there are several images with different crops.
- **Multi-monitor**: the app shows one background across windows (Main, Settings, Profile). Decode at the largest window's width (roadmap W4, capped at 3840). Per-monitor images are out of scope.

### Shipping sizes
- Current decode cap is 1920 px, with the source files at 1600 px. The 1600 px sources are the bottleneck for 1440p and 4K, so new images should be at least 2560 px on the long edge.
- Recommended: ship **2560 px long edge** JPEG at quality 80 to 85 for new images. Resize at runtime with `DecodeToWidth` to the window width (W4). Optionally add a 3840 px variant for 4K users if the download route (phase 4) is used.
- **WebP vs JPEG**: SkiaSharp (which Avalonia uses) decodes WebP, which is commonly 25 to 35 percent smaller than JPEG at similar quality. That is general knowledge, not measured here. Verify that `Bitmap.DecodeToWidth` accepts WebP on Windows and Linux before choosing it.

## Footprint

Estimates (not measured):

- A 2560 px JPEG at quality 82 is roughly 0.6 to 1.0 MB. At 1920 px it is roughly 0.3 to 0.6 MB. The six existing 1600 px files total about 2.4 MiB.
- Six themes with 8 images each (48 images) is about 29 to 48 MB at 2560 px JPEG, or about 15 to 29 MB at 1920 px. WebP would cut this by roughly a third.
- **Installer size**: JPEG and WebP are already compressed, so the installer archive will not shrink them. Every bundled image adds its full size to the download.
- **Velopack delta updates**: a delta carries only changed files. Images that do not change between releases cost nothing in later deltas. Adding new images in one release adds them once.
- **Option to keep the installer small**: ship one or two themes bundled, and download the rest from a signed manifest at runtime (phase 4), with SHA-256 checks.
- **Decoded memory**: see the table above. Peak about 24 MiB at 1920 px (one active layer plus crossfade plus pre-decode). Only one decoded image should be alive per layer.
- **Disk cache**: the runtime download cache should be capped (for example 100 MB) and pruned by LRU, following the existing `PruneWallpaperCache` pattern.

## Attribution UI

- Show a small info icon on the wallpaper gallery card and in the Appearance tab's status line. Tapping it opens a popover with the photographer, source name, licence and a link (text only, with the URL shown). Nothing else appears on the main window.
- Add a "Credits" section to the About tab listing all bundled images, grouped by source, mirroring `THIRD-PARTY-NOTICES.md`.
- Localise the strings in both locale files (`Helpers/Localization/Locales.cs` and `Locales.ru.cs`), following the existing `Scene_*` / `BuiltIn_*` pattern.
- Do not show credits on the main window while the wallpaper is visible. Keep the Appearance surface clean.

## Manifest format

One JSON file per bundled collection, for example `Assets/Wallpapers/manifest.json`. Fields:

```json
{
  "schema": 1,
  "collections": [
    {
      "id": "classic-art",
      "nameKey": "Wallpaper_classic_art",
      "descriptionKey": "Wallpaper_classic_art_Desc",
      "images": [
        {
          "id": "classic-art-01",
          "file": "classic-art/classic-art-01-2560.jpg",
          "width": 2560,
          "height": 1981,
          "theme": "classic-art",
          "author": "Johannes Vermeer",
          "title": "The Milkmaid",
          "year": "c. 1658",
          "licence": "CC0-1.0",
          "sourceUrl": "https://www.metmuseum.org/art/collection/search/..."
        }
      ]
    }
  ]
}
```

Rules:
- `licence` uses an SPDX-like string: `CC0-1.0`, `PD-art`, `PD-NASA`, `CC-BY-4.0`, `CC-BY-SA-4.0`. The app refuses to load an image whose licence is not in an allowed list.
- `sha256` is added for downloaded images (phase 4).
- `oledSafe` (bool) and `orientation` (`landscape` / `portrait`) are added when curated.
- Validation on load: unknown ids fall back to the default scene, sizes are capped, missing files fall back to None (mirrors `WallpaperGuard`).
- Example values above are placeholders showing the shape. Do not treat them as verified images.

## Phased plan

1. **Phase 0 (S): decisions and cleanup.** Correct the "9 scenes / 1.8 MB" figures in `WALLPAPER-ROADMAP.md`. Choose the licence allow-list. Confirm the app licence for CC BY-SA compatibility. Verify the Art Institute and Unsplash API terms in full.
2. **Phase 1 (M): default scene bundled first (D3).** One scene of 3 to 5 CC0 or public-domain images at 2560 px, 5 MB total at most. Add `manifest.json`, a `WallpaperCollection` loader, and a crossfade with a 5-minute interval (W11). Add the attribution popover. Tests: manifest validation, licence allow-list, interval math, decode width table, the 5 MB cap. Which images to use is not selected yet (see Open questions).
3. **Phase 2 (M): remaining themes as catalog entries.** Forest, flowers, space, modern art (PD only), seaside, plus the optional theme. 6 to 8 images each, not bundled: they are served through the phase 4 download (D3). Localisation in both locales. Update `THIRD-PARTY-NOTICES.md` for the default scene; downloaded items carry their attribution in the manifest.
4. **Phase 3 (S): rotation options and motion.** Interval choices 1, 5, 15, 60 minutes. Ken Burns as a Full-tier option. Pause on minimise. Respect OS reduce-motion.
5. **Phase 4 (L): runtime download.** Signed collection index, SHA-256 verified downloads, LRU cache cap, Unsplash and Pexels only if their terms are confirmed for that route. Keeps the installer small.

## Open questions

- Which exact images are chosen? None is selected or verified in this document.
- Does NullWave's own licence allow bundling CC BY-SA images? Not checked here.
- Is WebP decoded by `Bitmap.DecodeToWidth` on all target platforms? Needs a test.
- Real frame cost of crossfade plus Ken Burns on the i3 380M machine: not measured.
- Art Institute of Chicago CC0 status: unverified (fetch 403).
- Whether the existing `Starry Night` exclusive should join the rotation or stay separate.
- How the exclusive unlock interacts with collections (locked items hidden, as today).
- Whether the Minimal tier should disable the slideshow entirely or keep instant swaps.
- Unsplash API terms for bundling: the licence page does not address it, and the API guidelines were read only in summary.

## Sources

- Repository: `Services/System/WallpaperScenes.cs`, `Services/System/WallpaperBuiltIns.cs`, `Services/System/WallpaperService.cs`, `Helpers/Imaging/BitmapCacheService.cs`, `Helpers/Imaging/BitmapPrewarm.cs`, `Helpers/Imaging/ThumbnailCropper.cs`, `Views/Controls/WallpaperLayer.axaml`, `Views/Controls/AppearanceWallpaperView.axaml`, `Models/Settings/Preferences.cs`, `THIRD-PARTY-NOTICES.md`, `docs/WALLPAPER-ROADMAP.md`. Image dimensions measured with System.Drawing.
- [Unsplash License](https://unsplash.com/license)
- [Unsplash API guidelines](https://help.unsplash.com/api-guidelines/unsplash-api-guidelines)
- [Unsplash attribution guideline](https://help.unsplash.com/articles/2511315-guideline-attribution)
- [Unsplash triggering a download](https://help.unsplash.com/api-guidelines/guideline-triggering-a-download)
- [Unsplash hotlinking guideline](https://help.unsplash.com/api-guidelines/guideline-hotlinking-images)
- [Pexels License](https://www.pexels.com/license/)
- [Pixabay Content License summary](https://pixabay.com/service/license-summary/)
- [Wikimedia Commons: Reusing content outside Wikimedia](https://commons.wikimedia.org/wiki/Commons:Reusing_content_outside_Wikimedia)
- [Wikimedia Commons: Licensing](https://commons.wikimedia.org/wiki/Commons:Licensing)
- [The Met: Open Access](https://www.metmuseum.org/openaccess)
- [The Met: Image and data resources](https://www.metmuseum.org/en/policies/image-resources)
- [Rijksmuseum data policy](https://www.rijksmuseum.nl/en/data/policy)
- [Smithsonian: 2.8 million images released (CC0)](https://www.si.edu/newsdesk/releases/smithsonian-releases-28-million-free-images-broader-public-use)
- [Creative Commons: Smithsonian CC0 release](https://creativecommons.org/2020/02/27/smithsonian-releases-2-8-million-images-data-into-the-public-domain-using-cc0/)
- Art Institute of Chicago open access: fetch failed (HTTP 403), not cited.
