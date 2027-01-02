# One-click release: design and plan

> **For agentic workers:** REQUIRED SUB-SKILL: use superpowers:subagent-driven-development or superpowers:executing-plans to carry out the tasks. Steps use checkboxes.

**Goal:** on release day the owner presses **Approve**, and the release goes public with everything that belongs to it. Ready before 0.7.1 (18-Jan-2027), and the same for 0.7.2 (31-Jan) and 0.7.3 (12-Feb).

**State (01-Jan-2027): approved by the owner and on `main`** (pull request 36). 0.7.1 waits in pull request 37, 0.7.2 is prepared on `release/v0.7.2`. The approval itself runs for the first time on 18-Jan-2027.

## How it will feel

1. **Some days before:** Claude prepares a pull request "NullWave 0.7.1" from the finished branch. GitHub tests it.
2. **When the hand tests are fine:** the owner presses **Rebase and merge**. GitHub then builds all packages, starts them, and puts everything into a hidden draft. This takes about 10 minutes. Nothing is public yet.
3. **On release day:** the owner opens the waiting run (GitHub sends an e-mail), presses **Review deployments**, ticks `release` and presses **Approve and deploy**. The release, the tag, the update for installed apps and the website go public.

Step 2 can be up to 30 days before step 3; GitHub gives up waiting after that ([limits](https://docs.github.com/en/actions/reference/limits)). If `main` changes in between, the draft is built again by itself, so the approved one is always the newest.

If something is missing (no name, no exact date, wrong version), step 2 stops at once and says what.

## Approaches

| | How | For | Against |
|---|---|---|---|
| **A. Merge, then approve (recommended)** | The merge starts the build; the approval publishes | No new password or key. Most of it exists and ran for 0.7.0. Release day is one decision | The pull request is prepared by Claude, not by the button |
| B. One button that also moves the branch onto `main` | The workflow gets its own key that may write to `main` | One button for all | A stored key that can change `main` is the most dangerous thing in the repository. Conflicts between branches cannot be solved by a button |
| C. A command on the PC | `release.ps1 0.7.1` | No change on GitHub | Needs the PC, its login and a good connection on that day |

## What exists, and what is missing

`release.yml` already tests, builds four systems, starts the packages, makes the draft and waits for the owner. Missing or weak:

| Today | New |
|---|---|
| Somebody makes the tag by hand, and it starts everything | The merge starts it. The tag is made when the release goes public |
| The version is compared with the tag only | Version, notes, name, changelog date and "higher than the last release" are checked first, in one minute |
| The step that makes the draft public has **never run to its end**: 0.7.0 was published by hand | It uses the number of the draft instead of its name, and there is a way by hand if it fails (below) |
| The website is published by a separate run | It starts after the release |
| The release is built with .NET `10.0.x`, the tests run with `global.json` | Both use `global.json` |

**If the last step fails:** open the draft on the Releases page and press **Publish release**. That is how 0.7.0 went out, and it worked. WinGet then starts by itself, the website needs Actions > Website > Run workflow with "publish" ticked. Not when the message says that `main` has changed: then approve the newer run.

**If only the website or WinGet did not start:** start them by hand under Actions, the website with "publish" ticked, WinGet with the tag.

**Between the merge and the approval** the website cannot be published, because `main` already has the new version and the newest release is the old one. It stops with an error and stays as it is.

**Wrong release published:** it is not taken back. The fix is the next version (rule 5 in [PROJECT.md](PROJECT.md)).

## Not part of it

- Moving a branch onto `main` by a robot. Claude does it some days before, and the owner sees the result in the pull request.
- Hand tests: the pull request lists them, but no machine can tick them.
- Signed Windows files, AUR, Reddit and banners. WinGet starts as today, but does nothing until the secret `WINGET_TOKEN` exists (there is none now).

## Decided by the owner (01-Jan-2027)

1. Approach A.
2. The website goes public together with each release.
3. Built in one session, with one fresh review at the end.

---

# Plan

**Architecture:** one new script, `tools/check-release.sh`, decides whether the files are ready for a release; it also runs on the PC. `release.yml` gets a first job `plan` that calls it, and starts from a push to `main` instead of a tag. The jobs for building and starting the packages stay as they are.

**Tech stack:** GitHub Actions, bash, `gh`, the existing `build-release.ps1`.

**Spec:** the design above.

## Global constraints

- Nothing becomes public without the approval of the environment `release`.
- No new secret, no stored key. Only `GITHUB_TOKEN`, with write access only in the two jobs that need it.
- Actions from others stay pinned to a commit id.
- No commits on `dev/v0.7.1` and `dev/v0.7.2`. `main` only by pull request, never from a `dev/` branch (GitHub deletes the branch of a merged one).
- No commit, push, pull request or merge without the owner's yes. No AI trailer. Author: ZenQuantDev.
- `/.github/workflows/` of `main` wins when 0.7.1 or 0.7.2 is moved; in all other files the newer branch wins.

## Review focus

Cases that could hurt, and the task that covers each:

1. A push to `main` without a new version (a text correction): no release starts. Task 2, step 5.
2. `main` changes while a draft waits: the old run is cancelled, the draft is replaced, not doubled. Task 2, step 3; the cancelling itself is seen only when `main` changes while 0.7.1 waits.
3. Somebody starts the workflow on another branch: packages are built for trying, no draft. Task 2, step 5.
4. 0.7.2 is merged before 0.7.1 is public: stopped by nothing in the files, so the pull request of 0.7.2 is opened only after the release of 0.7.1. Task 4.
5. The changelog has no exact date, such as "about 31-Jan-2027": stopped with a clear message. Task 1.

## Task 1: the check script

**Files:** create `tools/check-release.sh`.

**Produces:** `bash tools/check-release.sh [last-released-version]`, run from the top folder. Prints the version on the last line and ends with 0, or prints **every** problem and ends with 1.

It checks, for the `<Version>` in `NullWave.csproj` (called V):
- V is higher than the given last release (`sort -V`); without the argument this check is left out.
- The first line of `docs/RELEASE-NOTES-V.md` is `## NullWave vV - "Name"`.
- The notes name the file `NullWave-V-Setup.exe`.
- The newest heading in `CHANGELOG.md` is `## [V] - DD-Mon-YYYY` with an exact day.

- [x] **Step 1: run it where it must fail or pass.** Try it in the folders of the three branches (they already exist), with the script called from the main folder:

  | Folder | Argument | Expected |
  |---|---|---|
  | `NullWave-0.7.1` | `0.7.0` | ends with 0, last line `0.7.1` |
  | `NullWave-0.7.1` | `0.7.1` | ends with 1, "0.7.1 is not higher than the last release 0.7.1" |
  | `NullWave-0.7.2` | `0.7.0` | ends with 1, names the changelog date `about 31-Jan-2027` |

  Before the script exists all three fail with "No such file".
- [x] **Step 2: write the script** and run the table again. All three as expected.

## Task 2: the workflow

**Files:** change `.github/workflows/release.yml`; change `setup-dotnet` in `.github/workflows/site.yml`.

**Uses:** `tools/check-release.sh` from task 1.
**Produces:** outputs of the job `plan`: `version` (for example `0.7.1`), `build` (`true`/`false`), `release` (`true`/`false`).

- [x] **Step 1: the start.** Replace the tag trigger:

  ```yaml
  on:
      push:
          branches: [main]      # a new version on main builds a draft; any other push ends after "plan"
      workflow_dispatch: {}     # on main: the same again. On another branch: only the packages, for trying
  concurrency:
      group: release-${{ github.ref }}
      cancel-in-progress: true  # a newer main replaces a draft that still waits for approval
  ```

- [x] **Step 2: the job `plan`** (Ubuntu, 5 minutes, `contents: read`, `actions: read`). It reads V, asks `gh api repos/$GITHUB_REPOSITORY/releases/tags/vV` whether V is public, and sets:

  | Where | V is public | V is new |
  |---|---|---|
  | push to `main` | `build=false`, `release=false` | run `check-release.sh` with the latest release; `build=true`, `release=true` |
  | started by hand on `main` | stop: "vV is already public" | the same as above |
  | started by hand elsewhere | `build=true`, `release=false` | `build=true`, `release=false` |

  Only the answer 404 means "new"; any other error stops the run. The check "the environment asks for approval" moves here from `verify`.
- [x] **Step 3: the other jobs.**
  - `verify`: `needs: plan`, `if: needs.plan.outputs.build == 'true'`. The step "Tag matches Version" goes away.
  - All `setup-dotnet` steps in `release.yml` and `site.yml`: `global-json-file: global.json`.
  - `publish-release`: `needs: [plan, build]`, `if: needs.plan.outputs.release == 'true'`. Before the upload it deletes an older **draft** of V (find it in `gh api repos/$GITHUB_REPOSITORY/releases` by `draft == true` and `tag_name == "vV"`; never one that is public). The upload gets `tag_name: vV` and `target_commitish: ${{ github.sha }}`. The fallback to the changelog goes away, because `check-release.sh` asks for the notes. New output `id`: the `id` of the upload step.
  - `publish`: `needs: [plan, publish-release]`.
- [x] **Step 4: making it public.** The step "Publish the draft":

  it stops when `main` no longer points to the built commit, makes the draft with the number `id` public (`gh api -X PATCH .../releases/ID -F draft=false -f make_latest=true`; a version with "-" becomes a pre-release), and a second step starts `site.yml` with `publish=true` and `winget.yml`, not for pre-releases.

- [x] **Step 5: try what can be tried without a release.** Done on 01-Jan-2027 (run 53140723684): all as expected.
  - `npx -y js-yaml .github/workflows/release.yml` reads the file without an error.
  - Push to `dev/v0.7.3` and start the workflow there by hand. Expected: `plan` green with `release=false`, four builds and the smoke walks green, `publish-release` and `publish` skipped, no new draft on the Releases page.

## Task 3: bring it onto `main`

- [x] **Step 1: the setting** (after the owner's yes). Settings > Environments > `release` allows only tags `v*`. Add the branch `main`, or nobody can approve a release. The job `plan` checks it.
- [x] **Step 2:** branch `release/one-click` from `origin/main` with only the files of tasks 1 and 2 and this plan, pull request (after the owner's yes), all checks green, merge.
- [x] **Step 3** (done on 01-Jan-2027: pull request 36, run 53151986087, as expected)**:** the merge itself is the first test. `main` says 0.7.0, which is public. Expected: the run "Release" ends after `plan`, all other jobs are skipped.

## Task 4: prepare 0.7.1

- [x] **Step 1: the branch.** `release/v0.7.1` starts at the local `move2/v0.7.1` (0.7.1 already on top of `main`, 30 commits), then `git rebase origin/main`, then `git cherry-pick -X theirs e309c4c c043f84` ("theirs" is 0.7.1 here; only documents conflict). In a conflict the side of 0.7.1 wins, except in `.github/workflows/`.
- [x] **Step 2: compare.** `git diff origin/dev/v0.7.1 release/v0.7.1 --stat` may show only files that `main` got after the branches parted (workflows, `tools/check-release.sh`, packaging, website) and documents. Any `.cs` or `.axaml` file in the list is a mistake.
- [x] **Step 3: check.** `bash tools/check-release.sh 0.7.0` ends with `0.7.1`. Debug and Release build without warnings, all tests pass (2,780 on `dev/v0.7.1`).
- [x] **Step 4: try the packages.** Push the branch (after a yes) and start "Release" on it by hand. The owner tries `Setup.exe` from the artifacts: update from 0.7.0, library still there.
- [x] **Step 5: pull request** to `main` with the 8 hand tests of `docs/PLAN-0.7.1-FIXES.md` as a list. Fewer than 100 commits and no merge commits, so "Rebase and merge" works. The required checks and CodeQL are green.
- [ ] **Step 6: the owner merges.** Expected after about 10 minutes: one draft "NullWave v0.7.1 - "The Great Wave"" with 46 files, and a run that waits.
- [ ] **Step 7: 18-Jan-2027, the owner approves.** Then check: the release is the latest one, tag `v0.7.1` is on `main`, an installed 0.7.0 offers the update, the website is published.

**0.7.2 and 0.7.3:** the same task again, each **after** the release before it is public (the small update packages are made from the last public release, and `main` must already hold it). 0.7.2 has 24 commits more than 0.7.1.

**0.7.2, state (01-Jan-2027):** steps 1 to 4 are done on `release/v0.7.2`, made with `git cherry-pick -X theirs origin/dev/v0.7.1..origin/dev/v0.7.2` on top of `release/v0.7.1`. Left, after 0.7.1 is public: `git rebase origin/main` (force-push with the owner's yes), all checks, pull request.

**Compare in both directions.** "The newer branch wins" also drops lines of the older one without a word: here the one line that made the Spotify fix work, its tests, and the banner of 0.7.1. So look for every line that the older release branch added and the new one lacks. The same for 0.7.3.

## Task 5: documents

- [x] `HANDOFF.md` ("For the next release", "The tag"), `PROJECT.md` ("Releases and names"), `PLAN-0.7.3.md`, `README.md` and `CODE-SIGNING-POLICY.md` describe the new way; the steps with the hand-made tag go away.

## What is not known yet

- Whether GitHub lets the workflow make the tag. For a commit that changes a workflow file it wants a branch or tag that already points there ([GitHub, Nov 2023](https://github.blog/changelog/2023-11-02-github-actions-enforcing-workflow-scope-when-creating-a-release)). `main` does, and step 4 of task 2 makes sure of it, but the first real proof is 0.7.1. Until then the way by hand is the safety net.
- Whether a run that waits for approval is really cancelled by a newer one. If not, approve only the newest; the check in step 4 refuses the old one.
