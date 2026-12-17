import { expect, type Locator, type Page } from '@playwright/test';

export const generalRateLimitSeconds = 60;

export function generalRateLimitNotice(page: Page): Locator {
  return page.locator('app-general-rate-limit-notice');
}

export async function mockGeneralRateLimit(
  page: Page,
  pattern: string,
  method: 'GET' | 'POST' = 'GET',
  onRequest?: () => void,
): Promise<void> {
  await page.route(pattern, async (route) => {
    if (route.request().method() !== method) {
      await route.continue();

      return;
    }

    onRequest?.();
    await route.fulfill({
      status: 429,
      contentType: 'application/problem+json',
      headers: { 'Retry-After': String(generalRateLimitSeconds) },
      body: JSON.stringify({ status: 429, code: 'rateLimit.general' }),
    });
  });
}

export async function expectGeneralRateLimitNotice(page: Page, text: string): Promise<Locator> {
  const notice = generalRateLimitNotice(page);

  await expect(notice).toHaveCount(1);
  await expect(notice).toHaveAttribute('aria-live', 'polite');
  await expect(notice).toContainText(text);
  await expect(notice.locator('time')).toHaveText(/^0?[01]:\d\d$/u);

  return notice;
}
