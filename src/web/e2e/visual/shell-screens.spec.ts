import { type Page } from '@playwright/test';

import { expect, test } from '../fixtures';
import { acceptInstallerInvitation, installerName } from '../support/account-flow';
import {
  gotoMembers,
  inviteAndAcceptNewMember,
  openMemberDetail,
  openMembers,
  peter,
  removeMember,
} from '../support/member-flow';
import { configureOrganization, installerOrganizationName } from '../support/organization-flow';
import { openPlatformFromAccountMenu } from '../support/platform-flow';
import { profileStrings } from '../support/profile-strings';
import { captureAllSizes, captureForApproval, prepareScreensFolder } from '../support/screens';
import { joinSecondOrganization } from '../support/second-organization';
import {
  chooseFromAccountMenu,
  drawerMenuButton,
  expectOrganizationOverview,
  openAccountMenu,
  openOrganizationSwitcher,
  openSettings,
  organizationIdOfUrl,
  shellOf,
  sidebarAside,
  sidebarLink,
  sidebarToggle,
} from '../support/shell-flow';
import { type AppLocale } from '../support/strings';

const longOrganizationName =
  'Hooli Cloud Infrastructure and Platform Engineering Partners of the Americas, Europe and Asia';
const longAccountName =
  'Maximilian Alexander Bartholomew-Fitzgerald de la Cruz Montenegro Oliveira da Silva Santos';
const longAccountEmail =
  'maximilian.alexander.bartholomew.fitzgerald@subdomain.very-long-company-name.example.test';
const crowdedOrganizationCount = 22;
const accountRoute = /\/api\/account\/(security|profile)$/u;

interface OrganizationItem {
  readonly organizationId: string;
  readonly name: string | null;
  readonly role: string;
  readonly status: string;
  readonly logoVersion: string | null;
  readonly needsConfiguration: boolean;
  readonly ready: boolean;
}

async function crowdOrganizations(page: Page, currentId: string): Promise<void> {
  const items: OrganizationItem[] = [
    {
      organizationId: currentId,
      name: longOrganizationName,
      role: 'administrator',
      status: 'active',
      logoVersion: null,
      needsConfiguration: false,
      ready: true,
    },
  ];

  for (let index = 1; index <= crowdedOrganizationCount; index += 1) {
    items.push({
      organizationId: `0193c0de-0000-7000-8000-${String(index).padStart(12, '0')}`,
      name:
        index % 4 === 0
          ? `${longOrganizationName} ${String(index)}`
          : `Organization ${String(index)}`,
      role: index % 2 === 0 ? 'administrator' : 'member',
      status: 'active',
      logoVersion: null,
      needsConfiguration: false,
      ready: true,
    });
  }

  await page.route('**/api/organizations', async (route) => {
    if (route.request().method() !== 'GET') {
      await route.continue();

      return;
    }

    await route.fulfill({ json: { items } });
  });
}

async function lengthenIdentity(page: Page): Promise<void> {
  await page.route(accountRoute, async (route) => {
    const isSecurity = route.request().url().endsWith('/security');

    await route.fulfill({
      json: isSecurity
        ? {
            name: longAccountName,
            email: longAccountEmail,
            totpEnabled: false,
            recoveryKeyCreatedAt: null,
            recoveryKeyAcknowledged: true,
            isPlatformAdministrator: true,
          }
        : {
            accountId: '0193c0de-0000-7000-8000-00000000ffff',
            name: longAccountName,
            email: longAccountEmail,
            photoVersion: null,
            language: 'en',
            appearance: 'System',
            version: 1,
          },
    });
  });
}

async function captureDrawer(
  page: Page,
  appLocale: AppLocale,
  prefix: string,
  state: string,
): Promise<void> {
  await page.setViewportSize({ width: 390, height: 844 });
  await drawerMenuButton(page, appLocale).click();
  await expect(page.locator('mat-sidenav')).toHaveClass(/mat-drawer-opened/u);
  await page.evaluate(async () => {
    await Promise.allSettled(document.getAnimations().map((animation) => animation.finished));
  });
  await captureAllSizes(page, prefix, state, { dialog: true, focus: false });
  await page.keyboard.press('Escape');
  await expect(page.locator('mat-sidenav')).not.toHaveClass(/mat-drawer-opened/u);
}

test('@visual shell screens in every state', async ({
  page,
  context,
  mailbox,
  virtualAuthenticator,
  freshInstallation,
  appLocale,
  copy,
  account,
  organization,
  members,
  platform,
}) => {
  expect(freshInstallation).toBeUndefined();
  test.skip(!test.info().project.name.endsWith('-desktop'), 'The sweep sets its own viewports.');
  test.setTimeout(1_800_000);
  prepareScreensFolder();
  const prefix = `shell-${test.info().project.name.replace(/-desktop$/u, '')}`;
  const screens = { appLocale, copy, account, members, organization, platform };
  const shell = shellOf(appLocale);
  const profile = profileStrings[appLocale];
  const menuOptions = { dialog: true, focus: false };

  await acceptInstallerInvitation({
    page,
    context,
    mailbox,
    virtualAuthenticator,
    appLocale,
    copy,
    account,
  });
  const firstInvitation = await mailbox.latestInvitationLink();

  await captureForApproval(page, '15-organization-configuration');
  await captureAllSizes(page, prefix, 'organization-configuration');

  await configureOrganization(page, organization, installerOrganizationName);
  await expectOrganizationOverview(page, appLocale, installerOrganizationName);
  await expect(page.getByText(organization.organizationConfigured)).toBeVisible();
  await captureAllSizes(page, prefix, 'overview-configured');

  await page.goto(page.url());
  await expectOrganizationOverview(page, appLocale, installerOrganizationName);
  const firstId = organizationIdOfUrl(page.url());

  await captureForApproval(page, '03-app-overview');
  await captureAllSizes(page, prefix, 'app-overview');
  await captureDrawer(page, appLocale, prefix, 'app-drawer-open');

  await page.setViewportSize({ width: 1440, height: 900 });
  const toggle = sidebarToggle(page, appLocale);

  await toggle.click();
  await expect(toggle).toHaveAttribute('aria-expanded', 'false');
  await expect
    .poll(() => sidebarAside(page).evaluate((aside) => aside.getBoundingClientRect().width))
    .toBe(76);
  await captureForApproval(page, '04-app-overview-collapsed');
  await captureAllSizes(page, prefix, 'app-overview-collapsed', { focus: false });
  await toggle.click();
  await expect
    .poll(() => sidebarAside(page).evaluate((aside) => aside.getBoundingClientRect().width))
    .toBe(264);

  await openMembers(page, screens);
  const device = await inviteAndAcceptNewMember({
    administrator: page,
    mailbox,
    virtualAuthenticator,
    screens,
    organizationName: installerOrganizationName,
    newcomer: peter,
  });

  await page.reload();
  await expect(page.getByText(peter.name)).toBeVisible();
  await captureForApproval(page, '07-members');
  await captureAllSizes(page, prefix, 'members');

  await sidebarLink(page, appLocale, shell.overview).click();
  await expectOrganizationOverview(page, appLocale, installerOrganizationName);
  await openSettings(page, appLocale);
  await expect(page.getByRole('heading', { name: organization.settingsTitle })).toBeVisible();
  await captureForApproval(page, '08-organization-settings');
  await captureAllSizes(page, prefix, 'organization-settings');

  await joinSecondOrganization({ page, mailbox, appLocale, organization, firstInvitation });
  await captureAllSizes(page, prefix, 'app-overview-second');

  await page.setViewportSize({ width: 1440, height: 900 });
  await openOrganizationSwitcher(page);
  await captureForApproval(page, '05-organization-switcher-open');
  await captureAllSizes(page, prefix, 'organization-switcher-open', menuOptions);
  await page.keyboard.press('Escape');

  await page.setViewportSize({ width: 1440, height: 900 });
  await openAccountMenu(page, appLocale);
  await captureForApproval(page, '06-account-menu-open');
  await captureAllSizes(page, prefix, 'account-menu-open', menuOptions);
  await page.keyboard.press('Escape');

  await crowdOrganizations(page, organizationIdOfUrl(page.url()));
  await lengthenIdentity(page);
  await page.goto(page.url());
  await expect(page.getByRole('button', { name: longOrganizationName })).toBeVisible();
  await captureAllSizes(page, prefix, 'worst-case-switcher-trigger', { focus: false });
  await page.setViewportSize({ width: 1440, height: 900 });
  await openOrganizationSwitcher(page);
  await captureAllSizes(page, prefix, 'worst-case-switcher-menu', menuOptions);
  await page.keyboard.press('Escape');
  await openAccountMenu(page, appLocale);
  await captureAllSizes(page, prefix, 'worst-case-account-menu', menuOptions);
  await page.keyboard.press('Escape');
  await page.unroute('**/api/organizations');
  await page.unroute(accountRoute);
  await page.goto(page.url());

  await chooseFromAccountMenu(page, appLocale, shell.profile);
  await expect(page.getByRole('heading', { name: profile.accountTitle, level: 1 })).toBeVisible();
  await expect(page.getByLabel(profile.nameLabel)).toHaveValue(installerName);
  await captureForApproval(page, '10-account-profile');
  await captureAllSizes(page, prefix, 'account-profile');

  await chooseFromAccountMenu(page, appLocale, shell.preferences);
  await expect(page).toHaveURL(new RegExp(`/${appLocale}/account/preferences$`, 'u'));
  await captureForApproval(page, '11-account-preferences');
  await captureAllSizes(page, prefix, 'account-preferences');

  await chooseFromAccountMenu(page, appLocale, shell.security);
  await expect(page).toHaveURL(new RegExp(`/${appLocale}/account/security$`, 'u'));
  await expect(page.getByText(account.thisDevice, { exact: true })).toBeVisible();
  await captureForApproval(page, '12-account-security');
  await captureAllSizes(page, prefix, 'account-security');

  await openPlatformFromAccountMenu(page, screens);
  await expect(page.getByText(organization.platformBadge, { exact: true })).toBeVisible();
  await captureForApproval(page, '13-admin-organizations');
  await captureAllSizes(page, prefix, 'admin-organizations');
  await captureDrawer(page, appLocale, prefix, 'admin-drawer-open');

  await page.setViewportSize({ width: 1440, height: 900 });
  await sidebarLink(page, appLocale, shell.platformAccounts).click();
  await expect(page.getByRole('heading', { name: platform.accountsTitle, level: 1 })).toBeVisible();
  await captureForApproval(page, '14-admin-accounts');
  await captureAllSizes(page, prefix, 'admin-accounts');

  await page.goto(`/${appLocale}/organizations`);
  await expect(page.getByText(installerOrganizationName, { exact: true })).toBeVisible();
  await captureAllSizes(page, prefix, 'organizations-list');

  await gotoMembers(page, screens, firstId);
  await openMemberDetail(page, peter.name);
  await removeMember(page, members);
  await expect(page.getByText(members.messageRemoved)).toBeVisible();

  const person = device.page;

  await person.goto(`/${appLocale}/organizations`);
  await expect(person.getByRole('heading', { name: shell.noOrganizationTitle })).toBeVisible();
  await captureForApproval(person, '09-no-organization');
  await captureAllSizes(person, prefix, 'no-organization');
});
