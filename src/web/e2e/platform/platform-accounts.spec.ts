import { expect, test } from '../fixtures';
import { expectNoAccessibilityViolations } from '../support/accessibility';
import { createInstallerAccount, installerName } from '../support/account-flow';
import { inviteAndAcceptNewMember, memberRow, openMembers, peter } from '../support/member-flow';
import { installerOrganizationName } from '../support/organization-flow';
import {
  chooseStatusFilter,
  expectAccountsPage,
  openAccountDetail,
  openAccountsFromMenu,
  openPlatformFromAccountMenu,
} from '../support/platform-flow';
import {
  expectOrganizationOverview,
  openAccountMenu,
  shellOf,
  sidebarNavigation,
} from '../support/shell-flow';

test.describe('platform accounts', () => {
  test.skip(
    ({ isMobile, colorScheme }) => isMobile || colorScheme !== 'light',
    'The platform accounts flow is checked once per locale.',
  );

  test.beforeEach(({ freshInstallation }) => {
    expect(freshInstallation).toBeUndefined();
  });

  test('lists, searches, filters and opens an account with its organizations', async ({
    page,
    context,
    mailbox,
    virtualAuthenticator,
    appLocale,
    copy,
    account,
    organization,
    members,
    platform,
  }) => {
    const screens = { appLocale, copy, account, members, organization, platform };

    await createInstallerAccount({ page, context, mailbox, virtualAuthenticator, ...screens });
    await openMembers(page, screens);
    await inviteAndAcceptNewMember({
      administrator: page,
      mailbox,
      virtualAuthenticator,
      screens,
      organizationName: installerOrganizationName,
      newcomer: peter,
    });

    await openAccountsFromMenu(page, screens);
    await expect(memberRow(page, installerName)).toContainText(platform.active);
    await expect(memberRow(page, peter.name)).toContainText(platform.active);
    await expect(memberRow(page, peter.name)).toContainText(peter.email);
    await expectNoAccessibilityViolations(page);

    const search = page.getByLabel(platform.searchLabel);

    await search.fill('gibb');
    await expect(memberRow(page, peter.name)).toBeVisible();
    await expect(memberRow(page, installerName)).toHaveCount(0);
    await expect(page).toHaveURL(/[?&]search=gibb/u);

    await search.fill('INITECH.example');
    await expect(memberRow(page, peter.name)).toBeVisible();
    await expect(memberRow(page, installerName)).toHaveCount(0);

    await search.fill('no-such-person');
    await expect(page.getByText(platform.empty)).toBeVisible();
    await expectNoAccessibilityViolations(page);
    await page.getByRole('button', { name: platform.clearFilters }).click();
    await expect(memberRow(page, installerName)).toBeVisible();
    await expect(memberRow(page, peter.name)).toBeVisible();
    await expect(search).toHaveValue('');

    await chooseStatusFilter(page, platform.filterBlocked);
    await expect(page).toHaveURL(/[?&]status=blocked/u);
    await expect(page.getByText(platform.empty)).toBeVisible();
    await chooseStatusFilter(page, platform.filterActive);
    await expect(memberRow(page, peter.name)).toBeVisible();
    await chooseStatusFilter(page, platform.filterAll);
    await expect(page).not.toHaveURL(/status=/u);

    await openAccountDetail(page, peter.name);
    await expect(page.getByText(peter.email)).toBeVisible();
    await expect(page.getByText(platform.active, { exact: true }).first()).toBeVisible();
    await expect(
      page.getByRole('heading', { name: platform.accountOrganizationsTitle }),
    ).toBeVisible();
    await expectNoAccessibilityViolations(page);

    await page.getByRole('link', { name: new RegExp(installerOrganizationName, 'u') }).click();
    await expect(
      page.getByRole('heading', { name: installerOrganizationName, level: 1 }),
    ).toBeVisible();
    await expect(page).toHaveURL(
      new RegExp(`/${appLocale}/platform/organizations/[0-9a-f-]{36}$`, 'u'),
    );
    await expect(memberRow(page, peter.name)).toBeVisible();
    await expectNoAccessibilityViolations(page);

    await memberRow(page, peter.name).getByRole('link').click();
    await expect(page.getByRole('heading', { name: peter.name, level: 1 })).toBeVisible();
  });

  test('moves between Organizations, Accounts and Security', async ({
    page,
    context,
    mailbox,
    virtualAuthenticator,
    appLocale,
    copy,
    account,
    organization,
    members,
    platform,
  }) => {
    const screens = { appLocale, copy, account, members, organization, platform };

    await createInstallerAccount({ page, context, mailbox, virtualAuthenticator, ...screens });
    const shell = shellOf(appLocale);
    const navigation = sidebarNavigation(page, appLocale);

    await openPlatformFromAccountMenu(page, screens);
    await expect(page.getByRole('heading', { name: organization.platformTitle })).toBeVisible();
    await expect(page.getByText(platform.badge, { exact: true })).toBeVisible();

    await navigation.getByRole('link', { name: shell.platformAccounts, exact: true }).click();
    await expectAccountsPage(page, platform);
    await expect(navigation.locator('a[aria-current="page"]')).toHaveText(shell.platformAccounts);

    await navigation.getByRole('link', { name: shell.platformOrganizations, exact: true }).click();
    await expect(page.getByRole('heading', { name: organization.platformTitle })).toBeVisible();

    await page.getByRole('link', { name: shell.backToApp, exact: true }).click();
    await expectOrganizationOverview(page, appLocale, installerOrganizationName);

    await openAccountsFromMenu(page, screens);
    await page.getByRole('link', { name: shell.backToApp, exact: true }).click();
    await expectOrganizationOverview(page, appLocale, installerOrganizationName);
  });

  test('keeps platform accounts away from a member who is not a platform administrator', async ({
    page,
    context,
    mailbox,
    virtualAuthenticator,
    appLocale,
    copy,
    account,
    organization,
    members,
    platform,
  }) => {
    const screens = { appLocale, copy, account, members, organization, platform };

    await createInstallerAccount({ page, context, mailbox, virtualAuthenticator, ...screens });
    await openMembers(page, screens);
    const device = await inviteAndAcceptNewMember({
      administrator: page,
      mailbox,
      virtualAuthenticator,
      screens,
      organizationName: installerOrganizationName,
      newcomer: peter,
    });
    const person = device.page;

    await openAccountMenu(person, appLocale);
    await expect(
      person.getByRole('menuitem', { name: shellOf(appLocale).platformAdministration }),
    ).toHaveCount(0);
    await person.keyboard.press('Escape');

    await person.goto(`/${appLocale}/platform/accounts`);
    await expect(person.getByRole('heading', { name: platform.forbiddenTitle })).toBeVisible();
    await expect(person.getByLabel(platform.searchLabel)).toHaveCount(0);
    await expectNoAccessibilityViolations(person);
  });
});
