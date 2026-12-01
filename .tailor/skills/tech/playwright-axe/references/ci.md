# CI with GitHub Actions

Sources: https://playwright.dev/docs/ci-intro, https://playwright.dev/docs/test-sharding, https://playwright.dev/docs/best-practices

## Documented basics

- Workflow runs on push and pull request to the main branch; one job on `ubuntu-latest` (best practice: run on Linux, every commit and PR).
- Steps: `actions/checkout@v6`, `actions/setup-node@v6` (`node-version: lts/*`), `npm ci`, `npx playwright install --with-deps` (install only the needed browser: `... install --with-deps chromium`), `npx playwright test`, upload report with `actions/upload-artifact@v5` under `if: ${{ !cancelled() }}`.
- The guide sets `globalTimeout` (one hour) in the config so reports are produced when a run times out.
- Playwright 1.65 dropped Node.js 20 support: use Node 22 or newer (`lts/*` today).
- Sharding: `--shard=x/y`; works on parallel-capable tests; by default by file, `fullyParallel: true` splits by test. Use the `blob` reporter on CI and merge with `npx playwright merge-reports --reporter html ./all-blob-reports`.

## Workflow for this project

The stack (Caddy HTTPS + API + DB) must be up before tests. How it starts (Aspire/Docker Compose) is project specific **(uncertain)**; the step below is a placeholder.

```yaml
name: e2e
on:
  pull_request:
    branches: [main]
  push:
    branches: [main]

jobs:
  e2e:
    runs-on: ubuntu-latest
    timeout-minutes: 45
    strategy:
      fail-fast: false
      matrix:
        shardIndex: [1, 2, 3, 4]
        shardTotal: [4]
    steps:
      - uses: actions/checkout@v6
      - uses: actions/setup-node@v6
        with:
          node-version: lts/*
      - run: npm ci
      - run: npx playwright install --with-deps chromium

      - name: Start the stack
        run: ./scripts/e2e-stack-up.sh        # placeholder: Aspire/Docker; must wait for https://localhost to answer
      - name: Trust the Caddy local CA
        run: ./scripts/e2e-trust-ca.sh        # placeholder; or set E2E_IGNORE_HTTPS_ERRORS=1 below

      - name: Run Playwright
        working-directory: e2e
        env:
          E2E_BASE_URL: https://localhost
          E2E_TOTP_SECRET: ${{ secrets.E2E_TOTP_SECRET }}
          E2E_USER_EMAIL: e2e-shard-${{ matrix.shardIndex }}@example.test
        run: npx playwright test --shard=${{ matrix.shardIndex }}/${{ matrix.shardTotal }}

      - name: Upload blob report
        if: ${{ !cancelled() }}
        uses: actions/upload-artifact@v5
        with:
          name: blob-report-${{ matrix.shardIndex }}
          path: e2e/blob-report
          retention-days: 1

      - name: Stack logs on failure
        if: ${{ failure() }}
        run: ./scripts/e2e-stack-logs.sh

  merge-reports:
    if: ${{ !cancelled() }}
    needs: [e2e]
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v6
      - uses: actions/setup-node@v6
        with:
          node-version: lts/*
      - run: npm ci
      - uses: actions/download-artifact@v5
        with:
          path: all-blob-reports
          pattern: blob-report-*
          merge-multiple: true
      - run: npx playwright merge-reports --reporter html ./all-blob-reports
      - uses: actions/upload-artifact@v5
        with:
          name: html-report--attempt-${{ github.run_attempt }}
          path: playwright-report
          retention-days: 14
```

Notes:
- Action versions are those in the official pages read; re-check when the guide changes.
- Each shard runs the `setup` project (it is a dependency), so each shard signs up its own user: give every shard a distinct email (shown above) or make sign-up idempotent. Shards run against the same shared stack, so test data must not collide **(project decision)**.
- Keep secrets (TOTP test secret) in repository secrets; secrets are unavailable to workflows from forked pull requests (the guide notes this for its Azure example).
- Set `E2E_BASE_URL` to the origin the stack serves; the Playwright container/host must resolve it. WebAuthn's RP ID must match that host.
- Traces: `on-first-retry` with `retries: 2` on CI; open the trace from the merged HTML report.
- Run the visual sweep and the full locale x scheme matrix on a schedule or on demand to keep PR time short (project decision).
- Docker image option: Playwright publishes images that include browsers and Node (1.65 notes Node 26 in images); the tag naming was not read: **(uncertain)**.
