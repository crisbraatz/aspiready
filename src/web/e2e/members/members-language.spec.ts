import { expect, test } from '../fixtures';
import { expectNoAccessibilityViolations } from '../support/accessibility';
import { createInstallerAccount, installerName } from '../support/account-flow';
import { chooseLanguage } from '../support/invitation-flow';
import { memberStrings } from '../support/member-strings';
import { openMemberDetail, openMembers } from '../support/member-flow';
import { type AppLocale, strings } from '../support/strings';

const nextLocale: Readonly<Record<AppLocale, AppLocale>> = {
  en: 'pt-BR',
  'pt-BR': 'es',
  es: 'en',
};

test.describe('language selector on the members pages', () => {
  test.skip(
    ({ isMobile, colorScheme }) => isMobile || colorScheme !== 'light',
    'The language flow is checked once per locale.',
  );

  test.beforeEach(({ freshInstallation }) => {
    expect(freshInstallation).toBeUndefined();
  });

  test('keeps the page when the language changes', async ({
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
    await openMembers(page, screens);

    await chooseLanguage(page, copy, strings[target].languageName);
    await expect(page).toHaveURL(new RegExp(`/${target}/organizations/[0-9a-f-]+/members$`, 'u'));
    await expect(
      page.getByRole('heading', { name: targetMembers.pageTitle, level: 1 }),
    ).toBeVisible();
    await expect(page.getByRole('heading', { name: targetMembers.pendingTitle })).toBeVisible();
    await expectNoAccessibilityViolations(page);

    await openMemberDetail(page, installerName);
    await chooseLanguage(page, strings[target], strings[appLocale].languageName);
    await expect(page).toHaveURL(
      new RegExp(`/${appLocale}/organizations/[0-9a-f-]+/members/[0-9a-f-]+$`, 'u'),
    );
    await expect(page.getByRole('heading', { name: installerName, level: 1 })).toBeVisible();
    await expect(page.getByRole('heading', { name: members.accessTitle })).toBeVisible();
  });
});
