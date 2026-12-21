# Handoff (21-Dec-2026)

Read this, then `docs/PROJECT.md` top block, then `ROADMAP.md`. Branch `dev/v0.7.0` (target 2-3 Jan 2027).

## Pushed on `dev/v0.7.0`
- `7c55733` dependency bump (Avalonia 12.2.2 and others), v0.7.0 plan, `CLAUDE.md`.
- `b7ba45c` pull request template and contribution guide.
- `7927d17` `verify-index` command in `tools/NullWave.StoreSign` (checks a plugin list and its signatures without the private key) and `StoreVerifyTests`.

CI was green after these pushes.

## Committed 21-Dec-2026, not pushed yet (1fa275d, 8dc091f, 236fa96 and the handoff commit)
- `plugins/store/NullWave.Store.SomaFm/`: first store plugin (SomaFM channels, keyless, `allowedDomains` somafm.com).
- `plugins/store/NullWave.Store.LautFm/`: second store plugin (laut.fm search and top stations, keyless, api.laut.fm).
- `plugins/store/Pack-StorePlugin.ps1`: builds a store plugin and writes `<id>-<version>.zip` plus its SHA-256 (needs `pwsh`).
- `plugins/store/README.md`: the plugins, the owner's release steps, the tests.
- Tests: `tests/NullWave.Tests/SomaFmStorePluginTests.cs`, `LautFmStorePluginTests.cs`, `StoreChainTests.cs` (pack, sign with a throwaway key, verify, install, update, downgrade and tamper refused).
- `tests/NullWave.Tests/NullWave.Tests.csproj`, `NullWave.slnx`: the two plugin projects.
- `docs/PROJECT.md`: "First store plugin" note.
- `docs/FUTURE-DESIGN.md`: section 9 moved into order and extended; sections 10-11 (Sonara, Sonora analysis); sections 12-16 (designs: install source, SignPath pipeline, WinGet, AUR, nightly, Flatpak, icon packs, settings file, Sonara ideas developed, other recommendations).
- `ROADMAP.md`: new "Never started" rows for those designs. `docs/PROJECT.md`: notes and Flatpak line. `docs/CODE-SIGNING-POLICY.md`: points to 12b.
- This file, and the "Start here" line in `CLAUDE.md`.

Push when the owner asks; CI has not run on these commits.

## Designs waiting for the owner (FUTURE-DESIGN 9 and 12-16)
- Build first, small: install source detection (12a). Everything about updates and packages depends on it.
- SignPath (12b): prototype with the test policy on `dev/*`; real application only after the owner says yes.
- WinGet (12c) and AUR (12d) in 0.7.1; nightly channel (12e); Flatpak (12f) later, libvlc and ffmpeg must be built inside it.
- Icon packs (13) need semantic icon names first; after density modes and looks.
- Settings file (14): backups already carry the settings; only "Export / Import settings" is proposed.
- Sonara ideas (15): embedded lyrics and save queue as playlist are small; keep-awake, import tally, silence trimming next; Listen Together and shared playlists need pairing first.

Last checks: full tests 2137/2137, Release build 0 warnings.

## Plugin index repo `ZenQuantDev/NullWave-plugins`
- Public, SHA-256 object format (`actions/checkout` does not work; the workflows fetch by hand).
- `main` is protected (ruleset "Main Branch Protection": PR required, required check `validate`, linear history, owner bypass).
- CI: `validate` (node script) and `verify` (runs `verify-index` from `ZenQuantDev/NullWave` at `dev/v0.7.0`; switch to `main` after the 0.7.0 release, then make it required).
- `plugins.json` is still empty and unsigned.
- To publish SomaFM (owner only, the key stays on the owner's PC): `pwsh plugins/store/Pack-StorePlugin.ps1 ...`, `sign-package` the zip, upload it as release `somafm-1.0.0`, PR the entry into `plugins.json`, then `sign-index`. Steps in `plugins/store/README.md`.

## Open questions for the owner
- Add embedded lyrics and "Save queue as playlist" to 0.7.0?
- Commit the store plugin work now?
- SignPath: apply or not (Sonora shows it working for a similar app; pipeline in FUTURE-DESIGN 12b).
- Which of the 12-16 designs go into which release (proposal in FUTURE-DESIGN section 9)? AUR needs an AUR account; WinGet automation needs a token secret.
- Banner credit line.
- VS Code default terminal: PowerShell (set now) or Git Bash.
- Draft a pinned Discussions post?
- ZenQuantCode must accept the write invitations on both repos.

## Next 0.7.0 work
Density modes, "Christmas Rose" theme, sidebar sections (6 pins), Easter eggs and hidden badges, metadata work, github.io website, fingerprint schema, and unhiding lyrics, palette, audio and plugins from `DevMode.ShowV07Features` once tested. Details in `ROADMAP.md` and `docs/FUTURE-DESIGN.md`.

## Not tested
- `verify-index --download` against a real signed zip.
- Playback of SomaFM `.pls` and laut.fm streams in the app; a live out-of-process laut.fm run.
- A store UI (none yet), Velopack + SignPath together.
- The new Windows Terminal default profile.
- Every design in FUTURE-DESIGN 12-16 is on paper only. Unchecked facts there: Velopack updating the Windows "Apps" version after a self-update (WinGet), signing Setup.exe after `vpk pack`, the Flathub .NET 10 generator flags.
