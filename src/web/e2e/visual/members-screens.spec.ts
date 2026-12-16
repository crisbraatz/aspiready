import { type Page, type Route } from '@playwright/test';

import { expect, test } from '../fixtures';
import { createInstallerAccount, installerName, openSecurity } from '../support/account-flow';
import { createPasskey, submitName } from '../support/invitation-flow';
import {
  blockMember,
  changeRole,
  expireMemberInvitations,
  gotoMembers,
  inviteAndAcceptNewMember,
  inviteMember,
  manageInvitation,
  expectMembersPage,
  memberRow,
  openMemberDetail,
  openMembers,
  organizationIdFrom,
  peter,
  quinn,
  removeMember,
  submitInvitation,
  type Newcomer,
} from '../support/member-flow';
import {
  installerOrganizationName,
  openOrganizationInvitation,
} from '../support/organization-flow';
import { captureAllSizes, prepareScreensFolder } from '../support/screens';
import { expectOrganizationOverview } from '../support/shell-flow';
import { openSettings } from '../support/shell-flow';

const rosa: Newcomer = { email: 'rosa@initech.example.test', name: 'Rosa Diaz' };
const zoeEmail = 'zoe.expired@initech.example.test';
const yanEmail = 'yan@initech.example.test';
const rateLimitSeconds = 600;
const unknownMember = '00000000-0000-0000-0000-000000000000';
const longName =
  'Maximiliana Alexandrina de Bragança e Orléans-Habsburgo da Silva-Santos Albuquerque';
const longEmail =
  'a.very.long.address.written.without.any.spaces@a-subdomain.of-a-company-with-a-long-name.example.test';

const membersListPattern = /\/api\/organizations\/[0-9a-f-]{36}\/members(\?.*)?$/u;
const invitationsPattern = /\/api\/organizations\/[0-9a-f-]{36}\/invitations$/u;
const rolePattern = /\/api\/organizations\/[0-9a-f-]{36}\/members\/[0-9a-f-]{36}\/role$/u;
const blockPattern = /\/api\/organizations\/[0-9a-f-]{36}\/members\/[0-9a-f-]{36}\/block$/u;
const organizationsPattern = /\/api\/organizations$/u;
const joinPattern = /\/api\/invitations\/current\/membership$/u;

interface MemberListing {
  items: { accountId: string; name: string; email: string; isSelf: boolean }[];
  page: number;
  pageSize: number;
  total: number;
  viewerRole: string;
}

async function fulfillProblem(
  route: Route,
  status: number,
  code: string,
  headers: Record<string, string> = {},
): Promise<void> {
  await route.fulfill({
    status,
    headers,
    contentType: 'application/problem+json',
    body: JSON.stringify({ status, code }),
  });
}

async function mockProblem(
  page: Page,
  pattern: RegExp,
  method: string,
  status: number,
  code: string,
): Promise<void> {
  await page.route(pattern, async (route) => {
    if (route.request().method() !== method) {
      await route.fallback();

      return;
    }

    const headers: Record<string, string> =
      status === 429 ? { 'Retry-After': String(rateLimitSeconds) } : {};

    await fulfillProblem(route, status, code, headers);
  });
}

async function mockMemberListing(
  page: Page,
  build: (pageNumber: number) => Pick<MemberListing, 'items' | 'total'>,
): Promise<void> {
  await page.route(membersListPattern, async (route) => {
    if (route.request().method() !== 'GET') {
      await route.fallback();

      return;
    }

    const pageNumber = Number(new URL(route.request().url()).searchParams.get('page') ?? '1');
    const listing: MemberListing = {
      ...build(pageNumber),
      page: pageNumber,
      pageSize: 20,
      viewerRole: 'administrator',
    };

    await route.fulfill({ json: listing });
  });
}

function numberedMember(
  index: number,
  name: string,
  email: string,
): MemberListing['items'][number] {
  const suffix = String(index).padStart(12, '0');

  return { accountId: `00000000-0000-0000-0000-${suffix}`, name, email, isSelf: false };
}

async function mockOrganizations(page: Page): Promise<void> {
  const body = await page.evaluate(async (): Promise<{ items: Record<string, unknown>[] }> => {
    const response = await fetch('/api/organizations');

    return (await response.json()) as { items: Record<string, unknown>[] };
  });

  body.items.push(
    {
      organizationId: '00000000-0000-0000-0000-0000000000a1',
      name: 'Pied Piper',
      status: 'active',
      logoVersion: null,
      needsConfiguration: false,
      ready: true,
      role: 'member',
    },
    {
      organizationId: '00000000-0000-0000-0000-0000000000a2',
      name: 'Hooli Cloud',
      status: 'active',
      logoVersion: null,
      needsConfiguration: false,
      ready: true,
      role: 'administrator',
    },
  );
  await page.route(organizationsPattern, (route) => route.fulfill({ json: body }));
}

test.describe('@visual members screens', () => {
  test.beforeEach(({ freshInstallation }) => {
    expect(freshInstallation).toBeUndefined();
    test.skip(!test.info().project.name.endsWith('-desktop'), 'The sweep sets its own viewports.');
    test.setTimeout(1_800_000);
    prepareScreensFolder();
  });

  test('@visual lists and details', async ({
    page,
    context,
    mailbox,
    virtualAuthenticator,
    appLocale,
    copy,
    account,
    organization,
    members,
  }) => {
    const prefix = `members-${test.info().project.name.replace(/-desktop$/u, '')}`;
    const screens = { appLocale, copy, account, members, organization };
    const onboarding = {
      administrator: page,
      mailbox,
      virtualAuthenticator,
      screens,
      organizationName: installerOrganizationName,
    };

    await createInstallerAccount({ page, context, mailbox, virtualAuthenticator, ...screens });
    const organizationId = await openMembers(page, screens);

    await captureAllSizes(page, prefix, 'list-admin-alone');

    const memberDevice = await inviteAndAcceptNewMember({ ...onboarding, newcomer: peter });
    const blockedDevice = await inviteAndAcceptNewMember({ ...onboarding, newcomer: rosa });

    await gotoMembers(page, screens, organizationId);
    await captureAllSizes(page, prefix, 'list-admin-members');

    await memberDevice.page.reload();
    await expectMembersPage(memberDevice.page, members);
    await expect(memberRow(memberDevice.page, installerName)).toBeVisible();
    await captureAllSizes(memberDevice.page, prefix, 'list-member');
    await openMemberDetail(memberDevice.page, installerName);
    await captureAllSizes(memberDevice.page, prefix, 'detail-member-view');

    await openMemberDetail(page, peter.name);
    await captureAllSizes(page, prefix, 'detail-admin');
    await gotoMembers(page, screens, organizationId);
    await openMemberDetail(page, installerName);
    await captureAllSizes(page, prefix, 'detail-self');

    await gotoMembers(page, screens, organizationId);
    await openMemberDetail(page, rosa.name);
    await blockMember(page, members);
    await expect(page.getByText(members.blocked, { exact: true })).toBeVisible();
    await captureAllSizes(page, prefix, 'detail-blocked');

    await gotoMembers(page, screens, organizationId);
    await inviteMember(page, members, zoeEmail, 'administrator');
    await expireMemberInvitations();
    await inviteMember(page, members, yanEmail);
    await page.reload();
    await expect(
      memberRow(page, zoeEmail).getByText(members.expired, { exact: true }),
    ).toBeVisible();
    await expect(memberRow(page, rosa.name).getByText(members.blockedChip)).toBeVisible();
    await captureAllSizes(page, prefix, 'list-admin-full');

    await blockedDevice.page.goto(`/${appLocale}/organizations/${organizationId}/members`);
    await expect(blockedDevice.page.getByText(members.lostAccess)).toBeVisible();
    await captureAllSizes(blockedDevice.page, prefix, 'organizations-lost-access');

    await page.goto(`/${appLocale}/organizations/${organizationId}/members/${unknownMember}`);
    await expect(page.getByRole('heading', { name: members.goneTitle })).toBeVisible();
    await captureAllSizes(page, prefix, 'detail-gone');

    await mockMemberListing(page, (pageNumber) => {
      const total = 120;
      const first = (pageNumber - 1) * 20;

      return {
        total,
        items: Array.from({ length: Math.min(20, total - first) }, (_, offset) => {
          const label = String(first + offset + 1).padStart(3, '0');

          return numberedMember(
            first + offset + 1,
            `Member ${label}`,
            `member${label}@initech.example.test`,
          );
        }),
      };
    });
    await gotoMembers(page, screens, organizationId);
    await expect(memberRow(page, 'Member 001')).toBeVisible();
    await captureAllSizes(page, prefix, 'list-paging');
    await page.unrouteAll({ behavior: 'ignoreErrors' });

    await mockMemberListing(page, () => ({
      total: 3,
      items: [
        numberedMember(1, longName, longEmail),
        numberedMember(2, 'W'.repeat(60), `${'w'.repeat(60)}@${'x'.repeat(30)}.example.test`),
        numberedMember(3, 'Li Wei', 'li@example.test'),
      ],
    }));
    await gotoMembers(page, screens, organizationId);
    await expect(memberRow(page, 'Li Wei')).toBeVisible();
    await captureAllSizes(page, prefix, 'list-long-values');
    await page.unrouteAll({ behavior: 'ignoreErrors' });
  });

  test('@visual dialogs', async ({
    page,
    context,
    mailbox,
    virtualAuthenticator,
    appLocale,
    copy,
    account,
    organization,
    members,
  }) => {
    const prefix = `members-${test.info().project.name.replace(/-desktop$/u, '')}`;
    const screens = { appLocale, copy, account, members, organization };
    const dialog = page.getByRole('dialog');
    const inDialog = { dialog: true };

    await createInstallerAccount({ page, context, mailbox, virtualAuthenticator, ...screens });
    const organizationId = await openMembers(page, screens);

    await inviteAndAcceptNewMember({
      administrator: page,
      mailbox,
      virtualAuthenticator,
      screens,
      organizationName: installerOrganizationName,
      newcomer: peter,
    });
    await gotoMembers(page, screens, organizationId);
    await inviteMember(page, members, yanEmail);

    await page.getByRole('button', { name: members.invite, exact: true }).click();
    await expect(dialog.getByRole('heading', { name: members.inviteTitle })).toBeVisible();
    await captureAllSizes(page, prefix, 'invite-dialog', inDialog);

    await dialog.getByLabel(members.inviteEmailLabel).fill('not-an-address');
    await dialog.getByRole('button', { name: members.inviteSubmit }).click();
    await expect(dialog.getByText(members.emailFormat)).toBeVisible();
    await captureAllSizes(page, prefix, 'invite-dialog-error', inDialog);

    await dialog.getByLabel(members.inviteEmailLabel).fill(yanEmail);
    await dialog.getByRole('button', { name: members.inviteSubmit }).click();
    await expect(dialog.getByRole('alert').getByText(members.alreadyPending)).toBeVisible();
    await captureAllSizes(page, prefix, 'invite-dialog-already-pending', inDialog);

    await dialog.getByLabel(members.inviteEmailLabel).fill(peter.email);
    await dialog.getByRole('button', { name: members.inviteSubmit }).click();
    await expect(dialog.getByRole('alert').getByText(members.alreadyMember)).toBeVisible();
    await captureAllSizes(page, prefix, 'invite-dialog-already-member', inDialog);

    await mockProblem(page, invitationsPattern, 'POST', 429, 'rateLimit.exceeded');
    await dialog.getByLabel(members.inviteEmailLabel).fill(quinn.email);
    await dialog.getByRole('button', { name: members.inviteSubmit }).click();
    await expect(dialog.getByRole('alert').or(dialog.getByRole('status')).first()).toBeVisible();
    await captureAllSizes(page, prefix, 'invite-dialog-rate-limited', inDialog);
    await page.unrouteAll({ behavior: 'ignoreErrors' });
    await dialog.getByRole('button', { name: members.inviteCancel }).click();
    await expect(dialog).toHaveCount(0);

    await page.getByRole('button', { name: `${members.manageLabelPrefix} ${yanEmail}` }).click();
    await expect(page.getByRole('menuitem', { name: members.menuResend })).toBeVisible();
    await captureAllSizes(page, prefix, 'manage-menu', { dialog: true, focus: false });
    await page.keyboard.press('Escape');

    await manageInvitation(page, members, yanEmail, members.menuChange);
    await expect(dialog.getByRole('heading', { name: members.changeEmailTitle })).toBeVisible();
    await captureAllSizes(page, prefix, 'change-email-dialog', inDialog);
    await dialog.getByLabel(members.changeEmailLabel).fill('not-an-address');
    await dialog.getByRole('button', { name: members.changeEmailSubmit }).click();
    await expect(dialog.getByText(members.emailFormat)).toBeVisible();
    await captureAllSizes(page, prefix, 'change-email-dialog-error', inDialog);
    await dialog.getByRole('button', { name: members.inviteCancel }).click();
    await expect(dialog).toHaveCount(0);

    await manageInvitation(page, members, yanEmail, members.menuCancel);
    await expect(
      dialog.getByRole('heading', { name: members.cancelInvitationTitle }),
    ).toBeVisible();
    await captureAllSizes(page, prefix, 'cancel-invitation-dialog', inDialog);
    await dialog.getByRole('button', { name: members.cancelInvitationKeep }).click();
    await expect(dialog).toHaveCount(0);

    await openMemberDetail(page, peter.name);
    await page.getByRole('button', { name: members.changeRole, exact: true }).click();
    await expect(dialog.getByRole('heading', { name: members.roleTitle })).toBeVisible();
    await captureAllSizes(page, prefix, 'role-dialog', inDialog);
    await dialog.locator('mat-radio-button[value="administrator"]').getByRole('radio').check();
    await captureAllSizes(page, prefix, 'role-dialog-changed', inDialog);

    await mockProblem(page, rolePattern, 'PUT', 409, 'membership.lastAdministrator');
    await dialog.getByRole('button', { name: members.roleSave }).click();
    await expect(dialog.getByRole('alert').getByText(members.lastAdministrator)).toBeVisible();
    await captureAllSizes(page, prefix, 'role-dialog-last-administrator', inDialog);
    await page.unrouteAll({ behavior: 'ignoreErrors' });
    await dialog.getByRole('button', { name: members.inviteCancel }).click();
    await expect(dialog).toHaveCount(0);

    const staleTab = await context.newPage();

    await staleTab.goto(page.url());
    await changeRole(staleTab, members, 'administrator');
    await expect(staleTab.getByText(members.roleChanged)).toBeVisible();
    await staleTab.close();
    await changeRole(page, members, 'administrator');
    await expect(page.getByText(members.versionMismatch)).toBeVisible();
    await captureAllSizes(page, prefix, 'detail-version-mismatch');

    await page.getByRole('button', { name: members.block, exact: true }).click();
    await expect(dialog.getByRole('heading', { name: members.blockTitle })).toBeVisible();
    await captureAllSizes(page, prefix, 'block-dialog', inDialog);
    await mockProblem(page, blockPattern, 'POST', 429, 'rateLimit.exceeded');
    await dialog.getByRole('button', { name: members.blockConfirm }).click();
    await expect(dialog.getByRole('alert').or(dialog.getByRole('status')).first()).toBeVisible();
    await captureAllSizes(page, prefix, 'block-dialog-rate-limited', inDialog);
    await page.unrouteAll({ behavior: 'ignoreErrors' });
    await dialog.getByRole('button', { name: members.inviteCancel }).click();
    await expect(dialog).toHaveCount(0);

    await page.getByRole('button', { name: members.remove, exact: true }).click();
    await expect(dialog.getByRole('heading', { name: members.removeTitle })).toBeVisible();
    await captureAllSizes(page, prefix, 'remove-dialog', inDialog);
    await dialog.getByRole('button', { name: members.removeKeep }).click();
    await expect(dialog).toHaveCount(0);

    await blockMember(page, members);
    await expect(page.getByText(members.statusBlocked, { exact: true })).toBeVisible();
    await page.getByRole('button', { name: members.unblock, exact: true }).click();
    await expect(dialog.getByRole('heading', { name: members.unblockTitle })).toBeVisible();
    await captureAllSizes(page, prefix, 'unblock-dialog', inDialog);
    await dialog.getByRole('button', { name: members.inviteCancel }).click();
    await expect(dialog).toHaveCount(0);
  });

  test('@visual entry points and acceptance', async ({
    page,
    context,
    mailbox,
    virtualAuthenticator,
    appLocale,
    copy,
    account,
    organization,
    members,
  }) => {
    const prefix = `members-${test.info().project.name.replace(/-desktop$/u, '')}`;
    const screens = { appLocale, copy, account, members, organization };

    await createInstallerAccount({ page, context, mailbox, virtualAuthenticator, ...screens });
    await openSecurity(page, screens);
    await expect(
      page
        .getByRole('tabpanel')
        .getByRole('link', { name: members.securityMembersLink, exact: true }),
    ).toBeVisible();
    await captureAllSizes(page, prefix, 'security-members-link');

    await openSettings(page, appLocale);
    await expect(page.getByRole('heading', { name: organization.settingsTitle })).toBeVisible();
    await captureAllSizes(page, prefix, 'settings-members-link');
    const organizationId = organizationIdFrom(page);

    await mockOrganizations(page);
    await openSecurity(page, screens);
    await expect(
      page
        .getByRole('tabpanel')
        .getByRole('link', { name: members.securityMembersLink, exact: true }),
    ).toBeVisible();
    await captureAllSizes(page, prefix, 'security-members-link-several');
    await page.goto(`/${appLocale}/organizations`);
    await expect(page.getByText('Pied Piper')).toBeVisible();
    await captureAllSizes(page, prefix, 'organizations-roles');
    await page.unrouteAll({ behavior: 'ignoreErrors' });

    await gotoMembers(page, screens, organizationId);
    await inviteMember(page, members, peter.email);
    const invitation = await mailbox.invitationTo(peter.email);
    const device = await virtualAuthenticator.openNewPersonDevice();
    const person = device.page;
    const roleTitle = members.invitedTitle(installerOrganizationName, members.roleMember);

    await openOrganizationInvitation(person, invitation.link, appLocale, roleTitle);
    await captureAllSizes(person, prefix, 'accept-name');
    await person.goto('about:blank');
    await openOrganizationInvitation(person, invitation.link, appLocale, roleTitle);
    await submitName(person, copy, peter.name);
    await expect(person.getByRole('heading', { name: copy.passkeyTitle })).toBeVisible();
    await captureAllSizes(person, prefix, 'accept-passkey');
    await createPasskey(person, copy);
    await expect(person.getByRole('heading', { name: copy.recoveryKeyTitle })).toBeVisible();
    await captureAllSizes(person, prefix, 'accept-recovery-key');
    await person.getByRole('checkbox', { name: copy.recoveryKeySaved }).check();
    await person.getByRole('button', { name: copy.recoveryKeyContinue }).click();
    await expectOrganizationOverview(person, appLocale, installerOrganizationName);
    await captureAllSizes(person, prefix, 'accept-landing');

    await page.reload();
    await openMemberDetail(page, peter.name);
    await removeMember(page, members);
    await expect(page.getByText(members.messageRemoved)).toBeVisible();
    await submitInvitation(page, members, peter.email);
    await expect(page.getByText(members.messageInvited)).toBeVisible();
    const secondInvitation = await mailbox.invitationTo(peter.email, {
      excludeLinks: [invitation.link],
    });

    await openOrganizationInvitation(
      page,
      secondInvitation.link,
      appLocale,
      organization.wrongAccountTitle,
    );
    await captureAllSizes(page, prefix, 'join-wrong-account');

    await device.context.clearCookies();
    await openOrganizationInvitation(person, secondInvitation.link, appLocale, roleTitle);
    await captureAllSizes(person, prefix, 'join-signed-out');
    await person.getByRole('link', { name: organization.signIn }).click();
    await expect(person.getByRole('heading', { name: account.signInTitle })).toBeVisible();
    await person.getByRole('button', { name: account.signInSubmit }).click();
    await expect(
      person.getByRole('heading', { name: organization.joinTitle(installerOrganizationName) }),
    ).toBeVisible();
    await captureAllSizes(person, prefix, 'join-ready');

    await mockProblem(person, joinPattern, 'POST', 409, 'membership.alreadyMember');
    await person.getByRole('button', { name: organization.joinSubmit }).click();
    await expect(person.getByRole('alert').getByText(members.alreadyMember)).toBeVisible();
    await captureAllSizes(person, prefix, 'join-already-member');
    await person.unrouteAll({ behavior: 'ignoreErrors' });

    await person.getByRole('button', { name: organization.joinSubmit }).click();
    await expectOrganizationOverview(person, appLocale, installerOrganizationName);
    await captureAllSizes(person, prefix, 'join-landing');
  });
});
