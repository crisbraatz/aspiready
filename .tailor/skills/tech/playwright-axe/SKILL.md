---
name: playwright-axe
description: Use when writing or running Playwright end-to-end tests (TypeScript, Playwright 1.66) for the Angular SPA against the real stack over HTTPS behind Caddy. Covers passkey sign-in with Playwright's virtual authenticator (browserContext.credentials) plus optional TOTP, setup projects with storageState, accessibility checks with @axe-core/playwright 4.14 (WCAG 2.2 AA), projects per locale (en, pt-BR, es) and color scheme (light, dark), full-page screenshots for visual review, and GitHub Actions CI with sharding. Not for Vitest unit tests.
---

# Playwright + axe-core (level 2 technology skill)

Generated from official docs (see `SOURCE.md`). Playwright 1.66.0, `@axe-core/playwright` 4.14.1.
Items marked **(uncertain)** are not confirmed by the official pages read; verify before relying on them.

## Scope and boundaries

- E2E tests live in the Angular project under `e2e/`. Vitest stays for unit tests; never import one runner in the other's files and never let `vitest` pick up `e2e/**` (exclude it) nor Playwright pick up `*.spec.ts` outside `e2e/` (`testDir: './e2e'`).
- Tests run against the **real stack** (Aspire/Docker: Caddy HTTPS, API, database). No mocking of our own backend. Only mock third parties we do not control (`page.route`), per Playwright best practices.
- Default browser is Chromium. Passkey tests use the Chromium-supported virtual authenticator (see below).
- Adding `@playwright/test` and `@axe-core/playwright` to `package.json` is a dependency change: ask for approval first. Versions: `@playwright/test@1.66.x`, `@axe-core/playwright@4.14.x` (its major.minor follows the bundled axe-core; patches never break).

## Layout

```
e2e/
  playwright.config.ts          # see references/configuration.md
  fixtures/
    test.ts                     # extended test: makeAxeBuilder, authenticated helpers
    totp.ts                     # RFC 6238 helper (Node crypto)
  setup/
    auth.setup.ts               # sign up / sign in once, save storageState
  specs/
    *.spec.ts                   # feature specs, auth reused via storageState
    a11y/*.a11y.spec.ts         # axe scans per page/state
  visual/
    review.spec.ts              # screenshot sweep (not part of default run)
  .auth/                        # gitignored: storageState json (secrets!)
  output/                       # gitignored: screenshots, reports
```

`.gitignore`: `e2e/.auth/`, `e2e/output/`, `test-results/`, `playwright-report/`, `blob-report/`. The auth guide says the state file can hold sensitive cookies/headers and must not be committed.

## Rules (prescriptive)

1. Locators in this order: `getByRole` (with `name`) > `getByLabel` > `getByText` (non-interactive) > `getByPlaceholder`/`getByAltText`/`getByTitle` > `getByTestId` > `page.locator(css)` as a last resort. Never XPath, never long CSS chains. Details: `references/locators.md`.
2. Web-first assertions only: `await expect(locator).toBeVisible()`. Never `waitForTimeout`, never `expect(await x.isVisible())`.
3. Each test is independent: own data, no ordering reliance. Reuse sign-in via a setup project, not by chaining tests.
4. Wait for the final URL or a signed-in element before saving state (cookies set during redirects must exist).
5. Locale and color scheme come from **projects**, not from per-test code. Locale also decides the URL prefix (`/en/`, `/pt-BR/`, `/es/`).
6. Assertions on visible text must come from the locale's own strings (a small `strings` map per locale) or from roles/test ids, never hard-coded English in non-English projects.
7. Every navigation to a new page or major UI state is followed by an axe scan in the a11y specs (`references/accessibility.md`). Exclude nothing by default; any `exclude`/`disableRules` needs a comment with a ticket reference.
8. Passkey ceremonies use the virtual authenticator; no test ever needs a human or hardware key.
9. Secrets (test TOTP secret, test account) come from environment variables or the seed file of the test environment, never from production, never logged.
10. Retries only in CI; trace `on-first-retry`; report with HTML locally and blob+HTML on CI.

## Minimal config skeleton

Full version in `references/configuration.md`.

```ts
import { defineConfig, devices } from '@playwright/test';

const baseURL = process.env.E2E_BASE_URL ?? 'https://localhost';

export default defineConfig({
  testDir: '.',
  fullyParallel: true,
  forbidOnly: !!process.env.CI,
  retries: process.env.CI ? 2 : 0,
  reporter: process.env.CI ? [['blob'], ['github']] : [['html', { open: 'never' }], ['list']],
  outputDir: 'output/test-results',
  use: { baseURL, trace: 'on-first-retry' },
  projects: [
    { name: 'setup', testMatch: /.*\.setup\.ts/ },
    // one project per locale x color scheme, generated (see configuration.md)
  ],
});
```

## Sign-in in tests (summary)

Preferred (Playwright 1.61+, native, documented): `browserContext.credentials` virtual authenticator.

```ts
// before the page first touches navigator.credentials
await context.credentials.install();
// ... drive the app's "Create passkey" UI; the page's navigator.credentials.create()/get() are answered.
const [passkey] = await context.credentials.get({ rpId: 'localhost' });
await context.storageState({ path: authFile, credentials: true }); // 1.62+: passkeys stored in the state
```

Fallback (Chromium only, lower level): CDP `WebAuthn` domain through `context.newCDPSession(page)`.
Both, plus the TOTP helper and the setup project, are in `references/passkeys-webauthn.md`.

User verification is required by the app: the virtual authenticator must report user verification as performed. With the native API this is built in **(uncertain: the Credentials page does not state UV behavior; verify with the first sign-in test)**. With CDP set `hasUserVerification: true, isUserVerified: true`.

## Accessibility (summary)

```ts
import AxeBuilder from '@axe-core/playwright';

const results = await new AxeBuilder({ page })
  .withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa'])
  .analyze();
expect(results.violations).toEqual([]);
```

- `AxeBuilder` is the default export in Playwright's guide; the README also shows a named export `{ AxeBuilder }`. Use the default import as the Playwright guide does.
- Scan the page in its current state: open menus, dialogs and expanded panels first, wait for them (web-first assertion), then scan. `include('#panel')` narrows a scan.
- Automated scanning finds only some issues. Keep manual checks (keyboard, screen reader) in the review checklist.
- Run the a11y specs in every locale and both color schemes (contrast differs by scheme).
- `wcag22aa` tag **(uncertain)**: the Playwright guide lists only `wcag2a`, `wcag2aa`, `wcag21a`, `wcag21aa`; `wcag22aa` is an axe-core tag (verify it exists in the bundled axe-core 4.14 with a deliberate failing page or the axe-core rule docs).

Details and a readable failure reporter: `references/accessibility.md`.

## Visual review (summary)

A dedicated spec writes full-page PNGs for widths 390, 768, 1024, 1440 in light and dark under `e2e/output/screenshots/<locale>/<scheme>/<page>-<width>.png` for human/agent review. `toHaveScreenshot` baselines are **not** adopted by default (OS-dependent rendering). See `references/visual-review.md`.

## HTTPS and the Caddy local CA

- `ignoreHTTPSErrors` exists (`use`, default `false`, since 1.10) and is the only certificate option the docs document for server certificates. The docs say nothing about trusting a custom CA.
- Preferred: trust the Caddy local root CA in the OS/NSS trust store of the machine or CI runner so Chromium accepts `https://localhost` without flags. How Chromium reads the trust store is outside Playwright's docs **(uncertain)**.
- Fallback: `ignoreHTTPSErrors: true` only for the local/CI test environment, behind an env flag, never as the silent default. Details: `references/configuration.md`.
- WebAuthn needs a secure context: `https://localhost` (or a trusted host) is fine; the RP ID must match the host the SPA uses.

## CI (summary)

GitHub Actions: `actions/checkout@v7`, `actions/setup-node@v7`, `npm ci`, `npx playwright install --with-deps chromium`, start the stack, run `npx playwright test --shard=i/n`, upload blob reports with `actions/upload-artifact@v7`, merge with `npx playwright merge-reports --reporter html`. Sharding requires parallelizable tests; keep `fullyParallel: true`. Setup projects run in every shard (they are dependencies), so keep sign-up idempotent per shard. See `references/ci.md`.

## Playwright 1.66 additions

- **Conditional retry rules**: `retries` accepts an array of rules with regex conditions (e.g. `[{ count: 1 }, { count: 3, condition: /Target crashed|worker process exited unexpectedly/ }]`).
- **Deferred retry strategy**: `retryStrategy: 'deferred'` queues failed tests to run after the first pass of the suite finishes, utilizing idle workers without delaying the initial pass.
- **Project-specific `webServer`**: `testProject.webServer` starts a server only when that project (or a dependent project) is selected.
- **Native Chromium MP4 screencasts**: `page.screencast.start()` records AV1 directly to `.mp4` without external FFmpeg.

## Debugging

- Failed in CI: download the HTML report artifact, open the trace (`on-first-retry`), not just screenshots.
- Locally: `npx playwright test --ui`, `--debug`, or `--trace on`. UI mode skips the `setup` project by default: enable it in the filters when the session expired.
- Never fix flakiness with fixed waits or higher timeouts; fix the locator or the assertion.

## References

- [Playwright Documentation & Release Notes](https://playwright.dev/docs/release-notes) — Version: Playwright 1.66.0 — Verified: 2026-12-18
- [Playwright Accessibility Testing & Configuration](https://playwright.dev/docs/accessibility-testing) — Version: Playwright 1.66.0 — Verified: 2026-12-18
- [@axe-core/playwright (Deque Systems)](https://github.com/dequelabs/axe-core-npm/blob/develop/packages/playwright/README.md) — Version: 4.14.1 — Verified: 2026-12-01
- [Chrome DevTools Protocol — WebAuthn Domain](https://chromedevtools.github.io/devtools-protocol/tot/WebAuthn/) — Version: living standard — Verified: 2026-12-01
- Local references: `references/configuration.md`, `references/passkeys-webauthn.md`, `references/locators.md`, `references/accessibility.md`, `references/visual-review.md`, `references/ci.md`, `SOURCE.md`.
