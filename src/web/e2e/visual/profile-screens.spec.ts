import { type Page } from '@playwright/test';

import { expect, test } from '../fixtures';
import { createInstallerAccount } from '../support/account-flow';
import { deletionStrings } from '../support/deletion-strings';
import { emailChangeStrings, type EmailChangeStrings } from '../support/email-change-strings';
import { solidPng } from '../support/images';
import { inviteAndAcceptNewMember, memberRow, openMembers, peter } from '../support/member-flow';
import { chooseLogoFile, installerOrganizationName } from '../support/organization-flow';
import { type Mailbox } from '../support/mailbox';
import { profileStrings, type ProfileStrings } from '../support/profile-strings';
import { captureAllSizes, prepareScreensFolder } from '../support/screens';

const newAddress = 'renamed.installer@example.test';
const longName =
  'Maximiliano Alessandro de la Santísima Trinidad Fernández-Villaverde y Montenegro Ferreira'.padEnd(
    100,
    'o',
  );
const longAddress = `peter.${'x'.repeat(58)}@initech-${'y'.repeat(50)}.example.test`;
const codeLine = /(\d{6})/u;

async function changeAddress(
  page: Page,
  mailbox: Mailbox,
  strings: { readonly profile: ProfileStrings; readonly change: EmailChangeStrings },
  address: string,
): Promise<void> {
  const { profile, change } = strings;
  const dialog = page.getByRole('dialog');

  await page.getByRole('button', { name: profile.changeEmail }).click();
  await dialog.getByRole('button', { name: change.passkeyUse }).click();
  await dialog.getByLabel(change.addressLabel).fill(address);
  await dialog.getByRole('button', { name: change.sendCode }).click();
  await expect(dialog.getByRole('heading', { name: change.verifyTitle })).toBeVisible();

  const code = await mailbox.latestRecoveryCode({
    to: address,
    subject: change.codeSubject,
    codeLine,
  });

  await dialog.getByLabel(change.codeLabel).fill(code);
  await dialog.getByRole('button', { name: change.confirm, exact: true }).click();
  await expect(dialog).toHaveCount(0);
}

async function openProfile(page: Page, appLocale: string): Promise<void> {
  await page.goto(`/${appLocale}/account/profile`);
  await expect(page.getByRole('tab', { selected: true })).toBeVisible();
}

test('@visual profile, preferences, e-mail change and deletion screens in every state', async ({
  page,
  context,
  mailbox,
  virtualAuthenticator,
  freshInstallation,
  appLocale,
  copy,
  account,
  organization,
  members,
}) => {
  expect(freshInstallation).toBeUndefined();
  test.skip(!test.info().project.name.endsWith('-desktop'), 'The sweep sets its own viewports.');
  test.setTimeout(900_000);
  prepareScreensFolder();
  const prefix = `profile-${test.info().project.name.replace(/-desktop$/u, '')}`;
  const screens = { appLocale, copy, account, members, organization };
  const profile = profileStrings[appLocale];
  const change = emailChangeStrings[appLocale];
  const deletion = deletionStrings[appLocale];
  const dialog = page.getByRole('dialog');
  const inDialog = { dialog: true };

  await createInstallerAccount({ page, context, mailbox, virtualAuthenticator, ...screens });

  await openProfile(page, appLocale);
  await expect(page.getByRole('heading', { name: deletion.dangerTitle, level: 2 })).toBeVisible();
  await captureAllSizes(page, prefix, 'profile');

  await chooseLogoFile(page, solidPng(120, 120));
  await expect(page.getByText(profile.photoSaved)).toBeVisible({ timeout: 60_000 });
  await expect(page.locator('app-photo-picker img')).toBeVisible();
  await captureAllSizes(page, prefix, 'profile-photo');

  await page.getByLabel(profile.nameLabel).fill('   ');
  await page.getByRole('button', { name: profile.nameSave, exact: true }).click();
  await expect(page.getByText(profile.nameRequired)).toBeVisible();
  await captureAllSizes(page, prefix, 'profile-name-error');

  await page.reload();
  await page.getByRole('button', { name: profile.changeEmail }).click();
  await expect(dialog.getByRole('heading', { name: change.confirmTitle })).toBeVisible();
  await captureAllSizes(page, prefix, 'email-confirm', inDialog);

  await dialog.getByRole('button', { name: change.passkeyUse }).click();
  await expect(dialog.getByRole('heading', { name: change.addressTitle })).toBeVisible();
  await captureAllSizes(page, prefix, 'email-address', inDialog);

  await dialog.getByLabel(change.addressLabel).fill('not an address');
  await dialog.getByRole('button', { name: change.sendCode }).click();
  await expect(dialog.getByText(change.formatError)).toBeVisible();
  await captureAllSizes(page, prefix, 'email-address-error', inDialog);

  await dialog.getByLabel(change.addressLabel).fill(newAddress);
  await dialog.getByRole('button', { name: change.sendCode }).click();
  await expect(dialog.getByRole('heading', { name: change.verifyTitle })).toBeVisible();
  await captureAllSizes(page, prefix, 'email-verify', inDialog);

  await dialog.getByLabel(change.codeLabel).fill('000000');
  await dialog.getByRole('button', { name: change.confirm, exact: true }).click();
  await expect(dialog.getByText(change.codeInvalid)).toBeVisible();
  await captureAllSizes(page, prefix, 'email-code-wrong', inDialog);

  const code = await mailbox.latestRecoveryCode({
    to: newAddress,
    subject: change.codeSubject,
    codeLine,
  });

  await dialog.getByLabel(change.codeLabel).fill(code);
  await dialog.getByRole('button', { name: change.confirm, exact: true }).click();
  await expect(dialog).toHaveCount(0);
  await expect(page.locator('dd', { hasText: newAddress })).toBeVisible();
  await captureAllSizes(page, prefix, 'profile-email-changed');

  await page.goto(`/${appLocale}/account/preferences`);
  await expect(page.getByRole('heading', { name: profile.appearanceTitle })).toBeVisible();
  await captureAllSizes(page, prefix, 'preferences');

  await page.goto(`/${appLocale}/account/security`);
  await expect(page.getByRole('tab', { name: profile.securityTab, selected: true })).toBeVisible();
  await captureAllSizes(page, prefix, 'security-tab');

  await openProfile(page, appLocale);
  await page.getByRole('button', { name: deletion.deleteAccount }).click();
  await expect(dialog.getByRole('heading', { name: deletion.blockedTitle })).toBeVisible();
  await expect(
    dialog.getByText(deletion.organizationBlocker(installerOrganizationName)),
  ).toBeVisible();
  await captureAllSizes(page, prefix, 'delete-blocked', inDialog);
  await dialog.getByRole('button', { name: deletion.close }).click();
  await expect(dialog).toHaveCount(0);

  await openMembers(page, screens);

  const colleague = await inviteAndAcceptNewMember({
    administrator: page,
    mailbox,
    virtualAuthenticator,
    screens,
    organizationName: installerOrganizationName,
    newcomer: peter,
    role: 'administrator',
  });
  const person = colleague.page;
  const personDialog = person.getByRole('dialog');

  await openProfile(person, appLocale);
  await captureAllSizes(person, prefix, 'profile-colleague');
  await person.getByRole('button', { name: deletion.deleteAccount }).click();
  await expect(
    personDialog.getByRole('heading', { name: deletion.consequencesTitle }),
  ).toBeVisible();
  await captureAllSizes(person, prefix, 'delete-consequences', inDialog);

  await personDialog.getByRole('button', { name: deletion.passkeyUse }).click();
  await expect(personDialog.getByRole('heading', { name: deletion.confirmTitle })).toBeVisible();
  await captureAllSizes(person, prefix, 'delete-confirm', inDialog);

  await personDialog.getByLabel(deletion.confirmLabel).fill(peter.email);
  await expect(personDialog.getByRole('button', { name: deletion.deleteAccount })).toBeEnabled();
  await captureAllSizes(person, prefix, 'delete-confirm-typed', inDialog);

  await personDialog.getByRole('button', { name: deletion.cancel }).click();
  await expect(personDialog).toHaveCount(0);

  await person.getByLabel(profile.nameLabel).fill(longName);
  await person.getByRole('button', { name: profile.nameSave, exact: true }).click();
  await expect(person.getByText(profile.nameSaved)).toBeVisible();
  await changeAddress(person, mailbox, { profile, change }, longAddress);
  await expect(person.locator('dd', { hasText: longAddress })).toBeVisible();
  await captureAllSizes(person, prefix, 'profile-worst-case');

  await openMembers(page, screens);
  await expect(memberRow(page, longName)).toBeVisible();
  await captureAllSizes(page, prefix, 'members-worst-case');

  await person.getByRole('button', { name: deletion.deleteAccount }).click();
  await personDialog.getByRole('button', { name: deletion.passkeyUse }).click();
  await expect(personDialog.getByRole('heading', { name: deletion.confirmTitle })).toBeVisible();
  await personDialog.getByLabel(deletion.confirmLabel).fill(longAddress);
  await captureAllSizes(person, prefix, 'delete-confirm-worst-case', inDialog);

  await personDialog.getByRole('button', { name: deletion.deleteAccount }).click();
  await expect(person.getByRole('status').getByText(deletion.signedOutNotice)).toBeVisible();
  await captureAllSizes(person, prefix, 'sign-in-deleted-notice');

  await openMembers(page, screens);
  await captureAllSizes(page, prefix, 'members-after-deletion');
});
