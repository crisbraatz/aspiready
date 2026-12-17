# CI and test tiers

Delivered 2026-12-17 · `tailor-add-feature`

## Problem

CI on `main` had failed since 2026-12-02 for two reasons: `.gitignore` line 439 (`Icon`) had lost its two trailing `\r` characters (due to `.gitattributes`'s `* text=auto eol=lf`), causing Git on macOS to ignore `src/web/src/app/shared/icon/` so the frontend and E2E jobs could not build on GitHub; and the single serial `backend` job hit its 30-minute timeout while running all ~1,800 tests (~70 minutes). Full Playwright E2E ran 49 functional specs across 12 projects (2–4 hours), and Dependabot opened separate PRs per NuGet and npm package.

## Solution

1. Restore `.gitignore` line 439 to `Icon\r\r`, protect `.gitignore` from EOL normalization in `.gitattributes` (`.gitignore -text`), ignore `src/web/e2e/output/` and `src/web/e2e/.auth/`, and commit `src/web/src/app/shared/icon/`.
2. Tag all 7 previously untagged pure unit test classes with `[Trait("Category", "Unit")]` so `--filter-trait "Category=Unit"` executes all 480 unit tests, enforced by an automated self-test.
3. Introduce three test tiers controlled by a single configuration file (`scripts/test-tiers.config.json`) and a zero-dependency cross-platform Node ESM runner (`scripts/test-tiers.mjs`, verified by `scripts/test-tiers.test.mjs`):
   - **Fast**: backend format, Release build, 480 `Unit` tests, script self-tests, frontend Prettier, ESLint, Vitest, and localized Angular build.
   - **Affected**: maps changed paths since `main` (or explicit `--base`/`--files`) to 6 disjoint backend integration areas and 11 E2E areas; shared infrastructure triggers expand to parallel full-layer jobs; a smoke set (sign-in, shell, isolation) always runs for non-documentation changes; fails closed on invalid git refs.
   - **Full**: runs on version tags (`v*`) and manual `workflow_dispatch` (no default nightly schedule), sharding backend integration across 6 parallel area jobs and E2E across 5 parallel shards with merged HTML reports.
4. Route Playwright projects in `src/web/playwright.config.ts` so functional specs run on `en-light-desktop`, layout specs (`landing.spec.ts`, `app-shell.spec.ts`, `admin-shell.spec.ts`, `keyboard.spec.ts`) also run on `en-light-mobile`, `e2e/localization/copy-check.spec.ts` checks compiled `pt-BR` and `es` copy, `e2e/a11y/a11y.spec.ts` sweeps WCAG 2.2 AA across all 12 projects, and `@visual` runs across the 12-project matrix when `E2E_VISUAL=1`.
5. Derive every local runner timeout (`dotnet test --timeout`, Playwright `--global-timeout`) and CI `timeout-minutes` dynamically from `measuredMinutes` in `scripts/test-tiers.config.json`.
6. Group weekly Dependabot updates per ecosystem (`github-actions`, `nuget`, `npm`) in `.github/dependabot.yml` and document the local-`affected` / CI-`full` policy and optional schedule snippet in `README.md` and `AGENTS.md`.

## Flow

1. Locally before saving, run `node scripts/test-tiers.mjs affected` (or `fast` during inner-loop iteration).
2. In CI (`.github/workflows/ci.yml`), the `plan` job runs `node --test scripts/test-tiers.test.mjs` and `node scripts/test-tiers.mjs plan --github-output "$GITHUB_OUTPUT"`.
3. `backend_fast` and `frontend` run on every push/PR with timeouts from `plan` outputs.
4. `backend_integration` and `e2e` expand dynamically from `plan` JSON matrices, each job carrying its own derived `timeout-minutes`, test filter/specs, and shard.
5. `e2e_report` merges uploaded `playwright-blob-*` artifacts into a single HTML report.
6. `.github/workflows/deploy.yml` remains triggered by `workflow_run` on `ci` completion for `push` on `main`.

## Acceptance criteria

| # | Criterion | Verification |
|---|---|---|
| AC1 | `src/web/src/app/shared/icon/` is committed and `.gitignore` ignores only macOS `Icon\r`; CI on `main` is green on GitHub. | `scripts/test-tiers.test.mjs` (`gitignore` test); GitHub Actions `ci` run on `main` |
| AC2 | Three tiers exist (`fast`, `affected`, `full`) with the cross-platform affected-area script and the smoke set. | `scripts/test-tiers.mjs`; `scripts/test-tiers.config.json`; `scripts/test-tiers.test.mjs` |
| AC3 | Functional E2E runs in `en-light-desktop` (+ `en-light-mobile` for layout); 12 projects only for visual/a11y; `pt-BR` and `es` copy checks. | `src/web/playwright.config.ts`; `src/web/e2e/a11y/a11y.spec.ts`; `src/web/e2e/localization/copy-check.spec.ts` |
| AC4 | Each CI job timeout comes from the size of what it runs (per area or per shard), configured in one place; no full-tier job is cancelled for time. | `scripts/test-tiers.config.json`; `scripts/test-tiers.mjs`; `.github/workflows/ci.yml`; GitHub Actions `full` run |
| AC5 | `README.md` and `AGENTS.md` document the rule (affected locally, full in CI) and how to add a schedule. | `README.md`; `AGENTS.md` |
| AC6 | Dependabot grouped per ecosystem per week. | `.github/dependabot.yml` |

## Affected modules

- **Repository root**: `.gitattributes`, `.gitignore`, `README.md`, `AGENTS.md`.
- **Scripts**: `scripts/test-tiers.config.json`, `scripts/test-tiers.mjs`, `scripts/test-tiers.test.mjs`.
- **CI & Dependabot**: `.github/workflows/ci.yml`, `.github/dependabot.yml`.
- **Web**: `src/web/src/app/shared/icon/{icon.ts,icon.html,icon.spec.ts}`, `src/web/playwright.config.ts`, `src/web/e2e/a11y/a11y.spec.ts`, `src/web/e2e/localization/copy-check.spec.ts`.
- **Backend tests**: 7 unit test classes tagged with `[Trait("Category", "Unit")]`.

## Data changes

None.
