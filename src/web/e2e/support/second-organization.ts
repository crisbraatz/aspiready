import { expect, type Page } from '@playwright/test';

import { type Mailbox } from './mailbox';
import {
  configureOrganization,
  createOrganization,
  expectNeedsConfiguration,
  openOrganizationInvitation,
  openPlatformOrganizations,
} from './organization-flow';
import { type OrganizationStrings } from './organization-strings';
import { expectOrganizationOverview } from './shell-flow';
import { type AppLocale } from './strings';

export const secondOrganizationName = 'Hooli Cloud';

export interface SecondOrganization {
  readonly page: Page;
  readonly mailbox: Mailbox;
  readonly appLocale: AppLocale;
  readonly organization: OrganizationStrings;
  readonly firstInvitation: string;
}

export async function joinSecondOrganization(setup: SecondOrganization): Promise<void> {
  const { page, mailbox, appLocale, organization, firstInvitation } = setup;

  await openPlatformOrganizations(page, appLocale, organization);
  await createOrganization(page, organization, secondOrganizationName, mailbox.installerEmail);
  await expectNeedsConfiguration(page, organization, secondOrganizationName);

  const invitation = await mailbox.invitationTo(mailbox.installerEmail, {
    excludeLinks: [firstInvitation],
  });

  await openOrganizationInvitation(
    page,
    invitation.link,
    appLocale,
    organization.joinTitle(secondOrganizationName),
  );
  await page.getByRole('button', { name: organization.joinSubmit }).click();
  await configureOrganization(page, organization, secondOrganizationName);
  await expectOrganizationOverview(page, appLocale, secondOrganizationName);
  await expect(page.getByText(organization.organizationConfigured)).toBeVisible();
}
