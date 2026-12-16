import { type Page } from '@playwright/test';

import { expect, test } from '../fixtures';
import { createInstallerAccount } from '../support/account-flow';
import { openPlatformFromAccountMenu } from '../support/platform-flow';
import { landingStrings } from '../support/landing-strings';
import { accountMenuButton, mainContent, shellOf } from '../support/shell-flow';

const focusableSelector =
  'a[href], button:not([disabled]), input:not([disabled]), select:not([disabled]), textarea:not([disabled]), [tabindex]:not([tabindex="-1"])';

async function firstFocusableName(page: Page): Promise<string> {
  return page.evaluate(
    (selector) => document.querySelector(selector)?.textContent.trim() ?? '',
    focusableSelector,
  );
}

async function focusedName(page: Page): Promise<string> {
  return page.evaluate(
    () =>
      document.activeElement?.getAttribute('aria-label') ??
      document.activeElement?.textContent.trim() ??
      '',
  );
}

async function tabNamesAfterSkipLink(
  page: Page,
  skipLabel: string,
  stops: number,
): Promise<string[]> {
  const names: string[] = [];

  await page.getByRole('link', { name: skipLabel }).focus();

  for (let stop = 0; stop < stops; stop += 1) {
    await page.keyboard.press('Tab');
    names.push(await focusedName(page));
  }

  return names;
}

async function expectSkipLinkMovesFocusToMain(page: Page, skipLabel: string): Promise<void> {
  const skipLink = page.getByRole('link', { name: skipLabel });

  expect(await firstFocusableName(page)).toBe(skipLabel);
  await skipLink.focus();
  await expect(skipLink).toBeFocused();

  const box = await skipLink.boundingBox();

  expect(box?.width ?? 0).toBeGreaterThan(40);
  expect(box?.height ?? 0).toBeGreaterThan(20);

  await page.keyboard.press('Enter');
  await expect(mainContent(page)).toBeFocused();
}

async function expectVisibleFocusRing(page: Page): Promise<void> {
  const ring = await page.evaluate(() => {
    const style = getComputedStyle(document.activeElement ?? document.body);

    return { outlineStyle: style.outlineStyle, outlineWidth: style.outlineWidth };
  });

  expect(ring.outlineStyle).not.toBe('none');
  expect(Number.parseFloat(ring.outlineWidth)).toBeGreaterThan(0);
}

test.describe('keyboard operation', () => {
  test('lets the landing page be crossed with the skip link first', async ({
    page,
    appLocale,
    isMobile,
  }) => {
    const shell = shellOf(appLocale);
    const copy = landingStrings[appLocale];

    await page.goto(`/${appLocale}/`);
    await expect(page.getByRole('heading', { level: 1 })).toBeVisible();

    await page.keyboard.press('Tab');
    await expect(page.getByRole('link', { name: shell.skipToContent })).toBeFocused();
    await expectVisibleFocusRing(page);
    await expectSkipLinkMovesFocusToMain(page, shell.skipToContent);

    await page.goto(`/${appLocale}/`);
    const names = await tabNamesAfterSkipLink(page, shell.skipToContent, 6);

    if (isMobile) {
      expect(names).toContain(copy.openMenu);
    } else {
      expect(names.some((name) => name.startsWith(shell.languageButton('').trim()))).toBe(true);
      expect(names).toContain(copy.signIn);
    }

    expect(names).toContain(copy.signIn);
  });

  test.describe('inside the shells', () => {
    test.beforeEach(({ freshInstallation }) => {
      expect(freshInstallation).toBeUndefined();
    });

    test('reaches every control of the app shell and skips to the content', async ({
      page,
      context,
      mailbox,
      virtualAuthenticator,
      appLocale,
      copy,
      account,
      isMobile,
      colorScheme,
    }) => {
      test.skip(colorScheme !== 'light', 'The keyboard flow is checked in light.');
      const screens = { appLocale, copy, account };
      const shell = shellOf(appLocale);

      await createInstallerAccount({ page, context, mailbox, virtualAuthenticator, ...screens });
      await expectSkipLinkMovesFocusToMain(page, shell.skipToContent);

      const names = await tabNamesAfterSkipLink(page, shell.skipToContent, isMobile ? 4 : 10);

      if (isMobile) {
        expect(names[0]).toBe(shell.openNavigation);
      } else {
        expect(names).toEqual(
          expect.arrayContaining([
            shell.overview,
            shell.members,
            shell.notes,
            shell.settings,
            shell.sidebarToggle,
            shell.accountMenu,
          ]),
        );
        await page.getByRole('link', { name: shell.skipToContent }).focus();
        await page.keyboard.press('Tab');
        await expect(page.getByRole('link', { name: shell.overview, exact: true })).toBeFocused();
        await expectVisibleFocusRing(page);
      }

      await accountMenuButton(page, appLocale).focus();
      await page.keyboard.press('Enter');
      await expect(page.getByRole('menu')).toBeVisible();
      await expect(page.getByRole('menuitem', { name: shell.profile })).toBeFocused();
      await page.keyboard.press('ArrowDown');
      await expect(page.getByRole('menuitem', { name: shell.preferences })).toBeFocused();
      await page.keyboard.press('Escape');
      await expect(accountMenuButton(page, appLocale)).toBeFocused();
    });

    test('moves focus to the content in the admin shell and the account area', async ({
      page,
      context,
      mailbox,
      virtualAuthenticator,
      appLocale,
      copy,
      account,
      members,
      organization,
      platform,
      colorScheme,
    }) => {
      test.skip(colorScheme !== 'light', 'The keyboard flow is checked in light.');
      const screens = { appLocale, copy, account, members, organization, platform };
      const shell = shellOf(appLocale);

      await createInstallerAccount({ page, context, mailbox, virtualAuthenticator, ...screens });
      await openPlatformFromAccountMenu(page, screens);
      await expect(mainContent(page).getByRole('heading', { level: 1 })).toBeVisible();
      await expectSkipLinkMovesFocusToMain(page, shell.skipToContent);

      await page.goto(`/${appLocale}/account/profile`);
      await expect(mainContent(page).getByRole('heading', { level: 1 })).toBeVisible();
      await expectSkipLinkMovesFocusToMain(page, shell.skipToContent);
    });
  });
});
