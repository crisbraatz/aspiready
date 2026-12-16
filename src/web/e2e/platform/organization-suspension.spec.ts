import { expect, test } from '../fixtures';
import { expectNoAccessibilityViolations } from '../support/accessibility';
import { createInstallerAccount, openSecurity } from '../support/account-flow';
import { markPng } from '../support/images';
import {
  expectInvalidLink,
  gotoMembers,
  inviteAndAcceptNewMember,
  inviteMember,
  memberRow,
  openInvitationLink,
  openMembers,
  peter,
  quinn,
} from '../support/member-flow';
import {
  chooseLogoFile,
  fetchStatus,
  installerOrganizationName,
  shownLogoUrl,
} from '../support/organization-flow';
import {
  gotoOrganizationDetail,
  reactivateOrganization,
  suspendOrganization,
} from '../support/platform-flow';
import { openSettings } from '../support/shell-flow';

test.describe('organization suspension', () => {
  test.skip(
    ({ isMobile, colorScheme }) => isMobile || colorScheme !== 'light',
    'The organization suspension flow is checked once per locale.',
  );

  test.beforeEach(({ freshInstallation }) => {
    expect(freshInstallation).toBeUndefined();
  });

  test('suspending closes the organization to its members and reactivating restores it', async ({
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
    await openSettings(page, appLocale);
    await chooseLogoFile(page, markPng(160, 160));
    await expect(page.getByText(organization.settingsLogoSaved)).toBeVisible();
    const logoUrl = await shownLogoUrl(page);

    const organizationId = await openMembers(page, screens);
    const device = await inviteAndAcceptNewMember({
      administrator: page,
      mailbox,
      virtualAuthenticator,
      screens,
      organizationName: installerOrganizationName,
      newcomer: peter,
      role: 'administrator',
    });
    const person = device.page;

    await gotoMembers(page, screens, organizationId);
    await inviteMember(page, members, quinn.email);
    const invitation = await mailbox.invitationTo(quinn.email);

    await person.reload();
    expect(await fetchStatus(person, logoUrl)).toBe(200);

    await gotoOrganizationDetail(page, screens, organizationId, installerOrganizationName);
    await suspendOrganization(page, platform, installerOrganizationName);
    await expect(page.getByText(platform.statusSuspended, { exact: true }).first()).toBeVisible();
    await expect(
      page.getByRole('button', { name: platform.reactivate, exact: true }),
    ).toBeVisible();
    await expectNoAccessibilityViolations(page);

    await memberRow(person, peter.name).getByRole('link').click();
    await expect(person).toHaveURL(new RegExp(`/${appLocale}/organizations$`, 'u'));
    await expect(person.getByText(members.lostAccess)).toBeVisible();
    await expect(person.getByRole('listitem')).toHaveCount(0);
    await expectNoAccessibilityViolations(person);

    await openSecurity(person, screens);
    await expect(
      person.getByRole('link', { name: members.securityMembersLink, exact: true }),
    ).toHaveCount(0);
    expect(await fetchStatus(person, logoUrl)).toBe(404);

    const stranger = await virtualAuthenticator.openNewPersonDevice();

    await expectInvalidLink(stranger.page, invitation.link, appLocale, copy);
    await expectNoAccessibilityViolations(stranger.page);

    await page.reload();
    await expect(memberRow(page, peter.name)).toBeVisible();
    await expect(page.getByRole('listitem').filter({ hasText: quinn.email })).toBeVisible();

    expect((await mailbox.messageTo(peter.email, platform.suspendedSubject)).text).toContain(
      installerOrganizationName,
    );
    expect(
      (await mailbox.messageTo(mailbox.installerEmail, platform.suspendedSubject)).text,
    ).toContain(installerOrganizationName);

    await reactivateOrganization(page, platform, installerOrganizationName);
    expect((await mailbox.messageTo(peter.email, platform.reactivatedSubject)).text).toContain(
      installerOrganizationName,
    );

    await gotoMembers(person, screens, organizationId);
    await expect(memberRow(person, peter.name)).toContainText(members.you);
    await expect(person.getByRole('button', { name: members.invite, exact: true })).toBeVisible();
    expect(await fetchStatus(person, logoUrl)).toBe(200);

    await openInvitationLink(
      stranger.page,
      invitation.link,
      appLocale,
      members.invitedTitle(installerOrganizationName, members.roleMember),
    );
    await expectNoAccessibilityViolations(stranger.page);
  });
});
