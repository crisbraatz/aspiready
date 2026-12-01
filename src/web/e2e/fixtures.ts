import AxeBuilder from '@axe-core/playwright';
import { expect, test as base } from '@playwright/test';

const wcagTags = ['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa'];

export const test = base.extend<{ accessibilityScan: undefined }>({
  accessibilityScan: [
    async ({ page }, use) => {
      await use(undefined);
      if (page.url() === 'about:blank') {
        return;
      }
      const results = await new AxeBuilder({ page }).withTags(wcagTags).analyze();
      expect(results.violations).toEqual([]);
    },
    { auto: true },
  ],
});

export { expect };
