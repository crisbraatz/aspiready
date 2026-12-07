import { expect, test } from '../fixtures';
import { expectNoAccessibilityViolations } from '../support/accessibility';
import { createInstallerAccount } from '../support/account-flow';
import {
  hyphenated,
  openRecovery,
  otherKey,
  readCode,
  requestCode,
  startRecovery,
  submitProof,
  leaveAccount,
} from '../support/recovery-flow';

test.describe('recovery support contacts', () => {
  test.beforeEach(({ freshInstallation }) => {
    expect(freshInstallation).toBeUndefined();
  });

  test('opens the support screen from the proof step without a key', async ({
    page,
    appLocale,
    copy,
    account,
    recovery,
  }) => {
    const screens = { appLocale, copy, account, recovery };

    await openRecovery(page, screens);
    await requestCode(page, screens, 'someone@example.test');
    await page.getByRole('button', { name: recovery.noKey }).click();

    await expect(page.getByRole('heading', { name: recovery.supportTitle })).toBeVisible();
    await expect(page.getByText(recovery.supportLead)).toBeVisible();
    await expect(page.getByText(recovery.supportMessage)).toBeVisible();
    await expect(page.getByRole('link', { name: recovery.supportEmail })).toHaveAttribute(
      'href',
      `mailto:${recovery.supportEmail}`,
    );
    const link = page.getByRole('link', { name: recovery.supportUrl });
    await expect(link).toHaveAttribute('href', recovery.supportUrl);
    await expect(link).toHaveAttribute('rel', 'noopener noreferrer');
    await expectNoAccessibilityViolations(page);

    await page.getByRole('link', { name: recovery.back }).click();
    await expect(page.getByRole('heading', { name: account.signInTitle })).toBeVisible();
  });

  test('shows the support contacts after the fifth wrong proof', async ({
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
    const recoveryKey = await createInstallerAccount({
      page,
      context,
      mailbox,
      virtualAuthenticator,
      ...screens,
    });

    await leaveAccount(page, screens);
    const code = await startRecovery(page, screens, mailbox);

    for (const remaining of [4, 3, 2, 1]) {
      await submitProof(page, screens, code, otherKey(recoveryKey));
      await expect(page.getByText(recovery.proofInvalid)).toBeVisible();
      await expect(page.getByText(account.attemptsLeft(remaining))).toBeVisible();
    }

    await expectNoAccessibilityViolations(page);
    await submitProof(page, screens, code, otherKey(recoveryKey));
    await expect(page.getByRole('heading', { name: recovery.supportTitle })).toBeVisible();
    await expect(page.getByText(recovery.supportMessage)).toBeVisible();
    await expect(page.getByRole('link', { name: recovery.supportEmail })).toBeVisible();
    await expectNoAccessibilityViolations(page);

    await openRecovery(page, screens);
    await requestCode(page, screens, mailbox.installerEmail);
    const fresh = await readCode(screens, mailbox, code);
    await submitProof(page, screens, fresh, hyphenated(recoveryKey));
    await expect(page.getByRole('heading', { name: recovery.passkeyTitle })).toBeVisible();
  });
});
