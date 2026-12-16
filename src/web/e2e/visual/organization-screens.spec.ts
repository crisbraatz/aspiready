import { expect, test } from '../fixtures';
import { acceptInstallerInvitation } from '../support/account-flow';
import { heicImage, noisePng, solidPng } from '../support/images';
import {
  chooseLogoFile,
  installerOrganizationName,
  setStorageRunning,
} from '../support/organization-flow';
import { captureAllSizes, prepareScreensFolder } from '../support/screens';
import { expectOrganizationOverview, openSettings } from '../support/shell-flow';

const unknownOrganization = '00000000-0000-0000-0000-000000000000';

test('@visual organization screens in every state', async ({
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
  const prefix = `organizations-${test.info().project.name.replace(/-desktop$/u, '')}`;
  const nameField = page.getByLabel(organization.configureNameLabel, { exact: true });
  const submit = page.getByRole('button', { name: organization.configureSubmit });

  await acceptInstallerInvitation({
    page,
    context,
    mailbox,
    virtualAuthenticator,
    appLocale,
    copy,
    account,
  });
  await captureAllSizes(page, prefix, 'configure-empty');

  await submit.click();
  await expect(page.getByText(organization.nameRequired)).toBeVisible();
  await captureAllSizes(page, prefix, 'configure-name-error');

  await nameField.fill('Acme Holdings');
  await chooseLogoFile(page, heicImage());
  await expect(page.getByRole('alert').getByText(organization.logoUndecodable)).toBeVisible();
  await captureAllSizes(page, prefix, 'configure-undecodable');

  await chooseLogoFile(page, noisePng(4000, 4000));
  await expect(page.getByText(organization.logoProcessing).first()).toBeVisible();
  await captureAllSizes(page, prefix, 'configure-processing');

  await chooseLogoFile(page, solidPng(240, 120));
  await expect(page.getByRole('button', { name: organization.logoChange })).toBeVisible();
  await expect(page.getByText(organization.logoProcessing)).toHaveCount(0);
  await captureAllSizes(page, prefix, 'configure-logo-preview');

  await setStorageRunning(false);

  try {
    await submit.click();
    await expect(page.getByRole('alert').getByText(organization.storageUnavailable)).toBeVisible();
    await captureAllSizes(page, prefix, 'configure-storage-failure');
  } finally {
    await setStorageRunning(true);
  }

  await submit.click();
  await expectOrganizationOverview(page, appLocale, installerOrganizationName);
  await expect(page.getByText(organization.organizationConfigured)).toBeVisible();
  await captureAllSizes(page, prefix, 'security-configured');

  await openSettings(page, appLocale);
  await expect(page.getByRole('heading', { name: organization.settingsTitle })).toBeVisible();
  await captureAllSizes(page, prefix, 'settings-with-logo');

  await page.getByRole('button', { name: organization.logoRemove }).click();
  await expect(page.getByText(organization.settingsLogoRemoved)).toBeVisible();
  await captureAllSizes(page, prefix, 'settings-logo-removed');

  const settingsName = page.getByLabel(organization.settingsNameLabel);

  await settingsName.fill('');
  await page.getByRole('button', { name: organization.settingsNameSave }).click();
  await expect(page.getByText(organization.nameRequired)).toBeVisible();
  await captureAllSizes(page, prefix, 'settings-name-error');

  const staleTab = await context.newPage();

  await staleTab.goto(page.url());
  await expect(staleTab.getByLabel(organization.settingsNameLabel)).toHaveValue('Acme Holdings');
  await settingsName.fill('Acme Global');
  await page.getByRole('button', { name: organization.settingsNameSave }).click();
  await expect(page.getByText(organization.settingsNameSaved)).toBeVisible();
  await captureAllSizes(page, prefix, 'settings-saved');

  await staleTab.getByLabel(organization.settingsNameLabel).fill('Acme Stale');
  await staleTab.getByRole('button', { name: organization.settingsNameSave }).click();
  await expect(staleTab.getByText(organization.versionMismatch)).toBeVisible();
  await captureAllSizes(staleTab, prefix, 'settings-stale-version');
  await staleTab.close();

  await page.goto(`/${appLocale}/organizations/${unknownOrganization}/settings`);
  await expect(page.locator('h1')).toBeVisible();
  await captureAllSizes(page, prefix, 'settings-not-found');
});
