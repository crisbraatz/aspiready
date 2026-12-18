import { PRODUCT_NAME } from '../../src/app/core/brand/product-name';
import { expect, test } from '../fixtures';
import { createInstallerAccount } from '../support/account-flow';
import { profileStrings } from '../support/profile-strings';

declare global {
  interface Window {
    schemeAtDomContentLoaded?: string;
  }
}

test.describe('appearance', () => {
  test.skip(
    ({ isMobile, colorScheme }) => isMobile || colorScheme !== 'light',
    'The appearance flows are checked once per locale.',
  );

  test.beforeEach(({ freshInstallation }) => {
    expect(freshInstallation).toBeUndefined();
  });

  test('keeps Dark over a reload with no light frame', async ({
    page,
    context,
    mailbox,
    virtualAuthenticator,
    appLocale,
    copy,
    account,
  }) => {
    const strings = profileStrings[appLocale];

    await createInstallerAccount({
      page,
      context,
      mailbox,
      virtualAuthenticator,
      appLocale,
      copy,
      account,
    });
    await page.goto(`/${appLocale}/account/preferences`);
    await page.getByRole('radio', { name: strings.appearanceDark, exact: true }).click();
    await expect(
      page.getByRole('radio', { name: strings.appearanceDark, checked: true }),
    ).toBeVisible();
    expect(await page.evaluate(() => document.documentElement.style.colorScheme)).toBe('dark');

    await page.addInitScript(() => {
      document.addEventListener('DOMContentLoaded', () => {
        window.schemeAtDomContentLoaded = document.documentElement.style.colorScheme;
      });
    });
    await page.reload();

    expect(await page.evaluate(() => window.schemeAtDomContentLoaded)).toBe('dark');
    await expect(
      page.getByRole('radio', { name: strings.appearanceDark, checked: true }),
    ).toBeVisible();
    await expect(page.getByRole('img', { name: PRODUCT_NAME.display })).toHaveAttribute(
      'src',
      /logo-dark\.svg$/u,
    );
  });

  test('follows the device live while System is chosen', async ({
    page,
    context,
    mailbox,
    virtualAuthenticator,
    appLocale,
    copy,
    account,
  }) => {
    const strings = profileStrings[appLocale];

    await createInstallerAccount({
      page,
      context,
      mailbox,
      virtualAuthenticator,
      appLocale,
      copy,
      account,
    });
    await page.goto(`/${appLocale}/account/preferences`);
    const logo = page.getByRole('img', { name: PRODUCT_NAME.display });

    await page.emulateMedia({ colorScheme: 'dark' });
    await expect(logo).toHaveAttribute('src', /logo-dark\.svg$/u);

    await page.emulateMedia({ colorScheme: 'light' });
    await expect(logo).toHaveAttribute('src', /logo-light\.svg$/u);

    await page.getByRole('radio', { name: strings.appearanceDark, exact: true }).click();
    await page.emulateMedia({ colorScheme: 'light' });
    await expect(logo).toHaveAttribute('src', /logo-dark\.svg$/u);

    await page.getByRole('radio', { name: strings.appearanceSystem, exact: true }).click();
    await expect(logo).toHaveAttribute('src', /logo-light\.svg$/u);
  });
});
