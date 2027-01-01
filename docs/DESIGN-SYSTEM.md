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
| App, everything | Inter, packed with the app; no view names a font. Sizes from `Themes/` | density setting |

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
| A question or list opens and closes; its plus turns into a minus | 0.25 s | site |
| The mark slides to the chosen look | 0.25 s | site |
| A new look fades in. No wipe over the whole page: it repaints everything in every step and froze Firefox (1 or 2 pictures instead of about 50 a second) | 0.3 s | site |
| Waveform opens once when the front page loads | 0.8 s | site, the one big moment |
| Waveform plays: played bars dance, most near the play position, the others breathe | a "song" of 60 s, repeats | site, with "Stop the waveform" |
| Clips of the app (library with lyrics, track editor) | 18 s and 8 s, repeat | site, only while visible, with "Stop the clip" |
| Selection in "Cut, split and join" grows | follows scrolling | site |
| The lyric line in the middle of the screen lights up | follows scrolling | site (without support one line stays lit) |

Not used: fade-in per section, parallax, cursor effects, magnetic buttons, counters, particles (one exception: the dated decorations in 6b).

## 6. Looks
Auto (follows the device), Light, Dark, True black. On the site they are four buttons side by side (icons, with words from 1216 px on), one press each. They need `theme.js`;
it saves the choice in the browser and nowhere else.
The script also marks the visitor's system (their download button comes first). `front.js` (front page only) has the waveform, the clips and the palette demo; `decor.js` draws the decorations of 6b and is loaded only on their dates. There are no other scripts. They send nothing.
Without scripts the buttons are hidden and the site follows the device. Every app picture exists in all three looks.

**Page changes** load only the new page's content (`theme.js`, Navigation API): address, title, Back, Forward, scroll position and links to sections work as usual, and the new heading gets the focus.
Pages load normally without scripts, in older browsers, on the 404 page, when something fails, and when the site is opened as a file. To see it, serve the built folder on the PC.
Clips begin to load one second after the page. Firefox 162 crashes the tab when a page is left at the moment a clip starts to load; with the second in between it did not happen again.

## 6b. Scenery and decorations (website only)
**Every day, on every page:** a sky behind the top (stars, and on the front page a moon; in Light a pale sun) and hills with spruces. Text pages are quieter: a fainter sky, and the hills stand on the footer. A season is always on; its colours stay even when decorations are off.

**Scenes:** every section of the front page ends in its own land with a small drawing about its topic. The drawings are `site/scenes/*.svg`; `build.ps1` puts them on the hills (`{{ground:name}}` in the page) and keeps spruces away from them. Phones show only the middle, so the main things stand there, and leave out what stands in front of them (`class="front"`, set by `build.ps1`) except the one thing of the special day. They are decoration: hidden from screen readers, never behind text (checked from 360 to 3440 px on 24-Dec-2026; the land is as high as the room below the text, `--land`).
What appears more than once (houses, people, animals, trees, lamps) is in `site/scenes/shared.svg`, once per page, and is shown with `<use>`. Every drawing has the detail of the cabin: bricks or boards, frames, doors, tiles, faces, clothes. Wood, skin, fur and leaves have soft natural colours of their own (`style.css`, "The land"). A class on the place changes one colour: `g1` to `g5` windows, `p1` to `p4` clothes, `b3` to `b5` balloons. Seasons work through variables such as `--snow` and `--spring`, because rules about the page do not reach into `<use>`: a drawing with the class `s-spring` has `display: var(--spring, none)`, so hidden ones cost nothing.
Cost, measured in Firefox: no difference in frame time with and without the drawings; the front page is 62 KB compressed, most other pages about 19 KB.
Things on the land in front of a scene use `<g at="2460" front="60" room="0">`: 0 is the line of the far hill, 100 that of the near one.

**Dark Reader and similar:** when the extension marks the page as dark, `theme.js` switches to our own dark look and asks the extension to leave the page alone (`darkreader-lock`). A look chosen in the menu stays. Its filter mode does not mark the page, so it cannot be noticed. Tested with the extension's engine in Firefox, not with the installed extension or others.

**Seasons and special days** are one table in `theme.js` and use the date of the device. All dates, the days of Georgia and their sources: [SITE-SEASONS.md](SITE-SEASONS.md).

Every section has its own scene per season and its own drawing per special day (table in SITE-SEASONS.md, 2b).

| Season | What moves (`decor.js`) | Beside the cabin (`seasons.svg`) |
|---|---|---|
| Winter (Dec, Jan) | snow, wind, icicles, frost | snowman, tree with lights until 7 January |
| Late winter (Feb) | dripping icicles | the melting snowman |
| Spring (Mar to May) | petals | a kite |
| Summer (Jun to Aug) | butterflies in Light, fireflies in the dark looks | a stage with a band |
| Autumn (Sep to Nov) | leaves; the wind lifts the heap | a rake, a heap of leaves with the cat |

A special day adds to the season (Halloween, World Music Day, Easter and so on). Visitors cannot choose; to test one, add `?day=1224` to the address. Text pages get what moves, the lights and the snow, not the scenes.

- **Lying snow:** on the upper edges of pictures, buttons, cards and the footer. It follows rounded corners, grows with the length of the visit and never covers text.
- **Wind:** starts by itself when the edges in view are more than 60 % full, and carries most of the snow away; then it piles up again. At least 20 seconds lie between two gusts. With little snow a light one passes every one to two minutes. It also bends the smoke and breaks a few icicles.
- **Frost:** ice grows in the corners of the app pictures. After 20 seconds without a mouse, key or touch the sides of the window freeze; the first movement melts them.
- **Snowman:** one ball after the other in the first half minute.
- **Waveform:** snow settles on quiet bars; bars that play shake it off.
- **Rules, so the site stays readable:** at most one large thing moves at a time; nothing takes clicks; nothing lies over text; only colours of section 2; no sound; no library.
- **Cost:** one loop, stopped in hidden tabs. Measured in Firefox without a graphics card: 3 to 4 ms per picture at 1440x900, 7 ms at 3440x1440, 1 to 2 ms on a phone size and on text pages. If a device is slow, flakes are taken away until it runs smoothly.
- "Turn decorations off" is remembered (motion over 5 seconds needs a way to stop it, WCAG 2.2.2). With "reduce motion" one still picture is drawn. Nothing with "more contrast" and Windows contrast themes.
- The app has nothing of this that moves, so old PCs lose nothing: winter there is the Christmas Rose theme, the scenes "Frost" and "Snowy night" and four winter pictures.
- Not used: Santa hats, red and green everywhere, music, countdowns.

**The whole year, all ideas and their state:** [SITE-SEASONS.md](SITE-SEASONS.md).
**Advent calendar (build it in autumn 2027):** 1 to 24 December, a row of 24 small doors on the front page. Each opens to one tip for NullWave (one sentence, a real command name). Doors of later days stay closed, opened ones are remembered in the browser only.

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
- WebP in `site/img`: `<name>-light`, `-dark`, `-black`. Phones get the same picture and clip, never a crop: the whole window stays visible. Taken with the dev tool (`screenshot` with `scale` 2). At a scale other than the screen's own, icons
  inside rounded tiles are missing in the picture (not in the app); copy them from a normal shot.

- **Clips** instead of GIFs: `site/clips/<name>-<look>.webm` (VP9, silent, 0.08 to 0.28 MB; the same as a GIF is over ten times larger). Recorded from the real app with the demo library, window only
  (`ffmpeg` filter `gfxcapture`); small windows as single pictures at scale 2. The picture stays below as a start, and for visitors without scripts or with less motion. Record again when the window changes.

## 8. Legal and safety on the site
`legal.html` ("Legal" in the menu) has every notice in short with a link to the full text. Privacy, disclaimer, security, third-party notices and code signing are also in the footer of every
page. The full texts are the repository files, so they cannot drift apart.

## 8b. Posts, posters and stickers
`node site/banners/render.mjs` makes all of them from one page (`site/banners/banner.html`) into `artifacts/banners`; it needs Firefox.
The banners of releases named after a painting come from `release-painting.html`: `node site/banners/render.mjs release-`, then save them as WebP under 400 KB in `docs/screenshots/release-<version>.webp`.
- **Idea:** the QR code sits in the waveform where the song is playing. One question or claim in Anton, one line that says what NullWave is, one address.
- **Designs:** "Where is all your music?" (dark), "No ads. Just music." (true black), and one with a picture of the app.
- **Sizes:** 1080x1080, 1080x1350, 1080x1920 (nothing important under the buttons of a story), 1200x675, header 1500x500 without a code. Paper: A3 and A4 with 3 mm to cut off, A4 for home printers
  (white, little ink), A4 with strips to tear off, sticker 10 cm.
- **Always write the address too.** Nobody can scan a code on their own phone, and NullWave is for the PC.
- The code (`qr.svg`) is dark on white with its free edge, level Q (about a quarter may be damaged). Do not recolour, crop or put a logo on it. A new site address needs a new code.
- No names or logos of other services, no covers of other people's music.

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
