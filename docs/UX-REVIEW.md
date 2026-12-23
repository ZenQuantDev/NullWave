# UI/UX review (15-Dec-2026, website added 23-Dec-2026)

Sections 1 to 5 are the first proposal of 15-Dec. What was built since is in section 6 and in `CHANGELOG.md`; the website part is section 7.

Source: two screenshots of the new logo in the app and seven saved short videos (UX and animation principles,
"13 motion fixes" parts 1 and 2, three "things to do before launch" lists on security, law and "vibecoded" looks).
They are written for web apps. This file keeps what fits a **desktop music player** and says what does not.
Decide first, build later. The changes would touch the whole app, not one window.

## 1. The logo at small sizes (a real problem, seen in the taskbar)

What the screenshots show: at 24-32 px (taskbar, window title bars) the eleven thin capsules melt into one white
blob. The water lines are gone (correct), but the wave has no shape left. In the sidebar (40 px) it is readable.

Proposal (not done):
- A **small master** for 16, 20, 24, 32 px: 5-7 fatter capsules, taller wave, no water lines, a bit more contrast in
  the tile. Draw it separately; do not just scale the big one.
- Put that master into `nullwave.ico` for the small entries and into the runtime window icon, which today is one
  256 px picture that Windows shrinks (blurry at 24 px). Build 16/24/32/48/256 and hand them over.
- Keep the big one (11 capsules + Swell) from 48 px up.
- Check at 100%, 125%, 150% scaling on a light and a dark taskbar.

## 2. UI/UX: what to add (ranked by value for a music player)

Already there, so no work (checked in the code on 15-Dec, after the first draft of this file got some of it wrong):
theme switching with fade, accent fade (350 ms), drag and drop, undo for deletes, a motion token file
(`Themes/Motion.axaml`: press, fast, page, stagger and a 400 ms ceiling) scaled by the `MotionMode` setting, a global
press scale on every button (0.97), page cross-fades, a keyboard and controller focus ring on every control
(`ControlStyles.axaml`, "KEYBOARD FOCUS ADORNMENTS"), a type scale (`Themes/Typography.axaml`, only 4 literal font sizes
left in all XAML), spacing and radius tokens (`Themes/Shapes.axaml`), automation names on 26 views.

**Should add**
1. **Skeleton and empty states.** No skeleton or shimmer exists. Library, Radio, Playlists and Search show nothing
   while loading, then jump. Add row skeletons while the library or a radio list loads, and one real empty state per
   page (picture, one sentence, one button: "Add Track", "Import a folder"). Highest value, low risk.
2. **Keep the list steady.** Rows should not jump when art or metadata arrives: fixed row height, fixed art box,
   fade the cover in. (Change blindness, layout stability.)
3. **Staggered row entry**, 20-30 ms per row, only for the first screenful, only on page change, never on scroll.
4. **Button press and focus.** Both exist. What is left: check the focus ring on custom controls (rows, chips, cards)
   by tabbing through every page, and give the press scale to rows that are buttons.
5. **Interruptible motion.** Page and sidebar transitions must be cancellable; a second click mid-animation
   continues from the current state instead of waiting or snapping.
6. **Shared element transition** for the cover: the small cover in the player bar grows into the Now Playing
   detail view and back. The one animation that would be remembered.
7. **Rolling numbers** for counts that change (track count, plays, listening stats). Cheap, and fits the stats pages.
8. **Hold to confirm** for the destructive actions (Wipe everything, Delete from disk) instead of a second dialog.
   We already back up first; a hold gives the same safety with less friction.
9. **Floating bar for multi-select** (play, add to playlist, delete) when several rows are selected, plus a count that
   rolls. Selection stacking for drag: show the first cover with a "+N" badge.
10. **Origin awareness:** menus and popups open from the button that opened them (transform origin), not from the
    window centre.
11. **Toast/undo**: after "Delete" show "Deleted 3 tracks, Undo" for 6 s. Partly there; make it uniform.
12. **Honour the OS**: reduced motion, high contrast, text scaling. Make "Normal / Reduced / Off" follow the system
    value by default.

**Can add (nice, after the above)**
- Animated sorting (rows slide to the new order), smooth reorder in playlists and queue.
- Icon morphing: play/pause, shuffle on/off, volume levels, favourite star (small scale-and-fill pop).
- Slide direction on tabs and pages (left/right by tab order); tab indicator that slides between tabs.
- Elastic end-of-list scroll (only where Avalonia allows it cheaply; skip if it needs custom scrolling).
- Number counter for the volume and the seek time while dragging.
- Particle feedback on "favourite": a few small dots, 300 ms, off in reduced motion.
- Magnetic buttons, mouse spotlight, cursor beam: **skip**, see section 3.

**Should NOT add**
- Gradient text, gradient hero text, emoji in headings, "New" badges above headlines. (None exist today. Keep it so.)
- Glassmorphism cards everywhere. The app has translucent chrome and wallpapers; do not add more blur layers
  (cost on weak GPUs, and the Effects tier already exists).
- Cursor-following beams, magnetic buttons, mouse spotlight: pure decoration, wasteful in a tool used for hours.
- Fade-in on scroll for list rows: it makes long lists feel slow. Entry animation only on page change.
- Buttons that fade on hover over 150 ms. Use instant hover, 80-100 ms at most.
- Swipe actions: no touch screen is a target. (Maybe later for Linux tablets; not now.)
- Colour-bordered cards, three icon boxes in a row, serif italic accents, grain over gradients.
- A cookie banner, terms-of-service wall or login. The app is local; none is needed (see section 4).

## 3. The "looks vibecoded" list, checked against NullWave

| Tell | NullWave today | Action |
|---|---|---|
| Purple-to-blue gradient | Default is gold-to-green (Oxeye Daisy). Purple is one choice among many | none |
| Gradient text, emoji in headings | none seen | keep |
| **Inter font everywhere** | **No, but the font is not unified either.** Inter is registered (`WithInterFont`) but the app font stack in `App.axaml` is `Segoe UI, Roboto, Noto Sans, ...`, so Windows shows Segoe UI, Linux Roboto or Noto, and macOS would fall back to something unlisted. Weights: 100 SemiBold, 44 Bold, 8 Medium, 3 Black | pick one body face bundled with the app (so every OS looks the same), one title face, and four named weights; see section 6 |
| Coloured-border cards, glass cards | settings cards use plain borders; panels are translucent | keep subtle; do not add |
| Low-contrast dark mode | some muted text (`00:00`, "0 tracks", disabled player buttons) is pale on pale in Light and grey on dark | **audit contrast**, target 4.5:1 for text, 3:1 for icons; there is a unit test pattern in `LogoPaletteTests` to copy |
| 3 icon boxes in a row, icons everywhere | the sidebar uses one icon tile per entry | acceptable; vary tile colour only by meaning (done: source colours) |
| Inconsistent spacing | density presets exist (Comfortable/Compact) | add a spacing scale (4, 8, 12, 16, 24) in `Themes` and replace odd margins as files are touched |
| Fade-in on scroll, buttons fade on hover | not present | keep it that way |
| Em dashes, buzzword copy | check strings: no em dashes in docs by policy; Locale files not yet scanned | scan `Locales*.cs` for em dashes and filler words |
| Untouched component library | Fluent theme with heavy custom styles | fine |
| Grain over gradient | none | skip |

## 4. Security and legal lists, mapped to a local desktop app

Most items are web-only and **do not apply** (CSRF, CORS, XSS, cookies, row-level security, JWT, webhooks, payment
checks, bot protection, login rate limits, HTTPS redirects, cookie banner, refund policy, age consent, unsubscribe
links, business details). What does apply, and where it stands:

| Item | NullWave | Status |
|---|---|---|
| Hide API keys, never in git | key store, `.env` never touched, log redaction (`ApiKeyRedactionEnricher`, `DiagnosticsRedactor`) | have; add a scan of the whole git history for secrets (gitleaks) before the first public release |
| Encrypt sensitive data | keys in the keystore; library and prefs are plain files | decide if prefs need protection; the wipe feature exists |
| Path traversal / unsafe file names | export names sanitised (fixed 14-Dec), Inbox, Rebuild, chapter split write new names | audit every place that builds a path from tags or URLs; add a Theory test with `..`, drive letters, reserved names |
| Insecure uploads (= imports) | files from disk, yt-dlp, Inbox | cap sizes, check extensions and ffprobe results before trusting tags; add tests |
| SSRF | the "import URL" fetch and radio/plugins call arbitrary URLs | block private and loopback ranges for user-supplied URLs unless it is a LAN feature; verify `NetworkHost` does it |
| Exposed logs | log viewer and export | redaction exists; add a test that a fake key never reaches the exported log |
| Scan dependencies | NuGet packages, yt-dlp, ffmpeg, libvlc | turn on Dependabot and `dotnet list package --vulnerable` in CI; the app already tracks yt-dlp updates |
| Validate all input, parameterised queries | SQLite via the library service | verify every query is parameterised (grep for string-built SQL) |
| Rate limits (local servers) | LAN pairing and share endpoints | verify pairing tokens are single-use (a test says they are) and add attempt limits |
| Privacy policy | `PRIVACY.md` exists | link it in the app (About) and in the installer |
| Terms, disclaimer, licences | `DISCLAIMER.md`, `LICENSE`, `THIRD-PARTY-NOTICES.md`, `LICENSES/` | keep current; re-check fonts and art licences (wallpapers, Oxeye art, the new logo is ours) |
| Accessibility: alt text, contrast, keyboard | 26 automation names; contrast not audited; keyboard shortcuts exist | the biggest open item: audit and fix (also section 2, items 4 and 12) |
| Remove dark patterns / hidden fees / fake reviews | none | keep: no nags, no upsell |
| Data deletion request | "Wipe everything" with backup and finish-on-restart | have |
| Third-party SDK audit | MusicBrainz, Last.fm, Deezer, LRCLIB, Met Norway, yt-dlp | list them in PRIVACY.md with what is sent (check it is complete) |

## 5. Questions to settle before any change (answered 15-Dec, see section 6)

1. Order: logo small master first, then skeleton/empty states, then focus and contrast, then motion?
2. Fonts: keep Inter only, or add one title face? (If yes, which licence-safe one, bundled offline.)
3. Motion budget: one global "Motion" setting (Normal / Reduced / Off) is there; do you want per-effect toggles?
4. Hold to confirm: all destructive actions, or only Wipe everything?
5. Shared cover transition: worth the extra code (Avalonia has no built-in shared element transition)?
6. Accessibility target: do you want WCAG AA as a written goal for 0.7.0?
7. README: which pages should the screenshots show (Library, Now Playing, Settings > Appearance, Radio, Profile),
   in Dark and Light, one wallpaper scene, 1920x1080 and a narrow window? A script that takes them through the
   dev MCP would keep them reproducible.

## 6. Decisions and status, 15-Dec evening

Decided with the maintainer: do the small logo, then security and legal, then the UI/UX list (all of it "to look more
premium"), unify fonts and sizes across the whole project, hold-to-confirm for all destructive actions (dropped if it
turns out painful), WCAG AA contrast and keyboard access as a written goal, rewrite the README without the "vibecoded" look.

**Done**
- Small logo master (5 fat capsules, no water lines) under 40 px in the app, in `nullwave-16/24/32.png`, in the `.ico`,
  and in the window icon (drawn at 64 px from the small master). Check it on a real taskbar at 100/125/150%.
- Security: `UrlGuard` blocks loopback, private, link-local and non-http addresses for thumbnail and artist-image
  downloads; file names lose right-to-left override characters (they could make `song.exe` look like `song.png`);
  Dependabot (NuGet weekly, Actions monthly); CI fails on a known-vulnerable package; Wikipedia added to PRIVACY.md
  and the network host list (it was contacted but not listed). Git history scanned for key shapes, private keys and
  secret-like files: nothing found. SQL: no string-built queries (only two `PRAGMA user_version` with integers).
- Contrast (WCAG AA): accent used as text now has its own colour (`ColorAccentText`, 5:1, darker in Light theme; gold
  text on white was 1.9:1), muted text in Dark raised to 4.9:1, status colours red/green/amber/blue darkened in Light,
  danger button readable. Tests now fail if any theme text colour, accent or status colour drops below 4.5:1.
- Hold-to-confirm (0.8 s, mouse or Space/Enter, No is the default button) on: delete a library file to the Recycle Bin,
  Wipe everything, Reset preferences, orphan sweep, delete a sidebar folder. One flag on `ConfirmDialog`, so more
  call sites are one word each. A plain click on Yes does nothing (verified); the real 0.8 s hold has to be tried by hand.
- README rewritten: logo on top, short pitch, grouped features, details folded; screenshots are a commented block
  until they are taken.

- Fonts: Inter first in the UI stack (`FontFamilyUi`) and one mono token (`FontFamilyMono`) replace the per-OS stack and seven hard-coded Consolas strings. No separate title face: titles are Inter at heavier weights.

- Weights: Black and ExtraBold became Bold, so four weights remain (Normal, Medium, SemiBold, Bold). Library empty state added.

- Empty states: Radio and Audiobooks reuse the library list, so they get the same one; Files already had its own. Skeleton rows dropped: the library loads before the window opens, so they would flash for milliseconds.
- Keyboard focus ring: root cause found and fixed. The shared ring template used a negative margin, which made it draw shifted up-left so only the top-left corner showed on every control. It is now one bordered element on the control's own edge (round for player buttons, a dark ring on the filled play button). Checked: Add Track flyout, player bar, sidebar profile button, Settings sidebar, in Light, Dark and True Black. Not yet checked by keyboard: track rows, chips and cards on Settings pages, context menus.

- Reduced motion: "Follow system" added to Animation speed (default for new installs; Windows only, other systems count as on).
- Keyboard pass: Settings chips and cards show the ring (checked on Appearance); context menus use the standard menu highlight.
- Motion: `RollingText` (the sidebar track count slides in when it changes) and `PopupMotion` (menus, flyouts and dropdowns grow from their top-left corner with a short fade). Both read `DurationFast`, so they follow the Animation speed setting and do nothing when animations are off. Origin is always top-left, which is right for the usual placement but not for popups that open upward or to the left.
- Left out on purpose: the shared cover transition. There is no full Now Playing page to travel to (only the details side panel), so the animation would have nothing to land on; revisit if a Now Playing page is built.

**Still to do, in this order**
1. Title face: decide later (the app is Inter plus one mono now). The only literal font size left is the share-card badge in ProfileWindow, which is artwork and must not scale.
2. Screenshots for the README (script through the dev MCP, Dark and Light, one wallpaper scene).
3. Security: gitleaks job added to CI on 15-Dec (check its first run). Image size caps (10 MB) and per-IP pairing throttling already existed. The key-in-exported-log test exists (`SecretLeakTests`). Left open on purpose: a connect-time check in `UrlGuard` for names that resolve to private addresses. A `ConnectCallback` also sees the proxy address, so it would break users behind a corporate proxy, for a low-risk 8-second image fetch; revisit if the app ever serves others.

## 7. Website review and second set of screenshots, 23-Dec-2026 (7d built the same day, see DESIGN-SYSTEM.md; 7e waits for 0.7.1)

Source: nine saved screenshots from the maintainer, and the built site measured in Firefox at 14 screen sizes.
Sections 2 to 4 above already sorted most of these lists for the app; this section adds the website and what is new.

### 7a. What the screenshots say, and the verdict

| Screenshot | Website | App |
|---|---|---|
| **Five toast rules**: hover pauses; longer text, longer time; stack, then fan; repeats get a count; errors stay | not needed, the site has no messages | see 7e: one of five is there |
| **10 design tips**: pulse to confirm, expand the same element, crossfade icons with blur, rubber band past the edge, reveal with masks, stage the focus, Fitts's law, Hick's law, Doherty threshold (the tenth is not shown) | yes: reveal with masks (waveform), Fitts (bigger links), Hick (one main button per system), stage the focus (one moving thing at a time). No: the rest | Doherty and stage the focus are in `Motion.axaml`; icon crossfade is a possible later item |
| **13 animations, part 1**: button press, tab indicator, number counter, expanding cards, magnetic buttons, mouse spotlight, icon morphing, expanding buttons, slide direction, animated sorting, drag and drop, interruptible animations, animated undo | yes: button press, menu indicator that slides between pages. No: magnetic buttons, mouse spotlight | sorted in section 2 |
| **11 animations, part 2**: theme switching, progress indicators, skeleton transition, input feedback, elastic overscroll, swipe actions, hold to confirm, floating toolbar, particle feedback, multi-selection stacking, empty-state transition | yes: progress (the waveform fills with the page). No: the rest, there is nothing to load, type or delete | theme fade, hold to confirm and floating bar exist; the rest is in section 2 |
| **Mobbin and a UX audit by roles** (first-time user, design pro, copy editor) | use the method: read each page once in each role before publishing | same for new pages |
| **20 "vibecoded" signs** | none of the 20 on the front page; the Guide text has em dashes | section 3 |
| **20 legal items** | open: the privacy page does not mention the website itself, the disclaimer is not linked, and screenshots show real album covers (item 19, licensed images). No cookies, forms, payments or mails, so no banner, consent, refund or unsubscribe is needed | section 4 |
| **Security checks 19 to 36, and 20 things before launch** | almost all need a server or login, which the site does not have. Useful: a content security policy in the page. HTTPS comes from GitHub; GitHub Pages does not let a site set its own headers | section 4 |

The lists contradict each other: "mouse spotlight" and "magnetic buttons" are praised in one, "cursor-following beam" and "fade-in on scroll" are
signs of a cheap site in another. Rule for NullWave: motion must answer an action or show progress; otherwise leave it out.

### 7b. Measured at each size (front page)

Sizes are in browser units (CSS pixels). S25 is documented as 360 x 780; the S22 has the same panel resolution. The Pixel 7 and tablet sizes are
estimates from resolution and density: check on the real devices.

| Screen | Size | Result |
|---|---|---|
| Small phone | 320 x 568 | fits; download buttons below the first screen |
| Galaxy S25, S22 | 360 x 780 | fits; headline breaks badly ("from" alone on a line); no app picture on the first screen |
| Pixel 7 | 412 x 915 | good |
| Phone sideways | 780 x 360 | **weak:** the headline fills the screen, buttons and text are below it |
| Xiaomi Pad 5 | 800 x 1280, 1280 x 800 | upright good; sideways the app picture starts below the first screen |
| Galaxy Tab S11 Ultra | 924 x 1480, 1480 x 924 | upright good; sideways the app picture is only just visible |
| 16:10 and Full HD | 1440 x 900, 1920 x 1200, 1920 x 1080 | good; the right half beside the headline is empty |
| QHD | 2560 x 1440 | content uses 44% of the width |
| Ultrawide | 3440 x 1440, 5120 x 1440 | **weak:** content uses 33% and 22%; waveform bars become wide blocks |

- No sideways scrolling and nothing cut off at any size.
- **Every link is about 20 px high** (menu, page list, footer). The usual minimum for fingers is 44 px.
- Lines in the text pages are about 87 characters long on tablets and PCs; 65 to 75 reads better.
- On phones the app picture is a shrunken desktop window: its text cannot be read.

### 7c. The 60-30-10 rule

Measured on the first screen, dark: background 78 to 82%, second colour 11 to 20%, rose 2 to 8%. The accent is right; **the second colour is too small**, so
the page looks like one flat surface. The Download page is 92% background.
- 60%: page (`#0F1A1C` dark, `#FCF9F9` light). 30%: surface and spruce (`#16252A`, `#1D3036`; light `#F4F6F7`, `#ECF1F3`). 10%: rose `#D4819A`, only for buttons, links and
  the played part of the waveform.
- Get there with full-width bands in the second colour for every other section, the footer and the download tables. No new colours.
- It is a guide, not a measurement to hit. Contrast (4.5:1) wins when they conflict.

### 7d. Proposed changes to the website

1. **Links 44 px high** everywhere, with the look unchanged.
2. **Phone:** smaller headline step so it breaks in three even lines; both buttons full width; a cropped, readable part of the app instead of the whole window.
3. **Low screens** (phone sideways, small laptops): size the headline by height too, so text and buttons fit on the first screen.
4. **Wide layout** from about 1100 px: headline on the left, app picture on the right, both on the first screen.
5. **Ultrawide:** content grows to about 1600 px and text a little with it, then stops; the bands and the waveform fill the rest. More bars instead of wider bars.
6. **Second colour bands** (7c), text lines of at most 75 characters.
7. **Motion**, CSS only, all off with "reduce motion":
   - on load the waveform opens from the middle once (about 0.8 s); this is the one big moment;
   - it fills while you scroll (exists);
   - buttons press in slightly (0.97, like in the app);
   - the track editor picture shows its selection growing as it comes into view;
   - changing pages crossfades and the menu marker slides (Chrome and Safari; Firefox changes pages normally).
8. **Legal and safety:** a short "This website" part in the privacy text (GitHub hosts it and sees IP addresses), a link to the disclaimer, a content security policy.
9. **Screenshots with demo music** whose covers may be shown (already planned in ROADMAP for the README).

Not proposed: fade-in for each section, cursor effects, parallax, glass cards, number counters, particles, an animation library.

### 7e. New for the app: toasts (after 0.7.0, the feature freeze is on)

| Rule | Today (`ToastService`) |
|---|---|
| Hover pauses | yes |
| Longer text, longer time | no: 4 s unless the caller sets a time, and always 4 s after hovering |
| Stack, then fan | no: up to 4 in a list, 8 more wait. Fine for a desktop app; leave it |
| Repeats get a count | no: a repeated message appears again, unless the caller gave it a scope |
| Errors stay | no: errors close by themselves too, some after 5 or 10 s |

Proposal for 0.7.1: reading time from the text length, "x3" on repeats, and errors stay until closed.
