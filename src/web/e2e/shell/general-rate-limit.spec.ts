import { expect, test } from '../fixtures';
import { createInstallerAccount, openSignIn, signInWithPasskey } from '../support/account-flow';
import {
  expectGeneralRateLimitNotice,
  generalRateLimitNotice,
  mockGeneralRateLimit,
} from '../support/general-rate-limit';
import { organizationIdFrom } from '../support/member-flow';
import { notesPath } from '../support/note-flow';
import { accountsPath } from '../support/platform-flow';
import { mainContent, shellOf } from '../support/shell-flow';

const noRetryWindowMilliseconds = 2500;

test.describe('general rate-limit notice', () => {
  test.skip(
    ({ colorScheme }) => colorScheme !== 'light',
    'The notice flows are checked once per locale and viewport in light.',
  );

  test.beforeEach(({ freshInstallation }) => {
    expect(freshInstallation).toBeUndefined();
  });

  test('shows a polite notice at the top of the app shell and never retries', async ({
    page,
    context,
    mailbox,
    virtualAuthenticator,
    appLocale,
    copy,
    account,
    members,
    organization,
  }) => {
    const screens = { appLocale, copy, account, members, organization };
    const shell = shellOf(appLocale);
    let requests = 0;

    await createInstallerAccount({ page, context, mailbox, virtualAuthenticator, ...screens });
    const organizationId = organizationIdFrom(page);
    await mockGeneralRateLimit(page, '**/api/organizations/*/notes*', 'GET', () => {
      requests += 1;
    });

    await page.goto(notesPath(appLocale, organizationId));

    const notice = await expectGeneralRateLimitNotice(page, shell.generalRateLimit);
    await expect(mainContent(page).locator('app-general-rate-limit-notice')).toHaveCount(1);
    await expect(page.getByRole('main')).toHaveCount(1);
    await expect(page.locator('app-account-panel')).toHaveCount(0);

    const seen = requests;
    await page.waitForTimeout(noRetryWindowMilliseconds);
    expect(requests).toBe(seen);
    await expect(notice.locator('time')).toBeVisible();
  });

  test('shows the notice in the platform administration shell', async ({
    page,
    context,
    mailbox,
    virtualAuthenticator,
    appLocale,
    copy,
    account,
    members,
    organization,
  }) => {
    const screens = { appLocale, copy, account, members, organization };
    const shell = shellOf(appLocale);

    await createInstallerAccount({ page, context, mailbox, virtualAuthenticator, ...screens });
    await mockGeneralRateLimit(page, '**/api/platform/accounts*');

    await page.goto(accountsPath(appLocale));

    await expectGeneralRateLimitNotice(page, shell.generalRateLimit);
    await expect(mainContent(page).locator('app-general-rate-limit-notice')).toHaveCount(1);
  });

  test('shows the notice on the sign-in page and leaves the local notice alone after the click', async ({
    page,
    appLocale,
    copy,
    account,
  }) => {
    const screens = { appLocale, copy, account };
    const shell = shellOf(appLocale);

    await mockGeneralRateLimit(page, '**/api/auth/sign-in/passkey-options', 'POST');
    await openSignIn(page, screens);

    await expectGeneralRateLimitNotice(page, shell.generalRateLimit);
    await expect(page.locator('app-account-panel app-general-rate-limit-notice')).toHaveCount(1);

    await signInWithPasskey(page, screens);

    await expect(page.locator('app-rate-limit-notice time')).toBeVisible();
    await expect(generalRateLimitNotice(page).locator('time')).toHaveCount(0);
    await expect(page.locator('time')).toHaveCount(1);
  });
});
