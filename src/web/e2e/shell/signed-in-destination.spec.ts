import { expect, test } from '../fixtures';
import {
  createInstallerAccount,
  expectSignedInLanding,
  openSignIn,
  signInWithPasskey,
  signOut,
} from '../support/account-flow';
import {
  inviteAndAcceptNewMember,
  openMemberDetail,
  openMembers,
  peter,
  removeMember,
} from '../support/member-flow';
import { installerOrganizationName } from '../support/organization-flow';
import { gotoAccounts, grantAdministrator, openAccountDetail } from '../support/platform-flow';
import { joinSecondOrganization, secondOrganizationName } from '../support/second-organization';
import {
  expectOrganizationOverview,
  mainContent,
  organizationIdOfUrl,
  organizationStorageKey,
  shellOf,
  sidebarNavigation,
} from '../support/shell-flow';

test.describe('where signing in lands', () => {
  test.skip(
    ({ isMobile, colorScheme }) => isMobile || colorScheme !== 'light',
    'The destination rules are checked once per locale.',
  );

  test.beforeEach(({ freshInstallation }) => {
    expect(freshInstallation).toBeUndefined();
  });

  test('goes to the last used organization, then the list when none is remembered', async ({
    page,
    context,
    mailbox,
    virtualAuthenticator,
    appLocale,
    copy,
    account,
    organization,
  }) => {
    const screens = { appLocale, copy, account };

    await createInstallerAccount({ page, context, mailbox, virtualAuthenticator, ...screens });
    const firstId = organizationIdOfUrl(page.url());
    const firstInvitation = await mailbox.latestInvitationLink();

    await joinSecondOrganization({ page, mailbox, appLocale, organization, firstInvitation });
    const secondId = organizationIdOfUrl(page.url());

    expect(secondId).not.toBe(firstId);
    expect(await page.evaluate((key) => localStorage.getItem(key), organizationStorageKey)).toBe(
      secondId,
    );

    await signOut(page, screens);
    await signInWithPasskey(page, screens);
    await expectOrganizationOverview(page, appLocale, secondOrganizationName);

    await page.goto(`/${appLocale}/organizations/${firstId}`);
    await expectOrganizationOverview(page, appLocale, installerOrganizationName);
    await page.goto(`/${appLocale}/`);
    await expectOrganizationOverview(page, appLocale, installerOrganizationName);

    await signOut(page, screens);
    await signInWithPasskey(page, screens);
    await expectOrganizationOverview(page, appLocale, installerOrganizationName);

    await page.evaluate((key) => {
      localStorage.removeItem(key);
    }, organizationStorageKey);
    await signOut(page, screens);
    await signInWithPasskey(page, screens);

    await expect(page).toHaveURL(new RegExp(`/${appLocale}/organizations$`, 'u'));
    await expect(
      mainContent(page).getByRole('heading', { name: organization.organizationsTitle, level: 1 }),
    ).toBeVisible();
    await expect(page.getByText(installerOrganizationName, { exact: true })).toBeVisible();
    await expect(page.getByText(secondOrganizationName, { exact: true })).toBeVisible();

    await page.evaluate(
      (entry) => {
        localStorage.setItem(entry.key, entry.value);
      },
      {
        key: organizationStorageKey,
        value: '00000000-0000-0000-0000-000000000000',
      },
    );
    await page.goto(`/${appLocale}/`);
    await expect(page).toHaveURL(new RegExp(`/${appLocale}/organizations$`, 'u'));
  });

  test('uses a valid internal return address and ignores hostile ones', async ({
    page,
    context,
    mailbox,
    virtualAuthenticator,
    appLocale,
    copy,
    account,
  }) => {
    const screens = { appLocale, copy, account };

    await createInstallerAccount({ page, context, mailbox, virtualAuthenticator, ...screens });
    await signOut(page, screens);

    await page.goto(
      `/${appLocale}/sign-in?returnUrl=${encodeURIComponent('/account/preferences')}`,
    );
    await signInWithPasskey(page, screens);
    await expect(page).toHaveURL(new RegExp(`/${appLocale}/account/preferences$`, 'u'));

    for (const hostile of ['//evil.example', 'https://evil.example', '/\\evil']) {
      await signOut(page, screens);
      await page.goto(`/${appLocale}/sign-in?returnUrl=${encodeURIComponent(hostile)}`);
      await signInWithPasskey(page, screens);

      await expectSignedInLanding(page, screens);
      expect(new URL(page.url()).hostname).toBe('localhost');
    }
  });

  test('sends a person without organizations to the empty state and a platform administrator to the platform', async ({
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
    const shell = shellOf(appLocale);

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

    await page.reload();
    await openMemberDetail(page, peter.name);
    await removeMember(page, members);
    await expect(page.getByText(members.messageRemoved)).toBeVisible();

    await person.goto(`/${appLocale}/organizations`);
    await signOut(person, screens);
    await openSignIn(person, screens);
    await signInWithPasskey(person, screens);

    await expect(person).toHaveURL(new RegExp(`/${appLocale}/organizations$`, 'u'));
    await expect(
      mainContent(person).getByRole('heading', { name: shell.noOrganizationTitle }),
    ).toBeVisible();
    await expect(person.getByRole('link', { name: shell.noOrganizationPlatformLink })).toHaveCount(
      0,
    );
    await expect(sidebarNavigation(person, appLocale).getByRole('link')).toHaveText([
      shell.organizations,
    ]);
    await expect(
      person.getByRole('button', { name: shell.switcherChoose, exact: true }),
    ).toBeVisible();

    await gotoAccounts(page, screens);
    await openAccountDetail(page, peter.name);
    await grantAdministrator(page, platform, peter.name);

    await person.goto(`/${appLocale}/organizations`);
    await expect(
      person.getByRole('link', { name: shell.noOrganizationPlatformLink }),
    ).toBeVisible();
    await signOut(person, screens);
    await openSignIn(person, screens);
    await signInWithPasskey(person, screens);

    await expect(person).toHaveURL(new RegExp(`/${appLocale}/platform/organizations$`, 'u'));
    await expect(person.getByText(shell.adminBadge, { exact: true })).toBeVisible();
  });
});
