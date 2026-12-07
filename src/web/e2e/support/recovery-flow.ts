import { type Page, expect } from '@playwright/test';

import {
  type InstallerSetup,
  type Screens,
  createInstallerAccount,
  enableTotp,
  openSecurity,
  signOut,
} from './account-flow';
import { readRecoveryKey } from './invitation-flow';
import { type Mailbox } from './mailbox';
import { type RecoveryStrings } from './strings';
import { type TotpDevice } from './totp';

export interface RecoveryScreens extends Screens {
  readonly recovery: RecoveryStrings;
}

export interface RecoverableAccount {
  readonly recoveryKey: string;
  readonly totp: TotpDevice | null;
}

export const unknownEmail = 'nobody@example.test';

export function hyphenated(recoveryKey: string): string {
  return (recoveryKey.match(/.{1,4}/gu) ?? []).join('-').toLowerCase();
}

export function otherKey(recoveryKey: string): string {
  const first = recoveryKey.startsWith('0') ? '1' : '0';

  return `${first}${recoveryKey.slice(1)}`;
}

export async function createRecoverableAccount(
  setup: InstallerSetup,
  options: { totp: boolean },
): Promise<RecoverableAccount> {
  const recoveryKey = await createInstallerAccount(setup);

  if (!options.totp) {
    return { recoveryKey, totp: null };
  }

  await openSecurity(setup.page, setup);

  return { recoveryKey, totp: await enableTotp(setup.page, setup) };
}

export async function openRecovery(page: Page, screens: RecoveryScreens): Promise<void> {
  await page.goto(`/${screens.appLocale}/recovery`);
  await expect(page.getByRole('heading', { name: screens.recovery.emailTitle })).toBeVisible();
}

export async function requestCode(
  page: Page,
  screens: RecoveryScreens,
  email: string,
): Promise<void> {
  await page.getByLabel(screens.recovery.emailLabel).fill(email);
  await page.getByRole('button', { name: screens.recovery.emailSubmit }).click();
  await expect(page.getByRole('heading', { name: screens.recovery.proofTitle })).toBeVisible();
}

export async function startRecovery(
  page: Page,
  screens: RecoveryScreens,
  mailbox: Mailbox,
): Promise<string> {
  await openRecovery(page, screens);
  await requestCode(page, screens, mailbox.installerEmail);

  return readCode(screens, mailbox);
}

export function readCode(
  screens: RecoveryScreens,
  mailbox: Mailbox,
  differentFrom?: string,
): Promise<string> {
  return mailbox.latestRecoveryCode({
    subject: screens.recovery.emailSubject,
    codeLine: screens.recovery.codeLine,
    differentFrom,
  });
}

export async function submitProof(
  page: Page,
  screens: RecoveryScreens,
  code: string,
  recoveryKey: string,
): Promise<void> {
  await page.getByLabel(screens.recovery.codeLabel, { exact: true }).fill(code);
  await page.getByLabel(screens.recovery.keyLabel, { exact: true }).fill(recoveryKey);
  await page.getByRole('button', { name: screens.recovery.proofSubmit }).click();
}

export async function createRecoveryPasskey(page: Page, screens: RecoveryScreens): Promise<void> {
  await expect(page.getByRole('heading', { name: screens.recovery.passkeyTitle })).toBeVisible();
  await page.getByRole('button', { name: screens.recovery.passkeyCreate }).click();
  await expect(page.getByText(screens.recovery.passkeyCreated, { exact: true })).toBeVisible();
}

export async function saveNewKey(page: Page, screens: RecoveryScreens): Promise<string> {
  await expect(page.getByRole('heading', { name: screens.recovery.keyTitle })).toBeVisible();
  const recoveryKey = await readRecoveryKey(page);

  await page.getByRole('checkbox', { name: screens.recovery.keySaved }).check();
  await page.getByRole('button', { name: screens.recovery.keyContinue }).click();
  await expect(page.getByRole('heading', { name: screens.recovery.doneTitle })).toBeVisible();

  return recoveryKey;
}

export async function recoverWithoutTotp(
  page: Page,
  screens: RecoveryScreens,
  mailbox: Mailbox,
  recoveryKey: string,
): Promise<string> {
  const code = await startRecovery(page, screens, mailbox);

  await submitProof(page, screens, code, recoveryKey);
  await createRecoveryPasskey(page, screens);
  await page.getByRole('button', { name: screens.recovery.passkeyFinish }).click();

  return saveNewKey(page, screens);
}

export async function leaveAccount(page: Page, screens: Screens): Promise<void> {
  await openSecurity(page, screens);
  await signOut(page, screens);
}
