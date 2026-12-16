import { execFile } from 'node:child_process';
import { promisify } from 'node:util';

import { expect, type Locator, type Page } from '@playwright/test';

import { type Screens, signInWithPasskey } from './account-flow';
import { createPasskey, localizedInvitationUrl, submitName } from './invitation-flow';
import { type Mailbox } from './mailbox';
import { type MemberStrings } from './member-strings';
import { type OrganizationStrings } from './organization-strings';
import { expectOrganizationOverview, openMembersFromSidebar } from './shell-flow';
import { type AppLocale, type InvitationStrings } from './strings';
import { type Device, type VirtualAuthenticator } from './virtual-authenticator';

export type MemberRole = 'administrator' | 'member';

export interface MemberScreens extends Screens {
  readonly members: MemberStrings;
  readonly organization: OrganizationStrings;
}

export interface Newcomer {
  readonly email: string;
  readonly name: string;
}

export interface Onboarding {
  readonly administrator: Page;
  readonly mailbox: Mailbox;
  readonly virtualAuthenticator: VirtualAuthenticator;
  readonly screens: MemberScreens;
  readonly organizationName: string;
  readonly newcomer: Newcomer;
  readonly role?: MemberRole;
}

export const peter: Newcomer = { email: 'peter@initech.example.test', name: 'Peter Gibbons' };
export const quinn: Newcomer = { email: 'quinn@initech.example.test', name: 'Quinn Marlow' };

const run = promisify(execFile);

export function roleText(members: MemberStrings, role: MemberRole): string {
  return role === 'administrator' ? members.roleAdministrator : members.roleMember;
}

export function organizationIdFrom(page: Page): string {
  const match = /\/organizations\/([0-9a-f-]{36})(?:[/?#]|$)/u.exec(page.url());

  if (match === null) {
    throw new Error(`No organization id in ${page.url()}.`);
  }

  return match[1];
}

export function membersPath(appLocale: string, organizationId: string): string {
  return `/${appLocale}/organizations/${organizationId}/members`;
}

export async function expectMembersPage(page: Page, members: MemberStrings): Promise<void> {
  await expect(page.getByRole('heading', { name: members.pageTitle, level: 1 })).toBeVisible();
}

export async function openMembers(page: Page, screens: MemberScreens): Promise<string> {
  await page.goto(`/${screens.appLocale}/organizations`);
  await openMembersFromSidebar(page, screens.appLocale);
  await expectMembersPage(page, screens.members);

  return organizationIdFrom(page);
}

export async function gotoMembers(
  page: Page,
  screens: MemberScreens,
  organizationId: string,
): Promise<void> {
  await page.goto(membersPath(screens.appLocale, organizationId));
  await expectMembersPage(page, screens.members);
}

export function memberRow(page: Page, text: string): Locator {
  return page.getByRole('listitem').filter({ hasText: text });
}

export async function chooseRole(scope: Locator, role: MemberRole): Promise<void> {
  await scope.locator(`mat-radio-button[value="${role}"]`).getByRole('radio').check();
}

export async function submitInvitation(
  page: Page,
  members: MemberStrings,
  email: string,
  role: MemberRole = 'member',
): Promise<void> {
  const dialog = page.getByRole('dialog');

  await page.getByRole('button', { name: members.invite, exact: true }).click();
  await expect(dialog.getByRole('heading', { name: members.inviteTitle })).toBeVisible();
  await dialog.getByLabel(members.inviteEmailLabel).fill(email);
  await chooseRole(dialog, role);
  await dialog.getByRole('button', { name: members.inviteSubmit }).click();
}

export async function inviteMember(
  page: Page,
  members: MemberStrings,
  email: string,
  role: MemberRole = 'member',
): Promise<void> {
  await submitInvitation(page, members, email, role);
  await expect(page.getByRole('dialog')).toHaveCount(0);
  await expect(page.getByText(members.messageInvited)).toBeVisible();
  await expect(memberRow(page, email)).toBeVisible();
}

export async function manageInvitation(
  page: Page,
  members: MemberStrings,
  email: string,
  action: string,
): Promise<void> {
  await page
    .getByRole('button', { name: `${members.manageLabelPrefix} ${email}`, exact: true })
    .click();
  await page.getByRole('menuitem', { name: action }).click();
}

export async function confirmInvitationCancellation(
  page: Page,
  members: MemberStrings,
): Promise<void> {
  const dialog = page.getByRole('dialog');

  await expect(dialog.getByRole('heading', { name: members.cancelInvitationTitle })).toBeVisible();
  await dialog.getByRole('button', { name: members.cancelInvitationConfirm }).click();
  await expect(dialog).toHaveCount(0);
}

export async function openMemberDetail(page: Page, name: string): Promise<void> {
  await page.getByRole('link', { name: new RegExp(name, 'u') }).click();
  await expect(page.getByRole('heading', { name, level: 1 })).toBeVisible();
}

export async function changeRole(
  page: Page,
  members: MemberStrings,
  role: MemberRole,
): Promise<void> {
  const dialog = page.getByRole('dialog');

  await page.getByRole('button', { name: members.changeRole, exact: true }).click();
  await expect(dialog.getByRole('heading', { name: members.roleTitle })).toBeVisible();
  await chooseRole(dialog, role);
  await dialog.getByRole('button', { name: members.roleSave }).click();
}

export async function blockMember(page: Page, members: MemberStrings): Promise<void> {
  const dialog = page.getByRole('dialog');

  await page.getByRole('button', { name: members.block, exact: true }).click();
  await expect(dialog.getByRole('heading', { name: members.blockTitle })).toBeVisible();
  await dialog.getByRole('button', { name: members.blockConfirm }).click();
  await expect(dialog).toHaveCount(0);
}

export async function unblockMember(page: Page, members: MemberStrings): Promise<void> {
  const dialog = page.getByRole('dialog');

  await page.getByRole('button', { name: members.unblock, exact: true }).click();
  await expect(dialog.getByRole('heading', { name: members.unblockTitle })).toBeVisible();
  await dialog.getByRole('button', { name: members.unblockConfirm }).click();
  await expect(dialog).toHaveCount(0);
}

export async function removeMember(page: Page, members: MemberStrings): Promise<void> {
  const dialog = page.getByRole('dialog');

  await page.getByRole('button', { name: members.remove, exact: true }).click();
  await expect(dialog.getByRole('heading', { name: members.removeTitle })).toBeVisible();
  await dialog.getByRole('button', { name: members.removeConfirm }).click();
  await expect(dialog).toHaveCount(0);
}

export async function acceptAsNewMember(
  page: Page,
  link: string,
  screens: MemberScreens,
  organizationName: string,
  newcomer: Newcomer,
  role: MemberRole = 'member',
): Promise<void> {
  const { appLocale, copy, members } = screens;

  await page.goto(localizedInvitationUrl(link, appLocale));
  await expect(
    page.getByRole('heading', {
      name: members.invitedTitle(organizationName, roleText(members, role)),
    }),
  ).toBeVisible();
  await submitName(page, copy, newcomer.name);
  await expect(page.getByRole('heading', { name: copy.passkeyTitle })).toBeVisible();
  await createPasskey(page, copy);
  await expect(page.getByRole('heading', { name: copy.recoveryKeyTitle })).toBeVisible();
  await page.getByRole('checkbox', { name: copy.recoveryKeySaved }).check();
  await page.getByRole('button', { name: copy.recoveryKeyContinue }).click();
  await expectOrganizationOverview(page, appLocale, organizationName);
}

export async function joinAsExistingAccount(
  page: Page,
  link: string,
  screens: MemberScreens,
  organizationName: string,
): Promise<void> {
  const { appLocale, account, organization } = screens;

  await page.goto(localizedInvitationUrl(link, appLocale));
  await page.getByRole('link', { name: organization.signIn }).click();
  await expect(page.getByRole('heading', { name: account.signInTitle })).toBeVisible();
  await signInWithPasskey(page, screens);
  await expect(
    page.getByRole('heading', { name: organization.joinTitle(organizationName) }),
  ).toBeVisible();
  await page.getByRole('button', { name: organization.joinSubmit }).click();
  await expectOrganizationOverview(page, appLocale, organizationName);
}

export async function inviteAndAcceptNewMember(onboarding: Onboarding): Promise<Device> {
  const { administrator, mailbox, virtualAuthenticator, screens, organizationName, newcomer } =
    onboarding;
  const role = onboarding.role ?? 'member';

  await inviteMember(administrator, screens.members, newcomer.email, role);
  const invitation = await mailbox.invitationTo(newcomer.email);
  const device = await virtualAuthenticator.openNewPersonDevice();

  await acceptAsNewMember(device.page, invitation.link, screens, organizationName, newcomer, role);
  await openMembersFromSidebar(device.page, screens.appLocale);
  await expectMembersPage(device.page, screens.members);

  return device;
}

export async function openInvitationLink(
  page: Page,
  link: string,
  appLocale: AppLocale,
  title: string,
): Promise<void> {
  await page.goto('about:blank');
  await page.goto(localizedInvitationUrl(link, appLocale));
  await expect(page.getByRole('heading', { name: title })).toBeVisible();
}

export async function expectInvalidLink(
  page: Page,
  link: string,
  appLocale: AppLocale,
  copy: InvitationStrings,
): Promise<void> {
  await page.goto('about:blank');
  await page.goto(localizedInvitationUrl(link, appLocale));
  await expect(page.getByRole('heading', { name: copy.invalidTitle })).toBeVisible();
}

export async function expireMemberInvitations(): Promise<void> {
  const engine = process.env['E2E_ENGINE'] ?? 'docker';
  const project = process.env['E2E_PROJECT'] ?? 'aspiready-e2e';
  const statement = `UPDATE "Invitations" SET "ExpiresAt" = now() - interval '1 hour' WHERE "Kind" = 'Member' AND "State" = 'Pending'`;
  const command = run(
    engine,
    [
      'exec',
      '--interactive',
      `${project}-postgres-1`,
      'sh',
      '-c',
      'PGPASSWORD="$POSTGRES_PASSWORD" psql --username postgres --dbname platform --no-psqlrc --set ON_ERROR_STOP=1',
    ],
    { timeout: 60_000 },
  );

  command.child.stdin?.end(statement);
  await command;
}

export interface Answer {
  readonly status: number;
  readonly code: string | null;
}

export async function fetchAnswer(page: Page, path: string): Promise<Answer> {
  return page.evaluate(async (target) => {
    const response = await fetch(target, { cache: 'no-store' });
    const body = (await response.json().catch(() => null)) as { code?: string } | null;

    return { status: response.status, code: body?.code ?? null };
  }, path);
}
