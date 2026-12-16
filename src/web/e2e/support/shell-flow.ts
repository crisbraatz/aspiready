import { expect, type Locator, type Page } from '@playwright/test';

import { type ShellStrings, shellStrings } from './shell-strings';
import { type AppLocale } from './strings';

export const organizationStorageKey = 'aspiready-organization';
export const sidebarStorageKey = 'aspiready-sidebar';
export const uuidPattern = '[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}';

export function shellOf(appLocale: AppLocale): ShellStrings {
  return shellStrings[appLocale];
}

export function mainContent(page: Page): Locator {
  return page.locator('main#main-content');
}

export function sidebarAside(page: Page): Locator {
  return page.locator('app-shell-frame aside');
}

export function sidebarToggle(page: Page, appLocale: AppLocale): Locator {
  return page.getByRole('button', { name: shellOf(appLocale).sidebarToggle, exact: true });
}

export function sidebarNavigation(page: Page, appLocale: AppLocale): Locator {
  return page.getByRole('navigation', { name: shellOf(appLocale).mainNavigation, exact: true });
}

export function sidebarLink(page: Page, appLocale: AppLocale, name: string): Locator {
  return sidebarNavigation(page, appLocale).getByRole('link', { name, exact: true });
}

export function accountMenuButton(page: Page, appLocale: AppLocale): Locator {
  return page.getByRole('button', { name: shellOf(appLocale).accountMenu, exact: true });
}

export async function openAccountMenu(page: Page, appLocale: AppLocale): Promise<void> {
  await accountMenuButton(page, appLocale).click();
  await expect(page.getByRole('menu')).toBeVisible();
}

export async function chooseFromAccountMenu(
  page: Page,
  appLocale: AppLocale,
  item: string,
): Promise<void> {
  await openAccountMenu(page, appLocale);
  await page.getByRole('menuitem', { name: item, exact: true }).click();
}

export function switcherButton(page: Page): Locator {
  return page.locator('app-organization-switcher').getByRole('button').first();
}

export async function openOrganizationSwitcher(page: Page): Promise<void> {
  await switcherButton(page).click();
  await expect(page.getByRole('menu')).toBeVisible();
}

export function appearanceToggleButton(page: Page): Locator {
  return page.locator('app-top-bar app-appearance-toggle button');
}

export function drawerMenuButton(page: Page, appLocale: AppLocale): Locator {
  return page.getByRole('button', { name: shellOf(appLocale).openNavigation, exact: true });
}

export async function expectOrganizationOverview(
  page: Page,
  appLocale: AppLocale,
  organizationName: string,
): Promise<void> {
  await expect(page).toHaveURL(new RegExp(`/${appLocale}/organizations/${uuidPattern}$`, 'u'));
  await expect(
    mainContent(page).getByRole('heading', { name: organizationName, level: 1 }),
  ).toBeVisible();
}

export async function expectNoLanguageSelector(page: Page): Promise<void> {
  await expect(page.getByRole('combobox')).toHaveCount(0);
  await expect(page.locator('app-language-selector')).toHaveCount(0);
}

export function organizationIdOfUrl(url: string): string {
  const match = new RegExp(`/organizations/(${uuidPattern})(?:[/?#]|$)`, 'u').exec(url);

  if (match === null) {
    throw new Error(`No organization id in ${url}.`);
  }

  return match[1];
}

export async function expectPlatformAdministrationItem(
  page: Page,
  appLocale: AppLocale,
  visible: boolean,
): Promise<void> {
  await openAccountMenu(page, appLocale);
  await expect(
    page.getByRole('menuitem', { name: shellOf(appLocale).platformAdministration, exact: true }),
  ).toHaveCount(visible ? 1 : 0);
  await page.keyboard.press('Escape');
  await expect(page.getByRole('menu')).toHaveCount(0);
}

export async function openSettings(page: Page, appLocale: AppLocale): Promise<void> {
  await sidebarLink(page, appLocale, shellOf(appLocale).settings).click();
  await expect(page).toHaveURL(
    new RegExp(`/${appLocale}/organizations/${uuidPattern}/settings$`, 'u'),
  );
}

export async function openMembersFromSidebar(page: Page, appLocale: AppLocale): Promise<void> {
  await sidebarLink(page, appLocale, shellOf(appLocale).members).click();
  await expect(page).toHaveURL(
    new RegExp(`/${appLocale}/organizations/${uuidPattern}/members$`, 'u'),
  );
}

export async function openAllOrganizations(page: Page, appLocale: AppLocale): Promise<void> {
  await openOrganizationSwitcher(page);
  await page.getByRole('menuitem', { name: shellOf(appLocale).switcherAll, exact: true }).click();
  await expect(page).toHaveURL(new RegExp(`/${appLocale}/organizations$`, 'u'));
  await expect(page.getByRole('menu')).toHaveCount(0);
}

export async function expectSidebarLinks(
  page: Page,
  appLocale: AppLocale,
  names: readonly string[],
): Promise<void> {
  await expect(sidebarNavigation(page, appLocale).getByRole('link')).toHaveText([...names]);
}
