import { type Page } from '@playwright/test';

import { expect, test } from '../fixtures';
import {
  createInstallerAccount,
  enableTotp,
  installerName,
  openSecurity,
} from '../support/account-flow';
import {
  blockMember,
  expireMemberInvitations,
  gotoMembers,
  inviteAndAcceptNewMember,
  inviteMember,
  memberRow,
  openMemberDetail,
  openMembers,
  peter,
  type Newcomer,
} from '../support/member-flow';
import {
  createOrganization,
  expectNeedsConfiguration,
  installerOrganizationName,
  platformRow,
} from '../support/organization-flow';
import {
  blockAccount,
  chooseStatusFilter,
  gotoAccounts,
  gotoOrganizationDetail,
  openAccountDetail,
  organizationPath,
  unblockAccount,
} from '../support/platform-flow';
import { captureAllSizes, prepareScreensFolder } from '../support/screens';
import { openAccountMenu, shellOf } from '../support/shell-flow';

const rosa: Newcomer = {
  email: 'rosa.with.a.very.long.address.for.layout.testing@subdomain.initech.example.test',
  name: 'Rosalinda Maximiliana Fernanda de Alcântara e Bragança Diaz',
};
const zoeEmail = 'zoe.expired@initech.example.test';
const yanEmail = 'yan@initech.example.test';
const globexName = 'Globex Corporation';
const globexEmail = 'owner@globex.example.test';

const accountsPattern = /\/api\/platform\/accounts(\?.*)?$/u;
const organizationMembersPattern =
  /\/api\/platform\/organizations\/[0-9a-f-]{36}\/members(\?.*)?$/u;
const organizationInvitationsPattern =
  /\/api\/platform\/organizations\/[0-9a-f-]{36}\/invitations(\?.*)?$/u;

const pagedTotal = 45;
const pageSize = 20;

function identifier(index: number): string {
  return `00000000-0000-0000-0000-${String(index).padStart(12, '0')}`;
}

function pagedRange(pageNumber: number): number[] {
  const first = (pageNumber - 1) * pageSize;

  return Array.from(
    { length: Math.min(pageSize, pagedTotal - first) },
    (_, offset) => first + offset + 1,
  );
}

function pagedName(index: number): string {
  return index % 3 === 0
    ? `Maximiliana Alexandrina de Orléans-Bragança Habsburgo ${String(index)}`.slice(0, 60)
    : `Person ${String(index).padStart(3, '0')}`;
}

function pagedEmail(index: number): string {
  return index % 4 === 0
    ? `a.very.long.address.written.without.any.spaces.${String(index)}@a-subdomain.of-a-company.example.test`
    : `person${String(index).padStart(3, '0')}@initech.example.test`;
}

function pageOf(url: string): number {
  return Number(new URL(url).searchParams.get('page') ?? '1');
}

async function mockPagedAccounts(page: Page): Promise<void> {
  await page.route(accountsPattern, async (route) => {
    if (route.request().method() !== 'GET') {
      await route.fallback();

      return;
    }

    const pageNumber = pageOf(route.request().url());

    await route.fulfill({
      json: {
        page: pageNumber,
        pageSize,
        total: pagedTotal,
        items: pagedRange(pageNumber).map((index) => ({
          accountId: identifier(index),
          name: pagedName(index),
          email: pagedEmail(index),
          status: index % 7 === 0 ? 'blocked' : 'active',
          createdAt: '2026-03-14T09:30:00Z',
          lastAccessAt: index % 5 === 0 ? null : '2026-11-30T17:45:00Z',
        })),
      },
    });
  });
}

async function mockPagedOrganizationDetail(page: Page): Promise<void> {
  await page.route(organizationMembersPattern, async (route) => {
    const pageNumber = pageOf(route.request().url());

    await route.fulfill({
      json: {
        page: pageNumber,
        pageSize,
        total: pagedTotal,
        items: pagedRange(pageNumber).map((index) => ({
          accountId: identifier(index),
          name: pagedName(index),
          email: pagedEmail(index),
          role: index % 2 === 0 ? 'administrator' : 'member',
          status: index % 7 === 0 ? 'blocked' : 'active',
        })),
      },
    });
  });
  await page.route(organizationInvitationsPattern, async (route) => {
    const pageNumber = pageOf(route.request().url());

    await route.fulfill({
      json: {
        page: pageNumber,
        pageSize,
        total: pagedTotal,
        items: pagedRange(pageNumber).map((index) => ({
          invitationId: identifier(index),
          email: pagedEmail(index),
          role: index % 2 === 0 ? 'administrator' : 'member',
          sentAt: '2026-12-01T10:00:00Z',
          expiresAt: index % 6 === 0 ? '2026-12-02T10:00:00Z' : '2027-01-01T10:00:00Z',
          expired: index % 6 === 0,
        })),
      },
    });
  });
}

test.describe('@visual platform administration screens', () => {
  test.beforeEach(({ freshInstallation }) => {
    expect(freshInstallation).toBeUndefined();
    test.skip(!test.info().project.name.endsWith('-desktop'), 'The sweep sets its own viewports.');
    test.setTimeout(2_400_000);
    prepareScreensFolder();
  });

  test('@visual accounts and organizations', async ({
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
    const prefix = `platform-${test.info().project.name.replace(/-desktop$/u, '')}`;
    const screens = { appLocale, copy, account, members, organization, platform };
    const onboarding = {
      administrator: page,
      mailbox,
      virtualAuthenticator,
      screens,
      organizationName: installerOrganizationName,
    };
    const dialog = page.getByRole('dialog');
    const inDialog = { dialog: true };

    await createInstallerAccount({ page, context, mailbox, virtualAuthenticator, ...screens });
    const organizationId = await openMembers(page, screens);
    const personDevice = await inviteAndAcceptNewMember({ ...onboarding, newcomer: peter });

    await inviteAndAcceptNewMember({ ...onboarding, newcomer: rosa });
    await page.reload();
    await inviteMember(page, members, zoeEmail, 'administrator');
    await expireMemberInvitations();
    await inviteMember(page, members, yanEmail);

    await gotoAccounts(page, screens);
    await expect(memberRow(page, rosa.name)).toBeVisible();
    await captureAllSizes(page, prefix, 'accounts-list');

    await openAccountMenu(page, appLocale);
    await expect(
      page.getByRole('menuitem', { name: shellOf(appLocale).platformAdministration }),
    ).toBeVisible();
    await captureAllSizes(page, prefix, 'account-menu-platform', { dialog: true, focus: false });
    await page.keyboard.press('Escape');

    await gotoAccounts(page, screens);
    await page.getByLabel(platform.searchLabel).fill('no-such-person');
    await expect(page.getByText(platform.empty)).toBeVisible();
    await captureAllSizes(page, prefix, 'accounts-search-empty');
    await page.getByRole('button', { name: platform.clearFilters }).click();
    await expect(memberRow(page, peter.name)).toBeVisible();

    await openAccountDetail(page, rosa.name);
    await expect(page.getByRole('heading', { name: platform.accessTitle })).toBeVisible();
    await captureAllSizes(page, prefix, 'account-detail');

    await page.getByRole('button', { name: platform.block, exact: true }).click();
    await expect(
      dialog.getByRole('heading', { name: platform.blockTitle(rosa.name) }),
    ).toBeVisible();
    await captureAllSizes(page, prefix, 'account-block-dialog', inDialog);
    await dialog.getByRole('button', { name: platform.blockConfirm, exact: true }).click();
    await expect(page.getByText(platform.messageBlocked)).toBeVisible();
    await captureAllSizes(page, prefix, 'account-detail-blocked');

    await page.getByRole('button', { name: platform.unblock, exact: true }).click();
    await expect(
      dialog.getByRole('heading', { name: platform.unblockTitle(rosa.name) }),
    ).toBeVisible();
    await captureAllSizes(page, prefix, 'account-unblock-dialog', inDialog);

    const staleTab = await context.newPage();

    await staleTab.goto(page.url());
    await expect(staleTab.getByRole('heading', { name: rosa.name, level: 1 })).toBeVisible();
    await unblockAccount(staleTab, platform, rosa.name);
    await dialog.getByRole('button', { name: platform.unblockConfirm, exact: true }).click();
    await expect(page.getByText(platform.accountVersionMismatch)).toBeVisible();
    await captureAllSizes(page, prefix, 'account-stale-notice');
    await staleTab.close();

    await blockAccount(page, platform, rosa.name);

    await gotoAccounts(page, screens);
    await chooseStatusFilter(page, platform.filterBlocked);
    await expect(memberRow(page, rosa.name)).toBeVisible();
    await expect(memberRow(page, peter.name)).toHaveCount(0);
    await captureAllSizes(page, prefix, 'accounts-blocked-filter');

    await gotoAccounts(page, screens);
    await openAccountDetail(page, installerName);
    await expect(page.getByText(platform.selfReason)).toBeVisible();
    await captureAllSizes(page, prefix, 'account-detail-self');

    await gotoAccounts(page, screens);
    await openAccountDetail(page, peter.name);
    await page.getByRole('button', { name: platform.administratorMake, exact: true }).click();
    await expect(
      dialog.getByRole('heading', { name: platform.grantTitle(peter.name) }),
    ).toBeVisible();
    await captureAllSizes(page, prefix, 'account-administrator-dialog', inDialog);
    await dialog.getByRole('button', { name: platform.cancel, exact: true }).click();
    await expect(dialog).toHaveCount(0);

    await openSecurity(page, screens);
    await enableTotp(page, screens);
    await gotoAccounts(page, screens);
    await openAccountDetail(page, peter.name);
    await page.getByRole('button', { name: platform.administratorMake, exact: true }).click();
    await dialog.getByRole('button', { name: platform.passkeyConfirm, exact: true }).click();
    await expect(dialog.getByRole('heading', { name: platform.codeTitle })).toBeVisible();
    await captureAllSizes(page, prefix, 'account-administrator-code-dialog', inDialog);
    await dialog.getByRole('button', { name: platform.cancel, exact: true }).click();
    await expect(dialog).toHaveCount(0);

    await mockPagedAccounts(page);
    await page.goto(`/${appLocale}/platform/accounts?page=2`);
    await expect(memberRow(page, 'Person 022')).toBeVisible();
    await captureAllSizes(page, prefix, 'accounts-paged');
    await page.unrouteAll({ behavior: 'ignoreErrors' });

    await gotoMembers(page, screens, organizationId);
    await openMemberDetail(page, rosa.name);
    await blockMember(page, members);
    await gotoOrganizationDetail(page, screens, organizationId, installerOrganizationName);
    await expect(memberRow(page, rosa.name).getByText(platform.memberBlocked)).toBeVisible();
    await expect(page.getByText(zoeEmail)).toBeVisible();
    await expect(page.getByText(platform.invitationExpired, { exact: true })).toBeVisible();
    await captureAllSizes(page, prefix, 'organization-detail');

    await page.getByRole('button', { name: platform.suspend, exact: true }).click();
    await expect(
      dialog.getByRole('heading', { name: platform.suspendTitle(installerOrganizationName) }),
    ).toBeVisible();
    await captureAllSizes(page, prefix, 'organization-suspend-dialog', inDialog);
    await dialog.getByRole('button', { name: platform.suspendConfirm, exact: true }).click();
    await expect(page.getByText(platform.messageSuspended)).toBeVisible();
    await captureAllSizes(page, prefix, 'organization-detail-suspended');

    await page.getByRole('button', { name: platform.reactivate, exact: true }).click();
    await expect(
      dialog.getByRole('heading', { name: platform.reactivateTitle(installerOrganizationName) }),
    ).toBeVisible();
    await captureAllSizes(page, prefix, 'organization-reactivate-dialog', inDialog);
    await dialog.getByRole('button', { name: platform.reactivateConfirm, exact: true }).click();
    await expect(page.getByText(platform.messageReactivated)).toBeVisible();

    await mockPagedOrganizationDetail(page);
    await page.goto(organizationPath(appLocale, organizationId));
    await expect(memberRow(page, 'Person 001')).toBeVisible();
    await captureAllSizes(page, prefix, 'organization-detail-paged');
    await page.unrouteAll({ behavior: 'ignoreErrors' });

    await page.goto(`/${appLocale}/platform/organizations`);
    await createOrganization(page, organization, globexName, globexEmail);
    await expectNeedsConfiguration(page, organization, globexName);
    await platformRow(page, globexName).getByRole('link', { name: globexName }).click();
    await expect(page.getByRole('heading', { name: globexName, level: 1 })).toBeVisible();
    await expect(page.getByText(globexEmail)).toBeVisible();
    await captureAllSizes(page, prefix, 'organization-detail-needs-configuration');

    await personDevice.page.goto(`/${appLocale}/platform/accounts`);
    await expect(
      personDevice.page.getByRole('heading', { name: platform.forbiddenTitle }),
    ).toBeVisible();
    await captureAllSizes(personDevice.page, prefix, 'forbidden');
  });
});
