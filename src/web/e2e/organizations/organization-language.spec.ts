import { expect, test } from '../fixtures';
import { expectNoAccessibilityViolations } from '../support/accessibility';
import { acceptInstallerInvitation } from '../support/account-flow';
import { organizationStrings } from '../support/organization-strings';
import { expectNoLanguageSelector } from '../support/shell-flow';
import { type AppLocale } from '../support/strings';

const nextLocale: Readonly<Record<AppLocale, AppLocale>> = {
  en: 'pt-BR',
  'pt-BR': 'es',
  es: 'en',
};

test.describe('configuration step in another language', () => {
  test.skip(
    ({ isMobile, colorScheme }) => isMobile || colorScheme !== 'light',
    'The language flow is checked once per locale.',
  );

  test.beforeEach(({ freshInstallation }) => {
    expect(freshInstallation).toBeUndefined();
  });

  test('offers no language selector and renders the same step in the other language', async ({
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

    await expectNoLanguageSelector(page);
    await expect(page.getByLabel(organization.configureNameLabel, { exact: true })).toBeVisible();

    await page.goto(page.url().replace(`/${appLocale}/`, `/${target}/`));

    await expect(page).toHaveURL(new RegExp(`/${target}/organizations/[0-9a-f-]+/configure`, 'u'));
    await expect(page.getByRole('heading', { name: targetStrings.configureTitle })).toBeVisible();
    await expect(page.getByText(targetStrings.stepCaption)).toBeVisible();
    await expect(page.getByLabel(targetStrings.configureNameLabel, { exact: true })).toBeVisible();
    await expect(page.getByRole('button', { name: targetStrings.logoChoose })).toBeVisible();
    await expectNoLanguageSelector(page);
    await expectNoAccessibilityViolations(page);
  });
});
