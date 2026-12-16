import { type Locator, type Page } from '@playwright/test';

import { expect, test } from '../fixtures';
import { landingStrings } from '../support/landing-strings';
import { shellStrings } from '../support/shell-strings';
import { type AppLocale, appLocales, strings } from '../support/strings';

const sizes = [
  { name: '390', width: 390, height: 844 },
  { name: '768', width: 768, height: 1024 },
  { name: '1024', width: 1024, height: 768 },
  { name: '1440', width: 1440, height: 900 },
  { name: '1440 short', width: 1440, height: 700 },
] as const;

const createAccountPattern = /create account|criar conta|crear cuenta/iu;

async function openLanding(page: Page, appLocale: AppLocale): Promise<void> {
  await page.goto(`/${appLocale}/`);
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible();
}

async function overflow(page: Page): Promise<{ vertical: number; horizontal: number }> {
  return page.evaluate(() => ({
    vertical: document.documentElement.scrollHeight - window.innerHeight,
    horizontal: document.documentElement.scrollWidth - window.innerWidth,
  }));
}

function heroAction(page: Page, appLocale: AppLocale): Locator {
  return page
    .getByRole('main')
    .getByRole('link', { name: landingStrings[appLocale].signIn, exact: true });
}

async function expectInsideViewport(page: Page, target: Locator): Promise<void> {
  const box = await target.boundingBox();
  const viewport = page.viewportSize();

  expect(box).not.toBeNull();
  expect(viewport).not.toBeNull();
  expect((box?.y ?? 0) + (box?.height ?? 0)).toBeLessThanOrEqual(viewport?.height ?? 0);
  expect((box?.x ?? 0) + (box?.width ?? 0)).toBeLessThanOrEqual(viewport?.width ?? 0);
}

test.describe('landing page', () => {
  test('is exactly one viewport with Sign in as the only primary action', async ({
    page,
    appLocale,
  }) => {
    const copy = landingStrings[appLocale];

    await openLanding(page, appLocale);
    await expect(page).toHaveTitle(copy.pageTitle);
    await expect(page.getByRole('heading', { level: 1, name: copy.headline })).toBeVisible();
    await expect(page.getByText(copy.invitationNote, { exact: true })).toBeVisible();

    for (const size of sizes) {
      await page.setViewportSize({ width: size.width, height: size.height });

      expect(await overflow(page), `no scroll at ${size.name}`).toEqual({
        vertical: 0,
        horizontal: 0,
      });
      await expectInsideViewport(page, heroAction(page, appLocale));
      await expectInsideViewport(page, page.getByText(copy.invitationNote, { exact: true }));
    }

    await expect(page.getByRole('main').getByRole('link')).toHaveCount(1);
    await expect(page.getByRole('main').getByRole('button')).toHaveCount(0);
    await expect(heroAction(page, appLocale)).toBeVisible();
    await expect(page.getByText(createAccountPattern)).toHaveCount(0);
    await expect(page.getByRole('link', { name: createAccountPattern })).toHaveCount(0);
  });

  test('keeps the Ready Peak decorative and the page free of a second primary action', async ({
    page,
    appLocale,
  }) => {
    await openLanding(page, appLocale);

    await expect(page.locator('app-ready-peak')).toHaveAttribute('aria-hidden', 'true');
    await expect(page.getByRole('main')).toHaveCount(1);
  });

  test('offers language and appearance in the top bar from 768 px', async ({ page, appLocale }) => {
    const shell = shellStrings[appLocale];
    const copy = landingStrings[appLocale];
    const header = page.getByRole('banner');

    await page.setViewportSize({ width: 1440, height: 900 });
    await openLanding(page, appLocale);

    await expect(
      header.getByRole('button', { name: shell.languageButton(strings[appLocale].languageName) }),
    ).toBeVisible();
    await expect(header.getByRole('link', { name: copy.signIn, exact: true })).toBeVisible();
    await expect(page.getByRole('button', { name: copy.openMenu })).toBeHidden();

    const toggle = header.getByRole('button', {
      name: shell.appearanceLabel(shell.appearanceSystem, shell.appearanceLight),
    });

    await toggle.click();
    await expect(
      header.getByRole('button', {
        name: shell.appearanceLabel(shell.appearanceLight, shell.appearanceDark),
      }),
    ).toBeVisible();
    await expect
      .poll(() => page.evaluate(() => document.documentElement.style.colorScheme))
      .toBe('light');
  });

  test('switches the language from the top bar menu', async ({
    page,
    appLocale,
    isMobile,
    colorScheme,
  }) => {
    test.skip(
      isMobile || colorScheme !== 'light',
      'The language switch is checked once per locale.',
    );
    const target = appLocales.find((locale) => locale !== appLocale) ?? 'en';
    const shell = shellStrings[appLocale];

    await page.setViewportSize({ width: 1440, height: 900 });
    await openLanding(page, appLocale);
    await page
      .getByRole('banner')
      .getByRole('button', { name: shell.languageButton(strings[appLocale].languageName) })
      .click();
    await page.getByRole('menuitemradio', { name: strings[target].languageName }).click();

    await expect(page).toHaveURL(new RegExp(`/${target}/$`, 'u'));
    await expect(
      page.getByRole('heading', { level: 1, name: landingStrings[target].headline }),
    ).toBeVisible();
    await expect(page).toHaveTitle(landingStrings[target].pageTitle);
  });

  test('opens Sign in from the hero and from the top bar', async ({ page, appLocale, account }) => {
    const copy = landingStrings[appLocale];

    await page.setViewportSize({ width: 1440, height: 900 });
    await openLanding(page, appLocale);
    await heroAction(page, appLocale).click();
    await expect(page).toHaveURL(new RegExp(`/${appLocale}/sign-in$`, 'u'));
    await expect(page.getByRole('heading', { name: account.signInTitle })).toBeVisible();

    await page.goBack();
    await expect(page.getByRole('heading', { level: 1, name: copy.headline })).toBeVisible();
    await page.getByRole('banner').getByRole('link', { name: copy.signIn, exact: true }).click();
    await expect(page).toHaveURL(new RegExp(`/${appLocale}/sign-in$`, 'u'));
  });

  test('keeps Sign in reachable when the content does not fit', async ({ page, appLocale }) => {
    await page.setViewportSize({ width: 640, height: 360 });
    await openLanding(page, appLocale);
    const signIn = heroAction(page, appLocale);

    await signIn.scrollIntoViewIfNeeded();
    await expect(signIn).toBeInViewport();
    expect(
      await page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth),
    ).toBe(0);
  });

  test.describe('menu sheet under 768 px', () => {
    test.beforeEach(async ({ page, appLocale }) => {
      await page.setViewportSize({ width: 390, height: 844 });
      await openLanding(page, appLocale);
    });

    test('hides the top bar actions and makes the hero action full width', async ({
      page,
      appLocale,
    }) => {
      const copy = landingStrings[appLocale];
      const hero = await heroAction(page, appLocale).boundingBox();

      await expect(page.getByRole('button', { name: copy.openMenu })).toBeVisible();
      await expect(
        page.getByRole('banner').getByRole('link', { name: copy.signIn, exact: true }),
      ).toBeHidden();
      expect(hero?.width ?? 0).toBeGreaterThan(340);
      expect(await overflow(page)).toEqual({ vertical: 0, horizontal: 0 });
    });

    test('never scrolls sideways with the menu sheet closed or open', async ({
      page,
      appLocale,
    }) => {
      const copy = landingStrings[appLocale];
      const scrollsSideways = (): Promise<boolean> =>
        page.evaluate(() => document.documentElement.scrollWidth !== window.innerWidth);

      expect(await scrollsSideways()).toBe(false);
      await page.getByRole('button', { name: copy.openMenu }).click();
      await expect(page.getByRole('dialog')).toBeVisible();
      expect(await scrollsSideways()).toBe(false);
    });

    test('traps focus, closes with Escape and gives focus back to the menu button', async ({
      page,
      appLocale,
    }) => {
      const copy = landingStrings[appLocale];
      const shell = shellStrings[appLocale];
      const menuButton = page.getByRole('button', { name: copy.openMenu });
      const sheet = page.getByRole('dialog');

      await menuButton.click();

      await expect(sheet).toBeVisible();
      await expect(sheet.getByRole('heading', { name: copy.menuTitle })).toBeVisible();
      await expect(sheet.getByRole('link', { name: copy.signIn, exact: true })).toBeVisible();
      await expect(
        sheet.getByRole('combobox', { name: strings[appLocale].languageLabel }),
      ).toBeVisible();
      await expect(
        sheet.getByRole('button', {
          name: shell.appearanceLabel(shell.appearanceSystem, shell.appearanceLight),
        }),
      ).toBeVisible();
      await expect(sheet.locator(':focus')).toHaveCount(1);

      for (let stop = 0; stop < 8; stop += 1) {
        await page.keyboard.press('Tab');
        await expect(sheet.locator(':focus')).toHaveCount(1);
      }

      await page.keyboard.press('Escape');
      await expect(sheet).toHaveCount(0);
      await expect(menuButton).toBeFocused();
    });

    test('closes with the Close button and goes to Sign in from the sheet', async ({
      page,
      appLocale,
      account,
    }) => {
      const copy = landingStrings[appLocale];
      const menuButton = page.getByRole('button', { name: copy.openMenu });
      const sheet = page.getByRole('dialog');

      await menuButton.click();
      await sheet.getByRole('button', { name: copy.closeMenu }).click();
      await expect(sheet).toHaveCount(0);
      await expect(menuButton).toBeFocused();

      await menuButton.click();
      await sheet.getByRole('link', { name: copy.signIn, exact: true }).click();
      await expect(page).toHaveURL(new RegExp(`/${appLocale}/sign-in$`, 'u'));
      await expect(page.getByRole('heading', { name: account.signInTitle })).toBeVisible();
    });
  });

  test.describe('Ready Peak motion', () => {
    test('strokes the check in once per page load', async ({ page, appLocale }) => {
      const peak = page.locator('app-ready-peak');
      const check = page.locator('.peak-check');

      await page.setViewportSize({ width: 1440, height: 900 });
      await openLanding(page, appLocale);

      await expect(peak).toHaveClass(/drawing/u);
      expect(await check.evaluate((element) => getComputedStyle(element).animationName)).toMatch(
        /peak-draw$/u,
      );
      expect(await check.evaluate((element) => getComputedStyle(element).animationDuration)).toBe(
        '0.9s',
      );

      await heroAction(page, appLocale).click();
      await expect(page).toHaveURL(new RegExp(`/${appLocale}/sign-in$`, 'u'));
      await page.goBack();
      await expect(page.getByRole('heading', { level: 1 })).toBeVisible();
      await expect(peak).not.toHaveClass(/drawing/u);
      expect(await check.evaluate((element) => getComputedStyle(element).animationName)).toBe(
        'none',
      );
    });

    test('shows the check drawn without animation under reduced motion', async ({
      page,
      appLocale,
    }) => {
      const check = page.locator('.peak-check');

      await page.emulateMedia({ reducedMotion: 'reduce' });
      await page.setViewportSize({ width: 1440, height: 900 });
      await openLanding(page, appLocale);

      const style = await check.evaluate((element) => {
        const computed = getComputedStyle(element);

        return {
          animationName: computed.animationName,
          dashoffset: computed.strokeDashoffset,
          drawing: element.closest('app-ready-peak')?.classList.contains('drawing') ?? false,
        };
      });

      expect(style.animationName).toBe('none');
      expect(Number.parseFloat(style.dashoffset)).toBe(0);
      await expect(check).toBeVisible();
    });
  });
});
