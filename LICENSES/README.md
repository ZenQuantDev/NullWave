# Bundled third-party license texts

- `LGPL-2.1.txt` is the canonical LGPL-2.1 text from
  https://www.gnu.org/licenses/old-licenses/lgpl-2.1.txt. It accompanies the bundled
  libvlc, LibVLCSharp, and TagLibSharp components, whose exact license terms are listed
  in `THIRD-PARTY-NOTICES.md`.
- `BSD-3-Clause.txt` is copied verbatim from the `LICENSE` entry in the
  `Avalonia.Angle.Windows.Natives` 2.1.27548.20260419 package. It is also preserved as a
  generic reference; the package-specific copy is in `components/`.
- `Apache-2.0.txt` is the canonical Apache License 2.0 text from
  https://www.apache.org/licenses/LICENSE-2.0.txt. It accompanies the Apache-2.0
  components listed in `THIRD-PARTY-NOTICES.md`.
- `MIT.txt` is the plain-text MIT license from the SPDX license-list repository at
  https://raw.githubusercontent.com/spdx/license-list-data/main/text/MIT.txt. It is a generic
  reference and does not provide a component-specific copyright holder; use a package-specific
  file from `components/` where one is available. NullWave's own license is separately stated
  in the repository-root `LICENSE`.
- `OFL-1.1.txt` applies to the Inter font software. Its copyright notice identifies
  The Inter Project Authors. The text was retrieved verbatim from the upstream Inter
  font license at https://raw.githubusercontent.com/google/fonts/main/ofl/inter/OFL.txt.
  The `Avalonia.Fonts.Inter` 12.2.2 nuspec declares MIT for the package, and the package
  contains no OFL file; verify that this upstream font license applies to the embedded
  font assets in the distributed package.

- `components/ppy.SDL3-CS-2026.1217.0.txt` (MIT, copyright line from the nuspec) and
  `components/SDL-3.5.0.txt` (the SDL zlib notice): the `ppy.SDL3-CS` package contains no
  license file. Both match upstream (checked 17-Dec-2026): `LICENCE` of ppy/SDL3-CS at `442a5a2` and
  `LICENSE.txt` of libsdl-org/SDL at `ea7a2da`, the commit that SDL3-CS pins.

Other files in `components/` are verbatim byte copies of matching license, copying, or notice
entries from the corresponding NuGet package archives. The notices table maps each bundled
component to its package-specific file when present, or to the generic reference otherwise.

The canonical texts were fetched from the cited sources and verified against the saved files
after normalizing line endings. See `THIRD-PARTY-NOTICES.md` for package metadata and remaining
verification items.
