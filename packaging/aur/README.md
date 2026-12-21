# AUR package `nullwave-bin` (draft)

Not published. Design: docs/FUTURE-DESIGN.md section 12d.

- Installs the Linux portable tar.gz from the GitHub release into `/opt/nullwave`, links `/usr/bin/nullwave`, and writes `install-source` = `aur` so the app does not update itself.
- The menu file is named `nullwave-url.desktop`, the same name the app writes to `~/.local/share/applications` for `nullwave:` links, so the user's copy replaces it and the menu shows one entry.
- Before the first push (needs an Arch machine or container): set the Maintainer line, run `updpkgsums` (checks every hash again), `makepkg -si` to test, then `makepkg --printsrcinfo > .SRCINFO`, and push both files to `ssh://aur@aur.archlinux.org/nullwave-bin.git`.
- Each release: change `pkgver`, reset `pkgrel=1`, `updpkgsums`, regenerate `.SRCINFO`, push.
