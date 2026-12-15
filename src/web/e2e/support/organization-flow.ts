import { execFile } from 'node:child_process';
import { promisify } from 'node:util';

import { expect, type Locator, type Page } from '@playwright/test';

import { type UploadFile } from './images';
import { createPasskey, localizedInvitationUrl, submitName } from './invitation-flow';
import { type OrganizationStrings } from './organization-strings';
import { type AppLocale, type InvitationStrings } from './strings';

export const installerOrganizationName = 'Acme Holdings';

export const organizationDatabasePattern = /^org_[0-9a-f]{32}$/u;

export async function configureOrganization(
  page: Page,
  organization: OrganizationStrings,
  name: string,
): Promise<void> {
  await expect(page.getByRole('heading', { name: organization.configureTitle })).toBeVisible();
  await page.getByLabel(organization.configureNameLabel, { exact: true }).fill(name);
  await page.getByRole('button', { name: organization.configureSubmit }).click();
}

export function platformRow(page: Page, name: string): Locator {
  return page.getByRole('row').filter({ hasText: name });
}

export async function openPlatformOrganizations(
  page: Page,
  appLocale: string,
  organization: OrganizationStrings,
): Promise<void> {
  await page.goto(`/${appLocale}/platform/organizations`);
  await expect(page.getByRole('heading', { name: organization.platformTitle })).toBeVisible();
  await expect(page.getByText(organization.platformBadge, { exact: true })).toBeVisible();
}

export async function submitCreateOrganization(
  page: Page,
  organization: OrganizationStrings,
  name: string,
  email: string,
): Promise<void> {
  const dialog = page.getByRole('dialog');

  await page.getByRole('button', { name: organization.platformCreate }).click();
  await expect(dialog).toBeVisible();
  await dialog.getByLabel(organization.platformCreateName).fill(name);
  await dialog.getByLabel(organization.platformCreateEmail).fill(email);
  await dialog.getByRole('button', { name: organization.platformCreateSubmit }).click();
}

export async function createOrganization(
  page: Page,
  organization: OrganizationStrings,
  name: string,
  email: string,
): Promise<void> {
  await submitCreateOrganization(page, organization, name, email);
  await expect(page.getByRole('dialog')).toHaveCount(0);
  await expect(page.getByText(organization.platformCreated)).toBeVisible();
}

export async function expectNeedsConfiguration(
  page: Page,
  organization: OrganizationStrings,
  name: string,
): Promise<void> {
  await expect(
    platformRow(page, name).getByText(organization.statusNeedsConfiguration, { exact: true }),
  ).toBeVisible({ timeout: 60_000 });
}

export async function manageInvitation(
  page: Page,
  organization: OrganizationStrings,
  name: string,
  action: string,
): Promise<void> {
  await platformRow(page, name)
    .getByRole('button', { name: new RegExp(`^${organization.platformManagePrefix}`, 'u') })
    .click();
  await page.getByRole('menuitem', { name: action }).click();
}

export async function postJson(page: Page, path: string, body: unknown): Promise<number> {
  return page.evaluate(
    async ({ target, payload }) => {
      await fetch('/api/antiforgery/token');
      const token = document.cookie
        .split('; ')
        .find((entry) => entry.startsWith('XSRF-TOKEN='))
        ?.split('=')[1];
      const response = await fetch(target, {
        method: 'POST',
        headers: {
          'Content-Type': 'application/json',
          'X-XSRF-TOKEN': decodeURIComponent(token ?? ''),
        },
        body: JSON.stringify(payload),
      });

      return response.status;
    },
    { target: path, payload: body },
  );
}

export async function chooseLogoFile(page: Page, file: UploadFile): Promise<void> {
  await page.locator('input[type="file"]').setInputFiles(file);
}

export interface ServedLogo {
  readonly status: number;
  readonly contentType: string;
  readonly bytes: number;
  readonly width: number;
  readonly height: number;
  readonly headers: Readonly<Record<string, string>>;
}

export async function readServedLogo(page: Page, url: string): Promise<ServedLogo> {
  return page.evaluate(async (target) => {
    const response = await fetch(target, { cache: 'no-store' });
    const blob = await response.blob();
    const bitmap = response.ok ? await createImageBitmap(blob) : null;

    return {
      status: response.status,
      contentType: response.headers.get('content-type') ?? '',
      bytes: blob.size,
      width: bitmap?.width ?? 0,
      height: bitmap?.height ?? 0,
      headers: Object.fromEntries(response.headers.entries()),
    };
  }, url);
}

export async function shownLogoUrl(page: Page): Promise<string> {
  return page
    .locator('app-organization-logo img')
    .evaluateAll((images) => images.at(0)?.getAttribute('src') ?? '');
}

export interface NewPersonAcceptance {
  readonly page: Page;
  readonly link: string;
  readonly appLocale: AppLocale;
  readonly copy: InvitationStrings;
  readonly organization: OrganizationStrings;
  readonly organizationName: string;
  readonly personName: string;
}

export async function openOrganizationInvitation(
  page: Page,
  link: string,
  appLocale: AppLocale,
  title: string,
): Promise<void> {
  await page.goto(localizedInvitationUrl(link, appLocale));
  await expect(page.getByRole('heading', { name: title })).toBeVisible();
}

export async function acceptAsNewPerson(acceptance: NewPersonAcceptance): Promise<void> {
  const { page, link, appLocale, copy, organization, organizationName, personName } = acceptance;

  await openOrganizationInvitation(
    page,
    link,
    appLocale,
    organization.invitedTitle(organizationName),
  );
  await submitName(page, copy, personName);
  await expect(page.getByRole('heading', { name: copy.passkeyTitle })).toBeVisible();
  await createPasskey(page, copy);
  await expect(page.getByRole('heading', { name: copy.recoveryKeyTitle })).toBeVisible();
  await page.getByRole('checkbox', { name: copy.recoveryKeySaved }).check();
  await page.getByRole('button', { name: copy.recoveryKeyContinue }).click();
  await expect(page.getByRole('heading', { name: organization.configureTitle })).toBeVisible();
}

const run = promisify(execFile);

export async function setStorageRunning(running: boolean): Promise<void> {
  const engine = process.env['E2E_ENGINE'] ?? 'docker';
  const project = process.env['E2E_PROJECT'] ?? 'aspiready-e2e';

  await run(engine, [running ? 'start' : 'stop', `${project}-rustfs-1`], { timeout: 60_000 });

  if (running) {
    await expect
      .poll(
        async () => {
          const { stdout } = await run(engine, [
            'inspect',
            '--format',
            '{{.State.Health.Status}}',
            `${project}-rustfs-1`,
          ]);

          return stdout.trim();
        },
        { message: 'object storage becomes healthy', timeout: 90_000 },
      )
      .toBe('healthy');
  }
}

export async function fetchStatus(page: Page, url: string): Promise<number> {
  return page.evaluate(async (target) => (await fetch(target, { cache: 'no-store' })).status, url);
}
