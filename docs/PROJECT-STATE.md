# NullWave Project State

- Updated: 05-Dec-2026
- Branch: main
- HEAD: 29a57a3
- Working tree: clean
- Local build/test: 793/793 green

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
| 🟡 | GitHub CI on current main must be confirmed green on windows-latest and ubuntu-latest |
| 🟡 | Filter-switch dip feel needs runtime eyeball |
| 🟡 | Support-bundle log redaction should be verified in Settings → DevTools if not already inspected |
| 🟡 | release.yml needs workflow_dispatch smoke |
| 📋 | docs/MOOD-MIX.md missing before this task |
| 📋 | Clean-machine install verification pending |
| 📋 | Feature freeze pending |

## Immediate next actions

1. P0 confirm CI green.
2. P0 run `dotnet run --dev` and verify dip feel.
3. P0 smoke `release.yml` from GitHub UI.
4. P1 finish docs index and MOOD-MIX.
5. P2 repo hygiene: THIRD-PARTY-NOTICES, issue templates, .gitignore audit.
6. P3 clean-machine verification.
7. P4 delete/recreate v0.6.5 tag only after all gates pass.

## Known deferred items

- Linux path identity hardening
- Unix symlink-loop guard
- Sidebar section customization
- True two-layer filter crossfade
- MotionScale preference
- Stagger/follow-through/peak-end delight layer
- Ctrl+K command palette
- Notifications phase
- Factory reset
