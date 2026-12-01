# Accessibility testing with axe

Sources: https://playwright.dev/docs/accessibility-testing, https://github.com/dequelabs/axe-core-npm/blob/develop/packages/playwright/README.md (also published on npm as `@axe-core/playwright`, Deque Systems). The npm page returned 403 to the fetcher; the GitHub README is the same package.

## Facts

- Install: `npm install --save-dev @axe-core/playwright` (needs `playwright`/`@playwright/test` present). Dependency change: ask for approval.
- Constructor: `new AxeBuilder({ page })`. Methods: `analyze()`, `include(selector)`, `exclude(selector)`, `withTags(tags)`, `withRules(rules)`, `disableRules(rules)`, `options(runOptions)`, `setLegacyMode()`.
- `include`/`exclude` take one selector per call (chain calls); arrays of multiple selectors are not supported.
- `options()` overrides other configuration including `withRules` and `withTags`: do not combine casually.
- `setLegacyMode()` is a last resort (disables cross-origin frame testing).
- axe injects into all frames automatically.
- Versioning: package major.minor follows the bundled axe-core; not SemVer. Pin the version (`4.14.x`).
- The scan sees only the current page state. Interact, wait for the target, then scan.
- `exclude()` also skips descendants and every rule for them; use sparingly. Do not snapshot the whole `violations` array (HTML snippets change); snapshot rule ids + targets if snapshotting.
- Playwright removed `page.accessibility` in 1.57 and points to axe.

## Tags (WCAG 2.2 AA)

```ts
export const WCAG_TAGS = ['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa'];
```
The Playwright guide documents the first four. `wcag22aa` is an axe-core tag for WCAG 2.2 AA rules (e.g. target size); it is not in the pages read: **(uncertain)** confirm against axe-core 4.14 docs (https://www.deque.com/axe/core-documentation/api-documentation/) before relying on it. An unknown tag matches no rules rather than failing loudly **(uncertain)**, so verify that at least the expected rule set runs (inspect `results.passes`/`results.applicable` once).
`best-practice` rules are outside the WCAG tags: add the `best-practice` tag deliberately, not by default.

## Shared fixture

```ts
// e2e/fixtures/test.ts
import { test as base, expect } from '@playwright/test';
import AxeBuilder from '@axe-core/playwright';
import type { Result } from 'axe-core';

const WCAG_TAGS = ['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa'];

type Fixtures = {
  makeAxeBuilder: () => AxeBuilder;
  expectNoA11yViolations: (label: string, scope?: string) => Promise<void>;
};

function format(violations: Result[]): string {
  return violations
    .map((v) => [
      `[${v.impact ?? 'n/a'}] ${v.id}: ${v.help}`,
      `  ${v.helpUrl}`,
      ...v.nodes.map((n) => `  - ${n.target.join(' ')}\n    ${n.failureSummary?.split('\n').join('\n    ')}`),
    ].join('\n'))
    .join('\n\n');
}

export const test = base.extend<Fixtures>({
  makeAxeBuilder: async ({ page }, use) => {
    await use(() => new AxeBuilder({ page }).withTags(WCAG_TAGS)); // no exclusions by default
  },
  expectNoA11yViolations: async ({ makeAxeBuilder }, use, testInfo) => {
    await use(async (label, scope) => {
      const builder = makeAxeBuilder();
      if (scope) builder.include(scope);
      const results = await builder.analyze();
      await testInfo.attach(`axe-${label}`, {
        body: JSON.stringify(results, null, 2),
        contentType: 'application/json',
      });
      expect(results.violations, format(results.violations)).toEqual([]);
    });
  },
});
export { expect };
```
`axe-core` types come with the `@axe-core/playwright` dependency tree (it depends on axe-core); importing `type { Result } from 'axe-core'` should resolve **(uncertain)**; if not, use `AxeResults['violations'][number]` from `axe-core` via the builder's return type.

`testInfo.attach` with the JSON results (guide-documented) keeps full detail (passes, incomplete) in the HTML report while the assertion message stays readable.

## Spec pattern: scan after each navigation or state change

```ts
import { test } from '../../fixtures/test';
import { expect } from '@playwright/test';

test.describe('a11y: dashboard', () => {
  test('page', async ({ page, expectNoA11yViolations }) => {
    await page.goto('/en/dashboard');
    await expect(page.getByRole('heading', { level: 1 })).toBeVisible(); // page rendered
    await expectNoA11yViolations('dashboard');
  });

  test('account menu open', async ({ page, expectNoA11yViolations }) => {
    await page.goto('/en/dashboard');
    await page.getByRole('button', { name: 'Account menu' }).click();
    await expect(page.getByRole('menu')).toBeVisible();
    await expectNoA11yViolations('dashboard-menu');           // whole page with the overlay
  });
});
```
- Cover: every route, each dialog/menu/snackbar/expanded panel, form error states, empty and loaded states.
- Angular Material renders overlays in `.cdk-overlay-container`; scan the whole page (not `include('#panel')`) when an overlay is open.
- Runs in all six projects: contrast failures often appear in only one color scheme or locale.
- Fix the app. If a violation is a confirmed false positive, narrow the exception to one rule on one element and comment why; never exclude whole regions silently.
- Automated results are partial: complement with keyboard-only walkthroughs and a screen-reader pass (the guide recommends manual assessment, e.g. Accessibility Insights for Web).
