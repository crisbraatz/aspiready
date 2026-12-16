import { type BrowserContext, expect, type Page } from '@playwright/test';

import {
  createPasskey,
  openInvitation,
  readRecoveryKey,
  sessionCookieName,
  submitName,
} from './invitation-flow';
import { type Mailbox } from './mailbox';
import { configureOrganization, installerOrganizationName } from './organization-flow';
import { organizationStrings } from './organization-strings';
import { chooseFromAccountMenu, expectOrganizationOverview, shellOf } from './shell-flow';
import { type AccountStrings, type AppLocale, type InvitationStrings } from './strings';
import { TotpDevice } from './totp';
import { type VirtualAuthenticator } from './virtual-authenticator';

export const installerName = 'Ana Installer';

export interface Screens {
  readonly appLocale: AppLocale;
  readonly copy: InvitationStrings;
  readonly account: AccountStrings;
}

export interface InstallerSetup extends Screens {
  readonly page: Page;
  readonly context: BrowserContext;
  readonly mailbox: Mailbox;
  readonly virtualAuthenticator: VirtualAuthenticator;
}

export async function acceptInstallerInvitation(setup: InstallerSetup): Promise<string> {
  const { page, context, mailbox, virtualAuthenticator, appLocale, copy } = setup;

  await context.grantPermissions(['clipboard-read', 'clipboard-write']);
  await virtualAuthenticator.approve();
  await openInvitation(page, await mailbox.latestInvitationLink(), appLocale, copy);
  await submitName(page, copy, installerName);
  await createPasskey(page, copy);
  await expect(page.getByRole('heading', { name: copy.recoveryKeyTitle })).toBeVisible();
  const recoveryKey = await readRecoveryKey(page);
  await page.getByRole('button', { name: copy.recoveryKeyCopy }).click();
  await page.getByRole('checkbox', { name: copy.recoveryKeySaved }).check();
  await page.getByRole('button', { name: copy.recoveryKeyContinue }).click();
  await expect(
    page.getByRole('heading', { name: organizationStrings[appLocale].configureTitle }),
  ).toBeVisible();
  expect((await context.cookies()).map((cookie) => cookie.name)).toContain(sessionCookieName);

  return recoveryKey;
}

export async function createInstallerAccount(setup: InstallerSetup): Promise<string> {
  const recoveryKey = await acceptInstallerInvitation(setup);

  await configureOrganization(
    setup.page,
    organizationStrings[setup.appLocale],
    installerOrganizationName,
  );
  await expectOrganizationOverview(setup.page, setup.appLocale, installerOrganizationName);

  return recoveryKey;
}

export async function openSecurity(page: Page, screens: Screens): Promise<void> {
  await page.goto(`/${screens.appLocale}/account/security`);
  await expect(
    page.getByRole('tab', { name: screens.account.securityTitle, selected: true }),
  ).toBeVisible();
}

export async function openSignIn(page: Page, screens: Screens): Promise<void> {
  await page.goto(`/${screens.appLocale}/sign-in`);
  await expect(page.getByRole('heading', { name: screens.account.signInTitle })).toBeVisible();
}

export async function signOut(page: Page, screens: Screens): Promise<void> {
  await chooseFromAccountMenu(page, screens.appLocale, shellOf(screens.appLocale).signOut);
  await expect(page.getByRole('heading', { name: screens.account.signInTitle })).toBeVisible();
}

export async function signInWithPasskey(page: Page, screens: Screens): Promise<void> {
  await page.getByRole('button', { name: screens.account.signInSubmit }).click();
}

export async function expectSignedInLanding(
  page: Page,
  screens: Screens,
  organizationName = installerOrganizationName,
): Promise<void> {
  await expectOrganizationOverview(page, screens.appLocale, organizationName);
}

export async function expectSecurityPage(page: Page, screens: Screens): Promise<void> {
  await expect(page).toHaveURL(new RegExp(`/${screens.appLocale}/account/security$`, 'u'));
  await expect(
    page.getByRole('tab', { name: screens.account.securityTitle, selected: true }),
  ).toBeVisible();
}

export async function submitCode(page: Page, screens: Screens, code: string): Promise<void> {
  await page.getByLabel(screens.account.codeLabel).fill(code);
  await page.getByRole('button', { name: screens.account.codeVerify }).click();
}

export async function enableTotp(page: Page, screens: Screens): Promise<TotpDevice> {
  const { account } = screens;
  const dialog = page.getByRole('dialog');

  await page.getByRole('button', { name: account.turnOn }).click();
  await expect(dialog.getByRole('heading', { name: account.enableConfirmTitle })).toBeVisible();
  await dialog.getByRole('button', { name: account.passkeyUse }).click();
  await expect(dialog.getByRole('heading', { name: account.enableScanTitle })).toBeVisible();

  const key = (await dialog.locator('p.font-mono').innerText()).replace(/\s+/gu, '');
  const device = new TotpDevice(key);

  await dialog.getByLabel(account.codeLabel).fill(device.nextCode());
  await dialog.getByRole('button', { name: account.turnOn }).click();
  await expect(dialog.getByRole('heading', { name: account.enableDoneTitle })).toBeVisible();
  await dialog.getByRole('button', { name: account.done }).click();
  await expect(dialog).toHaveCount(0);
  await expect(page.getByText(account.totpOn, { exact: true })).toBeVisible();

  return device;
}

export async function disableTotp(page: Page, screens: Screens, device: TotpDevice): Promise<void> {
  const { account } = screens;
  const dialog = page.getByRole('dialog');

  await page.getByRole('button', { name: account.turnOff }).click();
  await expect(dialog.getByRole('heading', { name: account.disableConfirmTitle })).toBeVisible();
  await dialog.getByRole('button', { name: account.passkeyUse }).click();
  await expect(dialog.getByRole('heading', { name: account.disableCodeTitle })).toBeVisible();
  await dialog.getByLabel(account.codeLabel).fill(device.nextCode());
  await dialog.getByRole('button', { name: account.turnOff }).click();
  await expect(dialog).toHaveCount(0);
  await expect(page.getByText(account.totpOff, { exact: true })).toBeVisible();
}

export async function createAccountWithTotp(setup: InstallerSetup): Promise<TotpDevice> {
  await createInstallerAccount(setup);
  await openSecurity(setup.page, setup);

  return enableTotp(setup.page, setup);
}
