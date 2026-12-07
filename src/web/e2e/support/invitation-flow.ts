import { expect, type Page } from '@playwright/test';

import { type AppLocale, type InvitationStrings } from './strings';

export const sessionCookieName = '__Host-aspiready-session';
export const languageCookieName = 'aspiready-language';

export function localizedInvitationUrl(link: string, appLocale: AppLocale): string {
  return link.replace(/\/(?:en|pt-BR|es)\/invitation/u, `/${appLocale}/invitation`);
}

export async function openInvitation(
  page: Page,
  link: string,
  appLocale: AppLocale,
  copy: InvitationStrings,
): Promise<void> {
  await page.goto(localizedInvitationUrl(link, appLocale));
  await expect(page.getByRole('heading', { name: copy.nameTitle })).toBeVisible();
}

export async function submitName(page: Page, copy: InvitationStrings, name: string): Promise<void> {
  await page.getByLabel(copy.nameLabel).fill(name);
  await page.getByRole('button', { name: copy.nameContinue }).click();
}

export async function createPasskey(page: Page, copy: InvitationStrings): Promise<void> {
  await page.getByRole('button', { name: copy.passkeyCreate }).click();
}

export async function chooseLanguage(
  page: Page,
  copy: InvitationStrings,
  languageName: string,
): Promise<void> {
  await page.getByRole('combobox', { name: copy.languageLabel }).click();
  await page.getByRole('option', { name: languageName }).click();
}

export async function readRecoveryKey(page: Page): Promise<string> {
  const groups = page.locator('app-recovery-key-display [role="group"] span');

  await expect(groups).toHaveCount(8);

  return (await groups.allInnerTexts()).join('');
}
