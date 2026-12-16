import { expect, test } from '../fixtures';
import { expectNoAccessibilityViolations } from '../support/accessibility';
import { createInstallerAccount, installerName } from '../support/account-flow';
import { openMemberDetail, openMembers, organizationIdFrom } from '../support/member-flow';
import { memberStrings } from '../support/member-strings';
import { expectNoLanguageSelector } from '../support/shell-flow';
import { type AppLocale } from '../support/strings';

const nextLocale: Readonly<Record<AppLocale, AppLocale>> = {
  en: 'pt-BR',
  'pt-BR': 'es',
  es: 'en',
};

test.describe('members pages in another language', () => {
  test.skip(
    ({ isMobile, colorScheme }) => isMobile || colorScheme !== 'light',
    'The language flow is checked once per locale.',
  );

  test.beforeEach(({ freshInstallation }) => {
    expect(freshInstallation).toBeUndefined();
  });

  test('offers no language selector and renders the same pages in the other language', async ({
    page,
    context,
    mailbox,
    virtualAuthenticator,
    appLocale,
    copy,
    account,
    organization,
    members,
  }) => {
    const screens = { appLocale, copy, account, members, organization };
    const target = nextLocale[appLocale];
    const targetMembers = memberStrings[target];

    await createInstallerAccount({ page, context, mailbox, virtualAuthenticator, ...screens });
    const organizationId = await openMembers(page, screens);
    await expectNoLanguageSelector(page);

    await page.goto(`/${target}/organizations/${organizationId}/members`);
    await expect(
      page.getByRole('heading', { name: targetMembers.pageTitle, level: 1 }),
    ).toBeVisible();
    await expect(page.getByRole('heading', { name: targetMembers.pendingTitle })).toBeVisible();
    await expectNoLanguageSelector(page);
    await expectNoAccessibilityViolations(page);

    await page.goto(`/${appLocale}/organizations/${organizationId}/members`);
    await openMemberDetail(page, installerName);
    await expectNoLanguageSelector(page);
    expect(organizationIdFrom(page)).toBe(organizationId);
    await expect(page.getByRole('heading', { name: members.accessTitle })).toBeVisible();
  });
});
