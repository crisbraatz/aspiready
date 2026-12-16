import { expect, test } from '../fixtures';
import { expectNoAccessibilityViolations } from '../support/accessibility';
import { createInstallerAccount, installerName } from '../support/account-flow';
import {
  acceptAsNewMember,
  expectMembersPage,
  inviteAndAcceptNewMember,
  inviteMember,
  joinAsExistingAccount,
  memberRow,
  openMemberDetail,
  openMembers,
  peter,
  quinn,
  removeMember,
  submitInvitation,
} from '../support/member-flow';
import {
  installerOrganizationName,
  openOrganizationInvitation,
} from '../support/organization-flow';
import { expectOrganizationOverview, openMembersFromSidebar } from '../support/shell-flow';

test.describe('invite and accept a member', () => {
  test.skip(
    ({ isMobile, colorScheme }) => isMobile || colorScheme !== 'light',
    'The member invitation flow is checked once per locale.',
  );

  test.beforeEach(({ freshInstallation }) => {
    expect(freshInstallation).toBeUndefined();
  });

  test('a new person accepts with a new account and lands on the organization overview', async ({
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
    await inviteMember(page, members, peter.email);
    const invitation = await mailbox.invitationTo(peter.email);

    expect(invitation.subject).toBe(members.emailSubject);
    expect(invitation.text).toContain(installerOrganizationName);
    await expect(memberRow(page, peter.email)).toContainText(members.roleMember);

    const device = await virtualAuthenticator.openNewPersonDevice();

    await acceptAsNewMember(
      device.page,
      invitation.link,
      screens,
      installerOrganizationName,
      peter,
    );

    await expectOrganizationOverview(device.page, appLocale, installerOrganizationName);
    await openMembersFromSidebar(device.page, appLocale);
    await expect(memberRow(device.page, peter.name)).toContainText(members.you);
    await expect(memberRow(device.page, installerName)).toBeVisible();
    await expectNoAccessibilityViolations(device.page);

    await page.reload();
    await expectMembersPage(page, members);
    await expect(page.getByText(members.pendingEmpty)).toBeVisible();
    await openMemberDetail(page, peter.name);
    await expect(page.getByText(members.roleMember, { exact: true })).toBeVisible();
    await expect(page.getByText(members.statusActive, { exact: true })).toBeVisible();
  });

  test('an existing account signs in and joins with the invited role', async ({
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
    const device = await inviteAndAcceptNewMember({
      administrator: page,
      mailbox,
      virtualAuthenticator,
      screens,
      organizationName: installerOrganizationName,
      newcomer: peter,
    });
    const firstLink = (await mailbox.invitationTo(peter.email)).link;

    await page.reload();
    await openMemberDetail(page, peter.name);
    await removeMember(page, members);
    await expectMembersPage(page, members);
    await expect(page.getByText(members.messageRemoved)).toBeVisible();

    await inviteMember(page, members, peter.email, 'administrator');
    const secondLink = (await mailbox.invitationTo(peter.email, { excludeLinks: [firstLink] }))
      .link;

    await device.context.clearCookies();
    await joinAsExistingAccount(device.page, secondLink, screens, installerOrganizationName);

    await expectOrganizationOverview(device.page, appLocale, installerOrganizationName);
    await openMembersFromSidebar(device.page, appLocale);
    await expect(
      device.page.getByRole('button', { name: members.invite, exact: true }),
    ).toBeVisible();
    await expect(memberRow(device.page, peter.name)).toContainText(members.you);
    await expectNoAccessibilityViolations(device.page);

    await page.reload();
    await openMemberDetail(page, peter.name);
    await expect(page.getByText(members.roleAdministrator, { exact: true })).toBeVisible();
  });

  test('refuses the wrong account, a duplicate invitation and an existing member', async ({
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
    const dialog = page.getByRole('dialog');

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

    await inviteAndAcceptNewMember({
      administrator: page,
      mailbox,
      virtualAuthenticator,
      screens,
      organizationName: installerOrganizationName,
      newcomer: quinn,
    });
    const firstQuinnLink = (await mailbox.invitationTo(quinn.email)).link;

    await page.reload();
    await openMemberDetail(page, quinn.name);
    await removeMember(page, members);
    await expect(page.getByText(members.messageRemoved)).toBeVisible();
    await inviteMember(page, members, quinn.email);
    const quinnInvitation = await mailbox.invitationTo(quinn.email, {
      excludeLinks: [firstQuinnLink],
    });

    await openOrganizationInvitation(
      device.page,
      quinnInvitation.link,
      appLocale,
      organization.wrongAccountTitle,
    );
    await expect(device.page.getByText(quinn.email)).toHaveCount(0);
    await expectNoAccessibilityViolations(device.page);

    await submitInvitation(page, members, quinn.email);
    await expect(dialog.getByRole('alert').getByText(members.alreadyPending)).toBeVisible();
    await expectNoAccessibilityViolations(page);

    await dialog.getByLabel(members.inviteEmailLabel).fill(peter.email);
    await dialog.getByRole('button', { name: members.inviteSubmit }).click();
    await expect(dialog.getByRole('alert').getByText(members.alreadyMember)).toBeVisible();

    await dialog.getByLabel(members.inviteEmailLabel).fill('not-an-address');
    await dialog.getByRole('button', { name: members.inviteSubmit }).click();
    await expect(dialog.getByText(members.emailFormat)).toBeVisible();
    await expectNoAccessibilityViolations(page);

    await dialog.getByRole('button', { name: members.inviteCancel }).click();
    await expect(dialog).toHaveCount(0);
    await expect(memberRow(page, quinn.email)).toHaveCount(1);
  });
});
