import { type Page } from '@playwright/test';

import { expect, test } from '../fixtures';
import { createInstallerAccount, openSecurity, signInWithPasskey } from '../support/account-flow';
import { markPng } from '../support/images';
import {
  acceptAsNewPerson,
  chooseLogoFile,
  configureOrganization,
  createOrganization,
  expectNeedsConfiguration,
  manageInvitation,
  openOrganizationInvitation,
  openPlatformOrganizations,
} from '../support/organization-flow';
import { captureAllSizes, prepareScreensFolder } from '../support/screens';
import { openSettings } from '../support/shell-flow';

const rateLimitSeconds = 600;
const listPattern = '**/api/platform/organizations?*';

interface ListedOrganization {
  organizationId: string;
  databaseName: string;
  status: string;
  name: string | null;
  responsibleEmail: string | null;
  invitationManageable: boolean;
}

interface Listing {
  items: ListedOrganization[];
  allowMultiple: boolean;
}

async function mockListing(page: Page, change: (listing: Listing) => void): Promise<void> {
  const listing = await page.evaluate(async (): Promise<Listing> => {
    const response = await fetch('/api/platform/organizations?page=1&pageSize=20');

    return (await response.json()) as Listing;
  });

  change(listing);
  await page.route(listPattern, (route) => route.fulfill({ json: listing }));
}

test('@visual platform and join screens in every state', async ({
  page,
  context,
  mailbox,
  virtualAuthenticator,
  freshInstallation,
  appLocale,
  copy,
  account,
  organization,
}) => {
  expect(freshInstallation).toBeUndefined();
  test.skip(!test.info().project.name.endsWith('-desktop'), 'The sweep sets its own viewports.');
  test.setTimeout(900_000);
  prepareScreensFolder();
  const project = test.info().project.name.replace(/-desktop$/u, '');
  const prefix = `platform-${project}`;
  const organizationsPrefix = `organizations-${project}`;
  const screens = { appLocale, copy, account };
  const dialog = page.getByRole('dialog');
  const inDialog = { dialog: true };
  const installerInvitation = await mailbox.latestInvitationLink();

  await createInstallerAccount({ page, context, mailbox, virtualAuthenticator, ...screens });
  await openSettings(page, appLocale);
  await chooseLogoFile(page, markPng(160, 160));
  await expect(page.getByText(organization.settingsLogoSaved)).toBeVisible();

  await openPlatformOrganizations(page, appLocale, organization);
  await captureAllSizes(page, prefix, 'list-single');

  await page.unrouteAll({ behavior: 'ignoreErrors' });
  await mockListing(page, (listing) => {
    listing.allowMultiple = false;
  });
  await page.reload();
  await expect(page.getByRole('button', { name: organization.platformCreate })).toBeDisabled();
  await captureAllSizes(page, prefix, 'list-create-disabled');
  await page.unrouteAll({ behavior: 'ignoreErrors' });
  await page.reload();

  await page.getByRole('button', { name: organization.platformCreate }).click();
  await expect(dialog).toBeVisible();
  await captureAllSizes(page, prefix, 'create-dialog', inDialog);

  await dialog.getByRole('button', { name: organization.platformCreateSubmit }).click();
  await expect(dialog.getByText(organization.nameRequired)).toBeVisible();
  await captureAllSizes(page, prefix, 'create-dialog-errors', inDialog);

  await dialog.getByLabel(organization.platformCreateName).fill('Acme  Holdings');
  await dialog.getByLabel(organization.platformCreateEmail).fill('owner@globex.example.test');
  await dialog.getByRole('button', { name: organization.platformCreateSubmit }).click();
  await expect(dialog.getByText(organization.nameTaken)).toBeVisible();
  await captureAllSizes(page, prefix, 'create-dialog-name-taken', inDialog);

  await page.route('**/api/platform/organizations', async (route) => {
    if (route.request().method() !== 'POST') {
      await route.fallback();

      return;
    }

    await route.fulfill({
      status: 429,
      headers: { 'Retry-After': String(rateLimitSeconds) },
      contentType: 'application/problem+json',
      body: JSON.stringify({ status: 429, code: 'rateLimit.exceeded' }),
    });
  });
  await dialog.getByLabel(organization.platformCreateName).fill('Globex Corporation');
  await dialog.getByRole('button', { name: organization.platformCreateSubmit }).click();
  await expect(dialog.getByRole('alert').or(dialog.getByRole('status')).first()).toBeVisible();
  await captureAllSizes(page, prefix, 'create-dialog-rate-limited', inDialog);
  await page.unrouteAll({ behavior: 'ignoreErrors' });
  await dialog.getByRole('button', { name: /^(Cancel|Cancelar)$/u }).click();
  await expect(dialog).toHaveCount(0);

  await createOrganization(page, organization, 'Globex Corporation', 'owner@globex.example.test');
  await expectNeedsConfiguration(page, organization, 'Globex Corporation');
  await captureAllSizes(page, prefix, 'list-needs-configuration');

  await mockListing(page, (listing) => {
    const target = listing.items.find((item) => item.name === 'Globex Corporation');

    if (target !== undefined) {
      target.status = 'preparing';
      target.invitationManageable = false;
    }

    listing.items.push({
      ...listing.items[0],
      organizationId: '00000000-0000-0000-0000-000000000001',
      databaseName: 'org_00000000000000000000000000000001',
      name: null,
      status: 'preparing',
      responsibleEmail: 'someone.with.a.very.long.address@subdomain.example-company.test',
      invitationManageable: false,
    });
    listing.items.push({
      ...listing.items[0],
      organizationId: '00000000-0000-0000-0000-000000000002',
      databaseName: 'org_00000000000000000000000000000002',
      name: 'Pied Piper',
      status: 'suspended',
      responsibleEmail: null,
      invitationManageable: false,
    });
  });
  await page.reload();
  await expect(page.getByText(organization.statusPreparing, { exact: true }).first()).toBeVisible();
  await captureAllSizes(page, prefix, 'list-preparing');
  await page.unrouteAll({ behavior: 'ignoreErrors' });
  await page.reload();
  await expectNeedsConfiguration(page, organization, 'Globex Corporation');

  await page
    .getByRole('row')
    .filter({ hasText: 'Globex Corporation' })
    .getByRole('button', { name: new RegExp(`^${organization.platformManagePrefix}`, 'u') })
    .click();
  await expect(page.getByRole('menuitem', { name: organization.menuResend })).toBeVisible();
  await captureAllSizes(page, prefix, 'manage-menu', { dialog: true, focus: false });
  await page.keyboard.press('Escape');

  await manageInvitation(page, organization, 'Globex Corporation', organization.menuChange);
  await expect(dialog).toBeVisible();
  await captureAllSizes(page, prefix, 'change-dialog', inDialog);
  await dialog.getByLabel(organization.changeEmailLabel).fill('not-an-address');
  await dialog.getByRole('button', { name: organization.changeSubmit }).click();
  await expect(dialog.getByText(organization.platformEmailFormat)).toBeVisible();
  await captureAllSizes(page, prefix, 'change-dialog-error', inDialog);
  await dialog.getByLabel(organization.changeEmailLabel).fill('owner.two@globex.example.test');
  await dialog.getByRole('button', { name: organization.changeSubmit }).click();
  await expect(page.getByText(organization.changed)).toBeVisible();
  await captureAllSizes(page, prefix, 'list-invitation-changed');

  await manageInvitation(page, organization, 'Globex Corporation', organization.menuCancel);
  await expect(dialog).toBeVisible();
  await captureAllSizes(page, prefix, 'cancel-dialog', inDialog);
  await dialog.getByRole('button', { name: organization.cancelConfirm }).click();
  await expect(page.getByText(organization.cancelled)).toBeVisible();
  await captureAllSizes(page, prefix, 'list-invitation-cancelled');

  await createOrganization(page, organization, 'Initech', 'peter@initech.example.test');
  await expectNeedsConfiguration(page, organization, 'Initech');
  const peterInvitation = await mailbox.invitationTo('peter@initech.example.test');
  const person = await virtualAuthenticator.openNewPersonDevice();

  await openOrganizationInvitation(
    person.page,
    peterInvitation.link,
    appLocale,
    organization.invitedTitle('Initech'),
  );
  await captureAllSizes(person.page, organizationsPrefix, 'accept-name');
  await person.page.goto('about:blank');
  await acceptAsNewPerson({
    page: person.page,
    link: peterInvitation.link,
    appLocale,
    copy,
    organization,
    organizationName: 'Initech',
    personName: 'Peter Gibbons',
  });
  await captureAllSizes(person.page, organizationsPrefix, 'configure-prefilled');
  await configureOrganization(person.page, organization, 'Initech');
  await expect(person.page.getByText(organization.organizationConfigured)).toBeVisible();

  await person.page.goto(`/${appLocale}/platform/organizations`);
  await expect(
    person.page.getByRole('heading', { name: organization.forbiddenTitle }),
  ).toBeVisible();
  await captureAllSizes(person.page, prefix, 'platform-forbidden');

  await createOrganization(page, organization, 'Hooli', mailbox.installerEmail);
  await expectNeedsConfiguration(page, organization, 'Hooli');
  const hooliInvitation = await mailbox.invitationTo(mailbox.installerEmail, {
    excludeLinks: [installerInvitation],
  });

  await openOrganizationInvitation(
    person.page,
    hooliInvitation.link,
    appLocale,
    organization.wrongAccountTitle,
  );
  await captureAllSizes(person.page, organizationsPrefix, 'join-wrong-account');

  const installerDevice = await virtualAuthenticator.openSecondDevice();

  await openOrganizationInvitation(
    installerDevice.page,
    hooliInvitation.link,
    appLocale,
    organization.invitedTitle('Hooli'),
  );
  await captureAllSizes(installerDevice.page, organizationsPrefix, 'join-signed-out');
  await installerDevice.page.getByRole('link', { name: organization.signIn }).click();
  await signInWithPasskey(installerDevice.page, screens);
  await expect(
    installerDevice.page.getByRole('heading', { name: organization.joinTitle('Hooli') }),
  ).toBeVisible();
  await captureAllSizes(installerDevice.page, organizationsPrefix, 'join-ready');
  await installerDevice.page.getByRole('button', { name: organization.joinSubmit }).click();
  await expect(
    installerDevice.page.getByRole('heading', { name: organization.configureTitle }),
  ).toBeVisible();
  await captureAllSizes(installerDevice.page, organizationsPrefix, 'configure-after-join');
  await configureOrganization(installerDevice.page, organization, 'Hooli Cloud');
  await expect(installerDevice.page.getByText(organization.organizationConfigured)).toBeVisible();

  await page.goto(`/${appLocale}/organizations`);
  await expect(page.getByText('Hooli Cloud')).toBeVisible();
  await captureAllSizes(page, organizationsPrefix, 'list-two');
  await openSecurity(page, screens);
});
