import { expect, test } from '../fixtures';
import {
  createInstallerAccount,
  expectSignedInLanding,
  openSignIn,
  signInWithPasskey,
} from '../support/account-flow';
import { profileStrings } from '../support/profile-strings';
import { accountStrings, type AppLocale } from '../support/strings';

const languageNames: Readonly<Record<AppLocale, string>> = {
  en: 'English',
  'pt-BR': 'Português (Brasil)',
  es: 'Español',
};

const otherLocale: Readonly<Record<AppLocale, AppLocale>> = {
  en: 'pt-BR',
  'pt-BR': 'es',
  es: 'en',
};

test.describe('preferences', () => {
  test.skip(
    ({ isMobile, colorScheme }) => isMobile || colorScheme !== 'light',
    'The preferences flows are checked once per locale.',
  );

  test.beforeEach(({ freshInstallation }) => {
    expect(freshInstallation).toBeUndefined();
  });

  test('switches the language and stays on Preferences', async ({
    page,
    context,
    mailbox,
    virtualAuthenticator,
    appLocale,
    copy,
    account,
  }) => {
    const target = otherLocale[appLocale];
    const current = profileStrings[appLocale];
    const next = profileStrings[target];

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
    await expect(
      page.getByRole('tab', { name: current.preferencesTab, selected: true }),
    ).toBeVisible();
    await page.getByRole('combobox', { name: current.languageTitle }).click();
    await page.getByRole('option', { name: languageNames[target] }).click();

    await expect(page).toHaveURL(new RegExp(`/${target}/account/preferences$`, 'u'));
    await expect(
      page.getByRole('tab', { name: next.preferencesTab, selected: true }),
    ).toBeVisible();
    await expect(page.getByRole('heading', { name: next.appearanceTitle })).toBeVisible();
  });

  test('applies the account language and appearance on a device that never chose them', async ({
    page,
    context,
    mailbox,
    virtualAuthenticator,
    appLocale,
    copy,
    account,
  }) => {
    const target = otherLocale[appLocale];
    const current = profileStrings[appLocale];
    const targetScreens = { appLocale: target, copy, account: accountStrings[target] };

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
    await page.getByRole('radio', { name: current.appearanceDark, exact: true }).click();
    await expect(
      page.getByRole('radio', { name: current.appearanceDark, checked: true }),
    ).toBeVisible();
    await page.getByRole('combobox', { name: current.languageTitle }).click();
    await page.getByRole('option', { name: languageNames[target] }).click();
    await expect(page).toHaveURL(new RegExp(`/${target}/account/preferences$`, 'u'));

    const other = await virtualAuthenticator.openSecondDevice();
    await other.context.addInitScript(() => {
      if (sessionStorage.getItem('e2e-storage-cleared') === null) {
        localStorage.clear();
        sessionStorage.setItem('e2e-storage-cleared', 'yes');
      }
    });
    await openSignIn(other.page, { appLocale, copy, account });
    await signInWithPasskey(other.page, { appLocale, copy, account });

    await expectSignedInLanding(other.page, targetScreens);
    expect(await other.page.evaluate(() => document.documentElement.style.colorScheme)).toBe(
      'dark',
    );
    expect(await other.page.evaluate(() => localStorage.getItem('aspiready-appearance'))).toBe(
      'Dark',
    );
  });
});
