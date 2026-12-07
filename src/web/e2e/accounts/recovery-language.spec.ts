import { expect, test } from '../fixtures';
import { createInstallerAccount } from '../support/account-flow';
import { chooseLanguage, languageCookieName } from '../support/invitation-flow';
import { TotpDevice } from '../support/totp';
import {
  createRecoverableAccount,
  createRecoveryPasskey,
  saveNewKey,
  startRecovery,
  submitProof,
  leaveAccount,
} from '../support/recovery-flow';
import { appLocales, recoveryStrings, strings } from '../support/strings';

test.describe('recovery language switch', () => {
  test.skip(
    ({ isMobile, colorScheme }) => isMobile || colorScheme !== 'light',
    'The language switch is checked once per locale.',
  );

  test.beforeEach(({ freshInstallation }) => {
    expect(freshInstallation).toBeUndefined();
  });

  test('keeps the proof and passkey steps when the language changes', async ({
    page,
    context,
    mailbox,
    virtualAuthenticator,
    appLocale,
    copy,
    account,
    recovery,
  }) => {
    const target = appLocales.find((locale) => locale !== appLocale) ?? 'en';
    const targetCopy = strings[target];
    const targetRecovery = recoveryStrings[target];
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

    await chooseLanguage(page, copy, targetCopy.languageName);
    await expect(page).toHaveURL(new RegExp(`/${target}/recovery/proof$`, 'u'));
    await expect(page.getByRole('heading', { name: targetRecovery.proofTitle })).toBeVisible();
    expect(await context.cookies()).toContainEqual(
      expect.objectContaining({ name: languageCookieName, value: target }),
    );

    await submitProof(page, { ...screens, recovery: targetRecovery }, code, recoveryKey);
    await expect(page.getByRole('heading', { name: targetRecovery.passkeyTitle })).toBeVisible();

    await chooseLanguage(page, targetCopy, copy.languageName);
    await expect(page).toHaveURL(new RegExp(`/${appLocale}/recovery/session/passkey$`, 'u'));
    await expect(page.getByRole('heading', { name: recovery.passkeyTitle })).toBeVisible();

    await createRecoveryPasskey(page, screens);
  });

  test('offers the language switch on the authenticator step but not on the new key', async ({
    page,
    context,
    mailbox,
    virtualAuthenticator,
    appLocale,
    copy,
    account,
    recovery,
  }) => {
    const target = appLocales.find((locale) => locale !== appLocale) ?? 'en';
    const targetCopy = strings[target];
    const targetRecovery = recoveryStrings[target];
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

    await chooseLanguage(page, copy, targetCopy.languageName);
    await expect(page).toHaveURL(new RegExp(`/${target}/recovery/session/totp$`, 'u'));
    await expect(page.getByRole('heading', { name: targetRecovery.totpTitle })).toBeVisible();

    const groups = page.locator('app-totp-enrollment-details p.font-mono span');

    await expect(groups.first()).toBeVisible();
    const device = new TotpDevice((await groups.allInnerTexts()).join(''));

    await page.getByLabel(targetRecovery.codeLabel, { exact: true }).fill(device.nextCode());
    await page.getByRole('button', { name: targetRecovery.totpContinue }).click();
    await expect(page.getByText(targetRecovery.totpConfirmed, { exact: true })).toBeVisible();
    await page.getByRole('button', { name: targetRecovery.totpFinish }).click();

    await expect(page.getByRole('heading', { name: targetRecovery.keyTitle })).toBeVisible();
    await expect(page.getByRole('combobox', { name: targetCopy.languageLabel })).toHaveCount(0);
    await saveNewKey(page, { ...screens, recovery: targetRecovery });
  });
});
