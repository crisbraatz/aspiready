import { type Page } from '@playwright/test';

import { expect, test } from '../fixtures';
import { expectNoAccessibilityViolations } from '../support/accessibility';
import {
  expectSignedInLanding,
  openSignIn,
  signInWithPasskey,
  submitCode,
} from '../support/account-flow';
import { sessionCookieName } from '../support/invitation-flow';
import {
  createRecoverableAccount,
  createRecoveryPasskey,
  saveNewKey,
  startRecovery,
  submitProof,
  leaveAccount,
} from '../support/recovery-flow';
import { type RecoveryStrings } from '../support/strings';
import { TotpDevice } from '../support/totp';

async function readNewSecret(page: Page): Promise<string> {
  const groups = page.locator('app-totp-enrollment-details p.font-mono span');

  await expect(groups.first()).toBeVisible();

  return (await groups.allInnerTexts()).join('');
}

async function confirmCode(page: Page, recovery: RecoveryStrings, code: string): Promise<void> {
  await page.getByLabel(recovery.codeLabel, { exact: true }).fill(code);
  await page.getByRole('button', { name: recovery.totpContinue }).click();
}

test.describe('account recovery with two-step verification', () => {
  test.beforeEach(({ freshInstallation }) => {
    expect(freshInstallation).toBeUndefined();
  });

  test('replaces the authenticator secret and refuses the old one afterwards', async ({
    page,
    context,
    mailbox,
    virtualAuthenticator,
    appLocale,
    copy,
    account,
    recovery,
  }) => {
    const screens = { appLocale, copy, account, recovery };
    const { recoveryKey, totp } = await createRecoverableAccount(
      { page, context, mailbox, virtualAuthenticator, ...screens },
      { totp: true },
    );
    const oldTotp = totp ?? new TotpDevice('');
    const rpId = new URL(page.url()).hostname;
    const oldCredentials = await context.credentials.get({ rpId });
    const oldDevice = await virtualAuthenticator.openSecondDevice();

    await leaveAccount(page, screens);
    const code = await startRecovery(page, screens, mailbox);

    await submitProof(page, screens, code, recoveryKey);
    await createRecoveryPasskey(page, screens);
    await expect(page.getByText(recovery.passkeyContinue, { exact: true })).toBeVisible();
    await page.getByRole('button', { name: recovery.passkeyContinue }).click();

    await expect(page.getByRole('heading', { name: recovery.totpTitle })).toBeVisible();
    await expect(page.locator('app-totp-enrollment-details img')).toHaveAttribute(
      'src',
      /^data:image\/svg\+xml;base64,/u,
    );
    await expectNoAccessibilityViolations(page);

    const secret = await readNewSecret(page);
    expect(secret).not.toBe(oldTotp.key);
    const newTotp = new TotpDevice(secret);

    await confirmCode(page, recovery, oldTotp.nextCode());
    await expect(page.getByText(account.codeInvalid)).toBeVisible();
    await expect(page.getByText(account.attemptsLeft(4))).toBeVisible();
    expect(await readNewSecret(page)).toBe(secret);
    await expectNoAccessibilityViolations(page);

    await confirmCode(page, recovery, newTotp.nextCode());
    await expect(page.getByText(recovery.totpConfirmed, { exact: true })).toBeVisible();
    await expectNoAccessibilityViolations(page);
    await page.getByRole('button', { name: recovery.totpFinish }).click();

    await saveNewKey(page, screens);
    expect((await context.cookies()).map((cookie) => cookie.name)).toContain(sessionCookieName);

    await openSignIn(oldDevice.page, screens);
    await signInWithPasskey(oldDevice.page, screens);
    await expect(oldDevice.page.getByRole('heading', { name: account.signInTitle })).toBeVisible();
    expect((await oldDevice.context.cookies()).map((cookie) => cookie.name)).not.toContain(
      sessionCookieName,
    );

    for (const credential of oldCredentials) {
      await context.credentials.delete(credential.id);
    }

    await leaveAccount(page, screens);
    await signInWithPasskey(page, screens);
    await expect(page.getByRole('heading', { name: account.codeTitle })).toBeVisible();

    await submitCode(page, screens, oldTotp.nextCode());
    await expect(page.getByText(account.codeInvalid)).toBeVisible();

    await submitCode(page, screens, newTotp.nextCode());
    await expectSignedInLanding(page, screens);
  });

  test.describe('once per locale', () => {
    test.skip(
      ({ isMobile, colorScheme }) => isMobile || colorScheme !== 'light',
      'These flows are checked once per locale.',
    );

    test('starts over with a new secret after five wrong codes', async ({
      page,
      context,
      mailbox,
      virtualAuthenticator,
      appLocale,
      copy,
      account,
      recovery,
    }) => {
      const screens = { appLocale, copy, account, recovery };
      const { recoveryKey } = await createRecoverableAccount(
        { page, context, mailbox, virtualAuthenticator, ...screens },
        { totp: true },
      );

      await leaveAccount(page, screens);
      const code = await startRecovery(page, screens, mailbox);

      await submitProof(page, screens, code, recoveryKey);
      await createRecoveryPasskey(page, screens);
      await page.getByRole('button', { name: recovery.passkeyContinue }).click();
      await expect(page.getByRole('heading', { name: recovery.totpTitle })).toBeVisible();

      const secret = await readNewSecret(page);
      const device = new TotpDevice(secret);

      for (const remaining of [4, 3, 2, 1]) {
        await confirmCode(page, recovery, device.wrongCode());
        await expect(page.getByText(account.attemptsLeft(remaining))).toBeVisible();
      }

      await confirmCode(page, recovery, device.wrongCode());
      await expect
        .poll(async () =>
          (await page.locator('app-totp-enrollment-details p.font-mono span').allInnerTexts()).join(
            '',
          ),
        )
        .not.toBe(secret);
      await expect(page.getByText(account.attemptsLeft(4))).toHaveCount(0);
      await expectNoAccessibilityViolations(page);

      const restarted = new TotpDevice(await readNewSecret(page));

      await confirmCode(page, recovery, restarted.nextCode());
      await expect(page.getByText(recovery.totpConfirmed, { exact: true })).toBeVisible();
      await page.getByRole('button', { name: recovery.totpFinish }).click();
      await saveNewKey(page, screens);
    });
  });
});
