import { type Page } from '@playwright/test';

import { expect, test } from '../fixtures';
import {
  createInstallerAccount,
  expectSignedInLanding,
  openSecurity,
  signInWithPasskey,
  signOut,
} from '../support/account-flow';
import { type EmailChangeStrings, emailChangeStrings } from '../support/email-change-strings';
import { inviteAndAcceptNewMember, openMembers, peter } from '../support/member-flow';
import { installerOrganizationName } from '../support/organization-flow';
import { profileStrings } from '../support/profile-strings';

const newAddress = 'renamed.installer@example.test';
const codeLine = /(\d{6})/u;

async function startChange(
  page: Page,
  profile: { changeEmail: string },
  copy: EmailChangeStrings,
): Promise<void> {
  const dialog = page.getByRole('dialog');

  await page.getByRole('button', { name: profile.changeEmail }).click();
  await expect(dialog.getByRole('heading', { name: copy.confirmTitle })).toBeVisible();
  await dialog.getByRole('button', { name: copy.passkeyUse }).click();
  await expect(dialog.getByRole('heading', { name: copy.addressTitle })).toBeVisible();
}

async function requestCode(page: Page, copy: EmailChangeStrings, address: string): Promise<void> {
  const dialog = page.getByRole('dialog');

  await dialog.getByLabel(copy.addressLabel).fill(address);
  await dialog.getByRole('button', { name: copy.sendCode }).click();
  await expect(dialog.getByRole('heading', { name: copy.verifyTitle })).toBeVisible();
  await expect(dialog.getByText(copy.verifyBody)).toBeVisible();
}

test.describe('e-mail change', () => {
  test.skip(
    ({ isMobile, colorScheme }) => isMobile || colorScheme !== 'light',
    'The e-mail change flow is checked once per locale.',
  );

  test.beforeEach(({ freshInstallation }) => {
    expect(freshInstallation).toBeUndefined();
  });

  test('a free address gets a code, the old address a notice, and nothing else changes', async ({
    page,
    context,
    mailbox,
    virtualAuthenticator,
    appLocale,
    copy,
    account,
  }) => {
    const profile = profileStrings[appLocale];
    const change = emailChangeStrings[appLocale];
    const dialog = page.getByRole('dialog');

    await createInstallerAccount({
      page,
      context,
      mailbox,
      virtualAuthenticator,
      appLocale,
      copy,
      account,
    });
    await page.goto(`/${appLocale}/account/profile`);
    await expect(page.locator('dd', { hasText: mailbox.installerEmail })).toBeVisible();

    await startChange(page, profile, change);
    await dialog.getByLabel(change.addressLabel).fill('not an address');
    await dialog.getByRole('button', { name: change.sendCode }).click();
    await expect(dialog.getByText(change.formatError)).toBeVisible();

    await dialog.getByLabel(change.addressLabel).fill(mailbox.installerEmail.toUpperCase());
    await dialog.getByRole('button', { name: change.sendCode }).click();
    await expect(dialog.getByText(change.sameAddressError)).toBeVisible();

    await requestCode(page, change, newAddress);
    await expect(dialog.getByText(change.resendIn)).toBeVisible();

    const code = await mailbox.latestRecoveryCode({
      to: newAddress,
      subject: change.codeSubject,
      codeLine,
    });

    await dialog.getByLabel(change.codeLabel).fill('000000');
    await dialog.getByRole('button', { name: change.confirm, exact: true }).click();
    await expect(dialog.getByText(change.codeInvalid)).toBeVisible();

    await dialog.getByLabel(change.codeLabel).fill(code);
    await dialog.getByRole('button', { name: change.confirm, exact: true }).click();
    await expect(dialog).toHaveCount(0);
    await expect(page.getByText(change.changed, { exact: true })).toBeVisible();
    await expect(page.locator('dd', { hasText: newAddress })).toBeVisible();

    const notice = await mailbox.messageTo(mailbox.installerEmail, change.noticeSubject);

    expect(notice.text).toContain(change.noticeBody);
    expect(notice.text).not.toContain(newAddress);
    expect(notice.text).toContain('support@aspiready.test');

    await page.reload();
    await expect(page.locator('dd', { hasText: newAddress })).toBeVisible();

    await openSecurity(page, { appLocale, copy, account });
    await signOut(page, { appLocale, copy, account });
    await signInWithPasskey(page, { appLocale, copy, account });
    await expectSignedInLanding(page, { appLocale, copy, account });
  });

  test('a taken address shows the same screen and its owner only gets the notice', async ({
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
    const profile = profileStrings[appLocale];
    const change = emailChangeStrings[appLocale];
    const screens = { appLocale, copy, account, members, organization };
    const dialog = page.getByRole('dialog');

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

    await page.goto(`/${appLocale}/account/profile`);
    await startChange(page, profile, change);
    await requestCode(page, change, peter.email);

    const notice = await mailbox.messageTo(peter.email, change.inUseSubject);

    expect(notice.text).not.toMatch(/\b\d{6}\b/u);
    expect(await mailbox.countMessages(change.codeSubject)).toBe(0);

    await dialog.getByLabel(change.codeLabel).fill('123456');
    await dialog.getByRole('button', { name: change.confirm, exact: true }).click();
    await expect(dialog.getByText(change.codeInvalid)).toBeVisible();
    await dialog.getByRole('button', { name: change.cancelChange }).click();
    await expect(dialog).toHaveCount(0);
    await expect(page.locator('dd', { hasText: mailbox.installerEmail })).toBeVisible();
  });

  test('five wrong codes end the request and Escape cancels the pending change', async ({
    page,
    context,
    mailbox,
    virtualAuthenticator,
    appLocale,
    copy,
    account,
  }) => {
    const profile = profileStrings[appLocale];
    const change = emailChangeStrings[appLocale];
    const dialog = page.getByRole('dialog');

    await createInstallerAccount({
      page,
      context,
      mailbox,
      virtualAuthenticator,
      appLocale,
      copy,
      account,
    });
    await page.goto(`/${appLocale}/account/profile`);

    await startChange(page, profile, change);
    await requestCode(page, change, newAddress);
    const code = await mailbox.latestRecoveryCode({
      to: newAddress,
      subject: change.codeSubject,
      codeLine,
    });

    for (let attempt = 0; attempt < 5; attempt += 1) {
      await dialog.getByLabel(change.codeLabel).fill(String(attempt).repeat(6));
      await dialog.getByRole('button', { name: change.confirm, exact: true }).click();
      await expect(dialog.getByText(change.codeInvalid)).toBeVisible();
    }

    await dialog.getByLabel(change.codeLabel).fill(code);
    await dialog.getByRole('button', { name: change.confirm, exact: true }).click();
    await expect(dialog.getByText(change.codeInvalid)).toBeVisible();

    const cancelled = page.waitForRequest(
      (request) =>
        request.method() === 'DELETE' && request.url().includes('/api/account/email-change'),
    );

    await page.keyboard.press('Escape');
    await cancelled;
    await expect(dialog).toHaveCount(0);
    await expect(page.locator('dd', { hasText: mailbox.installerEmail })).toBeVisible();
  });
});
