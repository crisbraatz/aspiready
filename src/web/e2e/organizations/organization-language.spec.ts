import { expect, test } from '../fixtures';
import { expectNoAccessibilityViolations } from '../support/accessibility';
import { acceptInstallerInvitation } from '../support/account-flow';
import { chooseLanguage } from '../support/invitation-flow';
import { chooseLogoFile } from '../support/organization-flow';
import { organizationStrings } from '../support/organization-strings';
import { solidPng } from '../support/images';
import { type AppLocale, strings } from '../support/strings';

const nextLocale: Readonly<Record<AppLocale, AppLocale>> = {
  en: 'pt-BR',
  'pt-BR': 'es',
  es: 'en',
};

test.describe('language selector on the configuration step', () => {
  test.skip(
    ({ isMobile, colorScheme }) => isMobile || colorScheme !== 'light',
    'The language flow is checked once per locale.',
  );

  test.beforeEach(({ freshInstallation }) => {
    expect(freshInstallation).toBeUndefined();
  });

  test('keeps the step and the typed name and asks for the logo again', async ({
    page,
    context,
    mailbox,
    virtualAuthenticator,
    appLocale,
    copy,
    account,
    organization,
  }) => {
    await acceptInstallerInvitation({
      page,
      context,
      mailbox,
      virtualAuthenticator,
      appLocale,
      copy,
      account,
    });
    const target = nextLocale[appLocale];
    const targetStrings = organizationStrings[target];

    await page.getByLabel(organization.configureNameLabel, { exact: true }).fill('Typed Name');
    await chooseLogoFile(page, solidPng(100, 50));
    await expect(page.getByRole('button', { name: organization.logoChange })).toBeVisible();

    await chooseLanguage(page, copy, strings[target].languageName);

    await expect(page).toHaveURL(new RegExp(`/${target}/organizations/[0-9a-f-]+/configure`, 'u'));
    await expect(page.getByRole('heading', { name: targetStrings.configureTitle })).toBeVisible();
    await expect(page.getByText(targetStrings.stepCaption)).toBeVisible();
    await expect(page.getByLabel(targetStrings.configureNameLabel, { exact: true })).toHaveValue(
      'Typed Name',
    );
    await expect(page.getByRole('button', { name: targetStrings.logoChoose })).toBeVisible();
    await expectNoAccessibilityViolations(page);
  });
});
