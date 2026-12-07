import { expect, test } from '../fixtures';
import { createInstallerAccount, enableTotp, openSecurity, signOut } from '../support/account-flow';
import {
  createRecoveryPasskey,
  openRecovery,
  readCode,
  requestCode,
  submitProof,
} from '../support/recovery-flow';
import { captureAllSizes, prepareScreensFolder } from '../support/screens';
import { TotpDevice } from '../support/totp';

const longMessage =
  'Our team answers on weekdays between nine and five, usually within one business day. ' +
  'Please include the e-mail address of your account and the approximate date of your last sign-in, ' +
  'and never send a recovery key or a code. '.repeat(2);
const longEmail = `${'very-long-support-mailbox-name-'.repeat(3)}@help.aspiready.test`;
const longLink = `https://help.aspiready.test/${'a-very-long-path-segment/'.repeat(6)}contact`;

test('@visual account recovery screens in every state', async ({
  page,
  context,
  mailbox,
  virtualAuthenticator,
  freshInstallation,
  appLocale,
  copy,
  account,
  recovery,
}) => {
  expect(freshInstallation).toBeUndefined();
  test.skip(!test.info().project.name.endsWith('-desktop'), 'The sweep sets its own viewports.');
  test.setTimeout(900_000);
  prepareScreensFolder();
  const prefix = `recovery-${test.info().project.name.replace(/-desktop$/u, '')}`;
  const screens = { appLocale, copy, account, recovery };

  const recoveryKey = await createInstallerAccount({
    page,
    context,
    mailbox,
    virtualAuthenticator,
    ...screens,
  });
  await openSecurity(page, screens);
  await enableTotp(page, screens);
  await signOut(page, screens);
  await captureAllSizes(page, prefix, 'sign-in-lost-access');

  await page.getByRole('link', { name: recovery.lostAccess }).click();
  await expect(page.getByRole('heading', { name: recovery.emailTitle })).toBeVisible();
  await captureAllSizes(page, prefix, 'email');

  await page.getByLabel(recovery.emailLabel).fill('not-an-email');
  await page.getByRole('button', { name: recovery.emailSubmit }).click();
  await expect(page.getByText(recovery.emailFormat)).toBeVisible();
  await captureAllSizes(page, prefix, 'email-format');

  await requestCode(page, screens, mailbox.installerEmail);
  await captureAllSizes(page, prefix, 'proof');

  const code = await readCode(screens, mailbox);
  await page.getByLabel(recovery.codeLabel, { exact: true }).fill(code);
  await page.getByLabel(recovery.keyLabel, { exact: true }).fill(recoveryKey);
  await captureAllSizes(page, prefix, 'proof-filled');

  await submitProof(page, screens, '12345', 'ABC');
  await expect(page.getByText(recovery.codeFormat)).toBeVisible();
  await captureAllSizes(page, prefix, 'proof-format');

  await submitProof(
    page,
    screens,
    code,
    `${recoveryKey.slice(0, 31)}${recoveryKey.endsWith('0') ? '1' : '0'}`,
  );
  await expect(page.getByText(recovery.proofInvalid)).toBeVisible();
  await expect(page.getByText(account.attemptsLeft(4))).toBeVisible();
  await captureAllSizes(page, prefix, 'proof-error');

  await page.waitForTimeout(61_000);
  await expect(page.getByRole('button', { name: recovery.resendLabel })).toBeEnabled();
  await captureAllSizes(page, prefix, 'proof-resend-available');

  await page.getByRole('button', { name: recovery.resendLabel }).click();
  await expect(page.getByText(recovery.resent)).toBeVisible();
  const resent = await readCode(screens, mailbox, code);
  await captureAllSizes(page, prefix, 'proof-resent');

  await page.route('**/api/support*', async (route) => {
    await route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({ email: longEmail, link: longLink, message: longMessage }),
    });
  });
  await page.getByRole('button', { name: recovery.noKey }).click();
  await expect(page.getByRole('heading', { name: recovery.supportTitle })).toBeVisible();
  await expect(page.getByText(longEmail)).toBeVisible();
  await captureAllSizes(page, prefix, 'support-long');
  await page.unroute('**/api/support*');

  await page.route('**/api/support*', async (route) => {
    await route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({ email: null, link: null, message: null }),
    });
  });
  await page.reload();
  await expect(page.getByRole('heading', { name: recovery.supportTitle })).toBeVisible();
  await expect(page.getByRole('link', { name: recovery.supportEmail })).toHaveCount(0);
  await captureAllSizes(page, prefix, 'support-fallback');
  await page.unroute('**/api/support*');

  await page.reload();
  await expect(page.getByRole('link', { name: recovery.supportEmail })).toBeVisible();
  await captureAllSizes(page, prefix, 'support-configured');

  await openRecovery(page, screens);
  await requestCode(page, screens, mailbox.installerEmail);
  const fresh = await readCode(screens, mailbox, resent);
  await submitProof(page, screens, fresh, recoveryKey);
  await expect(page.getByRole('heading', { name: recovery.passkeyTitle })).toBeVisible();
  await captureAllSizes(page, prefix, 'passkey');

  await createRecoveryPasskey(page, screens);
  await captureAllSizes(page, prefix, 'passkey-created');

  await page.getByRole('button', { name: recovery.passkeyContinue }).click();
  await expect(page.getByRole('heading', { name: recovery.totpTitle })).toBeVisible();
  await expect(page.locator('app-totp-enrollment-details img')).toBeVisible();
  await captureAllSizes(page, prefix, 'totp');

  await page.getByLabel(recovery.codeLabel, { exact: true }).fill('000000');
  await page.getByRole('button', { name: recovery.totpContinue }).click();
  await expect(page.getByText(account.codeInvalid)).toBeVisible();
  await captureAllSizes(page, prefix, 'totp-wrong');

  const groups = page.locator('app-totp-enrollment-details p.font-mono span');
  const device = new TotpDevice((await groups.allInnerTexts()).join(''));

  await page.getByLabel(recovery.codeLabel, { exact: true }).fill(device.nextCode());
  await page.getByRole('button', { name: recovery.totpContinue }).click();
  await expect(page.getByText(recovery.totpConfirmed, { exact: true })).toBeVisible();
  await captureAllSizes(page, prefix, 'totp-confirmed');

  await page.getByRole('button', { name: recovery.totpFinish }).click();
  await expect(page.getByRole('heading', { name: recovery.keyTitle })).toBeVisible();
  await captureAllSizes(page, prefix, 'key');

  await page.getByRole('checkbox', { name: recovery.keySaved }).check();
  await captureAllSizes(page, prefix, 'key-saved');

  await page.reload();
  await expect(page.getByRole('heading', { name: recovery.keyUnavailableTitle })).toBeVisible();
  await captureAllSizes(page, prefix, 'key-unavailable');

  await page.getByRole('button', { name: recovery.keyContinue }).click();
  await expect(page.getByRole('heading', { name: recovery.doneTitle })).toBeVisible();
  await captureAllSizes(page, prefix, 'done');
});
