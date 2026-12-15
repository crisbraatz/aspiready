import { expect, test } from '../fixtures';
import {
  createInstallerAccount,
  openSecurity,
  openSignIn,
  signInWithPasskey,
  signOut,
  submitCode,
} from '../support/account-flow';
import { captureAllSizes, prepareScreensFolder } from '../support/screens';
import { TotpDevice } from '../support/totp';

const rateLimitSeconds = 600;

function problem(status: number, code: string): Record<string, unknown> {
  return {
    status,
    contentType: 'application/problem+json',
    body: JSON.stringify({ status, code }),
  };
}

test('@visual account screens in every state', async ({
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
  const prefix = `account-${test.info().project.name.replace(/-desktop$/u, '')}`;
  const screens = { appLocale, copy, account };
  const dialog = page.getByRole('dialog');
  const inDialog = { dialog: true };

  await createInstallerAccount({ page, context, mailbox, virtualAuthenticator, ...screens });
  await captureAllSizes(page, prefix, 'security-first-visit');

  const other = await virtualAuthenticator.openSecondDevice();
  await openSignIn(other.page, screens);
  await signInWithPasskey(other.page, screens);
  await expect(
    other.page.getByRole('tab', { name: account.securityTitle, selected: true }),
  ).toBeVisible();
  await virtualAuthenticator.takeOverCounters(other);

  await openSecurity(page, screens);
  await expect(
    page.getByRole('region', { name: account.devicesTitle }).getByRole('listitem'),
  ).toHaveCount(2);
  await captureAllSizes(page, prefix, 'security-off');

  await page.getByRole('button', { name: account.turnOn }).click();
  await expect(dialog.getByRole('heading', { name: account.enableConfirmTitle })).toBeVisible();
  await captureAllSizes(page, prefix, 'enable-confirm', inDialog);

  const allowAssertions = await virtualAuthenticator.refuseAssertions();
  await dialog.getByRole('button', { name: account.passkeyUse }).click();
  await expect(dialog.getByRole('alert')).toHaveText(account.dialogCancelled);
  await captureAllSizes(page, prefix, 'enable-cancelled', inDialog);
  await allowAssertions();

  await dialog.getByRole('button', { name: account.passkeyUse }).click();
  await expect(dialog.getByRole('heading', { name: account.enableScanTitle })).toBeVisible();
  await expect(dialog.locator('img')).toHaveAttribute('src', /^data:image\/svg\+xml/u);
  await captureAllSizes(page, prefix, 'enable-scan', inDialog);

  await page.route('**/api/account/totp/enrollment/confirmation', async (route) => {
    await route.fulfill(problem(403, 'grant.invalid'));
  });
  await dialog.getByLabel(account.codeLabel).fill('123456');
  await dialog.getByRole('button', { name: account.turnOn }).click();
  await expect(dialog.getByRole('heading', { name: account.enableConfirmTitle })).toBeVisible();
  await expect(dialog.getByRole('alert')).toHaveText(account.grantExpired);
  await captureAllSizes(page, prefix, 'enable-expired', inDialog);
  await page.unroute('**/api/account/totp/enrollment/confirmation');

  await dialog.getByRole('button', { name: account.passkeyUse }).click();
  await expect(dialog.getByRole('heading', { name: account.enableScanTitle })).toBeVisible();
  const key = (await dialog.locator('p.font-mono').innerText()).replace(/\s+/gu, '');
  const totp = new TotpDevice(key);

  await dialog.getByLabel(account.codeLabel).fill(totp.nextCode());
  await dialog.getByRole('button', { name: account.turnOn }).click();
  await expect(dialog.getByRole('heading', { name: account.enableDoneTitle })).toBeVisible();
  await captureAllSizes(page, prefix, 'enable-done', inDialog);
  await dialog.getByRole('button', { name: account.done }).click();
  await expect(dialog).toHaveCount(0);
  await expect(page.getByText(account.totpOn, { exact: true })).toBeVisible();
  await captureAllSizes(page, prefix, 'security-on');

  await page.getByRole('button', { name: account.turnOff }).click();
  await expect(dialog.getByRole('heading', { name: account.disableConfirmTitle })).toBeVisible();
  await captureAllSizes(page, prefix, 'disable-passkey', inDialog);
  await dialog.getByRole('button', { name: account.passkeyUse }).click();
  await expect(dialog.getByRole('heading', { name: account.disableCodeTitle })).toBeVisible();
  await captureAllSizes(page, prefix, 'disable-code', inDialog);

  await dialog.getByRole('button', { name: account.dialogCancel }).click();
  await expect(dialog).toHaveCount(0);
  await captureAllSizes(page, prefix, 'security-recovery-key-confirmed');

  await page.getByRole('button', { name: recovery.generate }).click();
  await expect(dialog.getByRole('heading', { name: recovery.regenerateTitle })).toBeVisible();
  await captureAllSizes(page, prefix, 'regenerate-passkey', inDialog);

  await dialog.getByRole('button', { name: recovery.regenerateUse }).click();
  await expect(dialog.getByRole('heading', { name: account.codeTitle })).toBeVisible();
  await captureAllSizes(page, prefix, 'regenerate-code', inDialog);

  await dialog.getByLabel(account.codeLabel).fill(totp.wrongCode());
  await dialog.getByRole('button', { name: recovery.generate }).click();
  await expect(dialog.getByText(account.codeInvalid)).toBeVisible();
  await captureAllSizes(page, prefix, 'regenerate-code-wrong', inDialog);

  await dialog.getByLabel(account.codeLabel).fill(totp.nextCode());
  await dialog.getByRole('button', { name: recovery.generate }).click();
  await expect(dialog.getByRole('heading', { name: recovery.regenerateKeyTitle })).toBeVisible();
  await captureAllSizes(page, prefix, 'regenerate-key', inDialog);

  await dialog.getByRole('checkbox', { name: recovery.keySaved }).check();
  await captureAllSizes(page, prefix, 'regenerate-key-saved', inDialog);

  await dialog.getByRole('button', { name: recovery.regenerateClose }).click();
  await expect(dialog).toHaveCount(0);
  await expect(page.getByText(recovery.keyReminder)).toBeVisible();
  await captureAllSizes(page, prefix, 'security-recovery-key-reminder');

  await signOut(page, screens);
  await captureAllSizes(page, prefix, 'sign-in');

  await page.route('**/api/auth/sign-in', async (route) => {
    await route.fulfill(problem(400, 'signIn.failed'));
  });
  await signInWithPasskey(page, screens);
  await expect(page.getByRole('alert')).toHaveText(account.signInFailed);
  await captureAllSizes(page, prefix, 'sign-in-failed');
  await page.unroute('**/api/auth/sign-in');

  await page.route('**/api/auth/sign-in/passkey-options', async (route) => {
    await route.fulfill({
      ...problem(429, 'rateLimit.exceeded'),
      headers: { 'Retry-After': String(rateLimitSeconds) },
    });
  });
  await openSignIn(page, screens);
  await signInWithPasskey(page, screens);
  await expect(page.locator('app-rate-limit-notice time')).toBeVisible();
  await captureAllSizes(page, prefix, 'sign-in-rate-limited');
  await page.unroute('**/api/auth/sign-in/passkey-options');

  await page.route('**/api/auth/sign-in/challenge', async (route) => {
    await route.fulfill({
      ...problem(429, 'rateLimit.exceeded'),
      headers: { 'Retry-After': String(rateLimitSeconds) },
    });
  });
  await openSignIn(page, screens);
  await signInWithPasskey(page, screens);
  await expect(page.getByRole('heading', { name: account.codeTitle })).toBeVisible();
  await expect(page.locator('app-rate-limit-notice time')).toBeVisible();
  await captureAllSizes(page, prefix, 'code-rate-limited');
  await page.unroute('**/api/auth/sign-in/challenge');

  await openSignIn(page, screens);
  await signInWithPasskey(page, screens);
  await expect(page.getByRole('heading', { name: account.codeTitle })).toBeVisible();
  await captureAllSizes(page, prefix, 'code');

  await submitCode(page, screens, totp.wrongCode());
  await expect(page.getByText(account.attemptsLeft(4))).toBeVisible();
  await captureAllSizes(page, prefix, 'code-wrong');
});
