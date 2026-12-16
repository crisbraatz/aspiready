import { expect, test } from '../fixtures';
import { expectNoAccessibilityViolations } from '../support/accessibility';
import { createInstallerAccount, installerName } from '../support/account-flow';
import { type MailMessage } from '../support/mailbox';
import {
  blockMember,
  changeRole,
  expectMembersPage,
  gotoMembers,
  inviteAndAcceptNewMember,
  inviteMember,
  memberRow,
  openMemberDetail,
  openMembers,
  peter,
  removeMember,
  unblockMember,
} from '../support/member-flow';
import {
  installerOrganizationName,
  openOrganizationInvitation,
} from '../support/organization-flow';
import { expectOrganizationOverview, openMembersFromSidebar } from '../support/shell-flow';

function expectPlainNotification(mail: MailMessage): void {
  expect(mail.text).toContain(installerOrganizationName);
  expect(mail.html).toContain(installerOrganizationName);
  expect(mail.text).not.toMatch(/token=|\/invitation/u);
}

test.describe('manage members', () => {
  test.skip(
    ({ isMobile, colorScheme }) => isMobile || colorScheme !== 'light',
    'The member management flow is checked once per locale.',
  );

  test.beforeEach(({ freshInstallation }) => {
    expect(freshInstallation).toBeUndefined();
  });

  test('role, block, unblock and remove take effect on the next request', async ({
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
    const screens = { appLocale, copy, account, members, organization };
    const inviteButton = (target: typeof page) =>
      target.getByRole('button', { name: members.invite, exact: true });

    await createInstallerAccount({ page, context, mailbox, virtualAuthenticator, ...screens });
    const organizationId = await openMembers(page, screens);
    const device = await inviteAndAcceptNewMember({
      administrator: page,
      mailbox,
      virtualAuthenticator,
      screens,
      organizationName: installerOrganizationName,
      newcomer: peter,
    });
    const person = device.page;

    await page.reload();
    await openMemberDetail(page, installerName);
    for (const name of [members.changeRole, members.block, members.remove]) {
      const action = page.getByRole('button', { name, exact: true });

      await expect(action).toHaveAttribute('aria-disabled', 'true');
      await expect(action).toHaveAccessibleDescription(members.selfReason);
    }
    await expect(page.getByText(members.selfReason)).toBeVisible();
    await expectNoAccessibilityViolations(page);

    await gotoMembers(page, screens, organizationId);
    await openMemberDetail(page, peter.name);
    await changeRole(page, members, 'administrator');
    await expect(page.getByText(members.roleChanged)).toBeVisible();
    await expect(page.getByText(members.roleAdministrator, { exact: true })).toBeVisible();
    expectPlainNotification(await mailbox.messageTo(peter.email, members.roleChangedSubject));

    await person.reload();
    await expect(inviteButton(person)).toBeVisible();

    await changeRole(page, members, 'member');
    await expect(page.getByText(members.roleMember, { exact: true })).toBeVisible();
    await person.reload();
    await expect(memberRow(person, installerName).getByRole('link')).toBeVisible();
    await expect(inviteButton(person)).toHaveCount(0);

    await blockMember(page, members);
    await expect(page.getByText(members.blocked, { exact: true })).toBeVisible();
    await expect(page.getByText(members.statusBlocked, { exact: true })).toBeVisible();
    expectPlainNotification(await mailbox.messageTo(peter.email, members.blockedSubject));

    await memberRow(person, installerName).getByRole('link').click();
    await expect(person).toHaveURL(new RegExp(`/${appLocale}/organizations$`, 'u'));
    await expect(person.getByText(members.lostAccess)).toBeVisible();
    await expect(person.getByRole('listitem')).toHaveCount(0);
    await expectNoAccessibilityViolations(person);

    await gotoMembers(page, screens, organizationId);
    await expect(memberRow(page, peter.name).getByText(members.blockedChip)).toBeVisible();
    await openMemberDetail(page, peter.name);
    await unblockMember(page, members);
    await expect(page.getByText(members.unblocked)).toBeVisible();
    expectPlainNotification(await mailbox.messageTo(peter.email, members.unblockedSubject));

    await gotoMembers(person, screens, organizationId);
    await expect(memberRow(person, peter.name)).toContainText(members.you);

    await removeMember(page, members);
    await expectMembersPage(page, members);
    await expect(page.getByText(members.messageRemoved)).toBeVisible();
    await expect(memberRow(page, peter.name)).toHaveCount(0);
    expectPlainNotification(await mailbox.messageTo(peter.email, members.removedSubject));

    await person.goto(`/${appLocale}/organizations/${organizationId}/members`);
    await expect(person).toHaveURL(new RegExp(`/${appLocale}/organizations$`, 'u'));
    await expect(person.getByText(members.lostAccess)).toBeVisible();

    await inviteMember(page, members, peter.email);
    const invitation = await mailbox.invitationTo(peter.email);

    await openOrganizationInvitation(
      person,
      invitation.link,
      appLocale,
      organization.joinTitle(installerOrganizationName),
    );
    await person.getByRole('button', { name: organization.joinSubmit }).click();
    await expectOrganizationOverview(person, appLocale, installerOrganizationName);
    await openMembersFromSidebar(person, appLocale);
    await expectMembersPage(person, members);
    await expect(memberRow(person, peter.name)).toContainText(members.you);

    await page.reload();
    await expect(memberRow(page, peter.name)).toBeVisible();
    await openMemberDetail(page, peter.name);
    await expect(page.getByText(members.roleMember, { exact: true })).toBeVisible();
  });

  test('reloads the member with a message after a stale change from another tab', async ({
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
    const screens = { appLocale, copy, account, members, organization };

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
    await page.reload();
    await openMemberDetail(page, peter.name);

    const staleTab = await context.newPage();

    await staleTab.goto(page.url());
    await expect(staleTab.getByRole('heading', { name: peter.name, level: 1 })).toBeVisible();
    await changeRole(staleTab, members, 'administrator');
    await expect(staleTab.getByText(members.roleChanged)).toBeVisible();

    await changeRole(page, members, 'administrator');
    await expect(page.getByText(members.versionMismatch)).toBeVisible();
    await expect(page.getByText(members.roleAdministrator, { exact: true })).toBeVisible();
    await expectNoAccessibilityViolations(page);
    await staleTab.close();
  });
});
