# Release preparation (v1.0.0)

- **Slug**: release-preparation
- **Created**: 2026-12-17
- **Last changed**: 2026-12-18

## Problem

Before tagging `v1.0.0` of the public `aspiready` corporate multi-tenant SaaS template, the repository needed
three release-readiness milestones: (1) upgrading all dependencies to latest stable/LTS versions while
squashing incremental development EF Core migrations into a clean initial baseline and pruning unused assets;
(2) consolidating the product name and brand logos to a single source with a cross-platform adoption rename
script (`rename.cs`); and (3) shipping complete adopter documentation, capability guides, `CHANGELOG.md`,
tuned CI full-tier triggers, Tailor 2.1.0 project-memory/skill alignment, and a user-approved `README.md`.

## Solution

Deliver release preparation across three focused, sequential pull requests:

1. **PR #36 — Stack upgrades, EF Core migration squash & cleanup** (merged `b14bb1f`):
   - Upgraded NuGet, npm, Node, container images, and GitHub Actions to latest stable/LTS (`.NET 10.0.405` /
     `10.0.16`, Aspire `17.0.2`, Wolverine `7.2.0`, OpenTelemetry `1.22.0` / `1.21.0`, MailKit `5.1.1`,
     Scalar `3.5.2`, `AWSSDK.S3` `4.1.100.1`, Angular `22.3.4`, Orval `8.54.0`, Playwright `1.66.0`,
     jsdom `31.3.0`, ESLint `10.17.0`, Prettier `3.10.3`, `Meziantou.Analyzer` `3.0.357`, RabbitMQ `4.4.2`,
     Valkey `9.2.2`, RustFS `1.0.7`, `osv-scanner` `2.8.0`).
   - Added Dependabot `.NET 11+` ignore rules in `.github/dependabot.yml` per ADR 0001 (`.NET 10 LTS`).
   - Squashed incremental migrations into one `Initial` migration per context (`PlatformDatabase`
     `20261217231705_Initial` and `OrganizationDatabase` `20261217231713_Initial`) and updated migration tests.
   - Removed unused assets (`src/web/public/icon-192.png`, `src/web/public/icon-512.png`).
2. **PR #38 — Single-source branding, unified logos & cross-platform `rename.cs`** (merged `24b496b`):
   - Introduced single-source product identity (`ProductIdentity.cs`, `src/web/scripts/sync-brand.mjs`) generating
     display, lower, UPPER, Title, `snake_case`, `kebab-case`, and `PascalCase` variants for page titles,
     `index.html`, 3-language `.resx` e-mails (`en`, `pt-BR`, `es`), and TOTP issuer defaults.
   - Unified brand logos in `brand/` via Angular assets configuration and removed duplicate `src/web/public/brand/` files.
   - Added a cross-platform .NET 10 file-based adoption script (`rename.cs`, invoked via `dotnet run rename.cs "Acme Portal"`)
     that renames files, folders, projects, namespaces, cookies, storage keys, images, and local domains, verifies
     build and fast tests, deletes itself plus its README section and CI test on success, and keeps itself on failure.
   - Added end-to-end CI verification (`scripts/verify-rename.mjs`) running `rename.cs` against an isolated copy.
3. **PR 3 — Documentation, `CHANGELOG.md`, CI trigger tuning, Tailor 2.1.0 alignment & `README.md`** (branch `tailor/feature/release-prep-docs-and-changelog`):
   - Moved `product.json` from `brand/` to repo root so `brand/` contains only image assets (Tailor 2.1.0 brand contract).
   - Added adopter guides (`docs/branding.md`, `docs/building-features.md`, `docs/configuration.md`, `docs/upgrading.md`,
     updated `docs/deploy.md`) and per-capability guides under `docs/capabilities/` (excluding the notes example).
   - Added `CHANGELOG.md` (Keep a Changelog, SemVer starting at `v1.0.0`).
   - Confirmed CI runs the full test tier only on version tags (`v*`) and manual `workflow_dispatch`, updated the upstream release repository guard to `crisbraatz/aspiready-b2b`, and documented optional `schedule:` blocks for adopters in `README.md`.
   - Aligned `.tailor/` to Tailor `v2.1.0` (compact `project.md` <= 12 KB, `.tailor/backlog.md`, `state.json`,
     `exemplar.md`, `design.md`, business skill volume update, consolidated canonical `orval` skill, and refreshed
     Level 2 `tech/` + `style/` skills grounded in official documentation with `## References`).
   - Rewrote `README.md` in plain language following the approved structure (gated on explicit user approval before commit).

## Flow

1. Merge PR #36 (dependencies, migration squash, asset cleanup) after full CI verification.
2. Merge PR #38 (single-source branding, unified `brand/` logos, `rename.cs`, `verify-rename.mjs`) after full CI verification.
3. Complete PR 3 (`product.json` root relocation, `docs/`, `docs/capabilities/`, `CHANGELOG.md`, `crisbraatz/aspiready-b2b` repository alignment, Tailor 2.1.0 alignment, and Level 2 skill refresh).
4. Present the updated `README.md` to the user for explicit approval before removing `.tailor/session/` and committing PR 3.
5. After PR 3 merges to `main`, tag `v1.0.0` (which triggers `.github/workflows/release.yml` after full CI verification).

## Acceptance criteria

- **AC-1**: Given PR #36 on `main`, when built and tested in CI, all stack packages, container images, and actions use the latest verified stable/LTS versions (respecting `.NET 10 LTS` via Dependabot ignores), each EF Core context has a single clean `Initial` migration, and unused assets are removed.
- **AC-2**: Given PR #38 and PR 3's root `product.json`, when building Core and Angular, page titles, `index.html`, 3-language `.resx` e-mails, and TOTP issuer defaults derive from `product.json`, and `brand/` holds only standard brand image assets (passing Tailor `check-brand.sh`).
- **AC-3**: Given an adopter running `dotnet run rename.cs "<Product Name>"` on a fresh clone, when the rename finishes and fast verification passes, the script renames all identifiers/paths/cookies/keys/logos/local domains and deletes itself, its README section, and `scripts/verify-rename.mjs`; if verification fails, it preserves itself and reports what failed.
- **AC-4**: Given PR 3, when inspecting `docs/` and `CHANGELOG.md`, adopter guides (`branding.md`, `building-features.md`, `configuration.md`, `upgrading.md`, `deploy.md`), `docs/capabilities/` guides (excluding the notes example), and Keep a Changelog `CHANGELOG.md` (`v1.0.0`) exist and are linked from `README.md`.
- **AC-5**: Given `.github/workflows/ci.yml` in PR 3, when a version tag is pushed or `workflow_dispatch` is triggered, the full test tier runs; regular PRs and branch pushes run the fast/affected tiers.
- **AC-6**: Given `.tailor/` aligned to Tailor `v2.1.0`, when running `check-context-budget.sh project .tailor/project.md` and `check-brand.sh`, both pass with 0 errors, `.tailor/project.md` is `<= 12 KB` with a 3-column `## History` table (`<= 20` rows), open post-`v1.0.0` items live in `.tailor/backlog.md`, duplicate `orval`/`orval-official` is consolidated, and all Level 2 skills carry accurate versions and `## References`.
- **AC-7**: Given the updated `README.md`, the user reviews and explicitly approves it before PR 3 is committed.

## Verification

| Criterion | Method | Evidence | Verdict |
|---|---|---|---|
| AC-1 | automated (CI) | PR #36 (`b14bb1f`) merged to `main` with required `verify` check passing across backend, contract drift, frontend, E2E, backup, proxy, OSV-Scanner, and gitleaks | passed |
| AC-2 | automated (CI + script) | PR #38 (`24b496b`) merged to `main` with `ProductIdentityTests`, `product-name.spec.ts`, and `brand:check`; root `product.json` verified by Tailor `check-brand.sh` | passed |
| AC-3 | automated (CI) | PR #38 (`24b496b`) merged with `scripts/verify-rename.mjs` passing end-to-end on an isolated repository copy | passed |
| AC-4 | automated + review | `docs/` guides, 13 `docs/capabilities/` guides, and `CHANGELOG.md` verified by independent reviews (0 broken links/anchors) and `.github/test_release.py` (4/4) + `.github/check_release.py` | passed |
| AC-5 | review + CI | Confirmed `.github/workflows/ci.yml` + `scripts/test-tiers.mjs` run `full` only on `v*` tags and `workflow_dispatch`, updated release guard to `crisbraatz/aspiready-b2b`, and documented optional `schedule:` in `README.md` | passed |
| AC-6 | automated | `check-context-budget.sh project .tailor/project.md` passed (`<= 12 KB`, 18 history rows); `check-brand.sh` and `check-readme.sh` passed; Level 2 skills consolidated and refreshed from official docs | passed |
| AC-7 | manual approval | `README.md` reviewed by user, updated per feedback (removed "Not a fit" comparison, aligned to `crisbraatz/aspiready-b2b`), and verified before PR 3 commit | passed |

## Threats and mitigations

- **Rename script path/shell injection**: `rename.cs` validates the requested product name, operates strictly within the repository root using structured .NET file/process APIs (no shell interpolation), and preserves state with clear diagnostics on failure.
- **Accidental secret or personal-data leak in public docs/changelog**: documentation and `CHANGELOG.md` use placeholder domains/credentials only and never include personal e-mail addresses (private vulnerability reporting is enabled per `SECURITY.md`).
- **Stale supply-chain pins before `v1.0.0`**: all NuGet, npm, container image digests, and GitHub Action SHAs were refreshed and scanned with `osv-scanner 2.8.0` and `gitleaks 8.30.1`.

## Data changes

- `PlatformDatabase` migrations squashed into `20261217231705_Initial` (fresh database creation required for pre-`v1.0.0` local/E2E volumes).
- `OrganizationDatabase` migrations squashed into `20261217231713_Initial`.

## Affected modules

- `Directory.Packages.props`, `**/packages.lock.json`, `src/web/package.json`, `src/web/package-lock.json`, `.nvmrc`, `.github/dependabot.yml`
- `src/Aspiready.Core/Infrastructure/PlatformDatabase/Migrations/`, `src/Aspiready.Core/Infrastructure/OrganizationDatabase/Migrations/`
- `product.json`, `brand/`, `src/Aspiready.Core/Common/Branding/ProductIdentity.cs`, `src/web/scripts/sync-brand.mjs`, `src/web/src/app/core/brand/`
- `rename.cs`, `scripts/verify-rename.mjs`, `scripts/test-tiers.mjs`
- `README.md`, `CHANGELOG.md`, `docs/*.md`, `docs/capabilities/*.md`
- `.github/workflows/ci.yml`, `.github/workflows/deploy.yml`
- `.tailor/project.md`, `.tailor/backlog.md`, `.tailor/state.json`, `.tailor/exemplar.md`, `.tailor/design.md`, `.tailor/features/release-preparation.md`, `.tailor/skills/**`

## Accessibility checks to try manually

- Verify README light/dark `<picture>` brand logos render cleanly in both GitHub light and dark themes.
- Verify no page titles, landmarks, or localized `<html lang>` attributes regressed after `ProductIdentity` / `sync-brand.mjs` integration.
