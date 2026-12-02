import { expect, test } from '../fixtures';
import { createPasskey, openInvitation, submitName } from '../support/invitation-flow';
import { captureAllSizes, prepareScreensFolder } from '../support/screens';

test('@visual invitation screens in every state', async ({
  page,
  mailbox,
  virtualAuthenticator,
  freshInstallation,
  appLocale,
  copy,
}) => {
  expect(freshInstallation).toBeUndefined();
  test.skip(!test.info().project.name.endsWith('-desktop'), 'The sweep sets its own viewports.');
  prepareScreensFolder();
  const prefix = test.info().project.name.replace(/-desktop$/u, '');

  await page.goto(`/${appLocale}/invitation`);
  await expect(page.getByRole('heading', { name: copy.invalidTitle })).toBeVisible();
  await captureAllSizes(page, prefix, 'invalid');

  await page.goto('about:blank');
  await virtualAuthenticator.cancel();
  await openInvitation(page, await mailbox.latestInvitationLink(), appLocale, copy);
  await captureAllSizes(page, prefix, 'name');

  await submitName(page, copy, 'x'.repeat(101));
  await expect(page.getByText(copy.nameTooLong)).toBeVisible();
  await captureAllSizes(page, prefix, 'name-error');

  await submitName(page, copy, 'Ana Installer');
  await expect(page.getByRole('heading', { name: copy.passkeyTitle })).toBeVisible();
  await captureAllSizes(page, prefix, 'passkey');

  await createPasskey(page, copy);
  await expect(page.getByRole('alert')).toHaveText(copy.passkeyCancelled);
  await captureAllSizes(page, prefix, 'passkey-cancelled');

  await page.context().credentials.install();
  await createPasskey(page, copy);
  await expect(page.getByRole('heading', { name: copy.recoveryKeyTitle })).toBeVisible();
  await captureAllSizes(page, prefix, 'recovery-key');

  await page.getByRole('checkbox', { name: copy.recoveryKeySaved }).check();
  await page.getByRole('button', { name: copy.recoveryKeyContinue }).click();
  await expect(page.getByRole('heading', { name: copy.doneTitle })).toBeVisible();
  await captureAllSizes(page, prefix, 'done');

  await page.goto(`/${appLocale}/invitation/recovery-key`);
  await expect(page.getByText(copy.recoveryKeyUnavailable)).toBeVisible();
  await captureAllSizes(page, prefix, 'recovery-key-unavailable');
});
