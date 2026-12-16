import { expect, test } from '../fixtures';
import { expectNoAccessibilityViolations } from '../support/accessibility';
import { createInstallerAccount, installerName } from '../support/account-flow';
import {
  fetchAnswer,
  inviteAndAcceptNewMember,
  memberRow,
  openMemberDetail,
  openMembers,
  peter,
  removeMember,
} from '../support/member-flow';
import { installerOrganizationName } from '../support/organization-flow';
import { shellOf, sidebarLink } from '../support/shell-flow';

test.describe('what a member and an outsider can see', () => {
  test.skip(
    ({ isMobile, colorScheme }) => isMobile || colorScheme !== 'light',
    'The visibility flow is checked once per locale.',
  );

  test.beforeEach(({ freshInstallation }) => {
    expect(freshInstallation).toBeUndefined();
  });

  test('a member sees no administration, and a removed person sees nothing', async ({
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
    const base = `/api/organizations/${organizationId}`;

    await expect(sidebarLink(person, appLocale, shellOf(appLocale).members)).toBeVisible();
    await expect(sidebarLink(person, appLocale, shellOf(appLocale).settings)).toHaveCount(0);
    await expect(person.getByRole('heading', { name: members.activeTitle })).toBeVisible();
    await expect(person.getByRole('heading', { name: members.pendingTitle })).toHaveCount(0);
    await expect(person.getByRole('heading', { name: members.blockedTitle })).toHaveCount(0);
    await expect(person.getByRole('button', { name: members.invite, exact: true })).toHaveCount(0);
    await expect(person.getByRole('link', { name: members.settings, exact: true })).toHaveCount(0);
    await expectNoAccessibilityViolations(person);

    await openMemberDetail(person, installerName);
    await expect(person.getByRole('heading', { name: members.accessTitle })).toHaveCount(0);
    await expect(person.getByRole('button', { name: members.remove, exact: true })).toHaveCount(0);
    await expect(person.getByText(installerName, { exact: true }).first()).toBeVisible();
    await expectNoAccessibilityViolations(person);

    expect(await fetchAnswer(person, `${base}/members`)).toEqual({ status: 200, code: null });
    expect(await fetchAnswer(person, `${base}/blocked-members`)).toEqual({
      status: 403,
      code: 'authorization.forbidden',
    });
    expect(await fetchAnswer(person, `${base}/invitations`)).toEqual({
      status: 403,
      code: 'authorization.forbidden',
    });

    await person.goto(`/${appLocale}/organizations`);
    await expect(person).toHaveURL(
      new RegExp(`/${appLocale}/organizations/${organizationId}$`, 'u'),
    );

    await page.reload();
    await openMemberDetail(page, peter.name);
    await removeMember(page, members);
    await expect(memberRow(page, peter.name)).toHaveCount(0);

    for (const path of [`${base}/members`, `${base}/blocked-members`, `${base}/invitations`]) {
      expect(await fetchAnswer(person, path)).toEqual({
        status: 404,
        code: 'organization.notFound',
      });
    }
  });
});
