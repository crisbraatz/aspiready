import { expect, test } from '../fixtures';
import { expectNoAccessibilityViolations } from '../support/accessibility';
import { createInstallerAccount, installerName, signInWithPasskey } from '../support/account-flow';
import { type MailMessage } from '../support/mailbox';
import {
  expectMembersPage,
  inviteAndAcceptNewMember,
  memberRow,
  membersPath,
  openMembers,
  peter,
} from '../support/member-flow';
import { installerOrganizationName } from '../support/organization-flow';
import {
  blockAccount,
  gotoAccounts,
  openAccountDetail,
  unblockAccount,
} from '../support/platform-flow';
import { openRecovery, readCode, requestCode } from '../support/recovery-flow';

function expectNotificationWithoutAction(mail: MailMessage, name: string): void {
  expect(mail.text).toContain(name);
  expect(mail.text).not.toMatch(/token=|\/invitation/u);
  expect(mail.html).not.toMatch(/token=|\/invitation/u);
}

test.describe('block and unblock accounts', () => {
  test.skip(
    ({ isMobile, colorScheme }) => isMobile || colorScheme !== 'light',
    'The account blocking flow is checked once per locale.',
  );

  test.beforeEach(({ freshInstallation }) => {
    expect(freshInstallation).toBeUndefined();
  });

  test('blocking ends every session and sign-in, and unblocking restores the same role', async ({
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
    recovery,
  }) => {
    const screens = { appLocale, copy, account, members, organization, platform, recovery };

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

    await gotoAccounts(page, screens);
    await openAccountDetail(page, peter.name);
    await expect(page.getByText(platform.sessions)).toBeVisible();
    await blockAccount(page, platform, peter.name);
    await expect(page.getByText(platform.blocked, { exact: true }).first()).toBeVisible();
    await expect(page.getByRole('button', { name: platform.unblock, exact: true })).toBeVisible();
    await expectNoAccessibilityViolations(page);

    await memberRow(person, installerName).getByRole('link').click();
    await expect(person).toHaveURL(/\/sign-in/u);
    await expect(person.getByRole('heading', { name: account.signInTitle })).toBeVisible();

    await signInWithPasskey(person, screens);
    await expect(person.getByText(account.signInFailed)).toBeVisible();
    await expectNoAccessibilityViolations(person);

    const stranger = await virtualAuthenticator.openNewPersonDevice();
    const before = await mailbox.countMessagesTo(peter.email);

    await openRecovery(stranger.page, screens);
    await requestCode(stranger.page, screens, peter.email);
    await expectNoAccessibilityViolations(stranger.page);
    await openRecovery(stranger.page, screens);
    await requestCode(stranger.page, screens, mailbox.installerEmail);
    await readCode(screens, mailbox);
    expect(await mailbox.countMessagesTo(peter.email)).toBe(before);

    expectNotificationWithoutAction(
      await mailbox.messageTo(peter.email, platform.blockedSubject),
      peter.name,
    );

    await unblockAccount(page, platform, peter.name);
    expectNotificationWithoutAction(
      await mailbox.messageTo(peter.email, platform.unblockedSubject),
      peter.name,
    );

    await person.reload();
    await expect(person).toHaveURL(/\/sign-in/u);
    await signInWithPasskey(person, screens);
    await expect(person).toHaveURL(
      new RegExp(`/${appLocale}/organizations/${organizationId}/members/`, 'u'),
    );
    await expect(person.getByRole('heading', { name: installerName, level: 1 })).toBeVisible();

    await person.goto(membersPath(appLocale, organizationId));
    await expectMembersPage(person, members);
    await expect(memberRow(person, peter.name)).toContainText(members.you);
    await expect(person.getByRole('button', { name: members.invite, exact: true })).toHaveCount(0);

    await page.reload();
    await expect(page.getByRole('button', { name: platform.block, exact: true })).toBeVisible();
    await gotoAccounts(page, screens);
    await expect(memberRow(page, peter.name)).toContainText(platform.active);
  });

  test('disables the actions on the own account and says why', async ({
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
    await gotoAccounts(page, screens);
    await openAccountDetail(page, installerName);
    await expect(page.getByText(platform.administratorChip, { exact: true })).toBeVisible();

    for (const name of [platform.block, platform.administratorRemove]) {
      const action = page.getByRole('button', { name, exact: true });

      await expect(action).toHaveAttribute('aria-disabled', 'true');
      await expect(action).toHaveAccessibleDescription(platform.selfReason);
    }

    await expect(page.getByText(platform.selfReason)).toBeVisible();
    await expectNoAccessibilityViolations(page);
  });

  test('reloads the account with a message after a stale change from another tab', async ({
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
    await gotoAccounts(page, screens);
    await openAccountDetail(page, peter.name);

    const staleTab = await context.newPage();

    await staleTab.goto(page.url());
    await expect(staleTab.getByRole('heading', { name: peter.name, level: 1 })).toBeVisible();
    await blockAccount(staleTab, platform, peter.name);

    await page.getByRole('button', { name: platform.block, exact: true }).click();
    await page
      .getByRole('dialog')
      .getByRole('button', { name: platform.blockConfirm, exact: true })
      .click();
    await expect(page.getByText(platform.accountVersionMismatch)).toBeVisible();
    await expect(page.getByRole('button', { name: platform.unblock, exact: true })).toBeVisible();
    await expectNoAccessibilityViolations(page);
    await staleTab.close();
  });
});
