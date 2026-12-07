# NullWave licence review (2026-12-07)

Question from the maintainer (OPEN-QUESTIONS 4): NullWave started as MIT; make sure it really is MIT, list the problems, suggest fixes.
Not legal advice. Facts below are from the repo (`LICENSE`, `README.md`, `THIRD-PARTY-NOTICES.md`, `Directory.Packages.props`, `git shortlog`).

## Bottom line

**NullWave is not MIT today.** `LICENSE` is titled "MIT License with Attribution", but it is a custom licence: it drops
some MIT permissions and adds conditions MIT does not have. The dependencies are fine with plain MIT. Since the
maintainer is the only contributor (308 commits, one author), switching to plain MIT needs nobody else's consent.

## Problems in `LICENSE`

| # | Problem | Why it matters |
|---|---------|----------------|
| L1 | Clause 2 "No malicious use" (no scamming, scraping, illegal activity, circumventing copyright protection) restricts *how* the software may be used. | Open-source definitions forbid field-of-use restrictions (OSI Open Source Definition #6, FSF freedom 0). With it NullWave is "source-available", not open source and not MIT. GitHub shows it as "Other". Package indexes, distro repos (Fedora, Flathub), and free translation/hosting programs for open-source projects usually check for an OSI licence. |
| L2 | Clause 2 forbids "circumventing copyright protection systems", while NullWave's core feature runs yt-dlp against YouTube. | The licence can be read as forbidding the app's own main use case, which confuses users and weakens the licence. Legality of downloading belongs in `DISCLAIMER.md` and the Downloader Terms, which already cover it. |
| L3 | Vague terms: "scraping or harvesting data without consent", "any illegal activity" (illegal where?). | Unclear conditions are hard to enforce and scare away careful users and contributors. |
| L4 | The grant omits MIT's "merge, publish, sublicense, and/or sell". | Unclear whether commercial use or redistribution in bundles is allowed. |
| L5 | Clause 1 requires modified versions to *visibly* credit "Based on NullWave by ZenQuant". | MIT only requires keeping the copyright and permission notice in copies. A visible-credit rule is an extra condition (badgeware). |
| L6 | `README.md` badge and License section say "MIT with attribution"; `CONTRIBUTING.md` points to the "No malicious features" clause. | Calling a custom licence MIT is misleading; whichever option is chosen, wording must match. |
| L7 | Copyright holder "ZenQuant" is a pseudonym. | Allowed, but if the licence ever has to be enforced, a pseudonym can be harder to tie to a person. Optional: "Copyright (c) 2026 ZenQuant (<legal name>)". Maintainer's choice. |

## Dependencies (checked against plain MIT)

- **OK with MIT:** Avalonia, CommunityToolkit.Mvvm, Material.Icons (MIT; icon data Apache-2.0), QRCoder, Serilog (Apache-2.0), sqlite-net / SQLitePCLRaw, SkiaSharp, HarfBuzzSharp, Velopack, BouncyCastle.Cryptography (MIT), ppy.SDL3-CS (MIT), SDL3 (zlib), Inter font (OFL-1.1). All permissive: keep their notices (already done in `THIRD-PARTY-NOTICES.md` and `LICENSES/`).
- **LGPL-2.1 (libvlc, LibVLCSharp, TagLibSharp):** fine with an MIT app because they are dynamically linked and replaceable; the notices already explain this and link exact source. Keep it that way: never merge their code into NullWave's own source or statically link them.
- **User-installed tools:** yt-dlp (Unlicense), FFmpeg (LGPL or GPL depending on build), aria2c (GPL-2.0). Not bundled, run as separate programs: no effect on NullWave's licence. If any is ever bundled, add its licence text and, for GPL builds, a source offer.
- **Paintings:** public domain (van Gogh, Hokusai, Monet, Turner); Earthrise is a NASA photo (public domain in the US). Recorded in the notices.
- **Store and community plugins:** carry their own licences; `DISCLAIMER.md` already says so.
- **Reuse from Nuclear (AGPL-3.0):** not allowed under MIT. Copying its code would force NullWave to become AGPL. Ideas and behaviour may be reimplemented; code may not be copied.

## Open items found while checking

1. `LICENSES/components/SDL-3.5.0.txt` and `ppy.SDL3-CS-2026.1002.1.txt` were written by hand (the package ships no licence file). Replace with the upstream texts before release.
2. The Inter font revision and the package-level MIT vs embedded OFL relationship are still marked "unverified" in the notices.

## Options

**A. Plain MIT (recommended).** Standard MIT text, unchanged. Then:
- Move the "no malicious use" wishes to `DISCLAIMER.md` / `CONTRIBUTING.md` as a non-binding *acceptable-use statement* (a request, not a licence condition).
- Protect the *name and logo* instead of restricting use: add a short trademark note ("NullWave" name and logo may not be used for modified versions without permission; forks must rename). This is how Firefox and others keep forks from passing as the original, and it gives the attribution effect clause 1 was aiming for, without breaking MIT.
- Fix README badge/text and `CONTRIBUTING.md` wording.
- Past releases stay under the old terms; new commits are MIT.

**B. Keep the restrictions.** Then stop calling it MIT: name it plainly as a source-available licence ("NullWave License"), fix the README badge, accept that it is not open source (no OSI-only programs, harder for distros). Not recommended: the restrictions bind honest users, not bad actors.

**C. Copyleft (GPL-3.0 or AGPL-3.0).** Forks must stay open; could reuse Nuclear (AGPL) code under AGPL. A bigger change in direction; only if keeping forks open matters more than permissive reuse.

## Decision needed from the maintainer

A, B or C. If A: legal name in the copyright line or not, and whether to add the trademark note.

## Decision (2026-12-07)

Option A: plain MIT, copyright "ZenQuant" (a pseudonym is fine; no registration is needed, copyright exists automatically). The acceptable-use request and the name/logo note moved to `DISCLAIMER.md`; README, CONTRIBUTING and the About link updated.
