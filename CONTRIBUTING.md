# Contributing to NullWave

Thanks for your interest! Here's how to contribute:

## Rules
- Credit the original author: ZenQuant 
- No malicious features (see the acceptable-use request in DISCLAIMER.md)
- Follow existing code style (.editorconfig)
- Write clean, readable C#

## How to contribute
1. Fork the repo
2. Create a branch: `git checkout -b feat/your-feature`
3. Commit clearly: `git commit -m "feat: add your feature"`
4. Push and open a Pull Request

## Commit style
- `feat:` new feature
- `fix:` bug fix
- `chore:` maintenance
- `docs:` documentation
- `refactor:` code cleanup

## Issues, discussions and pull requests
- **Issues** are for bugs and accepted tasks. Use the forms; one problem per issue. Add your NullWave version and system.
- **Discussions** are for questions, ideas and show-and-tell. A good idea can become an issue once it is clear what to build.
- **Pull requests**: one topic each, branch from `dev/v<next version>` (see `docs/PROJECT.md`), keep the change small, and fill in the checklist. `main` only takes pull requests with green CI.
- Before you open a pull request run `dotnet build NullWave.csproj`, `dotnet build NullWave.csproj -c Release` and `dotnet test tests/NullWave.Tests`. Update the docs and `THIRD-PARTY-NOTICES.md` if you change a dependency or a network address (`PRIVACY.md`).
- Use `DateTime.UtcNow` (the analyzer bans `DateTime.Now`) and write docs dates as `DD-Mon-YYYY`.
- Commits should be signed off as yourself; no AI attribution lines are needed.
- Plugins for the store are listed in the separate [NullWave-plugins](https://github.com/ZenQuantDev/NullWave-plugins) repository (see `docs/PLUGINS.md`).
- Security problems: use the private report on the Security tab (see `SECURITY.md`), not a public issue.

## Labels
`bug`, `enhancement`, `question`, `documentation` for the type; `ui`, `plugins`, `audio`, `metadata`, `linux`, `windows`, `website`, `i18n`, `security` for the area; `needs-info` and `blocked` for status; `release: 0.7.0` and so on for the planned version.
