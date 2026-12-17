import { expect, test } from '../fixtures';
import { createInstallerAccount, openSignIn } from '../support/account-flow';
import { expectGeneralRateLimitNotice, mockGeneralRateLimit } from '../support/general-rate-limit';
import { organizationIdFrom } from '../support/member-flow';
import { notesPath } from '../support/note-flow';
import { captureAllSizes, captureForApproval, prepareScreensFolder } from '../support/screens';
import { shellOf } from '../support/shell-flow';

test('@visual general rate-limit notice in the app shell and on sign-in', async ({
  page,
  context,
  mailbox,
  virtualAuthenticator,
  freshInstallation,
  appLocale,
  copy,
  account,
  members,
  organization,
}) => {
  expect(freshInstallation).toBeUndefined();
  test.skip(!test.info().project.name.endsWith('-desktop'), 'The sweep sets its own viewports.');
  test.setTimeout(300_000);
  prepareScreensFolder();
  const prefix = `general-rate-limit-${test.info().project.name.replace(/-desktop$/u, '')}`;
  const screens = { appLocale, copy, account, members, organization };
  const text = shellOf(appLocale).generalRateLimit;

  await createInstallerAccount({ page, context, mailbox, virtualAuthenticator, ...screens });
  const organizationId = organizationIdFrom(page);

  await mockGeneralRateLimit(page, '**/api/organizations/*/notes*');
  await page.goto(notesPath(appLocale, organizationId));
  await expectGeneralRateLimitNotice(page, text);
  await captureForApproval(page, '01-rate-limit-notice-app');
  await captureAllSizes(page, prefix, 'app');
  await page.unroute('**/api/organizations/*/notes*');

  await mockGeneralRateLimit(page, '**/api/auth/sign-in/passkey-options', 'POST');
  await openSignIn(page, screens);
  await expectGeneralRateLimitNotice(page, text);
  await captureForApproval(page, '02-rate-limit-notice-sign-in');
  await captureAllSizes(page, prefix, 'sign-in');
});
