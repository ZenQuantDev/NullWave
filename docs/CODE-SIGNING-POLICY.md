# Code signing policy (draft, 20-Dec-2026)

**Status: draft. NullWave is not signed yet and has not applied to the SignPath Foundation.** This page is prepared because the
program asks every project to publish a policy before it signs. Do not link it from the README until the application is accepted.

## What would be signed

The Windows files of a release: `NullWave-<version>-Setup.exe`, `-Framework-Setup.exe` and the `.exe` and `.dll` files inside the
portable zip, for x64 and ARM64. Linux files are not signed this way (they are checked with `SHA256SUMS`).

## Where the files come from

Only builds made by the `Release` workflow (`.github/workflows/release.yml`) on GitHub Actions, from a commit tagged `v*` on
`main` in this repository (`ZenQuantDev/NullWave`). Nothing built on a personal computer is signed.

## Who may do what

| Role | Person |
| ---- | ------ |
| Author, committer, reviewer | ZenQuantDev (maintainer) |
| Approver of every signing request | ZenQuantDev |

Every signing request is approved by hand. The two-person rule cannot be met today because there is one maintainer; a second
approver will be added if the project gets one. Everyone with access to GitHub or SignPath uses multi-factor authentication.

## What is never signed

Anything with a closed-source part, a build from a branch or a pull request, a build whose tag does not match the version in
`NullWave.csproj`, or software meant to harm a computer or a person.

## Privacy

What the app stores and every address it can contact are described in [PRIVACY.md](../PRIVACY.md).

## Attribution (to add to the README once accepted)

Free code signing provided by [SignPath.io](https://signpath.io), certificate by [SignPath Foundation](https://signpath.org).

> Open point (21-Dec-2026): how SignPath fits Velopack packing is untested, see docs/FUTURE-DESIGN.md sections 4b and 12b (planned pipeline).
