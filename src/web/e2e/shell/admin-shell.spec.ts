import { expect, test } from '../fixtures';
import { createInstallerAccount } from '../support/account-flow';
import { installerOrganizationName } from '../support/organization-flow';
import { openPlatformFromAccountMenu } from '../support/platform-flow';
import {
  accountMenuButton,
  appearanceToggleButton,
  drawerMenuButton,
  expectNoLanguageSelector,
  expectOrganizationOverview,
  expectSidebarLinks,
  mainContent,
  shellOf,
  sidebarLink,
} from '../support/shell-flow';

test.describe('admin shell', () => {
  test.skip(
    ({ colorScheme }) => colorScheme !== 'light',
    'The admin shell flows are checked once per locale and viewport in light.',
  );

  test.beforeEach(({ freshInstallation }) => {
    expect(freshInstallation).toBeUndefined();
  });

  test('wraps the platform pages with the badge, the Plum line and registry items', async ({
    page,
    context,
    mailbox,
    virtualAuthenticator,
    appLocale,
    copy,
    account,
    members,
    organization,
    platform,
  }) => {
    test.skip(test.info().project.use.isMobile === true, 'The wide layout is checked on desktop.');
    const screens = { appLocale, copy, account, members, organization, platform };
    const shell = shellOf(appLocale);

    await createInstallerAccount({ page, context, mailbox, virtualAuthenticator, ...screens });
    await openPlatformFromAccountMenu(page, screens);

    await expect(page.getByText(shell.adminBadge, { exact: true })).toBeVisible();
    await expect(page.locator('app-platform-header')).toHaveCount(0);
    await expect(page.locator('app-organization-switcher')).toHaveCount(0);
    await expect(page.locator('app-account-panel')).toHaveCount(0);
    await expect(page.getByRole('main')).toHaveCount(1);
    await expect(mainContent(page).getByRole('heading', { level: 1 })).toHaveText(
      organization.platformTitle,
    );
    await expect(appearanceToggleButton(page)).toBeVisible();
    await expect(accountMenuButton(page, appLocale)).toBeVisible();
    await expectNoLanguageSelector(page);

    const line = page.locator('app-shell-frame div[aria-hidden="true"].bg-secondary');

    await expect(line).toHaveCount(1);
    expect(await line.evaluate((element) => element.getBoundingClientRect().height)).toBe(2);

    await expectSidebarLinks(page, appLocale, [
      shell.platformOrganizations,
      shell.platformAccounts,
    ]);
    await expect(sidebarLink(page, appLocale, shell.platformOrganizations)).toHaveAttribute(
      'aria-current',
      'page',
    );

    await sidebarLink(page, appLocale, shell.platformAccounts).click();
    await expect(page).toHaveURL(new RegExp(`/${appLocale}/platform/accounts$`, 'u'));
    await expect(sidebarLink(page, appLocale, shell.platformAccounts)).toHaveAttribute(
      'aria-current',
      'page',
    );
    await expect(mainContent(page).getByRole('heading', { level: 1 })).toHaveText(
      platform.accountsTitle,
    );

    await mainContent(page).getByRole('link').first().click();
    await expect(page).toHaveURL(new RegExp(`/${appLocale}/platform/accounts/[0-9a-f-]+$`, 'u'));
    await expect(sidebarLink(page, appLocale, shell.platformAccounts)).toHaveAttribute(
      'aria-current',
      'page',
    );

    await page.getByRole('link', { name: shell.backToApp, exact: true }).click();
    await expectOrganizationOverview(page, appLocale, installerOrganizationName);
    await expect(page.getByText(shell.adminBadge, { exact: true })).toHaveCount(0);
  });

  test('keeps Back to app as an icon on a phone and lists the admin items in the drawer', async ({
    page,
    context,
    mailbox,
    virtualAuthenticator,
    appLocale,
    copy,
    account,
    members,
    organization,
    platform,
  }) => {
    test.skip(test.info().project.use.isMobile !== true, 'The phone layout is checked on mobile.');
    const screens = { appLocale, copy, account, members, organization, platform };
    const shell = shellOf(appLocale);
    const back = page.getByRole('link', { name: shell.backToApp, exact: true });

    await createInstallerAccount({ page, context, mailbox, virtualAuthenticator, ...screens });
    await openPlatformFromAccountMenu(page, screens);

    await expect(page.getByText(shell.adminBadge, { exact: true })).toBeVisible();
    await expect(back).toBeVisible();
    expect(await back.evaluate((element) => element.getBoundingClientRect().width)).toBeLessThan(
      56,
    );

    await drawerMenuButton(page, appLocale).click();
    await expect(page.locator('mat-sidenav').getByRole('link')).toHaveText([
      shell.platformOrganizations,
      shell.platformAccounts,
    ]);
    await page.keyboard.press('Escape');

    await back.click();
    await expectOrganizationOverview(page, appLocale, installerOrganizationName);
  });
});
