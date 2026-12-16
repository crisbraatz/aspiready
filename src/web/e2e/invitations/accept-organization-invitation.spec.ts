import { expect, test } from '../fixtures';
import { expectNoAccessibilityViolations } from '../support/accessibility';
import { createInstallerAccount } from '../support/account-flow';
import { localizedInvitationUrl } from '../support/invitation-flow';
import {
  acceptAsNewPerson,
  configureOrganization,
  createOrganization,
  expectNeedsConfiguration,
  openPlatformOrganizations,
  platformRow,
} from '../support/organization-flow';
import {
  expectOrganizationOverview,
  expectPlatformAdministrationItem,
  openSettings,
} from '../support/shell-flow';

const organizationName = 'Initech';
const renamed = 'Initech Software';
const personEmail = 'peter@initech.example.test';

test.describe('accept an organization invitation with a new account', () => {
  test.skip(
    ({ isMobile, colorScheme }) => isMobile || colorScheme !== 'light',
    'The organization acceptance flow is checked once per locale.',
  );

  test.beforeEach(({ freshInstallation }) => {
    expect(freshInstallation).toBeUndefined();
  });

  test('creates the account and configures the organization with the name prefilled', async ({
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
    await openPlatformOrganizations(page, appLocale, organization);
    await createOrganization(page, organization, organizationName, personEmail);
    await expectNeedsConfiguration(page, organization, organizationName);
    const invitation = await mailbox.invitationTo(personEmail);
    const person = await virtualAuthenticator.openNewPersonDevice();

    await acceptAsNewPerson({
      page: person.page,
      link: invitation.link,
      appLocale,
      copy,
      organization,
      organizationName,
      personName: 'Peter Gibbons',
    });
    await expect(person.page).toHaveURL(
      new RegExp(`/${appLocale}/organizations/[0-9a-f-]+/configure`, 'u'),
    );
    await expect(person.page.getByText(organization.stepCaption)).toBeVisible();
    await expect(
      person.page.getByLabel(organization.configureNameLabel, { exact: true }),
    ).toHaveValue(organizationName);
    await expectNoAccessibilityViolations(person.page);

    await configureOrganization(person.page, organization, renamed);
    await expectOrganizationOverview(person.page, appLocale, renamed);
    await expect(person.page.getByText(organization.organizationConfigured)).toBeVisible();
    await expectPlatformAdministrationItem(person.page, appLocale, false);
    await openSettings(person.page, appLocale);
    await expect(person.page).toHaveURL(
      new RegExp(`/${appLocale}/organizations/[0-9a-f-]+/settings$`, 'u'),
    );
    await expect(person.page.getByLabel(organization.settingsNameLabel)).toHaveValue(renamed);

    await person.page.goto(`/${appLocale}/platform/organizations`);
    await expect(
      person.page.getByRole('heading', { name: organization.forbiddenTitle }),
    ).toBeVisible();
    await expectNoAccessibilityViolations(person.page);

    const stranger = await virtualAuthenticator.openNewPersonDevice();

    await stranger.page.goto(localizedInvitationUrl(invitation.link, appLocale));
    await expect(stranger.page.getByRole('heading', { name: copy.invalidTitle })).toBeVisible();
    await expect(stranger.page.getByText(/(cancelled|cancelado|cancelada)/u).first()).toBeVisible();
    await expectNoAccessibilityViolations(stranger.page);

    await page.reload();
    await expect(
      platformRow(page, renamed).getByText(organization.statusActive, { exact: true }),
    ).toBeVisible();
  });
});
