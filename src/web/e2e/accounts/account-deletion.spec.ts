import { type Page } from '@playwright/test';

import { expect, test } from '../fixtures';
import { createInstallerAccount, signInWithPasskey } from '../support/account-flow';
import { type DeletionStrings, deletionStrings } from '../support/deletion-strings';
import {
  acceptAsNewMember,
  expectMembersPage,
  fetchAnswer,
  inviteAndAcceptNewMember,
  inviteMember,
  memberRow,
  openMembers,
  peter,
} from '../support/member-flow';
import { installerOrganizationName } from '../support/organization-flow';
import { expectAccountsPage } from '../support/platform-flow';

const reborn = { email: peter.email, name: 'Peter Reborn' };

async function openDeletion(page: Page, appLocale: string, copy: DeletionStrings): Promise<void> {
  await page.goto(`/${appLocale}/account/profile`);
  await expect(page.getByRole('heading', { name: copy.dangerTitle, level: 2 })).toBeVisible();
  await page.getByRole('button', { name: copy.deleteAccount }).click();
}

test.describe('account deletion', () => {
  test.skip(
    ({ isMobile, colorScheme }) => isMobile || colorScheme !== 'light',
    'The account deletion flow is checked once per locale.',
  );

  test.beforeEach(({ freshInstallation }) => {
    expect(freshInstallation).toBeUndefined();
  });

  test('blockers explain what to do, a colleague can delete and nothing of the person is left', async ({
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
    const deletion = deletionStrings[appLocale];
    const screens = { appLocale, copy, account, members, organization };
    const dialog = page.getByRole('dialog');

    await createInstallerAccount({ page, context, mailbox, virtualAuthenticator, ...screens });

    await openDeletion(page, appLocale, deletion);
    await expect(dialog.getByRole('heading', { name: deletion.blockedTitle })).toBeVisible();
    await expect(dialog.getByText(deletion.platformBlocker)).toBeVisible();
    await expect(dialog.getByRole('link', { name: deletion.platformLink })).toBeVisible();
    await expect(
      dialog.getByText(deletion.organizationBlocker(installerOrganizationName)),
    ).toBeVisible();
    await expect(dialog.getByRole('button', { name: deletion.passkeyUse })).toHaveCount(0);
    await dialog
      .getByRole('link', { name: deletion.organizationLink(installerOrganizationName) })
      .click();
    await expectMembersPage(page, members);
    await expect(dialog).toHaveCount(0);

    const colleague = await inviteAndAcceptNewMember({
      administrator: page,
      mailbox,
      virtualAuthenticator,
      screens,
      organizationName: installerOrganizationName,
      newcomer: peter,
      role: 'administrator',
    });
    const invitationLink = await mailbox.invitationTo(peter.email);

    await openDeletion(page, appLocale, deletion);
    await expect(dialog.getByText(deletion.platformBlocker)).toBeVisible();
    await expect(
      dialog.getByText(deletion.organizationBlocker(installerOrganizationName)),
    ).toHaveCount(0);
    await dialog.getByRole('button', { name: deletion.close }).click();

    const person = colleague.page;
    const personDialog = person.getByRole('dialog');

    await openDeletion(person, appLocale, deletion);
    await expect(
      personDialog.getByRole('heading', { name: deletion.consequencesTitle }),
    ).toBeVisible();
    await expect(personDialog.getByText(deletion.consequencePersonal)).toBeVisible();
    await personDialog.getByRole('button', { name: deletion.passkeyUse }).click();
    await expect(personDialog.getByRole('heading', { name: deletion.confirmTitle })).toBeVisible();

    const typed = personDialog.getByLabel(deletion.confirmLabel);
    const confirm = personDialog.getByRole('button', { name: deletion.deleteAccount });

    await expect(confirm).toBeDisabled();
    await typed.fill('someone.else@initech.example.test');
    await expect(confirm).toBeDisabled();
    await typed.fill(peter.email.toUpperCase());
    await expect(confirm).toBeEnabled();
    await confirm.click();

    await expect(person).toHaveURL(
      new RegExp(`/${appLocale}/sign-in\\?notice=accountDeleted$`, 'u'),
    );
    await expect(person.getByRole('status').getByText(deletion.signedOutNotice)).toBeVisible();
    expect((await fetchAnswer(person, '/api/account/profile')).status).toBe(401);

    await signInWithPasskey(person, screens);
    await expect(person.getByText(account.signInFailed)).toBeVisible();

    const confirmation = await mailbox.messageTo(peter.email, deletion.confirmationSubject);

    expect(confirmation.text).not.toContain(peter.name);
    expect(confirmation.text).toContain('support@aspiready.test');

    const notice = await mailbox.messageTo(mailbox.installerEmail, deletion.adminNoticeSubject);

    expect(notice.text).toContain(deletion.adminNoticeBody(installerOrganizationName));
    expect(notice.text).not.toContain(peter.name);
    expect(notice.text).not.toContain(peter.email);

    await openMembers(page, screens);
    await expect(memberRow(page, peter.name)).toHaveCount(0);
    await expect(memberRow(page, peter.email)).toHaveCount(0);

    await page.goto(`/${appLocale}/platform/accounts`);
    await expectAccountsPage(page, platform);
    await expect(memberRow(page, peter.name)).toHaveCount(0);
    await expect(memberRow(page, peter.email)).toHaveCount(0);
    await openMembers(page, screens);

    await inviteMember(page, members, reborn.email);
    const again = await mailbox.invitationTo(reborn.email, { excludeLinks: [invitationLink.link] });
    const newDevice = await virtualAuthenticator.openNewPersonDevice();

    await acceptAsNewMember(newDevice.page, again.link, screens, installerOrganizationName, reborn);
    await openMembers(page, screens);
    await expect(memberRow(page, reborn.name)).toBeVisible();
    await expect(memberRow(page, peter.name)).toHaveCount(0);
  });
});
