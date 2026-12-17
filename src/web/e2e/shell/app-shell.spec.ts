import { type Page } from '@playwright/test';

import { expect, test } from '../fixtures';
import {
  createInstallerAccount,
  installerName,
  openSignIn,
  signInWithPasskey,
  signOut,
} from '../support/account-flow';
import { inviteAndAcceptNewMember, openMembers, peter } from '../support/member-flow';
import { installerOrganizationName } from '../support/organization-flow';
import { profileStrings } from '../support/profile-strings';
import { joinSecondOrganization, secondOrganizationName } from '../support/second-organization';
import {
  accountMenuButton,
  appearanceToggleButton,
  chooseFromAccountMenu,
  drawerMenuButton,
  expectNoLanguageSelector,
  expectOrganizationOverview,
  expectPlatformAdministrationItem,
  expectSidebarLinks,
  mainContent,
  openAccountMenu,
  openOrganizationSwitcher,
  organizationIdOfUrl,
  organizationStorageKey,
  shellOf,
  sidebarAside,
  sidebarLink,
  sidebarNavigation,
  sidebarStorageKey,
  sidebarToggle,
  switcherButton,
} from '../support/shell-flow';

async function asideWidth(page: Page): Promise<number> {
  return sidebarAside(page).evaluate((aside) => aside.getBoundingClientRect().width);
}

test.describe('app shell', () => {
  test.skip(
    ({ colorScheme }) => colorScheme !== 'light',
    'The shell flows are checked once per locale and viewport in light.',
  );

  test.beforeEach(({ freshInstallation }) => {
    expect(freshInstallation).toBeUndefined();
  });

  test.describe('on a wide screen', () => {
    test.skip(({ isMobile }) => isMobile, 'The wide layout is checked on desktop.');

    test('shows the organization overview with the administrator sidebar and no language selector', async ({
      page,
      context,
      mailbox,
      virtualAuthenticator,
      appLocale,
      copy,
      account,
      members,
      organization,
    }) => {
      const screens = { appLocale, copy, account, members, organization };
      const shell = shellOf(appLocale);

      await createInstallerAccount({ page, context, mailbox, virtualAuthenticator, ...screens });
      const organizationId = organizationIdOfUrl(page.url());

      await expect(mainContent(page).locator('app-organization-logo')).toBeVisible();
      await expect(
        mainContent(page).getByRole('heading', { name: shell.overviewEmptyTitle }),
      ).toBeVisible();
      await expect(page.getByRole('main')).toHaveCount(1);
      await expect(page.locator('app-account-panel')).toHaveCount(0);
      await expectSidebarLinks(page, appLocale, [
        shell.overview,
        shell.members,
        shell.notes,
        shell.settings,
      ]);
      await expect(sidebarLink(page, appLocale, shell.overview)).toHaveAttribute(
        'aria-current',
        'page',
      );
      expect(await page.evaluate((key) => localStorage.getItem(key), organizationStorageKey)).toBe(
        organizationId,
      );
      await expectNoLanguageSelector(page);

      await sidebarLink(page, appLocale, shell.members).click();
      await expect(page).toHaveURL(
        new RegExp(`/${appLocale}/organizations/${organizationId}/members$`, 'u'),
      );
      await expect(sidebarLink(page, appLocale, shell.members)).toHaveAttribute(
        'aria-current',
        'page',
      );
      await expect(sidebarLink(page, appLocale, shell.overview)).not.toHaveAttribute(
        'aria-current',
      );
      await expect(page.getByRole('main')).toHaveCount(1);
      await expect(page.locator('app-account-panel')).toHaveCount(0);
      await expectNoLanguageSelector(page);

      await sidebarLink(page, appLocale, shell.settings).click();
      await expect(page).toHaveURL(
        new RegExp(`/${appLocale}/organizations/${organizationId}/settings$`, 'u'),
      );
      await expect(sidebarLink(page, appLocale, shell.settings)).toHaveAttribute(
        'aria-current',
        'page',
      );
      await expectNoLanguageSelector(page);
    });

    test('collapses the sidebar to icons, keeps names and tooltips, and remembers the choice', async ({
      page,
      context,
      mailbox,
      virtualAuthenticator,
      appLocale,
      copy,
      account,
    }) => {
      const screens = { appLocale, copy, account };
      const shell = shellOf(appLocale);
      const toggle = sidebarToggle(page, appLocale);

      await createInstallerAccount({ page, context, mailbox, virtualAuthenticator, ...screens });
      await expect.poll(() => asideWidth(page)).toBe(264);
      await expect(toggle).toHaveAttribute('aria-expanded', 'true');

      await toggle.click();
      await expect.poll(() => asideWidth(page)).toBe(76);
      await expect(toggle).toHaveAttribute('aria-expanded', 'false');
      expect(await page.evaluate((key) => localStorage.getItem(key), sidebarStorageKey)).toBe(
        'collapsed',
      );
      await expect(sidebarNavigation(page, appLocale).getByRole('link')).toHaveCount(4);
      await expect(sidebarLink(page, appLocale, shell.overview)).toBeVisible();
      await expect(sidebarLink(page, appLocale, shell.settings)).toBeVisible();
      await expect(sidebarLink(page, appLocale, shell.members)).toBeVisible();

      await sidebarLink(page, appLocale, shell.members).hover();
      await expect(page.locator('mat-tooltip-component')).toContainText(shell.members);

      await page.reload();
      await expect(toggle).toHaveAttribute('aria-expanded', 'false');
      await expect.poll(() => asideWidth(page)).toBe(76);

      await toggle.click();
      await expect.poll(() => asideWidth(page)).toBe(264);
      await expect(toggle).toHaveAttribute('aria-expanded', 'true');
      await page.reload();
      await expect(toggle).toHaveAttribute('aria-expanded', 'true');
      await expect.poll(() => asideWidth(page)).toBe(264);
    });

    test('switches between the sidebar and the drawer at 1024 px and drops the motion when reduced', async ({
      page,
      context,
      mailbox,
      virtualAuthenticator,
      appLocale,
      copy,
      account,
    }) => {
      const screens = { appLocale, copy, account };

      await createInstallerAccount({ page, context, mailbox, virtualAuthenticator, ...screens });
      await page.setViewportSize({ width: 1023, height: 800 });
      await expect(drawerMenuButton(page, appLocale)).toBeVisible();
      await expect(sidebarAside(page)).toHaveCount(0);

      await page.setViewportSize({ width: 1024, height: 800 });
      await expect(drawerMenuButton(page, appLocale)).toHaveCount(0);
      await expect.poll(() => asideWidth(page)).toBe(264);

      const transition = await sidebarAside(page).evaluate((aside) => ({
        property: getComputedStyle(aside).transitionProperty,
        duration: getComputedStyle(aside).transitionDuration,
      }));

      expect(transition).toEqual({ property: 'width', duration: '0.28s' });

      await page.emulateMedia({ reducedMotion: 'reduce' });
      expect(
        await sidebarAside(page).evaluate((aside) => getComputedStyle(aside).transitionProperty),
      ).toBe('none');
    });

    test('keeps the section when switching organization and lists roles', async ({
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
      const screens = { appLocale, copy, account };
      const shell = shellOf(appLocale);

      await createInstallerAccount({ page, context, mailbox, virtualAuthenticator, ...screens });
      const firstId = organizationIdOfUrl(page.url());
      const firstInvitation = await mailbox.latestInvitationLink();

      await joinSecondOrganization({ page, mailbox, appLocale, organization, firstInvitation });
      const secondId = organizationIdOfUrl(page.url());

      await expect(switcherButton(page)).toContainText(secondOrganizationName);
      await openOrganizationSwitcher(page);
      const menu = page.getByRole('menu');

      await expect(menu.getByRole('menuitem')).toHaveCount(3);
      await expect(
        menu.getByRole('menuitem', { name: new RegExp(installerOrganizationName, 'u') }),
      ).toContainText(members.roleAdministrator);
      await expect(
        menu.getByRole('menuitem', { name: new RegExp(secondOrganizationName, 'u') }),
      ).toHaveAttribute('aria-current', 'true');
      await expect(menu.getByRole('menuitem', { name: shell.switcherAll })).toBeVisible();
      await page.keyboard.press('Escape');

      await sidebarLink(page, appLocale, shell.members).click();
      await expect(page).toHaveURL(new RegExp(`/organizations/${secondId}/members$`, 'u'));
      await openOrganizationSwitcher(page);
      await page
        .getByRole('menuitem', { name: new RegExp(installerOrganizationName, 'u') })
        .click();
      await expect(page).toHaveURL(new RegExp(`/organizations/${firstId}/members$`, 'u'));
      await expect(switcherButton(page)).toContainText(installerOrganizationName);

      await sidebarLink(page, appLocale, shell.settings).click();
      await openOrganizationSwitcher(page);
      await page.getByRole('menuitem', { name: new RegExp(secondOrganizationName, 'u') }).click();
      await expect(page).toHaveURL(new RegExp(`/organizations/${secondId}/settings$`, 'u'));

      await openOrganizationSwitcher(page);
      await page.getByRole('menuitem', { name: shell.switcherAll }).click();
      await expect(page).toHaveURL(new RegExp(`/${appLocale}/organizations$`, 'u'));
      await expect(page.getByRole('main')).toHaveCount(1);
      await expectNoLanguageSelector(page);
    });

    test('saves the appearance choice on the account and shows the avatar menu', async ({
      page,
      context,
      mailbox,
      virtualAuthenticator,
      appLocale,
      copy,
      account,
    }) => {
      const screens = { appLocale, copy, account };
      const shell = shellOf(appLocale);
      const profile = profileStrings[appLocale];
      const toggle = appearanceToggleButton(page);

      await createInstallerAccount({ page, context, mailbox, virtualAuthenticator, ...screens });
      await expect(toggle).toHaveAccessibleName(
        shell.appearanceLabel(shell.appearanceSystem, shell.appearanceLight),
      );

      await toggle.click();
      await expect(toggle).toHaveAccessibleName(
        shell.appearanceLabel(shell.appearanceLight, shell.appearanceDark),
      );
      await toggle.click();
      await expect(toggle).toHaveAccessibleName(
        shell.appearanceLabel(shell.appearanceDark, shell.appearanceSystem),
      );
      expect(await page.evaluate(() => document.documentElement.style.colorScheme)).toBe('dark');
      expect(await page.evaluate(() => localStorage.getItem('aspiready-appearance'))).toBe('Dark');

      await openAccountMenu(page, appLocale);
      const menu = page.getByRole('menu');

      await expect(menu).toContainText(installerName);
      await expect(menu).toContainText(mailbox.installerEmail);
      await expect(menu.getByRole('menuitem')).toHaveText([
        shell.profile,
        shell.preferences,
        shell.security,
        shell.platformAdministration,
        shell.signOut,
      ]);
      await page.keyboard.press('Escape');

      const other = await virtualAuthenticator.openSecondDevice();

      await other.context.addInitScript(() => {
        if (sessionStorage.getItem('e2e-storage-cleared') === null) {
          localStorage.clear();
          sessionStorage.setItem('e2e-storage-cleared', 'yes');
        }
      });
      await openSignIn(other.page, screens);
      await signInWithPasskey(other.page, screens);
      await expectOrganizationOverview(other.page, appLocale, installerOrganizationName);
      expect(await other.page.evaluate(() => document.documentElement.style.colorScheme)).toBe(
        'dark',
      );
      expect(await other.page.evaluate(() => localStorage.getItem('aspiready-appearance'))).toBe(
        'Dark',
      );

      await chooseFromAccountMenu(other.page, appLocale, shell.preferences);
      await expect(other.page).toHaveURL(new RegExp(`/${appLocale}/account/preferences$`, 'u'));
      await expect(
        other.page.getByRole('radio', { name: profile.appearanceDark, checked: true }),
      ).toBeVisible();
    });

    test('keeps the avatar current after a profile change and signs out from the menu', async ({
      page,
      context,
      mailbox,
      virtualAuthenticator,
      appLocale,
      copy,
      account,
    }) => {
      const screens = { appLocale, copy, account };
      const shell = shellOf(appLocale);
      const profile = profileStrings[appLocale];

      await createInstallerAccount({ page, context, mailbox, virtualAuthenticator, ...screens });

      await chooseFromAccountMenu(page, appLocale, shell.profile);
      await expect(page).toHaveURL(new RegExp(`/${appLocale}/account/profile$`, 'u'));
      await expect(
        page.getByRole('heading', { name: profile.accountTitle, level: 1 }),
      ).toBeVisible();
      await expect(page.getByRole('tablist', { name: profile.tabsLabel })).toBeVisible();
      await expect(page.getByRole('main')).toHaveCount(1);
      await expect(page.locator('app-account-panel')).toHaveCount(0);
      await expect(sidebarNavigation(page, appLocale).getByRole('link')).toHaveCount(4);
      await expectNoLanguageSelector(page);

      await page.getByLabel(profile.nameLabel).fill('Ana Souza');
      await page.getByRole('button', { name: profile.nameSave, exact: true }).click();
      await expect(page.getByText(profile.nameSaved)).toBeVisible();
      await expect(accountMenuButton(page, appLocale).locator('[data-initials]')).toHaveAttribute(
        'data-initials',
        'AS',
      );
      await openAccountMenu(page, appLocale);
      await expect(page.getByRole('menu')).toContainText('Ana Souza');
      await page.keyboard.press('Escape');

      await page.getByRole('tab', { name: profile.preferencesTab }).click();
      await expect(page).toHaveURL(new RegExp(`/${appLocale}/account/preferences$`, 'u'));
      await expect(page.getByRole('combobox', { name: profile.languageTitle })).toBeVisible();
      await expect(page.locator('app-top-bar app-language-selector')).toHaveCount(0);

      await page.getByRole('tab', { name: profile.securityTab }).click();
      await expect(page).toHaveURL(new RegExp(`/${appLocale}/account/security$`, 'u'));
      await expectNoLanguageSelector(page);
      await expect(
        page.getByRole('link', { name: shell.platformOrganizations, exact: true }),
      ).toHaveCount(0);

      await signOut(page, screens);
      await expect(page).toHaveURL(new RegExp(`/${appLocale}/sign-in`, 'u'));
    });

    test('a member sees Overview, Members and Notes but no Settings, and no platform entry', async ({
      page,
      context,
      mailbox,
      virtualAuthenticator,
      appLocale,
      copy,
      account,
      members,
      organization,
    }) => {
      const screens = { appLocale, copy, account, members, organization };
      const shell = shellOf(appLocale);

      await createInstallerAccount({ page, context, mailbox, virtualAuthenticator, ...screens });
      await openMembers(page, screens);
      const device = await inviteAndAcceptNewMember({
        administrator: page,
        mailbox,
        virtualAuthenticator,
        screens,
        organizationName: installerOrganizationName,
        newcomer: peter,
      });
      const person = device.page;

      await expectSidebarLinks(person, appLocale, [shell.overview, shell.members, shell.notes]);
      await expectPlatformAdministrationItem(person, appLocale, false);
      await expectNoLanguageSelector(person);

      await person.goto(`/${appLocale}/account/profile`);
      await expectSidebarLinks(person, appLocale, [shell.overview, shell.members, shell.notes]);
    });
  });

  test.describe('on a phone', () => {
    test.skip(({ isMobile }) => !isMobile, 'The drawer is checked on the phone viewport.');

    test('opens the navigation drawer, traps focus and closes with Escape, backdrop and navigation', async ({
      page,
      context,
      mailbox,
      virtualAuthenticator,
      appLocale,
      copy,
      account,
    }) => {
      const screens = { appLocale, copy, account };
      const shell = shellOf(appLocale);
      const menuButton = drawerMenuButton(page, appLocale);
      const drawer = page.locator('mat-sidenav');

      await createInstallerAccount({ page, context, mailbox, virtualAuthenticator, ...screens });
      await expect(sidebarAside(page)).toHaveCount(0);
      await expect(menuButton).toHaveAttribute('aria-expanded', 'false');

      await menuButton.click();
      await expect(drawer).toHaveClass(/mat-drawer-opened/u);
      await expect(menuButton).toHaveAttribute('aria-expanded', 'true');
      await expect(drawer.locator(':focus')).toHaveCount(1);
      await expect(drawer.getByRole('link', { name: shell.overview, exact: true })).toBeVisible();
      await expect(drawer.getByRole('link', { name: shell.settings, exact: true })).toBeVisible();

      for (let stop = 0; stop < 8; stop += 1) {
        await page.keyboard.press('Tab');
        await expect(drawer.locator(':focus')).toHaveCount(1);
      }

      await page.keyboard.press('Escape');
      await expect(drawer).not.toHaveClass(/mat-drawer-opened/u);
      await expect(menuButton).toBeFocused();

      await menuButton.click();
      await expect(drawer).toHaveClass(/mat-drawer-opened/u);
      await expect(drawer.locator(':focus')).toHaveCount(1);
      await page.locator('.mat-drawer-backdrop').click({ position: { x: 370, y: 400 } });
      await expect(drawer).not.toHaveClass(/mat-drawer-opened/u);
      await expect(menuButton).toBeFocused();

      await menuButton.click();
      await drawer.getByRole('link', { name: shell.members, exact: true }).click();
      await expect(page).toHaveURL(
        new RegExp(`/${appLocale}/organizations/[0-9a-f-]+/members$`, 'u'),
      );
      await expect(drawer).not.toHaveClass(/mat-drawer-opened/u);
    });
  });
});
