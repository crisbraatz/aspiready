import { expect, test } from '../fixtures';
import { expectNoAccessibilityViolations } from '../support/accessibility';
import { createInstallerAccount } from '../support/account-flow';
import {
  acceptAsNewMember,
  inviteMember,
  memberRow,
  openMembers,
  peter,
} from '../support/member-flow';
import { memberStrings } from '../support/member-strings';
import { installerOrganizationName } from '../support/organization-flow';
import { organizationStrings } from '../support/organization-strings';
import {
  blockAccount,
  chooseStatusFilter,
  expectAccountsPage,
  openAccountDetail,
} from '../support/platform-flow';
import { platformStrings } from '../support/platform-strings';
import { expectNoLanguageSelector } from '../support/shell-flow';
import { type AppLocale, accountStrings, strings } from '../support/strings';

const nextLocale: Readonly<Record<AppLocale, AppLocale>> = {
  en: 'pt-BR',
  'pt-BR': 'es',
  es: 'en',
};

test.describe('language on the platform administration pages', () => {
  test.skip(
    ({ isMobile, colorScheme }) => isMobile || colorScheme !== 'light',
    'The language flow is checked once per locale.',
  );

  test.beforeEach(({ freshInstallation }) => {
    expect(freshInstallation).toBeUndefined();
  });

  test('keeps the page, the search and the filter, and e-mails the recipient in their own language', async ({
    page,
    context,
    mailbox,
    virtualAuthenticator,
    appLocale,
    copy,
    account,
    organization,
    members,
    platform,
  }) => {
    const screens = { appLocale, copy, account, members, organization, platform };
    const target = nextLocale[appLocale];
    const targetPlatform = platformStrings[target];
    const targetScreens = {
      appLocale: target,
      copy: strings[target],
      account: accountStrings[target],
      members: memberStrings[target],
      organization: organizationStrings[target],
    };

    await createInstallerAccount({ page, context, mailbox, virtualAuthenticator, ...screens });
    await openMembers(page, screens);
    await inviteMember(page, members, peter.email);
    const invitation = await mailbox.invitationTo(peter.email);
    const device = await virtualAuthenticator.openNewPersonDevice();

    await acceptAsNewMember(
      device.page,
      invitation.link,
      targetScreens,
      installerOrganizationName,
      peter,
    );

    await page.goto(`/${appLocale}/platform/accounts?search=gibb&status=active`);
    await expectAccountsPage(page, platform);
    await expect(memberRow(page, peter.name)).toBeVisible();
    await expect(page.getByLabel(platform.searchLabel)).toHaveValue('gibb');
    await expect(
      page.getByRole('radio', { name: platform.filterActive, exact: true }),
    ).toBeChecked();
    await expectNoLanguageSelector(page);

    await page.goto(`/${target}/platform/accounts?search=gibb&status=active`);
    await expect(page).toHaveURL(
      new RegExp(`/${target}/platform/accounts\\?search=gibb&status=active$`, 'u'),
    );
    await expect(
      page.getByRole('heading', { name: targetPlatform.accountsTitle, level: 1 }),
    ).toBeVisible();
    await expect(page.getByLabel(targetPlatform.searchLabel)).toHaveValue('gibb');
    await expect(
      page.getByRole('radio', { name: targetPlatform.filterActive, exact: true }),
    ).toBeChecked();
    await expect(memberRow(page, peter.name)).toBeVisible();
    await expectNoAccessibilityViolations(page);

    await chooseStatusFilter(page, targetPlatform.filterAll);
    await openAccountDetail(page, peter.name);
    const detailPath = new URL(page.url()).pathname.replace(`/${target}/`, `/${appLocale}/`);

    await page.goto(detailPath);
    await expect(page).toHaveURL(new RegExp(`/${appLocale}/platform/accounts/[0-9a-f-]{36}$`, 'u'));
    await expect(page.getByRole('heading', { name: peter.name, level: 1 })).toBeVisible();
    await expect(page.getByRole('heading', { name: platform.accessTitle })).toBeVisible();
    await expectNoLanguageSelector(page);

    await blockAccount(page, platform, peter.name);
    const notification = await mailbox.messageTo(peter.email, targetPlatform.blockedSubject);

    expect(notification.text).toContain(peter.name);
    expect(notification.subject).not.toBe(platform.blockedSubject);
  });
});
