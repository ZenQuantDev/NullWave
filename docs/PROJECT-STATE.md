# NullWave Project State

- Updated: 05-Dec-2026
- Branch: main
- HEAD: a63331b
- Working tree: v0.6.5 close-out edits pending (drag-and-drop import, M3U export, Delete key, track-deletion and queue fixes; see CHANGELOG [0.6.5])
- Local build/test: 893/893 green

## Release position

The v0.6.5 tag is to be deleted and recreated after final verification. Current main contains
post-tag close-out work. Until it is recreated and verified, treat v0.6.5 as close-out pending,
not as final published stable.

## Verified / unverified

| State | Item |
| --- | --- |
| ✅ | Build/test local |
| ✅ | Motion tokens landed |
| ✅ | ControlStyles tokenization landed |
| ✅ | Sidebar easing unified |
| ✅ | Sidebar Filters+Sources promotion landed |
| ✅ | Smart-playlist correctness landed |
| ✅ | Ubuntu overlay CI fix landed |
| ✅ | OS-aware stable-id test landed |
| ✅ | README badges landed |
| ✅ | Phase 28 docs scaffold landed |
| ✅ | DiagnosticsRedactor text/path/prefs redaction implemented |
| ✅ | CI run #46 green on windows-latest and ubuntu-latest for pushed HEAD |
| ✅ | Linux symlink reparse-point regression validated on Ubuntu CI |
| ✅ | Localization coverage suite, missing-key tripwire, and Russian translation ratchet landed |
| ✅ | Remaining user-facing strings localized; Unix directory-symlink reparse guard landed |
| ✅ | GitHub issue templates and `.gitignore` TestResults/ entry landed |
| 🟡 | Local plural-count and path-identity edits need CI validation after push |
| 🟡 | Filter-switch dip feel needs runtime eyeball |
| 🟡 | Support-bundle log redaction should be verified in Settings → DevTools if not already inspected |
| 🟡 | release.yml needs workflow_dispatch smoke |
| 📋 | Clean-machine install verification pending |
| 🟡 | v0.6.5 close-out edits (drag-and-drop import, M3U export, Delete key, Storm Detector, Refresh weather) need a runtime check |
| 📋 | Feature freeze pending |

## Immediate next actions

1. P0 validate local plural-count and path-identity edits in CI after push.
2. P0 inspect the exported support bundle for redaction.
3. P0 run `dotnet run --dev` and verify dip feel, drag-and-drop import, M3U export, the Delete key, the
   Storm Detector toggle and Refresh weather.
4. P0 smoke `release.yml` from GitHub UI.
5. P1 repo hygiene: THIRD-PARTY-NOTICES and remaining audit.
6. P2 clean-machine verification and feature freeze.
7. P3 delete/recreate v0.6.5 tag only after all gates pass.

## Known deferred items

- Sidebar section customization
- True two-layer filter crossfade
- MotionScale preference
- Stagger/follow-through/peak-end delight layer
- Ctrl+K command palette
- Notifications phase
- Factory reset
