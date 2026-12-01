# Configuration

Sources: https://playwright.dev/docs/test-configuration, https://playwright.dev/docs/test-use-options, https://playwright.dev/docs/api/class-testoptions, https://playwright.dev/docs/auth, https://playwright.dev/docs/test-sharding

## Facts from the docs

- `use.baseURL` makes `page.goto('/en/')` relative.
- `retries: process.env.CI ? 2 : 0` and `trace: 'on-first-retry'` are the documented defaults pairing; traces are produced on the first retry of a failed test.
- `use.colorScheme`: `'light' | 'dark'` (emulates `prefers-color-scheme`; `null` resets to system; default `'light'`).
- `use.locale`: e.g. `en-GB`; affects `navigator.language`, `Accept-Language`, number/date formatting.
- `use.trace` values listed: `off`, `on`, `retain-on-failure`, `on-first-retry`, `retain-on-first-failure`, `retain-on-failure-and-retries`, `on-all-retries`.
- `use.screenshot`: `off`, `on`, `only-on-failure`.
- `outputDir` holds artifacts and is cleaned before each run (the auth guide says state not needed between runs can be written there).
- Reporters: `html`, `blob` (for sharding; default folder `blob-report`), plus `list`, `github` **(uncertain: `list` and `github` reporters exist in Playwright; their pages were not read here)**.
- Projects can `dependencies: ['setup']`; a project named `setup` with `testMatch: /.*\.setup\.ts/` is the documented pattern.

## playwright.config.ts (e2e/)

```ts
import { defineConfig, devices } from '@playwright/test';

const baseURL = process.env.E2E_BASE_URL ?? 'https://localhost';
const locales = [
  { locale: 'en-US', prefix: 'en' },
  { locale: 'pt-BR', prefix: 'pt-BR' },
  { locale: 'es', prefix: 'es' },
] as const;
const schemes = ['light', 'dark'] as const;

export default defineConfig({
  testDir: '.',
  fullyParallel: true,
  forbidOnly: !!process.env.CI,
  retries: process.env.CI ? 2 : 0,
  workers: process.env.CI ? 2 : undefined,
  reporter: process.env.CI
    ? [['blob'], ['github']]
    : [['html', { open: 'never' }], ['list']],
  outputDir: 'output/test-results',
  use: {
    baseURL,
    trace: 'on-first-retry',
    ignoreHTTPSErrors: process.env.E2E_IGNORE_HTTPS_ERRORS === '1', // fallback only
  },
  projects: [
    { name: 'setup', testMatch: /.*\.setup\.ts/ },
    ...locales.flatMap(({ locale, prefix }) =>
      schemes.map((colorScheme) => ({
        name: `${prefix}-${colorScheme}`,
        testMatch: /specs\/.*\.spec\.ts/,
        dependencies: ['setup'],
        metadata: { prefix },
        use: {
          ...devices['Desktop Chrome'],
          locale,
          colorScheme,
          storageState: '.auth/user.json',
        },
      })),
    ),
  ],
});
```

Notes:
- The locale prefix is read in tests from `test.info().project.metadata.prefix` (project `metadata` is a documented-in-API field **(uncertain: confirm in TestProject docs)**). A simpler alternative: a custom option fixture `localePrefix` with `test.extend` and `{ option: true }`, set in `use`.
- 3 locales x 2 schemes = 6 projects. For the full matrix run on CI nightly; for pull requests run `en-light` plus the a11y specs in all projects if time allows (decision for the project, not mandated by docs).
- The setup project logs in once (locale-independent: auth cookies are shared across `/en/`, `/pt-BR/`, `/es/` because same origin). If the session cookie path or the app stores locale-specific state, create one state per locale **(uncertain: depends on the app)**.
- `storageState` path is relative to the config file's working directory per Playwright's default resolution **(uncertain)**; run Playwright from `e2e/` or use `path.resolve(__dirname, '.auth/user.json')`.
- The visual-review spec (`visual/review.spec.ts`) is excluded from the project `testMatch` above and run with its own project or `--config` (see visual-review.md).
- Optional `webServer` (documented: `command`, `url`, `reuseExistingServer: !process.env.CI`) is for dev servers. Here the stack is started by Aspire/Docker before the run, so omit it.

## HTTPS: Caddy local CA vs ignoreHTTPSErrors

What the official docs support:
- `ignoreHTTPSErrors` (boolean, default `false`, added 1.10): "Whether to ignore HTTPS errors when sending network requests."
- `clientCertificates` (added 1.46) is **client** TLS authentication, unrelated to trusting a server CA.
- The pages read document **no** option for adding a custom CA to the browser trust store.

Recommendation:
1. Trust Caddy's root certificate in the machine trust store (developer machine; CI runner step) so no Playwright option is needed. How Chromium on Linux picks it up (NSS database) is not covered by Playwright docs: **(uncertain)**, verify locally; `NODE_EXTRA_CA_CERTS` affects Node processes (e.g. `request` fixture), not the browser **(uncertain: Node documentation, not read)**.
2. If trusting is impractical, set `E2E_IGNORE_HTTPS_ERRORS=1` for that environment only. Document why in the workflow file. Never commit `ignoreHTTPSErrors: true` unconditionally.
3. Do not weaken the app's own TLS or WebAuthn origin checks to make tests pass.

## Environment variables

| Variable | Meaning |
|---|---|
| `E2E_BASE_URL` | Origin of the stack, e.g. `https://localhost` |
| `E2E_IGNORE_HTTPS_ERRORS` | `1` to accept the local CA without trusting it |
| `E2E_TOTP_SECRET` | Base32 test-only TOTP secret (never real) |
| `CI` | Set by GitHub Actions; enables retries and blob reporter |
