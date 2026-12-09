import { expect, test } from '../fixtures';
import { expectNoAccessibilityViolations } from '../support/accessibility';
import { createInstallerAccount } from '../support/account-flow';
import {
  confirmInvitationCancellation,
  expectInvalidLink,
  expireMemberInvitations,
  inviteMember,
  manageInvitation,
  memberRow,
  openInvitationLink,
  openMembers,
  quinn,
} from '../support/member-flow';
import { installerOrganizationName } from '../support/organization-flow';

const quinnChanged = 'quinn.changed@initech.example.test';
const rosaEmail = 'rosa@initech.example.test';

test.describe('manage pending member invitations', () => {
  test.skip(
    ({ isMobile, colorScheme }) => isMobile || colorScheme !== 'light',
    'The invitation management flow is checked once per locale.',
  );

  test.beforeEach(({ freshInstallation }) => {
    expect(freshInstallation).toBeUndefined();
  });

  test('resend, change and cancel invalidate the previous link', async ({
    page,
    context,
    browser,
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
    await inviteMember(page, members, quinn.email);
    const first = await mailbox.invitationTo(quinn.email);
    const visitor = await browser.newContext({ locale: appLocale });
    const visitorPage = await visitor.newPage();

    await manageInvitation(page, members, quinn.email, members.menuResend);
    await expect(page.getByText(members.messageResent)).toBeVisible();
    const second = await mailbox.invitationTo(quinn.email, { excludeLinks: [first.link] });

    expect(second.link).not.toBe(first.link);
    await expectInvalidLink(visitorPage, first.link, appLocale, copy);
    await openInvitationLink(
      visitorPage,
      second.link,
      appLocale,
      members.invitedTitle(installerOrganizationName, members.roleMember),
    );
    await expectNoAccessibilityViolations(visitorPage);

    await manageInvitation(page, members, quinn.email, members.menuChange);
    const dialog = page.getByRole('dialog');

    await expect(dialog.getByRole('heading', { name: members.changeEmailTitle })).toBeVisible();
    await dialog.getByLabel(members.changeEmailLabel).fill(quinnChanged);
    await dialog.getByRole('button', { name: members.changeEmailSubmit }).click();
    await expect(dialog).toHaveCount(0);
    await expect(page.getByText(members.messageChanged)).toBeVisible();
    await expect(memberRow(page, quinnChanged)).toBeVisible();
    await expect(memberRow(page, quinn.email)).toHaveCount(0);
    const third = await mailbox.invitationTo(quinnChanged);

    await expectInvalidLink(visitorPage, second.link, appLocale, copy);
    await openInvitationLink(
      visitorPage,
      third.link,
      appLocale,
      members.invitedTitle(installerOrganizationName, members.roleMember),
    );

    await manageInvitation(page, members, quinnChanged, members.menuCancel);
    await confirmInvitationCancellation(page, members);
    await expect(page.getByText(members.messageCancelled)).toBeVisible();
    await expect(page.getByText(members.pendingEmpty)).toBeVisible();
    await expectInvalidLink(visitorPage, third.link, appLocale, copy);
    await visitor.close();
  });

  test('an expired invitation keeps an Expired chip until it is resent', async ({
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
    await inviteMember(page, members, rosaEmail);
    await expect(memberRow(page, rosaEmail).getByText(members.expired)).toHaveCount(0);

    await expireMemberInvitations();
    await page.reload();
    await expect(memberRow(page, rosaEmail).getByText(members.expired)).toBeVisible();
    await expectNoAccessibilityViolations(page);

    await manageInvitation(page, members, rosaEmail, members.menuResend);
    await expect(page.getByText(members.messageResent)).toBeVisible();
    await expect(memberRow(page, rosaEmail).getByText(members.expired)).toHaveCount(0);
  });
});
