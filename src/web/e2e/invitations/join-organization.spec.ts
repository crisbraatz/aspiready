import { expect, test } from '../fixtures';
import { expectNoAccessibilityViolations } from '../support/accessibility';
import { createInstallerAccount, signInWithPasskey } from '../support/account-flow';
import {
  acceptAsNewPerson,
  configureOrganization,
  createOrganization,
  expectNeedsConfiguration,
  installerOrganizationName,
  platformRow,
  openOrganizationInvitation,
  openPlatformOrganizations,
} from '../support/organization-flow';

const personOrganization = 'Initech';
const personEmail = 'peter@initech.example.test';
const secondOrganization = 'Hooli';
const secondOrganizationRenamed = 'Hooli Cloud';

test.describe('join an organization with an existing account', () => {
  test.skip(
    ({ isMobile, colorScheme }) => isMobile || colorScheme !== 'light',
    'The join flow is checked once per locale.',
  );

  test.beforeEach(({ freshInstallation }) => {
    expect(freshInstallation).toBeUndefined();
  });

  test('refuses another account and lets the installer join a second organization', async ({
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
    const installerInvitation = await mailbox.latestInvitationLink();

    await openPlatformOrganizations(page, appLocale, organization);
    await createOrganization(page, organization, personOrganization, personEmail);
    await expectNeedsConfiguration(page, organization, personOrganization);
    const person = await virtualAuthenticator.openNewPersonDevice();

    await acceptAsNewPerson({
      page: person.page,
      link: (await mailbox.invitationTo(personEmail)).link,
      appLocale,
      copy,
      organization,
      organizationName: personOrganization,
      personName: 'Peter Gibbons',
    });
    await configureOrganization(person.page, organization, personOrganization);
    await expect(person.page.getByText(organization.organizationConfigured)).toBeVisible();

    await createOrganization(page, organization, secondOrganization, mailbox.installerEmail);
    await expectNeedsConfiguration(page, organization, secondOrganization);
    const secondInvitation = await mailbox.invitationTo(mailbox.installerEmail, {
      excludeLinks: [installerInvitation],
    });

    await openOrganizationInvitation(
      person.page,
      secondInvitation.link,
      appLocale,
      organization.wrongAccountTitle,
    );
    await expect(person.page.getByText(mailbox.installerEmail)).toHaveCount(0);
    await expectNoAccessibilityViolations(person.page);

    const installerDevice = await virtualAuthenticator.openSecondDevice();

    await openOrganizationInvitation(
      installerDevice.page,
      secondInvitation.link,
      appLocale,
      organization.invitedTitle(secondOrganization),
    );
    await expectNoAccessibilityViolations(installerDevice.page);
    await installerDevice.page.getByRole('link', { name: organization.signIn }).click();
    await expect(
      installerDevice.page.getByRole('heading', { name: account.signInTitle }),
    ).toBeVisible();
    await signInWithPasskey(installerDevice.page, screens);
    await expect(
      installerDevice.page.getByRole('heading', {
        name: organization.joinTitle(secondOrganization),
      }),
    ).toBeVisible();
    await expectNoAccessibilityViolations(installerDevice.page);
    await installerDevice.page.getByRole('button', { name: organization.joinSubmit }).click();

    await configureOrganization(installerDevice.page, organization, secondOrganizationRenamed);
    await expect(installerDevice.page.getByText(organization.organizationConfigured)).toBeVisible();
    await installerDevice.page
      .getByRole('link', { name: organization.securityOrganizationsLink })
      .click();
    await expect(installerDevice.page.getByText(secondOrganizationRenamed)).toBeVisible();
    await expect(installerDevice.page.getByText(installerOrganizationName)).toBeVisible();
    await expect(
      installerDevice.page.getByRole('link', { name: organization.securityOrganizationsLink }),
    ).toHaveCount(0);

    await openPlatformOrganizations(installerDevice.page, appLocale, organization);
    await expect(
      platformRow(installerDevice.page, secondOrganizationRenamed).getByText(
        organization.statusActive,
        { exact: true },
      ),
    ).toBeVisible();
  });
});
