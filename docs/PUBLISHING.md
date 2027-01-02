# Where NullWave can be published

What each store asks for, what is ready, and what to do. Read from the stores' own pages on **23-Dec-2026**; rules change, so open the
source link again before you start. Technical designs are in [FUTURE-DESIGN.md](FUTURE-DESIGN.md) section 12.

## Overview

| Store | For | State | What stops it | When |
|---|---|---|---|---|
| GitHub Releases | everyone | in use | nothing | every release |
| WinGet | Windows | 0.6.6 sent, [PR 513610](https://github.com/microsoft/winget-pkgs/pull/513610) in review | a moderator | now |
| Microsoft Store | Windows | nothing yet (read 02-Jan-2027) | the owner's account; a version without downloads; a package of the kind MSIX | try with 0.7.3, publish later |
| AUR | Arch, Manjaro | draft in `packaging/aur/` | an AUR account, a test on Arch | after 0.7.0 |
| Scoop, own bucket | Windows | nothing yet | nothing | after 0.7.0 |
| Copr | Fedora | nothing yet | a Fedora account, a spec file, open questions below | after AUR and Scoop |
| Chocolatey | Windows | nothing yet | an account, every version is checked by people | later |
| Scoop Extras | Windows | nothing yet | about 100 stars or 50 forks (NullWave: 3 and 0) | when it has them |
| Flathub | all Linux | design only | AI rules, build from source, LibVLC | 0.8.0 or later |
| Snap, Nix | Linux | nothing | rules not read yet | low priority |

## For every store

- Publish the stable release on GitHub first. Stores want a fixed version, a fixed address and a SHA-256 (`SHA256SUMS` is in each release). Never send nightly builds.
- The store updates the app, so NullWave must not update itself there. The package puts a file `install-source` next to the program (FUTURE-DESIGN 12a).
  Any name in that file switches self-update off and says "your package manager" (`InstallSource`). Flatpak is recognised without it.
- Have ready: one-line description, long description, MIT licence, icon (`packaging/linux/nullwave.svg`), screenshots, website, release notes.
- The first package needs the owner's account and the owner's click. After it is accepted, add the install line to `README.md`.
- Stores may ask how music downloads work. The answer is in `DISCLAIMER.md`.

## WinGet

- **Ready:** manifests, a Sandbox test, and `.github/workflows/winget.yml` for later versions. All steps: [packaging/winget/README.md](../packaging/winget/README.md).
- **Left:** wait for the merge, then the README line and the `WINGET_TOKEN` secret.
- **Not checked:** arm64, updating from an older version, the workflow itself.

## Microsoft Store

Read on 02-Jan-2027: [policies 7.20](https://learn.microsoft.com/en-us/windows/apps/publish/store-policies), [accounts](https://learn.microsoft.com/en-us/windows/apps/publish/whats-new-individual-developer), [questions and answers](https://learn.microsoft.com/en-us/windows/apps/publish/faq/get-started-with-the-microsoft-store), [ways to publish](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/choose-distribution-path). Only a summary of section 11 of the policies was read, and no rule about downloading music was found in it (11.8 is "Illegal Activity"). A search found no report of a music downloader that was refused or removed; that proves nothing either way.

- **Cost:** nothing for one person, when the account is made at <https://storedeveloper.microsoft.com>. It wants an official ID and a selfie. The country cannot be changed later. Not found: which countries are left out, a minimum age.
- **Signing:** an **MSIX** package is signed by Microsoft for free and updated by the Store, so Windows shows no warning. Our present installer (EXE) would need a bought certificate for every file in it, so it is not an option.
- **Review:** up to three business days for each version. The name can be reserved up to three months before.
- **Needs:** privacy policy (`PRIVACY.md` on the website), age questions, pictures, true description, a yes from the user before listening data goes to Last.fm and similar.

**What could get it refused**

| NullWave today | Rule | Way out |
|---|---|---|
| Downloads from YouTube | content must be allowed by its owner (11.2) | a Store version **without** downloads, and a link to the website's full version only if the rules allow it |
| Fetches `yt-dlp` | no programs of others unless they improve the product (10.2.3), and they must be named at the start of the description (10.2.4) | falls away without downloads |
| Plugins are code that comes later | allowed, if they add nothing that breaks the rules (10.2.2) | only our signed list, without download plugins |
| Updates itself | no rule found for apps; the Store does it | switch off with `install-source`, as for the other stores |

**To try first (not known yet):** whether an MSIX version finds the library of the normal version, and what happens to the library when it is removed; whether plugins may start their own process there; the taskbar player.

**Steps:** 1. owner: make the account, reserve "NullWave". 2. Claude: trial MSIX package, tested in Windows Sandbox. 3. Claude: Store version without downloads. 4. owner: pictures, questions, send. 5. Later: send new versions from GitHub.

## AUR (`nullwave-bin`)

- **Ready:** `PKGBUILD` for 0.6.6 and a menu file. Steps: [packaging/aur/README.md](../packaging/aur/README.md).
- **Steps:** make an AUR account and add an SSH key; set version and hashes for 0.7.0; test with `makepkg -si` on Arch or in a container; write `.SRCINFO`; push.
- **Each release:** new version, new hashes, new `.SRCINFO`, push.
- **Not checked:** the draft was never built. The AUR's own submission rules were not read again.

## Scoop

- **Own bucket (best start):** a GitHub repository with one JSON file per app. No star limit and no review. It can use `Portable.zip` from the release.
  Users first add the bucket, then install.
- **Extras bucket:** the package request form asks for about 100 stars and/or 50 forks, an English interface, the latest stable version, the full version (no trial) and a standard install.
- **Main bucket:** 500 stars and 150 forks, and only programs without a window. Not for NullWave.
- **Steps:** make the bucket repository, write the JSON file (address, SHA-256, program name, automatic version check), test install, update and removal.
- **Decide first:** where the data folder lives, so an update by Scoop keeps the library. The Windows Portable.zip can update itself, which must be off here (`install-source`, see above).
- **Source:** the `ScoopInstaller/Extras` and `ScoopInstaller/Main` repositories on GitHub.

## Copr (Fedora)

- **Rules:** the licence must be on Fedora's allowed list, you must have the right to distribute everything in the package, and Fedora's legal rules and code of conduct apply.
  Fedora's Packaging Guidelines do **not** have to be followed. Needs a Fedora account.
- **Steps:** Fedora account, a new Copr project, an RPM spec file, a test on the Fedora laptop.
- **Not found on the page:** anything about AI, or about packing a program that is already built (our `tar.gz`). Ask before relying on it.
- **To solve:** Fedora's own repositories may not have everything NullWave needs (VLC, full FFmpeg); check on the laptop.
- **Source:** <https://docs.copr.fedorainfracloud.org/user_documentation.html>

## Chocolatey

- **Rules:** people check every version (are the texts right, does it install, VirusTotal scan). Putting the installer inside the package needs the right to redistribute it;
  otherwise the package downloads it from the official address with a SHA-256. Points marked "Requirement" must be fixed before approval.
- **Steps:** account and API key, a package with an install script, a test on a clean Windows, `choco push`, then answer the moderators.
- **Good to know:** the installer is not signed, so a virus scan may flag it. SignPath (FUTURE-DESIGN 12b) would help.
- **Source:** <https://docs.chocolatey.org/en-us/community-repository/moderation/package-validator/rules>

## Flathub (Flatpak)

**AI rule, read this first.** The manifest must not contain content made by AI or with its help. AI must not open the pull request or write commit messages, its text or replies.
AI-made code, docs or other material in the app must be disclosed (which parts, roughly how much), and reviewers may still refuse.
So **the owner writes the manifest and everything in the pull request**. An AI session may only research and explain; this page has no draft on purpose.

Other rules:

- **App id:** `io.github.zenquantdev.NullWave`, the same in the metainfo file; the repository address behind it must open.
- **Build:** everything from source, no network during the build, no binaries in the pull request. `flatpak-dotnet-generator.py` lists the NuGet packages. LibVLC and FFmpeg are built too (12f).
- **Files in this repository:** metainfo that passes validation with the right licence, a desktop file, and an SVG or 256 px icon.
- **Language:** complete English, no machine-made translations. The Russian texts were written with AI help, so ask about them or have a person check them.
- **Releases:** stable and tagged. Very new projects are usually not accepted.
- **Computers:** x86_64 and aarch64 by default; `flathub.json` can limit it to one.
- **Permissions:** as few as possible, portals first, each one explained in the pull request.
- **YouTube and yt-dlp:** no written rule found. Parabolic, a window for yt-dlp, is on Flathub.
- **Not read yet:** metainfo guidelines, verification, linter and permissions pages.
- **Sources:** <https://docs.flathub.org/docs/for-app-authors/requirements>, <https://docs.flathub.org/docs/for-app-authors/submission>,
  <https://docs.flatpak.org/en/latest/dotnet.html>

A Flatpak file can also be offered on GitHub Releases without Flathub. Flathub's rules do not apply then, but users get no store page and no automatic updates.

## Order after 0.7.0

1. WinGet: finish it. 2. AUR. 3. Own Scoop bucket. 4. Copr. 5. Chocolatey. 6. Scoop Extras when the stars allow it. 7. Flathub, 0.8.0 or later.
