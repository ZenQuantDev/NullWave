# 07 - NullWave GitHub-hosted website: research and plan

Status: future idea, not scheduled (maintainer, 2026-12-06). Research and plan kept as material for later. No site, workflow, or application code was created or changed.
Scope: GitHub Pages site for NullWave, fed by the repo, Releases, and Actions. Covers plugin store catalog, release notes and update feed, help/FAQ, showcases, and contributor guide.

Plugin store: `docs/research/06-plugin-store.md` now exists and is the source for the store design (decision D2, Ed25519 signing). This section was first written from `docs/PLUGIN-ROADMAP.md` (Store row, line 76: "JSON registry on GitHub served via jsDelivr ... `NullWave-plugins` registry repo + `plugins.json`") and the NuClear comparison in the same file (NuClear store at `NuclearPlayer/plugin-registry`, 31 plugins, line 9). Reconcile the store parts of this section with `06` where they differ.

## Decision

Approved in [DECISIONS.md](DECISIONS.md), item D6 (Phase 5):

- **Site:** Astro Starlight on GitHub Pages, deployed from an Actions artifact (see Build pipeline and Help and i18n).
- **Locales:** English and Russian, using Starlight's built-in locale support. Russian pages are a separate translation effort.
- **Search:** Starlight's built-in search (Pagefind, see Store catalog and search). The Pagefind licence is not verified yet.
- **Release notes:** `release-drafter` (see Release notes and update feed).
- **Generated data:** CI generates a static `updates.json` and a plugin catalog JSON at deploy time. The app reads these files instead of the GitHub API, so it stays under the 60 requests per hour unauthenticated limit (Cost and limits table).
- **Unverified:** the custom domain and HTTPS steps (Hosting limits table). Use `ZenQuantDev.github.io/NullWave/` until they are checked (DECISIONS.md open question 6).

---

## Current state

Repo facts (verified by reading files):

| Item | Path | Notes |
|---|---|---|
| User and operator docs | `docs/README.md`, `docs/INSTALL.md`, `docs/TROUBLESHOOTING.md`, `docs/MASTER-GUIDE.md` | `docs/README.md` is a documentation index with a Contributors section. `TROUBLESHOOTING.md` is the main source for a help/FAQ page. |
| Contributor guide | `CONTRIBUTING.md` (repo root) | Exists. Not yet linked from any site. |
| Plugin docs | `docs/PLUGIN-IMPLEMENTATION-GUIDE.md`, `docs/PLUGIN-PROVIDERS-GUIDE.md`, `docs/PLUGIN-ROADMAP.md` | Source for the plugin author pages. |
| Privacy and licences | `PRIVACY.md` (repo root); compliance commit `d597841` added bundled licence texts, third-party notices, and an About tab link | Candidate pages `/privacy` and `/licenses`. |
| Site or docs generator | None. No `site/` directory, no `docs` site config, no Pages workflow | Greenfield. |
| Workflows | `.github/workflows/ci.yml` (triggers: push to `main`, `release/**`, `feature/**`; PRs to `main`), `.github/workflows/release.yml` (trigger: tags `v*`; `workflow_dispatch` builds artifacts only; the release job runs only on `refs/tags/v`) | No Pages deploy yet. Release notes are not generated from commits yet. |
| Issue templates | `.github/ISSUE_TEMPLATE/bug_report.yml`, `feature_request.yml`, `config.yml` | `config.yml` sets `blank_issues_enabled: false` and links Discussions (`https://github.com/ZenQuantDev/NullWave/discussions`). No plugin-report template yet. |
| CODEOWNERS | `.github/CODEOWNERS` | Exists. |
| Update check | `Services/System/UpdateService.cs` | `RepoUrl = https://github.com/ZenQuantDev/NullWave` (line 39). Installed builds use Velopack `GithubSource(RepoUrl, accessToken: null, prerelease: ...)` (line 56). Builds without an updater (dev, Linux tar.gz) call `https://api.github.com/repos/ZenQuantDev/NullWave/releases?per_page=30` with no token (line 120), 8 s timeout, `User-Agent: NullWave-UpdateCheck`. |
| Version logic | `Services/System/UpdateVersioning.cs`, tests in `tests/NullWave.Tests/UpdateVersioningTests.cs` | `PickLatestRelease` and `IsNewer` are reused by the update check. |
| Changelog rendering | `Helpers/Text/ChangelogParser.cs`, `Views/Controls/ChangelogView.axaml.cs` | In-app changelog. Shows the release-notes format the site should match. |
| Updater package | `Directory.Packages.props`: `Velopack` 1.2.161 | Velopack hosts updates on GitHub Releases (per Velopack docs overview). |
| Release tooling | `release.yml` builds Windows, macOS, Linux (ARM64 and AppImage per commit `6422b05`), and uploads to a GitHub Release on tag | Release assets are the single source of truth for downloads. |

Implications:
- The app already calls the unauthenticated GitHub Releases API. Any site feed that the app reads should be static JSON on Pages, so the app is not limited to 60 requests per hour per IP (see Hosting limits).
- The repo has no Pages workflow, no `site/` folder, and no release-notes automation. Everything in this plan is new.

---

## Hosting limits (table)

Verified on the GitHub Pages limits page (https://docs.github.com/en/pages/getting-started-with-github-pages/github-pages-limits) and the REST rate-limit page (https://docs.github.com/en/rest/using-the-rest-api/rate-limits-for-the-rest-api).

| Limit | Value | Source | Effect on NullWave |
|---|---|---|---|
| Published site size | 1 GB | Pages limits page | Plenty for HTML, JSON, and screenshots if images are sized (see Showcases). |
| Source repo size | 1 GB, recommended | Pages limits page | Keep the site source separate from the app or keep screenshots in a dedicated folder. Do not commit large binaries. |
| Bandwidth | 100 GB per month, soft limit | Pages limits page | Only a concern for large image galleries or many update-feed fetches. Monitor. |
| Builds | 10 per hour, soft limit; does not apply to custom Actions workflows | Pages limits page | Use `actions/deploy-pages` (custom workflow) so the limit does not apply. |
| Deployment timeout | 10 minutes | Pages limits page | Fine for a static build. |
| Rate limiting | HTTP 429 with an HTML body when limited | Pages limits page | The app must treat non-JSON responses as a failed check, not as "no update". |
| Sites per account | One user or organisation site per account | Pages limits page | `ZenQuantDev.github.io` is the user site. Project sites (`/NullWave/`) are separate. Confirm no user site exists before choosing the URL. |
| Usage | Not for businesses, e-commerce, SaaS; no sensitive transactions | Pages limits page | Fine for an open-source project site. No accounts, no payments. |
| GitHub REST API, unauthenticated | 60 requests per hour (primary limit) | REST rate-limit page | The current update check (`api.github.com/.../releases`) uses this. Many users behind one NAT share it. |
| GitHub REST API, authenticated | 5,000 requests per hour | REST rate-limit page | Do not ship a token in the app. Use a static feed instead. |
| Custom domain and HTTPS | Not verified in this session | Gap | Expected: CNAME file, Let's Encrypt certificate, "Enforce HTTPS" toggle. Verify before committing to a domain. |
| Repo visibility | Pages on public repos is free; private repo Pages needs a paid plan | Not verified in this session | Repo is public per the URLs in the code. Confirm in repo settings. |
| Default branch vs `gh-pages` | Modern option: deploy from an Actions artifact with `actions/deploy-pages`; legacy option: publish a `gh-pages` branch | Not verified in this session | Recommend the Actions artifact route: no extra branch, no branch-protection conflict, no commits from the bot. |
| Static only | Pages serves static files; no server code, no database | Pages docs (general knowledge; not re-fetched) | Drives the design: all dynamic data is JSON built at deploy time or fetched from GitHub's API by the browser. |

Update-check arithmetic: if a static feed is read by the app once per launch, a user base of 10,000 launches per day uses about 10,000 requests per day of Pages traffic, about 300,000 per month. At a typical JSON size of a few KB, this stays well inside 100 GB per month (about 1 GB at 3 KB each). Inference, not measured.

---

## Sitemap and data sources

| Page | URL (proposed) | Data source | Build step |
|---|---|---|---|
| Home | `/` | Hand-written; latest version from `releases.json` | Static |
| Install and download | `/install/` | Latest release assets from GitHub Releases API at build time; falls back to `/releases/` | Build-time fetch |
| Changelog and release notes | `/changelog/` | `releases.json` (built from GitHub Releases bodies, which are generated from commits, see Release notes) | Build-time |
| Release feed (RSS) | `/feed.xml` | Same as changelog | Build-time |
| Update feed (app) | `/api/updates.json` (or `/updates.json`) | Latest stable and latest pre-release, with URLs, sha256, and minimum host version | Build-time |
| Help and FAQ | `/help/` and `/help/<topic>/` | `docs/TROUBLESHOOTING.md`, `docs/INSTALL.md` (copied into the site source by the build) | Markdown build |
| Manual | `/guide/` | `docs/MASTER-GUIDE.md` | Markdown build |
| Plugin store (catalog) | `/store/` | `plugins.json` from the `NullWave-plugins` registry repo (or `plugins.json` built on the site from the registry) | Build-time fetch plus client-side search |
| Plugin detail | `/store/<id>/` | Same `plugins.json`; README from the plugin repo | Build-time |
| Showcase | `/showcase/` | `site/showcase/*.yml` or Markdown, with images in `site/public/showcase/` | Static |
| Contributor guide | `/contribute/` | `CONTRIBUTING.md` and `docs/PLUGIN-IMPLEMENTATION-GUIDE.md` | Markdown build; link to plugin template repo |
| Report a plugin | `/report/` | Link to a new GitHub issue form (to be created; see Community) | Static link |
| Privacy | `/privacy/` | `PRIVACY.md` | Markdown build |
| Licences and notices | `/licenses/` | Bundled licence texts and third-party notices from commit `d597841` | Markdown build |
| Roadmap | `/roadmap/` | `ROADMAP.md` (optional) | Markdown build |
| Search | Modal on every page | Pagefind index built from the final HTML | Post-build step |

Language: EN and RU (see Help and i18n). Each page exists in both locales where a translation exists; otherwise the English text is shown.

---

## Build pipeline

Text diagram of the proposed Actions workflow (`.github/workflows/pages.yml`, not created):

```
Trigger: push to main (docs/site paths), release published, plugin registry dispatch, nightly schedule
   |
   v
[1] checkout NullWave (main)                     actions/checkout
[2] fetch releases                               gh api repos/ZenQuantDev/NullWave/releases
     -> site/data/releases.json  (tag, date, body, assets, sha256, prerelease flag)
[3] fetch plugin registry                        raw/jsDelivr URL of plugins.json (pinned SHA)
     -> site/data/plugins.json  (validate: id, version, sha256, downloadUrl, licence)
[4] generate feeds                               script: releases.json -> feed.xml, updates.json
[5] copy docs                                    docs/*.md -> site/content/ (en) ; RU translations
[6] site build                                   Starlight (Astro) or MkDocs Material
[7] search index                                 npx pagefind --site dist
[8] link check and sitemap check                 lychee or built-in link check (proposed)
[9] upload artifact                              actions/upload-pages-artifact
[10] deploy                                      actions/deploy-pages (environment: github-pages)
   |
   v
https://ZenQuantDev.github.io/NullWave/  (or custom domain)
```

Release-notes path (separate workflow, runs on tag):

```
PR merged to main
  -> release-drafter (labels from conventional-commit titles; draft release updated)
tag v0.x.y pushed
  -> release.yml (existing) builds, uploads assets, publishes GitHub Release
  -> release published event triggers pages.yml (steps 2 to 10)
```

Notes:
- Step 2 uses the `GITHUB_TOKEN` in the Action, so the 60 per hour unauthenticated limit does not apply to the build. The app never calls the API from the site.
- Step 3 pins the registry to a commit SHA so a registry edit cannot change the site without review.
- Trigger on `release: published` only; the existing release job already runs on tags.

---

## Store catalog and search

Catalog design (proposed, based on `docs/PLUGIN-ROADMAP.md` lines 76 and 78):
- Registry repo `NullWave-plugins` holds `plugins.json`. Each entry: `id`, `name`, `version`, `kinds`, `permissions`, `licence`, `homepage`, `downloadUrl`, `sha256`, `minHostVersion`. Matches the manifest fields in `PluginManifest` (roadmap line 69).
- Site build validates the file (JSON schema plus SHA-256 format) and rejects the build on failure.
- The app's Store tab reads the same JSON (roadmap line 76 says the network host must be listed in `PRIVACY.md`).
- Install by `downloadUrl` plus `sha256` check (roadmap line 75 already has this for the app side).
- Reference model: Nuclear's registry is consumed through jsDelivr (roadmap line 9 and line 76). jsDelivr serves GitHub files; cache behaviour should be verified before relying on it.

Search options (client-side, no server):

| Option | Licence | Approx. size | How it works | Fit |
|---|---|---|---|---|
| Pagefind | Not verified from the fetched page (the page names no licence; it says it is an independent open-source project created at CloudCannon). Check the repo before adoption. | Index chunked; "under 300kB including the library" for a 10,000-page site; "closer to 100kB" for most sites (pagefind.app) | Post-build indexer; searches run in the browser | Best fit: indexes the built HTML, works with Starlight out of the box (Starlight's search modal uses Pagefind; starlight.astro.build/guides/i18n). Works for the help pages, not for the JSON catalog unless the catalog is rendered to HTML. |
| Lunr.js | MIT (general knowledge; not re-verified) | Index built in advance by a script; size grows with content | Client-side JS index | Use only for the plugin catalog JSON if Pagefind is not used on that page. Needs a build step to create the index. |
| Fuse.js | Apache-2.0 (general knowledge; not re-verified) | No index; fuzzy search over JSON in memory | Client-side JS over the array | Simplest for a catalog of tens of plugins (the roadmap cites 31 plugins for Nuclear). No build step. Weak for long text. |
| No search | n/a | 0 | Category chips only | foobar2000 components page has no search and relies on tag links (see Examples). Acceptable for a small catalog. |

Recommendation: Pagefind for the whole site (help, docs, plugin pages); Fuse.js if the store page needs fuzzy search over plugin names only. Confirm licences before adoption.

---

## Release notes and update feed

Release notes:
- Generate draft notes with release-drafter (ISC licence per its repo page; https://github.com/release-drafter/release-drafter). It drafts notes from merged PRs, groups them by label, and can compute the next version from category rules. An autolabeler adds labels from file globs, branch, title, or body.
- Conventional commits: release-drafter can match PR titles or commits with `conventional: true` and filter by `type`, `scope`, and `breaking`. `include-commits: true` covers individual commits, but label and path conditions only apply to PRs.
- Alternative: GitHub auto-generated release notes (the Releases "Generate release notes" button or `generate_release_notes: true` in the release action). No extra tool; groups by PR labels only if configured. Not verified in this session.
- Recommendation: release-drafter with PR-title conventional-commit labels, because the repo already uses conventional commit titles (recent commits: `feat(compliance)`, `docs(v0.6.6)`, `fix(v0.6.5)`, `build:`).

Update feed:
- Current app behaviour: installed builds use Velopack `GithubSource` (`UpdateService.cs` line 56). Velopack reads update packages from GitHub Releases. Its own docs say updates can be hosted "anywhere static files can be served, eg. cloud file storage, GitHub Releases, and more" (docs.velopack.io overview). Velopack's GitHub source internals (RELEASES file, delta packages) were not verified in this session; the docs page fetched did not cover them.
- Non-Velopack builds call the GitHub API directly (`UpdateService.cs` line 120), 60 requests per hour unauthenticated per IP.
- Proposed: keep Velopack on GitHub Releases (no change to the updater). Add a static `updates.json` on Pages for the non-Velopack check and the site. The app can move its non-Velopack check to that file in a later release. This needs a change in the app, so it is out of scope for the site phase.
- RSS or Atom: `feed.xml` generated at build time from `releases.json`. Standard RSS 2.0 or Atom; both can be generated by a small script. Not verified: which feed reader support matters most.

---

## Help and i18n

Candidates (verified where noted):

| Tool | Licence | Build and runtime | Search | i18n | Notes |
|---|---|---|---|---|---|
| Astro Starlight | MIT (Starlight repo, verified) | Astro, Node (version not stated on the fetched page) | Built in, uses Pagefind; production builds only (verified, starlight.astro.build/guides/i18n) | Built in: `locales` and `defaultLocale`; each locale in its own folder; fallback to default language with a notice (verified) | Best fit: EN and RU with fallback, built-in search, Markdown content. Needs Node. |
| MkDocs Material | MIT (verified, github.com/squidfunk/mkdocs-material) | Python 3.11 or newer (verified) | Built in (search provider not named on the fetched page) | More than 60 languages (verified) | Maintained until end of life on 5 May 2027; the maintainer promotes Zensical as the successor (verified). A risk for a site that should last. |
| Docusaurus | MIT (general knowledge, not fetched) | React, Node | Algolia or local plugins | Built in | Used by Jellyfin (inferred from markup, not stated; see Examples). Heavier than Starlight. |
| Jekyll | MIT (general knowledge, not fetched) | Ruby; GitHub Pages can build it natively | Needs a plugin or client search | Via plugins | Native to GitHub Pages, but a Ruby toolchain is a poor fit for an app project that already uses .NET and Node (Actions only). |

Recommendation: Starlight, because it has the EN/RU fallback and search that the project needs, and it is MIT. Keep the content in Markdown in the repo. Verify the Node version before adopting.

Content mapping:
- `docs/TROUBLESHOOTING.md` to `/help/troubleshooting/`
- `docs/INSTALL.md` to `/help/install/`
- `docs/MASTER-GUIDE.md` to `/guide/`
- RU content: the app already has EN and RU locale files (`Helpers/Localization/Locales.cs` and `Locales.ru.cs`). Site RU pages are a separate translation effort; no RU Markdown exists in `docs/` (verified by listing).

---

## Showcases

- Screenshots: store under `site/public/showcase/`. Limits: Pages total 1 GB, so budget about 2 MB per image and about 60 images before the site is over budget. Resize to 1600 px wide and convert to WebP or AVIF to keep bandwidth low (the 100 GB per month soft limit).
- Format: one Markdown or YAML entry per showcase item (title, screenshot, short text, optional link). Built into a grid with lazy loading.
- Do not host videos on Pages. Link to YouTube or to a GitHub release asset.
- Source of truth for images: the repo, so screenshots can be reviewed in PRs.
- Gap: no existing screenshot folder was located in this session. Check `docs/` and the repo root for existing image assets before creating new ones.

---

## Community and moderation

- A static site cannot store user comments safely: no server, no database, no spam or abuse filter.
- Options:

| Option | Auth | Cost | Notes |
|---|---|---|---|
| No comments; link to Discussions | GitHub account for posting | Free | Already set up: `config.yml` links `https://github.com/ZenQuantDev/NullWave/discussions`. Simplest and safest. |
| Giscus | Commenters authorise the giscus GitHub App through OAuth; they can also comment directly on the Discussion | Free; MIT licence (verified, github.com/giscus/giscus) | Embeds Discussions on each page. Needs Discussions enabled on the repo. Requires commenters to grant the app access. |
| Utterances or other GitHub Issues embeds | GitHub account | Free | Not verified in this session. Issues get noisy. |
| Third-party comment service | Varies | Varies | Privacy and tracking concerns; conflicts with `PRIVACY.md`. Not recommended. |

Recommendation: Discussions link on all pages, plus giscus only on the showcase and help pages if wanted. Check `PRIVACY.md` first because giscus sends visitor data to GitHub.

Malicious plugin reports:
- Add a plugin-report issue form at `.github/ISSUE_TEMPLATE/report_plugin.yml` in the main repo, and link it from `/report/` and from `config.yml`.
- Store plugins: report to the registry repo through a template there. The store page links to that template per plugin.
- The site must not show a "verified" badge unless the registry review rules say so. Not decided.

Trust model to document: the catalog is a list of links plus SHA-256 hashes; the app verifies the hash and asks for approval (roadmap line 75 and the approval flow in commit `e6ee65a`). The site must say that it does not vet plugin code.

---

## Examples compared

Each example below was opened or fetched in this session, unless marked "not fetched".

| Example | What it does well | What to copy or avoid |
|---|---|---|
| Obsidian (help and community plugin directory) | Plugin listing is a web directory (community.obsidian.md). Submission links the GitHub account and reads `manifest.json` from the default branch. Requires root `README.md`, `LICENSE`, `manifest.json`, and a release whose tag matches the manifest version, with `main.js`, `manifest.json`, `styles.css` attached. Review is automatic; install is blocked until errors are fixed. The listing shows an excerpt of the README (verified, docs.obsidian.md). | Copy: tag-matches-version rule, automatic review, README excerpt on the listing. Avoid: the plugin list is not searchable from the site without the web directory. |
| VS Code Marketplace | Central store with search, ratings, and version history. Not static; Microsoft-hosted. Not fetched in this session. | Not a fit: requires a server and an account system. Reference only. |
| Jellyfin docs | Documentation site with a Plugins page and a Plugin Guide for writing plugins (verified, jellyfin.org/docs). Generator not stated; Docusaurus is inferred from the page markup, not confirmed. Translation project is linked (translate.jellyfin.org); the languages list was not found on the page. | Copy: separate "Plugins" and "Plugin Guide" pages for users and authors. Avoid: no store on the docs site. |
| Home Assistant with HACS | HACS publishes integrations from GitHub. Rules (verified, hacs.xyz): one integration per repo; files in `custom_components/NAME/` or `content_in_root` in `hacs.json`; `manifest.json` required fields; brand assets with `icon.png`; GitHub releases preferred, not required (HACS then uses the default branch). The default store list is maintained through PR to `hacs/default` according to general knowledge; not confirmed on the fetched page. | Copy: strict manifest and brand asset rules, which make store listings consistent. Avoid: the store is a separate app inside Home Assistant, so the site is not the store. |
| foobar2000 components page | Plain catalogue: platform filter (Windows 32/64, ARM, macOS), tag cloud, table with Name, Last Update, Description; each entry links to a detail page. No search box; no author field; no download links on the list; no changelog (verified, foobar2000.org/components). | Copy: tag cloud and platform filter; "Last Update" column. Avoid: no search, no author, and no version history on the list. |
| Audacity manual | Not fetched in this session. | Gap. |
| Calibre manual | Not fetched in this session. | Gap. |
| Strawberry Music Player | Separate website, wiki, and forum, not a `docs/` folder (verified, github.com/strawberrymusicplayer/strawberry). Releases distributed through a builds server, openSUSE Build Service, Ubuntu PPAs, source, and Repology. macOS and Windows releases are "currently available to sponsors only" (verified). GPL-3.0. | Copy: a clear list of install channels on the install page. Avoid: sponsor-only builds would conflict with the free-download model; do not copy. |

Summary of patterns:
- Store on a static site with no search: foobar2000 (works for small catalogs).
- Store that is a separate directory with a review rule: Obsidian; apply the tag and manifest rules to the NullWave registry.
- Docs in Markdown with built-in search and locales: Starlight (best match for EN and RU).

---

## Phased plan

Phase 0 - Decisions (no code)
- Choose URL: project site at `ZenQuantDev.github.io/NullWave/` or a custom domain. Verify the custom-domain and HTTPS steps before buying a domain.
- Confirm the repo is public and Pages is enabled with the Actions source.
- Confirm `ZenQuantDev.github.io` user site is free.
- Choose the site generator (recommend Starlight) and confirm Node version.
- Decide on giscus or Discussions link only.

Phase 1 - Static help and downloads
- Starlight site under `site/`, with `docs/` pages copied at build time.
- `/install/`, `/help/`, `/guide/`, `/privacy/`, `/licenses/`, `/contribute/`.
- `pages.yml` with `actions/deploy-pages`. Pagefind search.
- Download links to the GitHub Releases page (no API call at build time yet).

Phase 2 - Release notes and feeds
- release-drafter with conventional-commit labels; autolabeler config.
- `releases.json` built from the GitHub Releases API at build time with `GITHUB_TOKEN`.
- `/changelog/`, `/feed.xml`, `/api/updates.json`.
- Add a `release: published` trigger for `pages.yml`.

Phase 3 - Plugin store catalog (depends on the registry repo)
- Create `NullWave-plugins` registry repo with `plugins.json` and a schema; validation in CI.
- Build `/store/` and `/store/<id>/`; Pagefind or Fuse.js for search.
- Add report template and link from `/report/`.
- App side (out of scope for this site work): the Store tab reads the registry; the network host goes in `PRIVACY.md`.

Phase 4 - Showcase and community
- `/showcase/` with WebP screenshots, budget 2 MB each.
- Giscus or Discussions link on pages.
- Review trust and moderation text against `PRIVACY.md`.

Phase 5 - Localisation
- RU pages for install and help; Starlight fallback shows English for missing pages.

---

## Cost and limits table

| Item | Cost | Limit | Notes |
|---|---|---|---|
| GitHub Pages hosting | Free (public repo) | 1 GB site, 100 GB per month soft bandwidth, 10 builds per hour soft (not for custom Actions) | Verified limits. |
| GitHub Actions minutes | Free for public repos (general knowledge; not re-verified) | Confirm current quota | Pages build runs on each release and push to docs paths. |
| GitHub Releases | Free | Release asset size limit not checked in this session | Existing. |
| GitHub REST API from app | Free | 60 per hour unauthenticated per IP | Current non-Velopack check. Move to static `updates.json`. |
| GitHub REST API from build | Free | 5,000 per hour with `GITHUB_TOKEN` (per repo token, general knowledge; the 5,000 figure is for authenticated requests per the REST page) | Build-time only. |
| Custom domain | Domain cost only | Not verified | Requires DNS CNAME and HTTPS check. |
| giscus | Free, MIT | GitHub Discussions limits apply | Optional. |
| Pagefind | Free (licence to verify) | Index size as above | Client-side. |
| Starlight, Astro, Node | Free | None | Node version to verify. |
| MkDocs Material | Free, MIT | End of life 5 May 2027 (verified) | Not recommended for a long-lived site. |
| jsDelivr (registry) | Free (general knowledge; not verified) | Not verified | Roadmap says Nuclear uses it. Verify cache and limits before depending on it. |

---

## Open questions

1. Is the project site or a custom domain preferred? Who owns DNS?
2. Is `ZenQuantDev.github.io` free and unused?
3. Does the repo have Pages enabled already? (Not checked: this session only read files.)
4. Store registry: separate repo `NullWave-plugins` (as in the roadmap) or a folder inside this repo? Who reviews plugin PRs?
5. Should the app's non-Velopack update check move to the static `updates.json`? That needs an app change and a release.
6. Is a verified badge for plugins wanted? What is the review bar?
7. Is RU content required at launch or after the EN site?
8. Which feed format (RSS 2.0 or Atom) is wanted?
9. Are Audacity and Calibre manuals needed as examples? Not fetched in this session.
10. Pagefind and Lunr.js licences need checking on their repos before adoption.
11. Astro and Starlight Node version requirement and Actions Node version (repo already uses Node 24 actions per commit `6422b05`).
12. Is giscus acceptable given `PRIVACY.md`?

---

## Sources

Verified in this session (fetched):
- GitHub Pages limits: https://docs.github.com/en/pages/getting-started-with-github-pages/github-pages-limits
- GitHub REST rate limits: https://docs.github.com/en/rest/using-the-rest-api/rate-limits-for-the-rest-api
- Pagefind: https://pagefind.app/
- MkDocs Material (repo): https://github.com/squidfunk/mkdocs-material
- Astro Starlight (repo): https://github.com/withastro/starlight
- Starlight i18n guide: https://starlight.astro.build/guides/i18n/
- Obsidian plugin submission: https://docs.obsidian.md/Plugins/Releasing/Submit+your+plugin
- HACS integration publishing: https://hacs.xyz/docs/publish/integration/
- giscus: https://github.com/giscus/giscus
- release-drafter: https://github.com/release-drafter/release-drafter
- Velopack docs overview: https://docs.velopack.io/
- Jellyfin docs: https://jellyfin.org/docs/
- foobar2000 components: https://www.foobar2000.org/components
- Strawberry (repo): https://github.com/strawberrymusicplayer/strawberry

Failed to fetch:
- https://github.com/nicolo-ribaudo/tc39-proposal-structs was a probe URL included by mistake; ignore.
- https://docs.velopack.io/ did not include release-asset details; the Velopack distribution page (`/distributing/overview`, linked from the overview) was not fetched.

Local repo files (read in this session):
- `docs/` listing, `docs/PLUGIN-ROADMAP.md` (lines 9, 21, 27, 69, 75, 76, 78, 86, 87, 124)
- `Services/System/UpdateService.cs` (lines 39, 56, 112-135)
- `.github/ISSUE_TEMPLATE/config.yml`
- `.github/workflows/ci.yml`, `.github/workflows/release.yml` (triggers only)
- `Directory.Packages.props` (Velopack 1.2.161)
- `CONTRIBUTING.md` (exists; not opened)

Not fetched (gaps): Audacity manual, Calibre manual, Velopack GitHub source internals, Pagefind and Lunr.js licence text, Fuse.js licence, GitHub Pages custom-domain and visibility rules, GitHub Actions minute quota.
