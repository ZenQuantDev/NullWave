# NullWave design system (23-Dec-2026)

One set of rules for the app and the website. The app is the source: colours in `Services/System/ThemeService.cs`, spacing and shapes in `Themes/`.
The website repeats the values in `site/style.css`. Change the app first, then the site. Background: `docs/UX-REVIEW.md`, `docs/FUTURE-DESIGN.md` 18.

## 1. Character
- **What it is:** a calm, private music library made by one person. Dark spruce and winter grey, one dusty rose. The sign of NullWave is the **waveform**.
- **Voice:** plain and short. Say what happens ("Download for Windows"), not how great it is. No exclamation marks, no "seamless" or "powerful", no emoji, no em dashes.
- **Honest limits:** if something is off by default, needs a key, is not signed or works less well on Linux, say it next to the feature.
- **Name:** NullWave, one word. Logo: `Assets/Logo/nullwave.svg`, never recoloured on the site, at least 32 px, with free space of a quarter of its width.

## 2. Colour: 60-30-10
| Role | Share | Light | Dark | True black |
|---|---|---|---|---|
| Page | about 60 | `#FCF9F9` | `#0F1A1C` | `#000000` |
| Band (header, every other section, table heads, footer) | about 30 | `#E3EAED` | `#1D3036` | `#141414` |
| Rose (main action, played part of a wave, current page) | up to 10 | `#D4819A` | `#D4819A` | `#D4819A` |
| Text | | `#14261F` | `#F3EEF0` | `#F0F0F0` |
| Muted text | | `#3C525C` | `#B7C8D0` | `#9BA3AF` |
| Links | | `#7F4D5C` | `#E3ADBD` | `#E3ADBD` |
| Lines | | `#C5D0D5` | `#34515A` | `#2E2E2E` |

- Text on rose is always black (7.41). Source badges keep the app's own colours (`BadgeColors`), except SoundCloud on light: `#A84200` on the site, because the app's `#B34700` is too weak on the light band (4.44).
- The shares are a guide. Readable text wins: at least 4.5:1 on page **and** band. `DocsTruthTests` checks text, muted text and links in all three looks.
- Measured on the whole front page: page 50-52%, band 38%, rose 1.3%, text and pictures the rest. Rose stays small on purpose, so the buttons stand out.
- Lowest measured contrast: links on the light band 5.53. Badges pass in axe (4.5 or more).

## 3. Type
| Use | Font | Size |
|---|---|---|
| Headlines on the site | Anton (SIL OFL, own copy in `site/fonts`) | 40 to 110 px, by width and height of the screen |
| Everything else on the site | the system font | 17 px, up to 21 px on very wide monitors |
| App | Inter, sizes from `Themes/` | density setting |

Sentence case. Lines of text up to about 75 characters. Anton only for `h1` and front page headings, never for body text or in the app.

## 4. Space, shape, layout
- Corners: 8 px for controls, 10 px for pictures and boxes, round only for badges. No shadows, glass or gradients.
- **Rows with an action** (plugin, file, setting), in the app and on the site, at every width: the information together on the left (name, version, description, badges), the button or
  switch on the right. One main button in rose per group, the others with an outline (`quiet` on the site). Only the big buttons of a page stand under the text, at full width on phones.
- Targets at least 44 px high on the site, buttons 48 px.
- Content is at most 80rem wide, 96rem from 1800 px on. Bands and waveforms always reach both edges.

| Screen | What changes |
|---|---|
| up to 640 px (S25, S22, Pixel 7) | one column, full-width buttons, a readable crop of the app, table rows become blocks |
| 640 to 960 px (Pad 5 and S11 Ultra upright) | one column, large headline, whole app picture |
| from 960 px (tablets sideways, 16:10, 16:9) | text left, picture right |
| from 1800 px (QHD, 21:9, 32:9) | wider content and larger text; more waveform bars, not wider ones |
| lower than 480 px (phone sideways) | small headline, text and buttons fit on the first screen |

## 5. Motion
Motion answers an action or shows progress. Everything else stays still. With "reduce motion" all of it is off.

| What | Time | Where |
|---|---|---|
| Button press, scale 0.97 | 0.12 s | app and site |
| Page change, crossfade; the menu marker slides | 0.2 s | app and site (browsers without support change pages normally) |
| Waveform opens once when the front page loads | 0.8 s | site, the one big moment |
| Waveform fills, selection in "Cut, split and join" grows | follows scrolling | site |
| The lyric line in the middle of the screen lights up | follows scrolling | site (without support one line stays lit) |

Not used: fade-in per section, parallax, cursor effects, magnetic buttons, counters, particles (one exception: 6b).

## 6. Looks
Auto (follows the device), Light, Dark, True black. On the site the menu needs `theme.js`, the only script; it saves the choice in the browser and nowhere else.
The script also marks the visitor's system (their download button comes first) and runs the palette demo. It sends nothing.
Without scripts the menu is hidden and the site follows the device. Every app picture exists in all three looks.

## 6b. Winter (1 December to 31 January, website only)
The top of the front page gets falling snow, hills with spruces, a soft glow and snow on the bars of the waveform. Nothing else changes, and every other page stays as it is.
- `theme.js` switches it on by the date of the device. Without scripts there is no winter. Outside these months nobody has to remove anything.
- Colours are the ones from section 2: the near hill is the band colour, so the hero runs into the next band. New is only the flake: white on dark and black, `#8FA9B5` on light, where white cannot be seen.
- "Turn snow off" stops the flakes and is remembered (motion over 5 seconds needs a way to stop it, WCAG 2.2.2). With "reduce motion" they stay still.
- Flakes are behind text and never take clicks. No library: two SVG layers moved with CSS (`$winter` in `site/build.ps1`).
- The app has no snow that moves, so old PCs lose nothing: winter there is the Christmas Rose theme, the scenes "Frost" and "Snowy night" and four winter pictures.
- Not used: Santa hats, red and green everywhere, music, countdowns.

## 6c. Front page and search engines
- Order: hero with downloads, palette demo, sources, track editor, lyrics, listening, plugins, your library, questions, take part. Only real command names in the demo; without scripts a picture stands there.
- Lyrics on the page must be in the public domain. Today: "Auld Lang Syne" (Robert Burns).
- Every page has its own title and a description of 20 to 170 characters (the build checks it), a canonical address and a link preview. The front page also describes the app as data
  (`SoftwareApplication`, price 0). No ratings: we have none, and made-up ones break Google's rules.
- `sitemap.xml` is written by the build. No `robots.txt`: it only counts at the root of `github.io`, which is not ours.
- `site/img/share.jpg` (1200x630) is the picture for shared links: made once from a page in the site's own style. Make it again when the slogan or the look changes.
- For everyone: more contrast, Windows contrast themes, printing, browsers without `light-dark()`, and use without scripts each have their own rules in `style.css`.

## 7. Pictures
- Only music and covers that anyone may use. Today: Open Goldberg Variations and the Musopen Chopin Collection (both CC0), covers from The Met Open Access (CC0). Credits: `site/legal.body.html`.
- No results of an online search in a picture: they show other people's covers.
- WebP in `site/img`: `<name>-light`, `-dark`, `-black`, and `-phone-` for the crop. Taken with the dev tool (`screenshot` with `scale` 2). At a scale other than the screen's own, icons
  inside rounded tiles are missing in the picture (not in the app); copy them from a normal shot.

## 8. Legal and safety on the site
`legal.html` ("Legal" in the menu) has every notice in short with a link to the full text. Privacy, disclaimer, security, third-party notices and code signing are also in the footer of every
page. The full texts are the repository files, so they cannot drift apart.

## 9. Checklist for a new page or window
1. One main action, in rose. 2. Page and band colours, no new ones. 3. Text 4.5:1 in all three looks. 4. Targets 44 px on the site. 5. Works at 320 px, sideways and at 3440 px.
6. Keyboard: visible focus, sensible order. 7. Motion has a reason and stops with "reduce motion". 8. Limits and permissions are said in plain words. 9. Pictures may be shown publicly.
10. Information left, buttons right. 11. Cards in one row have the same height, and a single card is not wider than the others (`AutoFitPanel EqualRows`).
12. Rarely used actions go into a "More" menu.

## 10. Review, 23-Dec-2026
| Requirement | Result |
|---|---|
| Phones, tablets, 16:10, wide, ultrawide | 14 sizes in Firefox, 5 pages: no sideways scrolling, nothing cut off, download buttons on the first screen everywhere |
| 44 px targets | menu, buttons, page lists, footer: yes. Links inside sentences are smaller, as usual |
| Light, dark, true black | menu, saved choice, pictures and browser bar colour checked in each |
| 60-30-10 | see 2 |
| Motion | see 5 |
| Logo, voice, colours match the app | yes |
| Accessibility | axe finds nothing on the front page and the guide, light and dark; text over the snow is left to the eye |
| Not checked | real phones and tablets, Chrome, Safari, screen reader, printing, contrast themes, old browsers |
