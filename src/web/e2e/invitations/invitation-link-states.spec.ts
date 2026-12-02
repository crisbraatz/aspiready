import { expect, test } from '../fixtures';
import { expectNoAccessibilityViolations } from '../support/accessibility';
import {
  createPasskey,
  localizedInvitationUrl,
  openInvitation,
  submitName,
} from '../support/invitation-flow';

const tokenOfWrongLength = 'AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA';

test('shows the generic invalid screen for a link that was never issued', async ({
  page,
  appLocale,
  copy,
}) => {
  await page.goto(`/${appLocale}/invitation#token=${tokenOfWrongLength}`);

  await expect(page.getByRole('heading', { name: copy.invalidTitle })).toBeVisible();
  expect(page.url()).not.toContain('#');
  await expectNoAccessibilityViolations(page);
});

test('shows the same screen when the link has no token', async ({ page, appLocale, copy }) => {
  await page.goto(`/${appLocale}/invitation`);

  await expect(page.getByRole('heading', { name: copy.invalidTitle })).toBeVisible();
});

test.describe('a link that was already used', () => {
  test.skip(
    ({ isMobile, colorScheme }) => isMobile || colorScheme !== 'light',
    'The used link is checked once per locale.',
  );

  test.beforeEach(({ freshInstallation }) => {
    expect(freshInstallation).toBeUndefined();
  });

  test('shows the same generic screen as an invalid link', async ({
    page,
    browser,
    mailbox,
    virtualAuthenticator,
    appLocale,
    copy,
  }) => {
    await virtualAuthenticator.approve();
    const link = await mailbox.latestInvitationLink();
    await openInvitation(page, link, appLocale, copy);
    await submitName(page, copy, 'Ana Installer');
    await createPasskey(page, copy);
    await expect(page.getByRole('heading', { name: copy.recoveryKeyTitle })).toBeVisible();

    const secondVisitor = await browser.newContext({ locale: appLocale });
    const secondPage = await secondVisitor.newPage();
    await secondPage.goto(localizedInvitationUrl(link, appLocale));

    await expect(secondPage.getByRole('heading', { name: copy.invalidTitle })).toBeVisible();
    await secondVisitor.close();
  });
});
