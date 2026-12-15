import { expect, test } from '../fixtures';
import { createInstallerAccount, installerName } from '../support/account-flow';
import { profileStrings } from '../support/profile-strings';

test.describe('profile', () => {
  test.skip(
    ({ isMobile, colorScheme }) => isMobile || colorScheme !== 'light',
    'The profile flow is checked once per locale.',
  );

  test.beforeEach(({ freshInstallation }) => {
    expect(freshInstallation).toBeUndefined();
  });

  test('opens Profile from the account root, renames and warns a stale tab', async ({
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

    await page.goto(`/${appLocale}/account`);
    await expect(page).toHaveURL(new RegExp(`/${appLocale}/account/profile$`, 'u'));
    await expect(page.getByRole('heading', { name: profile.accountTitle, level: 1 })).toBeVisible();
    await expect(page.getByRole('tablist', { name: profile.tabsLabel })).toBeVisible();
    await expect(page.getByRole('tab', { name: profile.profileTab, selected: true })).toBeVisible();
    await expect(page.getByRole('heading', { name: profile.identityTitle })).toBeVisible();
    await expect(page.getByLabel(profile.nameLabel)).toHaveValue(installerName);

    const staleTab = await context.newPage();
    await staleTab.goto(`/${appLocale}/account/profile`);
    await expect(staleTab.getByLabel(profile.nameLabel)).toHaveValue(installerName);

    const nameField = page.getByLabel(profile.nameLabel);
    const save = page.getByRole('button', { name: profile.nameSave, exact: true });

    await nameField.fill('   ');
    await save.click();
    await expect(page.getByText(profile.nameRequired)).toBeVisible();

    await nameField.fill('  Ana   Souza  ');
    await save.click();
    await expect(page.getByText(profile.nameSaved)).toBeVisible();
    await expect(nameField).toHaveValue('Ana Souza');

    await staleTab.getByLabel(profile.nameLabel).fill('Another Name');
    await staleTab.getByRole('button', { name: profile.nameSave, exact: true }).click();
    await expect(staleTab.getByRole('alert')).toContainText(profile.changedElsewhere);
    await expect(staleTab.getByLabel(profile.nameLabel)).toHaveValue('Ana Souza');

    await page.reload();
    await expect(page.getByLabel(profile.nameLabel)).toHaveValue('Ana Souza');

    await page.getByRole('tab', { name: profile.securityTab }).click();
    await expect(page).toHaveURL(new RegExp(`/${appLocale}/account/security$`, 'u'));
    await expect(
      page.getByRole('tab', { name: profile.securityTab, selected: true }),
    ).toBeVisible();
  });
});
