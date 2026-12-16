import { expect, test } from '../fixtures';
import { expectNoAccessibilityViolations } from '../support/accessibility';
import { openSignIn, signInWithPasskey } from '../support/account-flow';
import { createPasskey, openInvitation, submitName } from '../support/invitation-flow';
import { configureOrganization, installerOrganizationName } from '../support/organization-flow';
import { expectOrganizationOverview } from '../support/shell-flow';

const installerName = 'Ana Installer';

test.describe('initial organization configuration', () => {
  test.beforeEach(({ freshInstallation }) => {
    expect(freshInstallation).toBeUndefined();
  });

  test('configures the first organization after the recovery key and then forces it on sign-in', async ({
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
    await openInvitation(page, await mailbox.latestInvitationLink(), appLocale, copy);
    await submitName(page, copy, installerName);
    await createPasskey(page, copy);
    await expect(page.getByRole('heading', { name: copy.recoveryKeyTitle })).toBeVisible();
    await page.getByRole('button', { name: copy.recoveryKeyCopy }).click();
    await page.getByRole('checkbox', { name: copy.recoveryKeySaved }).check();
    await page.getByRole('button', { name: copy.recoveryKeyContinue }).click();

    await expect(page).toHaveURL(
      new RegExp(`/${appLocale}/organizations/[0-9a-f-]+/configure`, 'u'),
    );
    await expect(page.getByRole('heading', { name: organization.configureTitle })).toBeVisible();
    await expect(page.getByText(organization.stepCaption)).toBeVisible();
    await expectNoAccessibilityViolations(page);

    const submit = page.getByRole('button', { name: organization.configureSubmit });
    const nameField = page.getByLabel(organization.configureNameLabel, { exact: true });

    await expect(page.getByText(organization.nameRequired)).toHaveCount(0);
    await submit.click();
    await expect(page.getByText(organization.nameRequired)).toBeVisible();
    await expectNoAccessibilityViolations(page);

    await nameField.fill('x'.repeat(101));
    await submit.click();
    await expect(page.getByText(organization.nameTooLong)).toBeVisible();

    await page.goto(`/${appLocale}/account/security`);
    await expect(page.getByRole('heading', { name: organization.configureTitle })).toBeVisible();
    await expect(page.getByText(organization.stepCaption)).toHaveCount(0);
    await expectNoAccessibilityViolations(page);

    const other = await virtualAuthenticator.openSecondDevice();
    const screens = { appLocale, copy, account };

    await openSignIn(other.page, screens);
    await signInWithPasskey(other.page, screens);
    await expect(other.page).toHaveURL(
      new RegExp(`/${appLocale}/organizations/[0-9a-f-]+/configure`, 'u'),
    );
    await expect(
      other.page.getByRole('heading', { name: organization.configureTitle }),
    ).toBeVisible();
    await expect(other.page.getByText(organization.stepCaption)).toHaveCount(0);

    await configureOrganization(other.page, organization, `  ${installerOrganizationName}   `);
    await expectOrganizationOverview(other.page, appLocale, installerOrganizationName);
    await expect(other.page.getByText(organization.organizationConfigured)).toBeVisible();
    await expectNoAccessibilityViolations(other.page);

    await page.goto(`/${appLocale}/account/security`);
    await expect(
      page.getByRole('tab', { name: account.securityTitle, selected: true }),
    ).toBeVisible();
    await expect(page.getByText(organization.organizationConfigured)).toHaveCount(0);
  });
});
