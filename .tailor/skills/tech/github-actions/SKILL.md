---
name: github-actions
description: Use when writing or changing GitHub Actions workflows (.github/workflows) for the project's CI (format check, build with warnings as errors, tests with Testcontainers, Angular lint/test/build for en/pt-BR/es, Playwright, OpenAPI diff, OSV-Scanner, gitleaks) and deploy (publish to ghcr.io, SSH to the VPS, docker compose, optional staging switched by a repository variable, production environment approval) - workflow syntax, needs, matrix, built-in caches, least-privilege permissions, SHA pinning, secrets, concurrency, artifacts and reusable workflows.
---

# GitHub Actions

Sources: see SOURCE.md. Depth in `references/` (`ci-workflow.md`, `deploy-workflow.md`, `security.md`).

## Rules

1. Every workflow starts with a top-level `permissions: contents: read`; a job adds only what it needs (`packages: write` for GHCR push). Once any scope is listed, all unlisted scopes become `none`.
2. Third-party actions are pinned to a full-length commit SHA with the version in a trailing comment (`uses: owner/action@<40-hex-sha> # v4.2.0`). Verify the SHA belongs to the original repository, not a fork. Keep them fresh with Dependabot version updates for `github-actions`. Official `actions/*` are also pinned by SHA in this project (docs allow tags only for creators you trust).
3. Use the current major of each official action and re-check at every change: verified on 2026-12-18 — `actions/checkout@v7`, `actions/setup-dotnet@v6`, `actions/setup-node@v7` (`v7.2.0` adds `allow-alpha`, avoids manifest API rate limits, excludes pre-releases for `latest`/`current`/`node`, and fixes GitHub vs. mirror token routing), `actions/upload-artifact@v7`, `actions/download-artifact@v8`, `docker/login-action@v4`, and `osv-scanner` `v2.8.0` (OSV-SCALIBR v2 architecture with PR/SARIF scanning). Because SHAs cannot be derived from docs, write `<full-sha>` placeholders only in drafts and resolve them with `gh api repos/OWNER/REPO/commits/TAG --jq .sha` before committing.
4. Never put untrusted context (`github.head_ref`, PR title, branch names) directly in `run:`. Assign to an `env:` variable and quote it in the script.
5. Secrets: only through the `secrets` context into `env:` or `with:`; never echo, never pass on a command line, never in `if:` directly (copy to job `env` first). Secrets are not passed to fork PRs (except `GITHUB_TOKEN`), nor automatically to reusable workflows. One secret per value (no JSON blobs). A leaked value in a log: delete the log and rotate.
6. Do not use `pull_request_target` or `workflow_run` with a checkout of untrusted PR code.
7. `timeout-minutes` on every job; `concurrency` on every workflow.
8. Toggles are repository variables (`vars.NAME`), not secrets. An unset variable is the empty string, so compare with `== 'true'`: "off by default" needs no setup.
9. `actions/checkout` with `persist-credentials: false` unless the job pushes.

## CI skeleton

```yaml
name: ci

on:
  pull_request:
  push:
    branches: [main]

permissions:
  contents: read

concurrency:
  group: ${{ github.workflow }}-${{ github.ref }}
  cancel-in-progress: ${{ github.event_name == 'pull_request' }}

jobs:
  format:
    runs-on: ubuntu-latest
    timeout-minutes: 10
    steps:
      - uses: actions/checkout@<full-sha> # v7
        with:
          persist-credentials: false
      - uses: actions/setup-dotnet@<full-sha> # v6
        with:
          global-json-file: global.json
          cache: true
          cache-dependency-path: "**/packages.lock.json"
      - run: dotnet restore --locked-mode
      - run: dotnet format --verify-no-changes --no-restore
```

Facts: `setup-dotnet` caching is off by default (`cache: true`), keys on `packages.lock.json` (the action errors if no lock file exists, so the project must commit lock files and restore with `--locked-mode`); `setup-node` takes `cache: npm` and `cache-dependency-path`, default lock files `package-lock.json` / `npm-shrinkwrap.json` / `yarn.lock`. `dotnet format` flags are not from these docs (UNVERIFIED here; see the dotnet skill).

## Jobs, needs, matrix

- `needs: job1` or `needs: [a, b]`: a failed or skipped dependency skips the dependent unless its `if:` says otherwise (`always()`).
- `if:` on a job is evaluated before the matrix expands.
- `strategy.matrix` with `include` / `exclude`, `fail-fast`, `max-parallel`. Use it for the Angular locales so one job builds and tests each:

```yaml
  web:
    runs-on: ubuntu-latest
    timeout-minutes: 20
    strategy:
      fail-fast: false
      matrix:
        locale: [en, pt-BR, es]
    steps:
      - run: npm run build -- --localize=false
        env:
          LOCALE: ${{ matrix.locale }}
```

(The build command is an illustration; use the Angular skills for the real i18n build.)
- Share build output between jobs with `upload-artifact` / `download-artifact`; artifacts from v4 on are immutable, a name can be uploaded once per run (`overwrite: true` replaces). Hidden files (paths starting with `.`) are skipped unless `include-hidden-files: true`. Set `retention-days` and `if-no-files-found: error`.
- Testcontainers works on `ubuntu-latest` because Docker is preinstalled there (not confirmed by the pages read: UNVERIFIED; the hosted runner image docs list it).
- Job outputs (1 MB per job, 50 MB per run) pass small values such as a version or digest.

## Deploy gating

```yaml
  deploy-staging:
    if: ${{ vars.STAGING_ENABLED == 'true' }}
    needs: [publish]
    environment: staging
    ...

  deploy-production:
    needs: [publish, deploy-staging]
    if: ${{ !cancelled() && needs.publish.result == 'success' && (needs.deploy-staging.result == 'success' || needs.deploy-staging.result == 'skipped') }}
    environment: production
    ...
```

- A job with `environment:` waits for that environment's protection rules (required reviewers up to 6, one approval is enough, optional prevent-self-review, wait timer, deployment branch restriction) before it starts and before it can read environment secrets and variables.
- The production reviewer rule is configured in repository settings, not in YAML. "Approval only when staging is on" cannot be expressed as a rule; the supported design is production always requires approval, and when staging is off the approver is simply the gate. If the product decision is "no approval when staging is off", use two environments (`production` with reviewers, `production-direct` without) selected by `environment: ${{ vars.STAGING_ENABLED == 'true' && 'production' || 'production-direct' }}` (environment accepts expressions per the syntax page; this exact design is UNVERIFIED).
- The `needs.<job>.result` value `skipped` is standard `needs` context behavior but was not on the pages read: UNVERIFIED.

## Reusable workflows

Define `on: workflow_call` (inputs typed boolean/number/string, secrets, outputs) and call at job level with `uses: ./.github/workflows/x.yml`, `with:`, `secrets:` (or `secrets: inherit`). Callers cannot use `GITHUB_ENV` to pass values; use outputs. Permissions can only be reduced by the called workflow. Up to 10 nesting levels and 50 reusable workflows per top-level file. Do not give caller and callee the same `concurrency.group` with `cancel-in-progress`. Use one for the deploy steps shared by staging and production.

## Checklist

- [ ] `permissions` least privilege at workflow and job level.
- [ ] Actions pinned by SHA with version comment; Dependabot for `github-actions`.
- [ ] Lock files committed; caches enabled through setup actions.
- [ ] `concurrency`, `timeout-minutes` set; deploy concurrency never cancels a running deploy (`cancel-in-progress: false`).
- [ ] No secret echoed; no untrusted input in `run:`.
- [ ] Staging off when `vars.STAGING_ENABLED` is not `'true'`.

## References

- [GitHub Actions — Workflow Syntax & Secure Use](https://docs.github.com/en/actions/reference/workflows-and-actions/workflow-syntax) — Version: living documentation — Verified: 2026-12-01
- [GitHub Actions — Reusable Workflows & Environments](https://docs.github.com/en/actions/reference/workflows-and-actions/reusing-workflow-configurations) — Version: living documentation — Verified: 2026-12-01
- [actions/setup-node Releases (v7.2.0)](https://github.com/actions/setup-node/releases) — Version: v7.2.0 — Verified: 2026-12-18
- [google/osv-scanner & osv-scanner-action (v2.8.0)](https://github.com/google/osv-scanner) — Version: v2.8.0 — Verified: 2026-12-18
