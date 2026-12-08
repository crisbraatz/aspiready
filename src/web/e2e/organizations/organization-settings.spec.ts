import { expect, test } from '../fixtures';
import { expectNoAccessibilityViolations } from '../support/accessibility';
import { createInstallerAccount } from '../support/account-flow';
import {
  createOrganization,
  expectNeedsConfiguration,
  openPlatformOrganizations,
} from '../support/organization-flow';

const otherOrganization = 'Beta Labs';

test.describe('organization settings', () => {
  test.skip(
    ({ isMobile, colorScheme }) => isMobile || colorScheme !== 'light',
    'The settings flow is checked once per locale.',
  );

  test.beforeEach(({ freshInstallation }) => {
    expect(freshInstallation).toBeUndefined();
  });

  test('renames the organization and reloads after a stale change', async ({
    page,
    context,
    mailbox,
    virtualAuthenticator,
    appLocale,
    copy,
    account,
    organization,
  }) => {
    await createInstallerAccount({
      page,
      context,
      mailbox,
      virtualAuthenticator,
      appLocale,
      copy,
      account,
    });
    await openPlatformOrganizations(page, appLocale, organization);
    await createOrganization(page, organization, otherOrganization, 'owner@beta.example.test');
    await expectNeedsConfiguration(page, organization, otherOrganization);

    await page.goto(`/${appLocale}/account/security`);
    await page.getByRole('link', { name: organization.securityOrganizationsLink }).click();
    await expect(page).toHaveURL(
      new RegExp(`/${appLocale}/organizations/[0-9a-f-]+/settings$`, 'u'),
    );
    await expect(page.getByRole('heading', { name: organization.settingsTitle })).toBeVisible();
    await expectNoAccessibilityViolations(page);

    const nameField = page.getByLabel(organization.settingsNameLabel);
    const save = page.getByRole('button', { name: organization.settingsNameSave });

    await nameField.fill('');
    await save.click();
    await expect(page.getByText(organization.nameRequired)).toBeVisible();
    await nameField.fill('x'.repeat(101));
    await save.click();
    await expect(page.getByText(organization.nameTooLong)).toBeVisible();
    await expectNoAccessibilityViolations(page);

    await nameField.fill('  beta   LABS ');
    await save.click();
    await expect(page.getByText(organization.nameTaken)).toBeVisible();

    await nameField.fill('  Acme   Global  ');
    await save.click();
    await expect(page.getByText(organization.settingsNameSaved)).toBeVisible();
    await expect(page.getByText('Acme Global', { exact: true })).toBeVisible();
    await expectNoAccessibilityViolations(page);

    const staleTab = await context.newPage();

    await staleTab.goto(page.url());
    await expect(staleTab.getByLabel(organization.settingsNameLabel)).toHaveValue('Acme Global');

    await nameField.fill('Acme One');
    await save.click();
    await expect(page.getByText('Acme One', { exact: true })).toBeVisible();

    await staleTab.getByLabel(organization.settingsNameLabel).fill('Acme Two');
    await staleTab.getByRole('button', { name: organization.settingsNameSave }).click();
    await expect(staleTab.getByText(organization.versionMismatch)).toBeVisible();
    await expect(staleTab.getByLabel(organization.settingsNameLabel)).toHaveValue('Acme One');
    await expectNoAccessibilityViolations(staleTab);

    await staleTab.getByLabel(organization.settingsNameLabel).fill('Acme Two');
    await staleTab.getByRole('button', { name: organization.settingsNameSave }).click();
    await expect(staleTab.getByText(organization.settingsNameSaved)).toBeVisible();
  });
});
