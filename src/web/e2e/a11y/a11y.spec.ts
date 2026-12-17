import { expect, test } from '../fixtures';
import { expectNoAccessibilityViolations } from '../support/accessibility';
import { createInstallerAccount, openSecurity, openSignIn } from '../support/account-flow';
import { landingStrings } from '../support/landing-strings';
import { gotoMembers } from '../support/member-flow';
import { gotoNotes } from '../support/note-flow';
import { openPlatformOrganizations } from '../support/organization-flow';
import { gotoAccounts } from '../support/platform-flow';
import { profileStrings } from '../support/profile-strings';
import { openRecovery } from '../support/recovery-flow';
import { drawerMenuButton, mainContent, organizationIdOfUrl, shellOf } from '../support/shell-flow';

test.describe('accessibility sweep', () => {
  test('scans public routes and overlays', async ({
    page,
    appLocale,
    copy,
    account,
    recovery,
    isMobile,
  }) => {
    const landing = landingStrings[appLocale];
    const shell = shellOf(appLocale);

    await page.goto(`/${appLocale}/`);
    await expect(page.getByRole('heading', { level: 1, name: landing.headline })).toBeVisible();
    await expectNoAccessibilityViolations(page);

    if (isMobile) {
      await page.getByRole('button', { name: landing.openMenu }).click();
      const sheet = page.getByRole('dialog');

      await expect(sheet).toBeVisible();
      await expectNoAccessibilityViolations(page);
      await page.keyboard.press('Escape');
      await expect(sheet).toHaveCount(0);
    } else {
      await page
        .getByRole('banner')
        .getByRole('button', { name: shell.languageButton(copy.languageName) })
        .click();
      const menu = page.getByRole('menu');

      await expect(menu).toBeVisible();
      await expectNoAccessibilityViolations(page);
      await page.keyboard.press('Escape');
      await expect(menu).toHaveCount(0);
    }

    await openSignIn(page, { appLocale, copy, account });
    await expectNoAccessibilityViolations(page);

    await openRecovery(page, { appLocale, copy, account, recovery });
    await expectNoAccessibilityViolations(page);
  });

  test.describe('authenticated shells', () => {
    test.beforeEach(({ freshInstallation }) => {
      expect(freshInstallation).toBeUndefined();
    });

    test('scans organization, account and platform administration pages', async ({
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
      isMobile,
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
      const organizationId = organizationIdOfUrl(page.url());

      await expect(
        mainContent(page).getByRole('heading', { name: shell.overviewEmptyTitle }),
      ).toBeVisible();
      await expectNoAccessibilityViolations(page);

      if (isMobile) {
        const drawer = page.locator('mat-sidenav');

        await drawerMenuButton(page, appLocale).click();
        await expect(drawer).toHaveClass(/mat-drawer-opened/u);
        await expectNoAccessibilityViolations(page);
        await page.keyboard.press('Escape');
        await expect(drawer).not.toHaveClass(/mat-drawer-opened/u);
      }

      await gotoMembers(page, { appLocale, copy, account, members, organization }, organizationId);
      await expect(page.getByRole('heading', { name: members.activeTitle })).toBeVisible();
      await expectNoAccessibilityViolations(page);

      await gotoNotes(page, appLocale, notes, organizationId);
      await expect(page.getByRole('heading', { name: notes.emptyTitle })).toBeVisible();
      await expectNoAccessibilityViolations(page);

      await page.goto(`/${appLocale}/organizations/${organizationId}/settings`);
      await expect(
        page.getByRole('heading', { name: organization.settingsTitle, level: 1 }),
      ).toBeVisible();
      await expect(page.getByLabel(organization.settingsNameLabel, { exact: true })).toBeVisible();
      await expectNoAccessibilityViolations(page);

      await page.goto(`/${appLocale}/account/profile`);
      await expect(
        page.getByRole('heading', { name: profile.accountTitle, level: 1 }),
      ).toBeVisible();
      await expect(page.getByRole('heading', { name: profile.identityTitle })).toBeVisible();
      await expectNoAccessibilityViolations(page);

      await page.goto(`/${appLocale}/account/preferences`);
      await expect(
        page.getByRole('tab', { name: profile.preferencesTab, selected: true }),
      ).toBeVisible();
      await expect(page.getByRole('heading', { name: profile.appearanceTitle })).toBeVisible();
      await expectNoAccessibilityViolations(page);

      await openSecurity(page, { appLocale, copy, account });
      await expect(page.getByRole('heading', { name: account.totpTitle })).toBeVisible();
      await expectNoAccessibilityViolations(page);

      await openPlatformOrganizations(page, appLocale, organization);
      await expect(page.getByRole('button', { name: organization.platformCreate })).toBeVisible();
      await expectNoAccessibilityViolations(page);

      await gotoAccounts(page, { appLocale, copy, account, members, organization, platform });
      await expect(page.getByLabel(platform.searchLabel)).toBeVisible();
      await expectNoAccessibilityViolations(page);
    });
  });
});
