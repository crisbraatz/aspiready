import { expect, type Page } from '@playwright/test';

import { type MemberScreens } from './member-flow';
import { type PlatformStrings } from './platform-strings';
import { chooseFromAccountMenu, shellOf, sidebarLink } from './shell-flow';

export interface PlatformScreens extends MemberScreens {
  readonly platform: PlatformStrings;
}

export function accountsPath(appLocale: string): string {
  return `/${appLocale}/platform/accounts`;
}

export function organizationPath(appLocale: string, organizationId: string): string {
  return `/${appLocale}/platform/organizations/${organizationId}`;
}

export function accountIdFrom(page: Page): string {
  const match = /\/platform\/accounts\/([0-9a-f-]{36})/u.exec(page.url());

  if (match === null) {
    throw new Error(`No account id in ${page.url()}.`);
  }

  return match[1];
}

export async function expectAccountsPage(page: Page, platform: PlatformStrings): Promise<void> {
  await expect(page.getByRole('heading', { name: platform.accountsTitle, level: 1 })).toBeVisible();
  await expect(page.getByText(platform.badge, { exact: true })).toBeVisible();
}

export async function openPlatformFromAccountMenu(
  page: Page,
  screens: PlatformScreens,
): Promise<void> {
  const shell = shellOf(screens.appLocale);

  await chooseFromAccountMenu(page, screens.appLocale, shell.platformAdministration);
  await expect(page).toHaveURL(/\/platform\/organizations$/u);
}

export async function openAccountsFromMenu(page: Page, screens: PlatformScreens): Promise<void> {
  await openPlatformFromAccountMenu(page, screens);
  await sidebarLink(page, screens.appLocale, shellOf(screens.appLocale).platformAccounts).click();
  await expectAccountsPage(page, screens.platform);
}

export async function gotoAccounts(page: Page, screens: PlatformScreens): Promise<void> {
  await page.goto(accountsPath(screens.appLocale));
  await expectAccountsPage(page, screens.platform);
}

export async function openAccountDetail(page: Page, name: string): Promise<void> {
  await page.getByRole('link', { name: new RegExp(name, 'u') }).click();
  await expect(page.getByRole('heading', { name, level: 1 })).toBeVisible();
}

export async function gotoOrganizationDetail(
  page: Page,
  screens: PlatformScreens,
  organizationId: string,
  name: string,
): Promise<void> {
  await page.goto(organizationPath(screens.appLocale, organizationId));
  await expect(page.getByRole('heading', { name, level: 1 })).toBeVisible();
  await expect(page.getByText(screens.platform.badge, { exact: true })).toBeVisible();
}

async function confirmInDialog(
  page: Page,
  title: string,
  openingButton: string,
  confirmButton: string,
): Promise<void> {
  const dialog = page.getByRole('dialog');

  await page.getByRole('button', { name: openingButton, exact: true }).click();
  await expect(dialog.getByRole('heading', { name: title })).toBeVisible();
  await dialog.getByRole('button', { name: confirmButton, exact: true }).click();
  await expect(dialog).toHaveCount(0);
}

export async function blockAccount(
  page: Page,
  platform: PlatformStrings,
  name: string,
): Promise<void> {
  await confirmInDialog(page, platform.blockTitle(name), platform.block, platform.blockConfirm);
  await expect(page.getByText(platform.messageBlocked)).toBeVisible();
}

export async function unblockAccount(
  page: Page,
  platform: PlatformStrings,
  name: string,
): Promise<void> {
  await confirmInDialog(
    page,
    platform.unblockTitle(name),
    platform.unblock,
    platform.unblockConfirm,
  );
  await expect(page.getByText(platform.messageUnblocked)).toBeVisible();
}

export async function grantAdministrator(
  page: Page,
  platform: PlatformStrings,
  name: string,
): Promise<void> {
  await confirmInDialog(
    page,
    platform.grantTitle(name),
    platform.administratorMake,
    platform.passkeyConfirm,
  );
  await expect(page.getByText(platform.messageGranted)).toBeVisible();
}

export async function revokeAdministrator(
  page: Page,
  platform: PlatformStrings,
  name: string,
): Promise<void> {
  await confirmInDialog(
    page,
    platform.revokeTitle(name),
    platform.administratorRemove,
    platform.passkeyConfirm,
  );
  await expect(page.getByText(platform.messageRevoked)).toBeVisible();
}

export async function suspendOrganization(
  page: Page,
  platform: PlatformStrings,
  name: string,
): Promise<void> {
  await confirmInDialog(
    page,
    platform.suspendTitle(name),
    platform.suspend,
    platform.suspendConfirm,
  );
  await expect(page.getByText(platform.messageSuspended)).toBeVisible();
}

export async function reactivateOrganization(
  page: Page,
  platform: PlatformStrings,
  name: string,
): Promise<void> {
  await confirmInDialog(
    page,
    platform.reactivateTitle(name),
    platform.reactivate,
    platform.reactivateConfirm,
  );
  await expect(page.getByText(platform.messageReactivated)).toBeVisible();
}

export async function chooseStatusFilter(page: Page, label: string): Promise<void> {
  await page.getByRole('radio', { name: label, exact: true }).click();
}

export interface CapturedGrant {
  readonly url: string;
  readonly body: string;
  readonly headers: Readonly<Record<string, string>>;
}

export function captureGrantRequest(page: Page): () => CapturedGrant {
  const captured: { grant: CapturedGrant | null } = { grant: null };

  page.on('request', (request) => {
    if (request.method() === 'POST' && request.url().endsWith('/platform-administrator')) {
      captured.grant = {
        url: request.url(),
        body: request.postData() ?? '',
        headers: request.headers(),
      };
    }
  });

  return () => {
    if (captured.grant === null) {
      throw new Error('The platform administrator request was not sent.');
    }

    return captured.grant;
  };
}

export async function replayGrantRequest(
  page: Page,
  grant: CapturedGrant,
): Promise<{ status: number; code: string | null }> {
  return page.evaluate(async (request) => {
    const current = (await (
      await fetch(request.url.replace(/\/platform-administrator$/u, ''))
    ).json()) as {
      version: number | string;
    };
    const response = await fetch(request.url, {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
        'If-Match': String(current.version),
        'X-XSRF-TOKEN': request.headers['x-xsrf-token'],
      },
      body: request.body,
    });
    const problem = (await response.json().catch(() => null)) as { code?: string } | null;

    return { status: response.status, code: problem?.code ?? null };
  }, grant);
}
