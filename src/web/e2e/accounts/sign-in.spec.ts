import { expect, test } from '../fixtures';
import { expectNoAccessibilityViolations } from '../support/accessibility';
import {
  createInstallerAccount,
  expectSecurityPage,
  expectSignedInLanding,
  openSecurity,
  openSignIn,
  signInWithPasskey,
  signOut,
} from '../support/account-flow';
import { sessionCookieName } from '../support/invitation-flow';

test.describe('sign in with a passkey', () => {
  test.beforeEach(({ freshInstallation }) => {
    expect(freshInstallation).toBeUndefined();
  });

  test('signs in with the passkey and lands on the organization overview', async ({
    page,
    context,
    mailbox,
    virtualAuthenticator,
    appLocale,
    copy,
    account,
  }) => {
    const screens = { appLocale, copy, account };

    await createInstallerAccount({
      page,
      context,
      mailbox,
      virtualAuthenticator,
      ...screens,
    });
    await openSecurity(page, screens);
    await signOut(page, screens);
    expect((await context.cookies()).map((cookie) => cookie.name)).not.toContain(sessionCookieName);
    await expectNoAccessibilityViolations(page);

    await signInWithPasskey(page, screens);

    await expectSignedInLanding(page, screens);
    expect((await context.cookies()).map((cookie) => cookie.name)).toContain(sessionCookieName);
    await expectNoAccessibilityViolations(page);

    await openSecurity(page, screens);
    await expect(page.getByText(account.thisDevice, { exact: true })).toBeVisible();
  });

  test.describe('once per locale', () => {
    test.skip(
      ({ isMobile, colorScheme }) => isMobile || colorScheme !== 'light',
      'These flows are checked once per locale.',
    );

    test('sends a protected page to sign-in and returns to it afterwards', async ({
      page,
      context,
      mailbox,
      virtualAuthenticator,
      appLocale,
      copy,
      account,
    }) => {
      const screens = { appLocale, copy, account };

      await createInstallerAccount({
        page,
        context,
        mailbox,
        virtualAuthenticator,
        ...screens,
      });
      await openSecurity(page, screens);
      await signOut(page, screens);

      await page.goto(`/${appLocale}/account/security`);
      await expect(page).toHaveURL(/\/sign-in\?returnUrl=/u);
      await expect(page.getByRole('heading', { name: account.signInTitle })).toBeVisible();

      await signInWithPasskey(page, screens);

      await expectSecurityPage(page, screens);
    });

    test('ignores a return address that leaves the site', async ({
      page,
      context,
      mailbox,
      virtualAuthenticator,
      appLocale,
      copy,
      account,
    }) => {
      const screens = { appLocale, copy, account };

      await createInstallerAccount({
        page,
        context,
        mailbox,
        virtualAuthenticator,
        ...screens,
      });
      await openSecurity(page, screens);
      await signOut(page, screens);

      await page.goto(`/${appLocale}/sign-in?returnUrl=//evil.example/steal`);
      await signInWithPasskey(page, screens);

      await expectSignedInLanding(page, screens);
      expect(new URL(page.url()).hostname).toBe('localhost');
    });

    test('shows a retry message when the passkey step is cancelled and works on retry', async ({
      page,
      context,
      mailbox,
      virtualAuthenticator,
      appLocale,
      copy,
      account,
    }) => {
      const screens = { appLocale, copy, account };

      await createInstallerAccount({
        page,
        context,
        mailbox,
        virtualAuthenticator,
        ...screens,
      });
      const device = await virtualAuthenticator.openSecondDevice({ approved: false });

      await openSignIn(device.page, screens);
      await signInWithPasskey(device.page, screens);
      await expect(device.page.getByRole('alert')).toHaveText(account.signInCancelled);
      await expectNoAccessibilityViolations(device.page);
      await expect(device.page.getByRole('button', { name: account.signInSubmit })).toBeEnabled();

      await device.approve();
      await signInWithPasskey(device.page, screens);

      await expectSignedInLanding(device.page, screens);
    });
  });
});
