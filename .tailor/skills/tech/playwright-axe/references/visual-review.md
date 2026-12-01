# Visual review screenshots

Sources: https://playwright.dev/docs/test-snapshots, https://playwright.dev/docs/api/class-pageassertions, https://playwright.dev/docs/test-use-options

Purpose: produce images for a human or agent to look at (design review, light/dark, responsive). This is not a regression gate.

## Sweep spec

```ts
// e2e/visual/review.spec.ts
import { test, expect } from '@playwright/test';

const widths = [390, 768, 1024, 1440];
const pages = [
  { name: 'home', path: '/' },
  { name: 'dashboard', path: '/dashboard' },
];

test.describe('visual review', () => {
  for (const { name, path } of pages) {
    for (const width of widths) {
      test(`${name} @${width}`, async ({ page }, testInfo) => {
        const prefix = testInfo.project.metadata.prefix as string;       // en | pt-BR | es
        const scheme = testInfo.project.use.colorScheme ?? 'light';
        await page.setViewportSize({ width, height: 900 });
        await page.goto(`/${prefix}${path}`);
        await expect(page.getByRole('heading', { level: 1 })).toBeVisible();
        await page.mouse.move(-1, -1);                                     // clear hover (documented tip)
        await page.screenshot({
          path: `output/screenshots/${prefix}/${scheme}/${name}-${width}.png`,
          fullPage: true,
          animations: 'disabled',
        });
      });
    }
  }
});
```

- `page.screenshot({ path, fullPage, animations })`: options confirmed for `toHaveScreenshot` in the docs read (`fullPage` default false, `animations: 'disabled'` default, `caret`, `mask`, `scale`); for `page.screenshot` itself they are standard API **(uncertain: Page screenshot reference not read)**.
- Run through projects that include `visual/` in their `testMatch` (e.g. a `visual-*` project set reusing locale/colorScheme), not in the default functional run. Example: `npx playwright test --project=visual-en-dark`.
- Output folder `e2e/output/screenshots/<locale>/<scheme>/` is gitignored. `outputDir` (test-results) is cleaned each run, so keep screenshots outside it.
- Mask volatile content (dates, avatars) with `mask: [locator]` in `toHaveScreenshot`; for plain screenshots wait for data via assertions first.
- Review checklist: no horizontal scroll at 390; text not truncated in `pt-BR`/`es` (longer strings); contrast and focus visible in dark; layout shifts at breakpoints 768/1024.

## toHaveScreenshot (only if adopted)

- `await expect(page).toHaveScreenshot('name.png', { fullPage: true, maxDiffPixels: 100 })`; first run writes the baseline; update with `npx playwright test --update-snapshots`.
- Snapshot names include project name and platform; docs warn rendering varies with host OS, settings, hardware and headless mode, so generate and compare baselines in the same environment (the CI Docker/Linux runner) and commit the `-snapshots` folders after review.
- `threshold` default 0.2, `maxDiffPixels` unset by default; `stylePath` hides volatile elements.
- Adoption is a project decision; without it, do not add baselines.
