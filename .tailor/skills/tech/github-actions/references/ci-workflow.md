# CI workflow for this project

Sources:
- https://docs.github.com/en/actions/reference/workflows-and-actions/workflow-syntax
- https://docs.github.com/en/actions/how-tos/write-workflows/choose-what-workflows-do/run-job-variations
- https://github.com/actions/setup-dotnet
- https://github.com/actions/setup-node
- https://github.com/actions/upload-artifact
- https://github.com/actions/download-artifact
- https://github.com/actions/checkout

## Job layout (project design)

| Job | Purpose | Needs |
|---|---|---|
| `format` | `dotnet format --verify-no-changes`, `prettier --check` | none |
| `build-test` | restore `--locked-mode`, build with warnings as errors (`-warnaserror` or `TreatWarningsAsErrors` in props), unit tests, integration tests (Testcontainers) | none |
| `web` (matrix en, pt-BR, es) | `npm ci`, lint, unit tests, build per locale | none |
| `e2e` | Playwright against built app, upload report on failure | `build-test`, `web` |
| `openapi` | regenerate OpenAPI document and client, `git diff --exit-code` | `build-test` |
| `security` | OSV-Scanner on lock files, gitleaks on history | none |

Jobs without `needs` run in parallel. Gate the deploy workflow on all of them (branch protection required checks, or `needs` in a single workflow).

## Facts

- `setup-dotnet`: `dotnet-version` (exact, partial, band or `latest`, multi-line for several), `global-json-file` (action fails if missing; if both given, both installed), `cache: true`, `cache-dependency-path` (for lock files in subdirectories, e.g. `**/packages.lock.json`). With cache, only `global-packages` is restored; set `DisableImplicitNuGetFallbackFolder` if NU1403 appears; `NUGET_PACKAGES` controls the location.
- `setup-node`: `node-version` or `node-version-file`, `cache: npm`, `cache-dependency-path`; `package-manager-cache` (default true) enables automatic npm caching when `packageManager` / `devEngines.packageManager` is npm and no `cache` input is given.
- `checkout`: `fetch-depth` default 1 (use `0` for gitleaks history scans), `persist-credentials` default true.
- `upload-artifact`: inputs `name`, `path`, `retention-days` (1-90 unless repo allows more), `if-no-files-found` (`warn` default, `error`, `ignore`), `overwrite`, `include-hidden-files`.
- `download-artifact`: `name`, `path`, `pattern` (ignored when `name` set), `merge-multiple`.
- Matrix: `include` extends or adds combinations; `exclude` removes; `fail-fast` cancels the rest when one fails; `max-parallel` caps concurrency. `continue-on-error: ${{ matrix.experimental }}` keeps experimental legs from failing the run.

## UNVERIFIED (not on the pages read)

- Docker preinstalled on `ubuntu-latest` for Testcontainers (check the runner-images documentation).
- Playwright browser caching and `npx playwright install --with-deps` behavior.
- OSV-Scanner and gitleaks official actions, their versions and SHAs: take them from their own repositories (google/osv-scanner-action, gitleaks/gitleaks-action) and pin by SHA; gitleaks-action licensing for organizations should be checked in its README.
- `dotnet format` and `-warnaserror` usage (dotnet skill).

## Playwright / e2e hint

Upload the HTML report with `if: ${{ !cancelled() }}`, `if-no-files-found: ignore`, short retention (7 days).
