import { expect, test } from '../fixtures';
import {
  createAccountWithTotp,
  signInWithPasskey,
  signOut,
  submitCode,
} from '../support/account-flow';
import {
  chooseLanguage,
  languageCookieName,
  openInvitation,
  submitName,
} from '../support/invitation-flow';
import { installerOrganizationName } from '../support/organization-flow';
import { expectOrganizationOverview } from '../support/shell-flow';
import { accountStrings, appLocales, strings } from '../support/strings';
test.describe('language switch', () => {
  test.skip(
    ({ isMobile, colorScheme }) => isMobile || colorScheme !== 'light',
    'The language switch is checked once per locale.',
  );

  test.beforeEach(({ freshInstallation }) => {
    expect(freshInstallation).toBeUndefined();
  });

  test('keeps the step and stores the language on the name and passkey steps', async ({
    page,
    context,
    mailbox,
    appLocale,
    copy,
  }) => {
    const target = appLocales.find((locale) => locale !== appLocale) ?? 'en';
    const targetCopy = strings[target];

    await openInvitation(page, await mailbox.latestInvitationLink(), appLocale, copy);
    await chooseLanguage(page, copy, targetCopy.languageName);
    await expect(page).toHaveURL(new RegExp(`/${target}/invitation/name$`, 'u'));
    await expect(page.getByRole('heading', { name: targetCopy.nameTitle })).toBeVisible();
    expect(await context.cookies()).toContainEqual(
      expect.objectContaining({ name: languageCookieName, value: target }),
    );

    await submitName(page, targetCopy, 'Ana Installer');
    await expect(page.getByRole('heading', { name: targetCopy.passkeyTitle })).toBeVisible();
    await chooseLanguage(page, targetCopy, copy.languageName);
    await expect(page).toHaveURL(new RegExp(`/${appLocale}/invitation/passkey$`, 'u'));
    await expect(page.getByRole('heading', { name: copy.passkeyTitle })).toBeVisible();
    expect(await context.cookies()).toContainEqual(
      expect.objectContaining({ name: languageCookieName, value: appLocale }),
    );
  });

  test('shows the localized errors for an empty and a too long name', async ({
    page,
    mailbox,
    appLocale,
    copy,
  }) => {
    await openInvitation(page, await mailbox.latestInvitationLink(), appLocale, copy);

    await submitName(page, copy, 'x'.repeat(101));
    await expect(page.getByText(copy.nameTooLong)).toBeVisible();
    await expect(page.getByRole('heading', { name: copy.nameTitle })).toBeVisible();

    await submitName(page, copy, '   ');
    await expect(page.getByText(copy.nameRequired)).toBeVisible();
  });

  test('keeps the code step when the language changes and lands in the account language', async ({
    page,
    context,
    mailbox,
    virtualAuthenticator,
    appLocale,
    copy,
    account,
  }) => {
    const target = appLocales.find((locale) => locale !== appLocale) ?? 'en';
    const targetCopy = strings[target];
    const targetAccount = accountStrings[target];
    const device = await createAccountWithTotp({
      page,
      context,
      mailbox,
      virtualAuthenticator,
      appLocale,
      copy,
      account,
    });

    await signOut(page, { appLocale, copy, account });
    await signInWithPasskey(page, { appLocale, copy, account });
    await expect(page.getByRole('heading', { name: account.codeTitle })).toBeVisible();

    await chooseLanguage(page, copy, targetCopy.languageName);
    await expect(page).toHaveURL(new RegExp(`/${target}/sign-in/code$`, 'u'));
    await expect(page.getByRole('heading', { name: targetAccount.codeTitle })).toBeVisible();

    await submitCode(
      page,
      { appLocale: target, copy: targetCopy, account: targetAccount },
      device.nextCode(),
    );

    await expectOrganizationOverview(page, appLocale, installerOrganizationName);
  });
});
