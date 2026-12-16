import { expect, test } from '../fixtures';
import { expectNoAccessibilityViolations } from '../support/accessibility';
import { openSecurity } from '../support/account-flow';
import {
  createPasskey,
  openInvitation,
  sessionCookieName,
  submitName,
} from '../support/invitation-flow';
import { configureOrganization, installerOrganizationName } from '../support/organization-flow';
import { expectOrganizationOverview } from '../support/shell-flow';

const installerName = 'Ana Installer';

test.describe('accept the installer invitation', () => {
  test.beforeEach(({ freshInstallation }) => {
    expect(freshInstallation).toBeUndefined();
  });

  test('creates the first administrator from the e-mail link', async ({
    page,
    context,
    mailbox,
    virtualAuthenticator,
    appLocale,
    copy,
    account,
    organization,
  }) => {
    await context.grantPermissions(['clipboard-read', 'clipboard-write']);
    await virtualAuthenticator.approve();
    const link = await mailbox.latestInvitationLink();

    await openInvitation(page, link, appLocale, copy);
    expect(page.url()).not.toContain('#');
    expect(page.url()).toContain(`/${appLocale}/invitation/name`);
    await expectNoAccessibilityViolations(page);

    await submitName(page, copy, installerName);
    await expect(page.getByRole('heading', { name: copy.passkeyTitle })).toBeVisible();
    await expectNoAccessibilityViolations(page);

    await createPasskey(page, copy);
    await expect(page.getByRole('heading', { name: copy.recoveryKeyTitle })).toBeVisible();
    await expectNoAccessibilityViolations(page);
    expect((await context.cookies()).map((cookie) => cookie.name)).toContain(sessionCookieName);
    await expect(page.getByRole('combobox', { name: copy.languageLabel })).toHaveCount(0);

    const continueButton = page.getByRole('button', { name: copy.recoveryKeyContinue });
    await expect(continueButton).toBeDisabled();
    await page.getByRole('button', { name: copy.recoveryKeyCopy }).click();
    await expect(page.getByText(copy.recoveryKeyCopied, { exact: true })).toBeVisible();
    await page.getByRole('checkbox', { name: copy.recoveryKeySaved }).check();
    await expect(continueButton).toBeEnabled();
    await continueButton.click();

    await expect(page).toHaveURL(
      new RegExp(`/${appLocale}/organizations/[0-9a-f-]+/configure`, 'u'),
    );
    await expect(page.getByRole('heading', { name: organization.configureTitle })).toBeVisible();
    await expect(page.getByText(organization.stepCaption)).toBeVisible();
    await expectNoAccessibilityViolations(page);

    await configureOrganization(page, organization, installerOrganizationName);
    await expectOrganizationOverview(page, appLocale, installerOrganizationName);
    await expect(page.getByText(organization.organizationConfigured)).toBeVisible();
    await expectNoAccessibilityViolations(page);

    await openSecurity(page, { appLocale, copy, account });
    await expect(page.getByText(account.thisDevice, { exact: true })).toBeVisible();

    await page.goto(`/${appLocale}/invitation/recovery-key`);
    await expect(page.getByText(copy.recoveryKeyUnavailable)).toBeVisible();
    await expectNoAccessibilityViolations(page);
  });

  test.describe('retry', () => {
    test.skip(
      ({ isMobile, colorScheme }) => isMobile || colorScheme !== 'light',
      'The retry flow is checked once per locale.',
    );

    test('keeps the account unsaved when the passkey is cancelled and succeeds on retry', async ({
      page,
      mailbox,
      virtualAuthenticator,
      appLocale,
      copy,
    }) => {
      await virtualAuthenticator.cancel();
      await openInvitation(page, await mailbox.latestInvitationLink(), appLocale, copy);
      await submitName(page, copy, installerName);

      await createPasskey(page, copy);
      await expect(page.getByRole('alert')).toHaveText(copy.passkeyCancelled);
      await expectNoAccessibilityViolations(page);

      await page.context().credentials.install();
      await createPasskey(page, copy);
      await expect(page.getByRole('heading', { name: copy.recoveryKeyTitle })).toBeVisible();
    });
  });
});
