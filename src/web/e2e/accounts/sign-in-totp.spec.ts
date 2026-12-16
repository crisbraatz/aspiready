import { expect, test } from '../fixtures';
import { expectNoAccessibilityViolations } from '../support/accessibility';
import {
  createAccountWithTotp,
  expectSignedInLanding,
  openSecurity,
  signInWithPasskey,
  signOut,
  submitCode,
} from '../support/account-flow';

test.describe('sign in with a passkey and a code', () => {
  test.beforeEach(({ freshInstallation }) => {
    expect(freshInstallation).toBeUndefined();
  });

  test('asks for the authenticator code after the passkey', async ({
    page,
    context,
    mailbox,
    virtualAuthenticator,
    appLocale,
    copy,
    account,
  }) => {
    const screens = { appLocale, copy, account };
    const device = await createAccountWithTotp({
      page,
      context,
      mailbox,
      virtualAuthenticator,
      ...screens,
    });

    await signOut(page, screens);
    await signInWithPasskey(page, screens);

    await expect(page).toHaveURL(new RegExp(`/${appLocale}/sign-in/code$`, 'u'));
    await expect(page.getByRole('heading', { name: account.codeTitle })).toBeVisible();
    await expectNoAccessibilityViolations(page);

    await submitCode(page, screens, device.nextCode());

    await expectSignedInLanding(page, screens);
    await openSecurity(page, screens);
    await expect(page.getByText(account.thisDevice, { exact: true })).toBeVisible();
  });

  test.describe('once per locale', () => {
    test.skip(
      ({ isMobile, colorScheme }) => isMobile || colorScheme !== 'light',
      'These flows are checked once per locale.',
    );

    test('counts wrong codes and starts over after the fifth', async ({
      page,
      context,
      mailbox,
      virtualAuthenticator,
      appLocale,
      copy,
      account,
    }) => {
      const screens = { appLocale, copy, account };
      const device = await createAccountWithTotp({
        page,
        context,
        mailbox,
        virtualAuthenticator,
        ...screens,
      });

      await signOut(page, screens);
      await signInWithPasskey(page, screens);
      await expect(page.getByRole('heading', { name: account.codeTitle })).toBeVisible();

      await submitCode(page, screens, '12345');
      await expect(page.getByText(account.codeFormat)).toBeVisible();
      await expect(page.getByText(account.attemptsLeft(4))).toHaveCount(0);

      await submitCode(page, screens, device.wrongCode());
      await expect(page.getByText(account.codeInvalid)).toBeVisible();
      await expect(page.getByText(account.attemptsLeft(4))).toBeVisible();
      await expectNoAccessibilityViolations(page);

      for (const remaining of [3, 2, 1]) {
        await submitCode(page, screens, device.wrongCode());
        await expect(page.getByText(account.attemptsLeft(remaining))).toBeVisible();
      }

      await submitCode(page, screens, device.wrongCode());

      await expect(page.getByRole('heading', { name: account.signInTitle })).toBeVisible();
      await expect(
        page.getByRole('status').filter({ hasText: account.attemptsExhausted }),
      ).toBeVisible();
      await expectNoAccessibilityViolations(page);
    });

    test('keeps the sign-in alive after wrong codes until the right one', async ({
      page,
      context,
      mailbox,
      virtualAuthenticator,
      appLocale,
      copy,
      account,
    }) => {
      const screens = { appLocale, copy, account };
      const device = await createAccountWithTotp({
        page,
        context,
        mailbox,
        virtualAuthenticator,
        ...screens,
      });

      await signOut(page, screens);
      await signInWithPasskey(page, screens);
      await submitCode(page, screens, device.wrongCode());
      await expect(page.getByText(account.attemptsLeft(4))).toBeVisible();

      await submitCode(page, screens, device.nextCode());

      await expectSignedInLanding(page, screens);
    });
  });
});
