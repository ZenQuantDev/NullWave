# UI/UX rules and open items

What came out of the reviews of 15-Dec-2026 (app) and 23-Dec-2026 (website). What was built is in `CHANGELOG.md`, the values are in [DESIGN-SYSTEM.md](DESIGN-SYSTEM.md); the full reviews are in git: `git show d6c77f2:docs/UX-REVIEW.md`.

## Rules

- **Motion must answer an action or show progress; otherwise leave it out.** The popular lists contradict each other ("mouse spotlight" is praised in one and a sign of a cheap site in the next).
- WCAG AA: text 4.5:1, icons 3:1, everything reachable by keyboard. Tests fail if a theme text colour, accent or status colour drops below 4.5:1.
- Hold-to-confirm (0.8 s, mouse or Space/Enter, "No" is the default) for everything that destroys data: one flag on `ConfirmDialog`.
- One typeface (Inter) for everything, codes and paths too (owner, 26-Dec-2026), four weights (Normal, Medium, SemiBold, Bold).
- 60-30-10 is a guide, not a measurement to hit. Contrast wins when they conflict.
- Read each new page once as a first-time user, once as a designer, once as a copy editor.
- No skeleton rows: the library loads before the window opens, so they would only flash.

### Do not add

- Gradient text, gradient hero text, emoji in headings, "New" badges above headlines. (None exist today. Keep it so.)
- Glassmorphism cards everywhere. The app has translucent chrome and wallpapers; do not add more blur layers
  (cost on weak GPUs, and the Effects tier already exists).
- Cursor-following beams, magnetic buttons, mouse spotlight: pure decoration, wasteful in a tool used for hours.
- Fade-in on scroll for list rows: it makes long lists feel slow. Entry animation only on page change.
- Buttons that fade on hover over 150 ms. Use instant hover, 80-100 ms at most.
- Swipe actions: no touch screen is a target. (Maybe later for Linux tablets; not now.)
- Colour-bordered cards, three icon boxes in a row, serif italic accents, grain over gradients.
- A cookie banner, terms-of-service wall or login. The app is local; none is needed.
- Purple-to-blue gradients, em dashes and buzzwords in texts.

## Open

- **Staggered row entry** (`DurationStagger` exists in `Themes/Motion.axaml`): 20-30 ms per row, only the first screenful, only on page change, never on scroll.
- **Interruptible motion:** a second click during a page or sidebar transition continues from the current state.
- **Shared cover transition** (small cover grows into Now Playing and back): needs the full-screen player (built for 0.7.2, hidden).
- Done 01-Jan-2027: popups grow from their button (a right-click menu from its top left corner); the ring shows on song rows with the arrow keys too.
- Title face of its own: decide later.
- `UrlGuard` has no check at connect time for names that lead to private addresses, on purpose (it would break users behind a company proxy). Look at it again if the app ever serves others.

Nice to have, nothing decided:

- Animated sorting (rows slide to the new order), smooth reorder in playlists and queue.
- Icon morphing: play/pause, shuffle on/off, volume levels, favourite star (small scale-and-fill pop).
- Slide direction on tabs and pages (left/right by tab order); tab indicator that slides between tabs.
- Elastic end-of-list scroll (only where Avalonia allows it cheaply; skip if it needs custom scrolling).
- Number counter for the volume and the seek time while dragging.
- Queue: the drag animations could be better (maintainer, 12-Dec-2026).
- Particle feedback on "favourite": a few small dots, 300 ms, off in reduced motion.

## Settings and the new parts, 02-Jan-2027

Looked at in the running app with a test library: General, Appearance, the top of Audio, the main window and the full-screen player.

**State (02-Jan-2027):** the owner said yes to a page of its own for the Windows features, and to a better order of Appearance, which stays **one page**.

| State | Points |
|---|---|
| **Done** | A1 to A5, B1, B2, B6, B7, B8. Of C: switches, short texts behind "?" and one kind of row (`SettingRow`) on the new page, titles of the wallpaper cards |
| Wait for a yes | B3, B4, B5 |
| The owner thinks about it | the three ideas in D |
| Open | C on the other pages; the fixed corner values |

The tables below describe how it was before.

**Main finding:** every single setting is fine, but there are too many in one place. In the normal window General is 6.5 screens long with the three Windows features on (5.3 with them off), Appearance is 8.

### A. Small mistakes

| # | What is wrong | Fix |
|---|---|---|
| A1 | The "Christmas Rose" card shows the colours of the accent in use (gold and green in the test), not rose | give it its own colours (`AccentSections.axaml`) |
| A2 | Sliders of a feature that is off look as if they were on (crossfade, scrobbling) | draw `WaveSeekBar` paler while it is disabled |
| A3 | Under the scrobble slider, "30%" and "70%" stand in the wrong place, and "50%" is always bold | put them where the value is, or take them away: the title already shows it |
| A4 | Old texts: song history says the recap "will use it later"; "The online wallpaper catalog is not available yet"; "P2P ... nullwave:// protocol"; the lines under the titles of General and Appearance leave out half the page | write them new or remove them |
| A5 | The width slider of the taskbar player shows no number; the small song window offers a bare "3, 5, 8, 12" | "300 px", "5 seconds" |

### B. Order of the settings

| # | Today | Better |
|---|---|---|
| B1 | Player in the taskbar, card on the desktop and small song window stand in General, under "App" | a page of their own, **"Taskbar and desktop"**, only on Windows |
| B2 | Cover, background, animations, colour, lyrics and long titles also change the desktop card, but stand inside the taskbar player | one card **"Look of both"** on that page, then one card for each feature with only its own options. Since 02-Jan-2027 the background is in each card: the same word meant two things |
| B3 | Online lookups, scrobbling and provider routing are in General | move to Integrations, where the plugins and accounts are |
| B4 | The switch for experimental features is at the end of General, but it only opens "Smart features" and one menu item in the profile | move it to the top of Smart features |
| B5 | "Sharing and devices" in General has no setting, only text | remove it; Profile > Sharing explains it |
| B6 | Appearance starts with three cards of accent colours; light and dark come after them | new order: theme, ready looks, accent (one card), background, layout, sidebar |
| B7 | Ready looks, "Reset appearance" and "Export look" are in three places | one card "Looks" |
| B8 | Density, compact mode, font size and sidebar width are two cards at the very end | one card "Layout" |

### C. One style everywhere

- **One kind of control for one kind of choice:** on or off is a switch (today also 11 check boxes in General); two to four short choices are chips; more are a list.
- **One row for all settings:** title, short text, control on the right. Today the same block is written again for each setting, and lists have eight different widths.
- **Titles in the wallpaper cards** are smaller than on all other pages. Use the same style.
- **Corners:** 27 fixed values of 13 kinds in the views, though `Themes/Shapes.axaml` has seven names for them. Use the names.
- **Shorter texts:** the taskbar player explains six mouse actions in one paragraph. Put them behind the "?" button that other settings have.

### D. Ideas

- **Search in the settings.** There are 11 pages (12 with the developer page) and no search field. Helps more than any new order.
- **Three ready looks for the taskbar player** (small, normal, everything), with the single options folded under "More options".
- **Full-screen player:** a star for favourites and the name of the next song. Otherwise it is good: clear, calm, readable.

### Suggested order

1. B3 to B5, if the owner wants them (they belong in the same version as the new order, so that people search only once). 2. Search (medium). 3. The rest of C, page by page.

**Not looked at:** the taskbar player, the desktop card and the small song window themselves (only their settings), lyrics with a real song, Downloads, Integrations, Smart features, Maintenance and the other pages (only counted), use with the keyboard only, Linux.

## Screen sizes for website checks

In browser units (CSS pixels). The Pixel 7 and tablet sizes are estimates: check on the real devices. Links should be 44 px high, text lines at most 75 characters.

| Screen | Size |
|---|---|
| Small phone | 320 x 568 |
| Galaxy S25, S22 | 360 x 780 |
| Pixel 7 | 412 x 915 |
| Phone sideways | 780 x 360 |
| Xiaomi Pad 5 | 800 x 1280, 1280 x 800 |
| Galaxy Tab S11 Ultra | 924 x 1480, 1480 x 924 |
| 16:10 and Full HD | 1440 x 900, 1920 x 1200, 1920 x 1080 |
| QHD | 2560 x 1440 |
| Ultrawide | 3440 x 1440, 5120 x 1440 |

## 7e. Toasts

| Rule | Today (`ToastService`) |
|---|---|
| Hover pauses | yes |
| Longer text, longer time | yes: 2 s and 50 ms for each letter, or longer when the caller asks for it |
| Stack, then fan | no: up to 4 in a list, 8 more wait. Fine for a desktop app; leave it |
| Repeats get a count | yes: "×3" beside the title, when the text is the same and there is no button |
| Errors stay | yes, the two newest until they are closed; older ones close by themselves |

Built on 01-Jan-2027 for 0.7.3.
