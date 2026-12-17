import { expect, test } from '../fixtures';
import { createInstallerAccount, openSignIn } from '../support/account-flow';
import { landingStrings } from '../support/landing-strings';
import { expectMembersPage } from '../support/member-flow';
import { expectNotesPage, openNotesFromSidebar } from '../support/note-flow';
import { expectAccountsPage, openPlatformFromAccountMenu } from '../support/platform-flow';
import { profileStrings } from '../support/profile-strings';
import { openRecovery } from '../support/recovery-flow';
import {
  chooseFromAccountMenu,
  expectSidebarLinks,
  mainContent,
  openMembersFromSidebar,
  openSettings,
  shellOf,
  sidebarLink,
} from '../support/shell-flow';

test.describe('localized copy', () => {
  test('renders public pages in the active locale', async ({
    page,
    appLocale,
    copy,
    account,
    recovery,
  }) => {
    const landing = landingStrings[appLocale];

    await page.goto(`/${appLocale}/`);
    await expect(page).toHaveTitle(landing.pageTitle);
    await expect(page.getByRole('heading', { level: 1, name: landing.headline })).toBeVisible();
    await expect(page.getByText(landing.invitationNote, { exact: true })).toBeVisible();
    await expect(
      page.getByRole('main').getByRole('link', { name: landing.signIn, exact: true }),
    ).toBeVisible();

    await openSignIn(page, { appLocale, copy, account });
    await expect(page.getByRole('button', { name: account.signInSubmit })).toBeVisible();

    await openRecovery(page, { appLocale, copy, account, recovery });
    await expect(page.getByRole('button', { name: recovery.emailSubmit })).toBeVisible();
  });

  test.describe('authenticated shells', () => {
    test.beforeEach(({ freshInstallation }) => {
      expect(freshInstallation).toBeUndefined();
    });

    test('renders organization, account and platform administration pages in the active locale', async ({
      page,
      context,
      mailbox,
      virtualAuthenticator,
      appLocale,
      copy,
      account,
      organization,
      members,
      notes,
      platform,
    }) => {
      const shell = shellOf(appLocale);
      const profile = profileStrings[appLocale];

      await createInstallerAccount({
        page,
        context,
        mailbox,
        virtualAuthenticator,
        appLocale,
        copy,
        account,
      });

      await expect(
        mainContent(page).getByRole('heading', { name: shell.overviewEmptyTitle }),
      ).toBeVisible();
      await expectSidebarLinks(page, appLocale, [
        shell.overview,
        shell.members,
        shell.notes,
        shell.settings,
      ]);

      await openMembersFromSidebar(page, appLocale);
      await expectMembersPage(page, members);
      await expect(page.getByRole('heading', { name: members.activeTitle })).toBeVisible();

      await openNotesFromSidebar(page, appLocale);
      await expectNotesPage(page, notes);
      await expect(page.getByRole('heading', { name: notes.emptyTitle })).toBeVisible();

      await openSettings(page, appLocale);
      await expect(
        page.getByRole('heading', { name: organization.settingsTitle, level: 1 }),
      ).toBeVisible();
      await expect(page.getByLabel(organization.settingsNameLabel, { exact: true })).toBeVisible();

      await chooseFromAccountMenu(page, appLocale, shell.profile);
      await expect(
        page.getByRole('heading', { name: profile.accountTitle, level: 1 }),
      ).toBeVisible();
      await expect(
        page.getByRole('tab', { name: profile.profileTab, selected: true }),
      ).toBeVisible();
      await expect(page.getByRole('heading', { name: profile.identityTitle })).toBeVisible();

      await page.getByRole('tab', { name: profile.preferencesTab }).click();
      await expect(
        page.getByRole('tab', { name: profile.preferencesTab, selected: true }),
      ).toBeVisible();
      await expect(page.getByRole('heading', { name: profile.languageTitle })).toBeVisible();
      await expect(page.getByRole('heading', { name: profile.appearanceTitle })).toBeVisible();

      await page.getByRole('tab', { name: profile.securityTab }).click();
      await expect(
        page.getByRole('tab', { name: account.securityTitle, selected: true }),
      ).toBeVisible();
      await expect(page.getByRole('heading', { name: account.totpTitle })).toBeVisible();
      await expect(page.getByRole('heading', { name: account.devicesTitle })).toBeVisible();

      await openPlatformFromAccountMenu(page, {
        appLocale,
        copy,
        account,
        members,
        organization,
        platform,
      });
      await expect(page.getByText(shell.adminBadge, { exact: true })).toBeVisible();
      await expectSidebarLinks(page, appLocale, [
        shell.platformOrganizations,
        shell.platformAccounts,
      ]);
      await expect(
        mainContent(page).getByRole('heading', { name: organization.platformTitle, level: 1 }),
      ).toBeVisible();

      await sidebarLink(page, appLocale, shell.platformAccounts).click();
      await expectAccountsPage(page, platform);
      await expect(page.getByLabel(platform.searchLabel)).toBeVisible();
    });
  });
});
