import { expect, test } from '../fixtures';
import { expectNoAccessibilityViolations } from '../support/accessibility';
import { createInstallerAccount } from '../support/account-flow';
import { localizedInvitationUrl } from '../support/invitation-flow';
import {
  createOrganization,
  expectNeedsConfiguration,
  installerOrganizationName,
  manageInvitation,
  organizationDatabasePattern,
  platformRow,
  postJson,
  submitCreateOrganization,
} from '../support/organization-flow';
import { chooseFromAccountMenu, shellOf } from '../support/shell-flow';

const organizationName = 'Globex Corporation';
const firstEmail = 'owner@globex.example.test';
const secondEmail = 'owner.two@globex.example.test';

test.describe('platform organizations', () => {
  test.skip(
    ({ isMobile, colorScheme }) => isMobile || colorScheme !== 'light',
    'The platform flow is checked once per locale.',
  );

  test.beforeEach(({ freshInstallation }) => {
    expect(freshInstallation).toBeUndefined();
  });

  test('creates organizations and manages their invitations', async ({
    page,
    context,
    mailbox,
    virtualAuthenticator,
    appLocale,
    copy,
    account,
    organization,
  }) => {
    const screens = { appLocale, copy, account };

    await createInstallerAccount({ page, context, mailbox, virtualAuthenticator, ...screens });
    await chooseFromAccountMenu(page, appLocale, shellOf(appLocale).platformAdministration);
    await expect(page.getByRole('heading', { name: organization.platformTitle })).toBeVisible();
    await expect(platformRow(page, installerOrganizationName)).toContainText(
      organization.statusActive,
    );
    await expectNoAccessibilityViolations(page);

    await submitCreateOrganization(page, organization, '', 'not-an-address');
    const dialog = page.getByRole('dialog');

    await expect(dialog.getByText(organization.nameRequired)).toBeVisible();
    await expect(dialog.getByText(organization.platformEmailFormat)).toBeVisible();
    await expectNoAccessibilityViolations(page);

    await dialog.getByLabel(organization.platformCreateName).fill('x'.repeat(101));
    await dialog.getByRole('button', { name: organization.platformCreateSubmit }).click();
    await expect(dialog.getByText(organization.nameTooLong)).toBeVisible();

    await dialog
      .getByLabel(organization.platformCreateName)
      .fill(`  ${organizationName.replace(' ', '   ')} `);
    await dialog.getByLabel(organization.platformCreateEmail).fill(firstEmail);
    await dialog.getByRole('button', { name: organization.platformCreateSubmit }).click();
    await expect(dialog).toHaveCount(0);
    await expect(page.getByText(organization.platformCreated)).toBeVisible();
    await expect(platformRow(page, organizationName)).toBeVisible();
    await expectNoAccessibilityViolations(page);
    await expectNeedsConfiguration(page, organization, organizationName);
    await expectNoAccessibilityViolations(page);

    const first = await mailbox.invitationTo(firstEmail);

    expect(first.subject).toBe(organization.emailSubject);
    expect(first.text).toContain(organizationName);
    expect(first.link).toContain(`/${appLocale}/invitation#token=`);

    await submitCreateOrganization(page, organization, organizationName.toUpperCase(), secondEmail);
    await expect(page.getByRole('dialog').getByText(organization.nameTaken)).toBeVisible();
    await expectNoAccessibilityViolations(page);
    await page
      .getByRole('dialog')
      .getByRole('button', { name: /^(Cancel|Cancelar)$/u })
      .click();
    await expect(page.getByRole('dialog')).toHaveCount(0);
    expect(await mailbox.countMessagesTo(secondEmail)).toBe(0);

    const statuses = await Promise.all(
      ['Race Works', 'race  works'].map((name, index) =>
        postJson(page, '/api/platform/organizations', {
          name,
          responsibleEmail: `racer${String(index)}@race.example.test`,
          language: appLocale,
        }),
      ),
    );

    expect([...statuses].sort((left, right) => left - right)).toEqual([201, 409]);

    await manageInvitation(page, organization, organizationName, organization.menuResend);
    await expect(page.getByText(organization.resent)).toBeVisible();
    const resent = await mailbox.invitationTo(firstEmail, { excludeLinks: [first.link] });

    expect(resent.link).not.toBe(first.link);
    const stranger = await virtualAuthenticator.openNewPersonDevice();

    await stranger.page.goto(localizedInvitationUrl(first.link, appLocale));
    await expect(stranger.page.getByRole('heading', { name: copy.invalidTitle })).toBeVisible();
    await expectNoAccessibilityViolations(stranger.page);

    await manageInvitation(page, organization, organizationName, organization.menuChange);
    const changeDialog = page.getByRole('dialog');

    await changeDialog.getByLabel(organization.changeEmailLabel).fill(secondEmail);
    await changeDialog.getByRole('button', { name: organization.changeSubmit }).click();
    await expect(page.getByText(organization.changed)).toBeVisible();
    const changed = await mailbox.invitationTo(secondEmail);

    await stranger.page.goto(localizedInvitationUrl(resent.link, appLocale));
    await expect(stranger.page.getByRole('heading', { name: copy.invalidTitle })).toBeVisible();

    await manageInvitation(page, organization, organizationName, organization.menuCancel);
    await expectNoAccessibilityViolations(page);
    await page
      .getByRole('dialog')
      .getByRole('button', { name: organization.cancelConfirm })
      .click();
    await expect(page.getByText(organization.cancelled)).toBeVisible();

    await stranger.page.goto(localizedInvitationUrl(changed.link, appLocale));
    await expect(stranger.page.getByRole('heading', { name: copy.invalidTitle })).toBeVisible();

    await manageInvitation(page, organization, organizationName, organization.menuResend);
    await expect(page.getByText(organization.resent)).toBeVisible();
    const renewed = await mailbox.invitationTo(secondEmail, { excludeLinks: [changed.link] });

    expect(renewed.link).not.toBe(changed.link);

    await platformRow(page, organizationName)
      .getByRole('button', { name: new RegExp(`^${organization.platformCopyPrefix}`, 'u') })
      .click();
    await expect(page.getByText(organization.platformCopied)).toBeVisible();
    expect(await page.evaluate(() => navigator.clipboard.readText())).toMatch(
      organizationDatabasePattern,
    );
  });

  test('keeps the page for platform administrators only', async ({
    page,
    context,
    mailbox,
    virtualAuthenticator,
    appLocale,
    copy,
    account,
    organization,
  }) => {
    await createInstallerAccount({
      page,
      context,
      mailbox,
      virtualAuthenticator,
      appLocale,
      copy,
      account,
    });
    await page.goto(`/${appLocale}/platform/organizations`);
    await expect(page.getByRole('heading', { name: organization.platformTitle })).toBeVisible();
    await createOrganization(page, organization, 'Initech', 'peter@initech.example.test');
  });
});
