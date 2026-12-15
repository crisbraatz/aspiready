import { expect, test } from '../fixtures';
import { expectNoAccessibilityViolations } from '../support/accessibility';
import { createInstallerAccount, installerName, openSecurity } from '../support/account-flow';
import { inviteAndAcceptNewMember, memberRow, openMembers, peter } from '../support/member-flow';
import { installerOrganizationName } from '../support/organization-flow';
import {
  chooseStatusFilter,
  expectAccountsPage,
  openAccountDetail,
  openAccountsFromSecurity,
  platformNavigation,
} from '../support/platform-flow';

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

    await openSecurity(page, screens);
    await expect(
      page.getByRole('heading', { name: platform.securityTitle, level: 2 }),
    ).toBeVisible();
    await openAccountsFromSecurity(page, screens);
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
    await openSecurity(page, screens);
    await page.getByRole('link', { name: platform.securityOrganizationsLink, exact: true }).click();
    await expect(page.getByRole('heading', { name: organization.platformTitle })).toBeVisible();
    await expect(page.getByText(platform.badge, { exact: true })).toBeVisible();

    await platformNavigation(page, platform)
      .getByRole('link', { name: platform.navigationAccounts, exact: true })
      .click();
    await expectAccountsPage(page, platform);
    await expect(platformNavigation(page, platform).locator('a[aria-current="page"]')).toHaveText(
      platform.navigationAccounts,
    );

    await platformNavigation(page, platform)
      .getByRole('link', { name: platform.navigationOrganizations, exact: true })
      .click();
    await expect(page.getByRole('heading', { name: organization.platformTitle })).toBeVisible();

    await page.getByRole('link', { name: platform.back, exact: true }).click();
    await expect(
      page.getByRole('tab', { name: account.securityTitle, selected: true }),
    ).toBeVisible();

    await openAccountsFromSecurity(page, screens);
    await page.getByRole('link', { name: platform.back, exact: true }).click();
    await expect(
      page.getByRole('tab', { name: account.securityTitle, selected: true }),
    ).toBeVisible();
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

    await openSecurity(person, screens);
    await expect(
      person.getByRole('heading', { name: platform.securityTitle, level: 2 }),
    ).toHaveCount(0);
    await expect(
      person.getByRole('link', { name: platform.securityAccountsLink, exact: true }),
    ).toHaveCount(0);

    await person.goto(`/${appLocale}/platform/accounts`);
    await expect(person.getByRole('heading', { name: platform.forbiddenTitle })).toBeVisible();
    await expect(person.getByLabel(platform.searchLabel)).toHaveCount(0);
    await expectNoAccessibilityViolations(person);
  });
});
