import { expect, test } from '../fixtures';
import { expectNoAccessibilityViolations } from '../support/accessibility';
import {
  createAccountWithTotp,
  createInstallerAccount,
  disableTotp,
  expectSecurityPage,
  expectSignedInLanding,
  openSecurity,
  signInWithPasskey,
  signOut,
} from '../support/account-flow';
import { TotpDevice } from '../support/totp';

const keyGroupPattern = /^[A-Z2-7]{4}$/u;

test.describe('two-step verification on the Security page', () => {
  test.beforeEach(({ freshInstallation }) => {
    expect(freshInstallation).toBeUndefined();
  });

  test('turns on with a scanned code and sends a notice without secrets', async ({
    page,
    context,
    mailbox,
    virtualAuthenticator,
    appLocale,
    copy,
    account,
  }) => {
    const screens = { appLocale, copy, account };
    const dialog = page.getByRole('dialog');

    await createInstallerAccount({ page, context, mailbox, virtualAuthenticator, ...screens });
    await openSecurity(page, screens);
    await expect(page.getByText(account.totpOff, { exact: true })).toBeVisible();

    await page.getByRole('button', { name: account.turnOn }).click();
    await expect(dialog.getByRole('heading', { name: account.enableConfirmTitle })).toBeVisible();
    await expectNoAccessibilityViolations(page);
    await dialog.getByRole('button', { name: account.passkeyUse }).click();
    await expect(dialog.getByRole('heading', { name: account.enableScanTitle })).toBeVisible();

    const qr = dialog.locator('img');
    await expect(qr).toHaveAttribute('src', /^data:image\/svg\+xml;base64,/u);
    await expect
      .poll(() => qr.evaluate((image: HTMLImageElement) => image.naturalWidth))
      .toBeGreaterThan(0);

    const groups = await dialog.locator('p.font-mono span').allInnerTexts();
    expect(groups.length).toBeGreaterThan(0);
    for (const group of groups) {
      expect(group).toMatch(keyGroupPattern);
    }
    await expectNoAccessibilityViolations(page);

    const totp = new TotpDevice(groups.join(''));

    await dialog.getByLabel(account.codeLabel).fill(totp.wrongCode());
    await dialog.getByRole('button', { name: account.turnOn }).click();
    await expect(dialog.getByText(account.codeInvalid)).toBeVisible();
    await expect(dialog.getByRole('heading', { name: account.enableScanTitle })).toBeVisible();
    expect(await dialog.locator('p.font-mono span').allInnerTexts()).toEqual(groups);

    await dialog.getByLabel(account.codeLabel).fill(totp.nextCode());
    await dialog.getByRole('button', { name: account.turnOn }).click();
    await expect(dialog.getByRole('heading', { name: account.enableDoneTitle })).toBeVisible();
    await expectNoAccessibilityViolations(page);
    await dialog.getByRole('button', { name: account.done }).click();
    await expect(page.getByText(account.totpOn, { exact: true })).toBeVisible();

    const message = await mailbox.messageWithSubject(account.emailEnabledSubject);
    expect(message.text).toContain(`/${appLocale}/account/security`);
    expect(message.text).not.toContain(totp.key);
    expect(message.html).not.toContain(totp.key);
    expect(message.text).not.toMatch(/otpauth|secret|token/iu);
    const links = [...message.html.matchAll(/href="([^"]+)"/gu)].map((match) => match[1]);
    expect(links).toHaveLength(1);
    expect(links[0]).toMatch(new RegExp(`/${appLocale}/account/security$`, 'u'));
  });

  test('turns off with the passkey and a code, keeps sessions and signs in without a code', async ({
    page,
    context,
    mailbox,
    virtualAuthenticator,
    appLocale,
    copy,
    account,
  }) => {
    const screens = { appLocale, copy, account };
    const totp = await createAccountWithTotp({
      page,
      context,
      mailbox,
      virtualAuthenticator,
      ...screens,
    });

    await page.getByRole('button', { name: account.turnOff }).click();
    const dialog = page.getByRole('dialog');
    await expect(dialog.getByRole('heading', { name: account.disableConfirmTitle })).toBeVisible();
    await expectNoAccessibilityViolations(page);
    await dialog.getByRole('button', { name: account.passkeyUse }).click();
    await expect(dialog.getByRole('heading', { name: account.disableCodeTitle })).toBeVisible();
    await expectNoAccessibilityViolations(page);
    await dialog.getByRole('button', { name: account.dialogCancel }).click();
    await expect(dialog).toHaveCount(0);
    await expect(page.getByText(account.totpOn, { exact: true })).toBeVisible();

    await disableTotp(page, screens, totp);

    const message = await mailbox.messageWithSubject(account.emailDisabledSubject);
    expect(message.text).toContain(`/${appLocale}/account/security`);
    expect(message.text).not.toContain(totp.key);
    expect(message.html).not.toContain(totp.key);
    expect([...message.html.matchAll(/href="([^"]+)"/gu)]).toHaveLength(1);

    await page.reload();
    await expectSecurityPage(page, screens);
    await expect(page.getByText(account.thisDevice, { exact: true })).toBeVisible();

    await signOut(page, screens);
    await signInWithPasskey(page, screens);
    await expectSignedInLanding(page, screens);
  });

  test('refuses a wrong code when turning off and keeps two-step verification on', async ({
    page,
    context,
    mailbox,
    virtualAuthenticator,
    appLocale,
    copy,
    account,
  }) => {
    const screens = { appLocale, copy, account };
    const totp = await createAccountWithTotp({
      page,
      context,
      mailbox,
      virtualAuthenticator,
      ...screens,
    });
    const dialog = page.getByRole('dialog');

    await page.getByRole('button', { name: account.turnOff }).click();
    await dialog.getByRole('button', { name: account.passkeyUse }).click();
    await dialog.getByLabel(account.codeLabel).fill(totp.wrongCode());
    await dialog.getByRole('button', { name: account.turnOff }).click();

    await expect(dialog.getByText(account.codeInvalid)).toBeVisible();
    await expect(dialog.getByText(account.attemptsLeft(4))).toBeVisible();
    await dialog.getByRole('button', { name: account.dialogCancel }).click();
    await expect(page.getByText(account.totpOn, { exact: true })).toBeVisible();
  });
});
