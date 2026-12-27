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

- **Staggered row entry** (`DurationStagger` and `StaggerMaxItems` exist in `Themes/Motion.axaml`): 20-30 ms per row, only the first screenful, only on page change, never on scroll.
- **Interruptible motion:** a second click during a page or sidebar transition continues from the current state.
- **Shared cover transition** (small cover grows into Now Playing and back): needs the full-screen player (built for 0.7.2, hidden).
- `PopupMotion` always grows from the top left; popups that open upward or to the left should grow from their button.
- Keyboard focus ring: not yet checked on track rows.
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
| Longer text, longer time | no: 4 s unless the caller sets a time, and always 4 s after hovering |
| Stack, then fan | no: up to 4 in a list, 8 more wait. Fine for a desktop app; leave it |
| Repeats get a count | no: a repeated message appears again, unless the caller gave it a scope |
| Errors stay | no: errors close by themselves too, some after 5 or 10 s |

Proposal (not built): reading time from the text length, "x3" on repeats, and errors stay until closed.
