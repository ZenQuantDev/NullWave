# NullWave: notes for Claude sessions

NullWave is a music player and organizer (Avalonia 12, .NET 10, SQLite, LibVLC) for Windows and Linux, MIT, one maintainer (ZenQuantDev). No macOS, no paid signing.

## Start here
0. `docs/HANDOFF.md`: read its "Start here" block first (state, next steps, what waits for the owner).
1. `docs/PROJECT.md`: the maintainer's rules and decisions that still apply.
2. `ROADMAP.md` ("How to use this roadmap"): release order and every open item.
3. `docs/PLAN-0.7.2.md`: state of 0.7.2 (built), open review findings and what is left. `docs/guides/`: what each feature does and where its code is; `docs/NEXT-FEATURES.md`: the designs.
4. `docs/FUTURE-DESIGN.md`: written designs (fingerprinting, Subsonic, portable mode, website and plugin hosting, sidebar, badges, Easter eggs, banners).
Branches: work on `dev/v0.7.3` (fixes and improvements, made from `dev/v0.7.2`); leave `dev/v0.7.1` and `dev/v0.7.2` alone unless the owner says otherwise. 0.7.0 is released (01-Jan-2027, `main`); `dev/v0.7.0` is **closed** and kept for its history: no commits there. `dev/v0.7.2` is `dev/v0.7.1` plus 18 commits: a fix for 0.7.1 is copied line for line from 0.7.2 and checked against it (`docs/PLAN-0.7.1-FIXES.md` on `dev/v0.7.1`). Neither branch is on top of `main` yet; that happens with the release of 0.7.1. `main` is protected: changes reach it by pull request only.

## Rules (the maintainer's, always apply)
- Do not commit, push, rewrite history, merge or open PRs unless asked. When asked: keep commits compact, at most 10-12 a day (urgent, important ones are not counted), so put related topics together; no Co-Authored-By or other AI trailer; no model names in commit text.
- Research first, reuse existing helpers, change only what the task needs. Ask 2-3 short questions if something is ambiguous.
- Never open `.env`, API keys, the plugin-store private key (`nullwave-store.key`), or the real user data folders. Never kill a running `NullWave.exe`.
- Only the maintainer is a commit author. Do not merge Dependabot PRs; apply the bump yourself in `Directory.Packages.props` and update `THIRD-PARTY-NOTICES.md` and `LICENSES/`.
- Not-ready features stay behind `DevMode.ShowFutureFeatures` (`ShowV07Features` now covers only access levels and links of paired devices). Prefer free keyless providers. Every network address must be listed in `PRIVACY.md`.
- The maintainer ticks `docs/TESTING.md` and `docs/HOME-TESTS.md`; do not tick boxes.
- Release naming: tag `v0.7.0`; release title `NullWave v0.7.0 - "Name"`; major = flower, minor = painting (see `docs/PROJECT.md`).
- Keep answers short and plain; say what was not checked.

## After each task
`dotnet build NullWave.csproj`, `dotnet build NullWave.csproj -c Release` (analyzer RS0030 bans `DateTime.Now`, use UTC), `dotnet test tests/NullWave.Tests`. Docs dates are DD-Mon-YYYY. `.gitattributes` stores text as LF; `.ps1` files are CRLF.

## Working on the Fedora laptop
- Needs .NET SDK 10 (`global.json` pins 10.0.100 with roll-forward rules; check `dotnet --version`), system VLC (libvlc) and `ffmpeg`. Known Fedora findings are in `docs/FEDORA-BUGS.md`.
- Release packaging uses `build-release.ps1` (needs PowerShell 7, `pwsh`); everyday work needs only `dotnet`.
- Log in to GitHub with `gh auth login` and push with the gh credential helper (the credential manager can hang): `GIT_TERMINAL_PROMPT=0 git -c credential.helper= -c 'credential.helper=!gh auth git-credential' push origin <branch>`.
- Windows-only code (DPAPI, taskbar buttons, registry) is skipped on Linux; keys use the Secret Service, so the keyring must be unlocked.
- Use a scratch data folder for experiments: `NULLWAVE_HOME=/tmp/nw-test dotnet run`.
- Pull the branch you work on before starting and push before leaving; unpushed work is lost if the PC is off.
