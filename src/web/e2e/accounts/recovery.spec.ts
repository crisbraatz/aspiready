import { expect, test } from '../fixtures';
import { expectNoAccessibilityViolations } from '../support/accessibility';
import {
  expectSecurityPage,
  expectSignedInLanding,
  openSignIn,
  signInWithPasskey,
} from '../support/account-flow';
import { sessionCookieName } from '../support/invitation-flow';
import {
  createRecoverableAccount,
  hyphenated,
  openRecovery,
  otherKey,
  readCode,
  recoverWithoutTotp,
  requestCode,
  startRecovery,
  submitProof,
  unknownEmail,
  leaveAccount,
} from '../support/recovery-flow';

const recoveryCookieName = '__Host-aspiready-recovery';

function wrongCodeFor(code: string): string {
  return code.replace(/\d$/u, (digit) => String((Number(digit) + 1) % 10));
}

test.describe('account recovery without two-step verification', () => {
  test.beforeEach(({ freshInstallation }) => {
    expect(freshInstallation).toBeUndefined();
  });

  test('recovers the account with the e-mail code and the recovery key', async ({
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
      { totp: false },
    );
    const rpId = new URL(page.url()).hostname;
    const oldCredentials = await context.credentials.get({ rpId });
    const signedInDevice = await virtualAuthenticator.openSecondDevice();

    await openSignIn(signedInDevice.page, screens);
    await signInWithPasskey(signedInDevice.page, screens);
    await expectSignedInLanding(signedInDevice.page, screens);
    const oldDevice = await virtualAuthenticator.openSecondDevice({ from: signedInDevice });

    await leaveAccount(page, screens);
    await expect(page.getByRole('link', { name: recovery.lostAccess })).toBeVisible();
    await page.getByRole('link', { name: recovery.lostAccess }).click();
    await expect(page).toHaveURL(new RegExp(`/${appLocale}/recovery$`, 'u'));
    await expect(page.getByRole('heading', { name: recovery.emailTitle })).toBeVisible();
    await expectNoAccessibilityViolations(page);

    await mailbox.clear();
    await requestCode(page, screens, unknownEmail);
    await expectNoAccessibilityViolations(page);

    await context.clearCookies({ name: recoveryCookieName });
    await openRecovery(page, screens);
    await requestCode(page, screens, mailbox.installerEmail);
    const code = await readCode(screens, mailbox);
    expect(await mailbox.countMessages(recovery.emailSubject)).toBe(1);

    const resend = page.getByRole('button', { name: recovery.resendLabel });
    await expect(resend).toHaveCount(0);
    await expect(page.getByText(recovery.resendIn)).toBeVisible();
    await expectNoAccessibilityViolations(page);

    await submitProof(page, screens, wrongCodeFor(code), recoveryKey);
    await expect(page.getByText(recovery.proofInvalid)).toBeVisible();
    await expect(page.getByText(account.attemptsLeft(4))).toBeVisible();
    await expectNoAccessibilityViolations(page);

    await submitProof(page, screens, code, hyphenated(recoveryKey));
    await expect(page.getByRole('heading', { name: recovery.passkeyTitle })).toBeVisible();
    await expect(page.getByText(recovery.passkeyCreated, { exact: true })).toHaveCount(0);
    await expectNoAccessibilityViolations(page);

    await page.getByRole('button', { name: recovery.passkeyCreate }).click();
    await expect(page.getByText(recovery.passkeyCreated, { exact: true })).toBeVisible();
    await expectNoAccessibilityViolations(page);

    await openSignIn(oldDevice.page, screens);
    await signInWithPasskey(oldDevice.page, screens);
    await expect(oldDevice.page.getByRole('heading', { name: account.signInTitle })).toBeVisible();
    expect((await oldDevice.context.cookies()).map((cookie) => cookie.name)).not.toContain(
      sessionCookieName,
    );

    await page.getByRole('button', { name: recovery.passkeyFinish }).click();
    await expect(page.getByRole('heading', { name: recovery.keyTitle })).toBeVisible();
    await expectNoAccessibilityViolations(page);
    const newKey = await page
      .locator('app-recovery-key-display [role="group"] span')
      .allInnerTexts();
    expect(newKey.join('')).toMatch(/^[0-9A-Z]{32}$/u);
    expect(newKey.join('')).not.toBe(recoveryKey);

    await page.getByRole('checkbox', { name: recovery.keySaved }).check();
    await page.getByRole('button', { name: recovery.keyContinue }).click();
    await expect(page.getByRole('heading', { name: recovery.doneTitle })).toBeVisible();
    await expectNoAccessibilityViolations(page);
    expect((await context.cookies()).map((cookie) => cookie.name)).toContain(sessionCookieName);
    expect((await context.cookies()).map((cookie) => cookie.name)).not.toContain(
      recoveryCookieName,
    );

    await page.getByRole('link', { name: recovery.doneGoToSecurity }).click();
    await expectSecurityPage(page, screens);
    await expect(
      page
        .getByRole('region', { name: recovery.keySection })
        .getByText(recovery.keyChipSaved, { exact: true }),
    ).toBeVisible();

    const status = await signedInDevice.page.evaluate(
      async () => (await fetch('/api/account/security')).status,
    );
    expect(status).toBe(401);

    const recovered = await mailbox.messageWithSubject(recovery.recoveredSubject);
    expect(recovered.text).toContain(`/${appLocale}/account/security`);
    expect(recovered.text).not.toContain(newKey.join(''));
    expect(recovered.html).not.toContain(newKey.join(''));

    for (const credential of oldCredentials) {
      await context.credentials.delete(credential.id);
    }

    await leaveAccount(page, screens);
    await signInWithPasskey(page, screens);
    await expectSignedInLanding(page, screens);
  });

  test.describe('once per locale', () => {
    test.skip(
      ({ isMobile, colorScheme }) => isMobile || colorScheme !== 'light',
      'These flows are checked once per locale.',
    );

    test('refuses the old recovery key in a new recovery', async ({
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
        { totp: false },
      );

      await leaveAccount(page, screens);
      const newKey = await recoverWithoutTotp(page, screens, mailbox, recoveryKey);
      await leaveAccount(page, screens);

      await mailbox.clear();
      const code = await startRecovery(page, screens, mailbox);
      await submitProof(page, screens, code, recoveryKey);
      await expect(page.getByText(recovery.proofInvalid)).toBeVisible();
      await expect(page.getByText(account.attemptsLeft(4))).toBeVisible();

      await submitProof(page, screens, code, newKey);
      await expect(page.getByRole('heading', { name: recovery.passkeyTitle })).toBeVisible();
    });

    test('sends a new code after the countdown and invalidates the previous one', async ({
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
        { totp: false },
      );

      await leaveAccount(page, screens);
      const first = await startRecovery(page, screens, mailbox);
      const resend = page.getByRole('button', { name: recovery.resendLabel });

      await expect(resend).toHaveCount(0);
      await expect(resend).toBeEnabled({ timeout: 70_000 });
      await expect(page.getByText(recovery.resendAvailable)).toBeAttached();
      await resend.click();
      await expect(page.getByText(recovery.resent)).toBeVisible();
      await expect(resend).toHaveCount(0);

      const second = await readCode(screens, mailbox, first);
      expect(second).not.toBe(first);

      await submitProof(page, screens, first, recoveryKey);
      await expect(page.getByText(recovery.proofInvalid)).toBeVisible();
      await expect(page.getByText(account.attemptsLeft(4))).toBeVisible();

      await submitProof(page, screens, second, recoveryKey);
      await expect(page.getByRole('heading', { name: recovery.passkeyTitle })).toBeVisible();
    });

    test('shows the format errors without spending an attempt', async ({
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
        { totp: false },
      );

      await leaveAccount(page, screens);
      const code = await startRecovery(page, screens, mailbox);

      await expect(page.getByText(recovery.codeFormat)).toHaveCount(0);
      await submitProof(page, screens, '12345', otherKey(recoveryKey).slice(0, 10));
      await expect(page.getByText(recovery.codeFormat)).toBeVisible();
      await expect(page.getByText(recovery.keyFormat)).toBeVisible();
      await expect(page.getByText(account.attemptsLeft(4))).toHaveCount(0);
      await expectNoAccessibilityViolations(page);

      await submitProof(page, screens, code, recoveryKey);
      await expect(page.getByRole('heading', { name: recovery.passkeyTitle })).toBeVisible();
    });

    test('rejects an invalid e-mail format before sending anything', async ({
      page,
      mailbox,
      appLocale,
      copy,
      account,
      recovery,
    }) => {
      const screens = { appLocale, copy, account, recovery };

      await mailbox.clear();
      await openRecovery(page, screens);
      await expect(page.getByText(recovery.emailFormat)).toHaveCount(0);
      await page.getByLabel(recovery.emailLabel).fill('not-an-email');
      await page.getByRole('button', { name: recovery.emailSubmit }).click();
      await expect(page.getByText(recovery.emailFormat)).toBeVisible();
      await expect(page.getByRole('heading', { name: recovery.emailTitle })).toBeVisible();
      await expectNoAccessibilityViolations(page);
    });

    test('returns to the e-mail step when the recovery was cancelled', async ({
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
        { totp: false },
      );

      await leaveAccount(page, screens);
      const code = await startRecovery(page, screens, mailbox);

      await submitProof(page, screens, code, recoveryKey);
      await expect(page.getByRole('heading', { name: recovery.passkeyTitle })).toBeVisible();

      await context.clearCookies({ name: recoveryCookieName });
      await page.reload();
      await expect(page.getByRole('heading', { name: recovery.emailTitle })).toBeVisible();
      await expect(page.getByText(recovery.expired)).toBeVisible();

      await page.goto(`/${appLocale}/account/security`);
      await expect(page.getByRole('heading', { name: account.signInTitle })).toBeVisible();
    });
  });
});
