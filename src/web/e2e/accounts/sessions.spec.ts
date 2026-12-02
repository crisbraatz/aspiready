import { type Page } from '@playwright/test';

import { expect, test } from '../fixtures';
import { expectNoAccessibilityViolations } from '../support/accessibility';
import {
  createInstallerAccount,
  expectSecurityPage,
  openSecurity,
  openSignIn,
  signInWithPasskey,
  signOut,
} from '../support/account-flow';
import { sessionCookieName } from '../support/invitation-flow';
import { type AccountStrings } from '../support/strings';

function deviceRows(page: Page, account: AccountStrings): ReturnType<Page['getByRole']> {
  return page.getByRole('region', { name: account.devicesTitle }).getByRole('listitem');
}

function endButtons(page: Page, account: AccountStrings): ReturnType<Page['getByRole']> {
  return page.getByRole('button', { name: new RegExp(`^${account.endSessionLabel}`, 'u') });
}

test.describe('sessions across two devices', () => {
  test.beforeEach(({ freshInstallation }) => {
    expect(freshInstallation).toBeUndefined();
  });

  test('lists both devices and ends the other one', async ({
    page,
    context,
    mailbox,
    virtualAuthenticator,
    appLocale,
    copy,
    account,
  }) => {
    const screens = { appLocale, copy, account };

    await createInstallerAccount({ page, context, mailbox, virtualAuthenticator, ...screens });
    const other = await virtualAuthenticator.openSecondDevice();
    await openSignIn(other.page, screens);
    await signInWithPasskey(other.page, screens);
    await expectSecurityPage(other.page, screens);

    await openSecurity(page, screens);
    await expect(deviceRows(page, account)).toHaveCount(2);
    await expect(page.getByText(account.thisDevice, { exact: true })).toHaveCount(1);
    await expect(endButtons(page, account)).toHaveCount(1);
    await expect(page.getByRole('button', { name: account.endOthers })).toBeEnabled();
    await expectNoAccessibilityViolations(page);

    await endButtons(page, account).click();
    await expect(page.getByText(account.sessionEnded)).toBeVisible();
    await expect(deviceRows(page, account)).toHaveCount(1);
    await expect(page.getByRole('button', { name: account.endOthers })).toBeDisabled();

    await other.page.getByRole('button', { name: account.turnOn }).click();
    await expect(other.page).toHaveURL(/\/sign-in\?returnUrl=/u);
    await expect(other.page.getByRole('heading', { name: account.signInTitle })).toBeVisible();
    await signInWithPasskey(other.page, screens);
    await expectSecurityPage(other.page, screens);
  });

  test('ends every other session and keeps the current one', async ({
    page,
    context,
    mailbox,
    virtualAuthenticator,
    appLocale,
    copy,
    account,
  }) => {
    const screens = { appLocale, copy, account };

    await createInstallerAccount({ page, context, mailbox, virtualAuthenticator, ...screens });
    const second = await virtualAuthenticator.openSecondDevice();

    await openSignIn(second.page, screens);
    await signInWithPasskey(second.page, screens);
    await expectSecurityPage(second.page, screens);

    const third = await virtualAuthenticator.openSecondDevice({ from: second });

    await openSignIn(third.page, screens);
    await signInWithPasskey(third.page, screens);
    await expectSecurityPage(third.page, screens);

    await openSecurity(page, screens);
    await expect(deviceRows(page, account)).toHaveCount(3);
    await page.getByRole('button', { name: account.endOthers }).click();
    await expect(page.getByText(account.otherSessionsEnded)).toBeVisible();
    await expect(deviceRows(page, account)).toHaveCount(1);
    await expect(page.getByText(account.thisDevice, { exact: true })).toBeVisible();

    for (const device of [second, third]) {
      await device.page.reload();
      await expect(device.page).toHaveURL(/\/sign-in\?returnUrl=/u);
    }

    await page.reload();
    await expectSecurityPage(page, screens);
  });

  test('signs out and invalidates the old session cookie', async ({
    page,
    context,
    mailbox,
    virtualAuthenticator,
    playwright,
    baseURL,
    appLocale,
    copy,
    account,
  }) => {
    const screens = { appLocale, copy, account };

    await createInstallerAccount({ page, context, mailbox, virtualAuthenticator, ...screens });
    await openSecurity(page, screens);
    const cookie = (await context.cookies()).find((entry) => entry.name === sessionCookieName);
    expect(cookie).toBeDefined();
    const header = `${sessionCookieName}=${cookie?.value ?? ''}`;
    const client = await playwright.request.newContext({
      baseURL,
      ignoreHTTPSErrors: true,
      extraHTTPHeaders: { cookie: header },
    });

    expect((await client.get('/api/account/security')).status()).toBe(200);

    await signOut(page, screens);

    expect((await client.get('/api/account/security')).status()).toBe(401);
    expect((await context.cookies()).map((entry) => entry.name)).not.toContain(sessionCookieName);
    await page.goto(`/${appLocale}/account/security`);
    await expect(page).toHaveURL(/\/sign-in\?returnUrl=/u);
    await client.dispose();
  });
});
