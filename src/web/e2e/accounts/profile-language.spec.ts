import { expect, test } from '../fixtures';
import { createInstallerAccount } from '../support/account-flow';
import { deletionStrings } from '../support/deletion-strings';
import { emailChangeStrings } from '../support/email-change-strings';
import { installerOrganizationName } from '../support/organization-flow';
import { profileStrings } from '../support/profile-strings';

test.describe('profile and account language', () => {
  test.skip(
    ({ isMobile, colorScheme }) => isMobile || colorScheme !== 'light',
    'The copy of each screen is checked once per locale.',
  );

  test.beforeEach(({ freshInstallation }) => {
    expect(freshInstallation).toBeUndefined();
  });

  test('every screen and dialog speaks the page language', async ({
    page,
    context,
    mailbox,
    virtualAuthenticator,
    appLocale,
    copy,
    account,
  }) => {
    const profile = profileStrings[appLocale];
    const change = emailChangeStrings[appLocale];
    const deletion = deletionStrings[appLocale];
    const dialog = page.getByRole('dialog');

    await createInstallerAccount({
      page,
      context,
      mailbox,
      virtualAuthenticator,
      appLocale,
      copy,
      account,
    });

    await page.goto(`/${appLocale}/account/profile`);
    await expect(page.locator('html')).toHaveAttribute(
      'lang',
      new RegExp(`^${appLocale.split('-')[0]}`, 'u'),
    );
    await expect(page.getByRole('heading', { name: profile.accountTitle, level: 1 })).toBeVisible();
    await expect(page.getByRole('tablist', { name: profile.tabsLabel })).toBeVisible();
    await expect(page.getByRole('tab', { name: profile.preferencesTab })).toBeVisible();
    await expect(page.getByRole('tab', { name: profile.securityTab })).toBeVisible();
    await expect(page.getByRole('heading', { name: profile.identityTitle })).toBeVisible();
    await expect(page.getByLabel(profile.nameLabel)).toBeVisible();
    await expect(page.getByText(profile.emailLabel, { exact: true })).toBeVisible();
    await expect(page.getByRole('button', { name: profile.photoChoose })).toBeVisible();
    await expect(page.getByRole('button', { name: profile.nameSave, exact: true })).toBeVisible();
    await expect(page.getByRole('heading', { name: deletion.dangerTitle, level: 2 })).toBeVisible();
    await expect(page.getByText(deletion.dangerBody)).toBeVisible();

    await page.getByRole('button', { name: profile.changeEmail }).click();
    await expect(dialog.getByRole('heading', { name: change.confirmTitle })).toBeVisible();
    await expect(dialog.getByRole('button', { name: change.passkeyUse })).toBeVisible();
    await dialog.getByRole('button', { name: change.passkeyUse }).click();
    await expect(dialog.getByRole('heading', { name: change.addressTitle })).toBeVisible();
    await dialog.getByLabel(change.addressLabel).fill('not an address');
    await dialog.getByRole('button', { name: change.sendCode }).click();
    await expect(dialog.getByText(change.formatError)).toBeVisible();
    await dialog.getByRole('button', { name: deletion.cancel }).click();
    await expect(dialog).toHaveCount(0);

    await page.getByRole('button', { name: deletion.deleteAccount }).click();
    await expect(dialog.getByRole('heading', { name: deletion.blockedTitle })).toBeVisible();
    await expect(dialog.getByText(deletion.platformBlocker)).toBeVisible();
    await expect(
      dialog.getByText(deletion.organizationBlocker(installerOrganizationName)),
    ).toBeVisible();
    await expect(dialog.getByRole('link', { name: deletion.platformLink })).toBeVisible();
    await dialog.getByRole('button', { name: deletion.close }).click();
    await expect(dialog).toHaveCount(0);

    await page.getByRole('tab', { name: profile.preferencesTab }).click();
    await expect(
      page.getByRole('tab', { name: profile.preferencesTab, selected: true }),
    ).toBeVisible();
    await expect(page.getByRole('heading', { name: profile.languageTitle })).toBeVisible();
    await expect(page.getByRole('heading', { name: profile.appearanceTitle })).toBeVisible();
    await expect(page.getByRole('radio', { name: profile.appearanceSystem })).toBeVisible();
    await expect(page.getByRole('radio', { name: profile.appearanceLight })).toBeVisible();
    await expect(page.getByRole('radio', { name: profile.appearanceDark })).toBeVisible();
  });

  test('a single-language installation hides the language card', async ({
    page,
    context,
    mailbox,
    virtualAuthenticator,
    appLocale,
    copy,
    account,
  }) => {
    const profile = profileStrings[appLocale];

    await createInstallerAccount({
      page,
      context,
      mailbox,
      virtualAuthenticator,
      appLocale,
      copy,
      account,
    });
    await page.route('**/api/localization', async (route) => {
      await route.fulfill({
        status: 200,
        contentType: 'application/json',
        body: JSON.stringify({
          mode: 'single',
          languages: [appLocale],
          defaultLanguage: appLocale,
        }),
      });
    });

    await page.goto(`/${appLocale}/account/preferences`);
    await expect(page.getByRole('heading', { name: profile.appearanceTitle })).toBeVisible();
    await expect(page.getByRole('heading', { name: profile.languageTitle })).toHaveCount(0);
    await expect(page.getByRole('combobox', { name: profile.languageTitle })).toHaveCount(0);
  });
});
