import { type Page, type Route } from '@playwright/test';

import { expect, test } from '../fixtures';
import { createInstallerAccount, installerName } from '../support/account-flow';
import {
  gotoMembers,
  inviteAndAcceptNewMember,
  openMemberDetail,
  openMembers,
  peter,
  removeMember,
} from '../support/member-flow';
import {
  createNote,
  fillNote,
  gotoNotes,
  noteIdFrom,
  noteRow,
  notesPath,
  openDeleteDialog,
  openNote,
  saveNote,
  startEditing,
  startNewNote,
} from '../support/note-flow';
import { installerOrganizationName } from '../support/organization-flow';
import { captureAllSizes, captureForApproval, prepareScreensFolder } from '../support/screens';

const inDialog = { dialog: true };
const unbrokenTitle = 'W'.repeat(120);
const longAuthorName =
  'Maximiliana Alexandrina de Bragança e Orléans-Habsburgo da Silva-Santos Albuquerque';
const longUrl = 'https://example.test/' + 'a-very-long-path-segment/'.repeat(4) + 'end';
const worstCaseBody = Array.from(
  { length: 40 },
  (_, line) => `Line ${String(line + 1)} ${longUrl} and some more words to fill the line.`,
)
  .join('\n')
  .slice(0, 4000);
const worstCaseNoteId = '00000000-0000-7000-8000-0000000000aa';
const pageSize = 20;
const listPattern = /\/api\/organizations\/[0-9a-f-]{36}\/notes(\?.*)?$/u;
const detailPattern = /\/api\/organizations\/[0-9a-f-]{36}\/notes\/[0-9a-f-]{36}$/u;

function person(name: string): Record<string, unknown> {
  return {
    state: 'active',
    accountId: '00000000-0000-7000-8000-0000000000bb',
    name,
    photoVersion: null,
  };
}

async function fulfillJson(route: Route, body: unknown, status = 200): Promise<void> {
  await route.fulfill({ status, json: body });
}

async function mockUnavailableList(page: Page): Promise<void> {
  await page.route(listPattern, async (route) => {
    if (route.request().method() !== 'GET') {
      await route.fallback();

      return;
    }

    await route.fulfill({
      status: 503,
      contentType: 'application/problem+json',
      body: JSON.stringify({ status: 503, code: 'organization.unavailable' }),
    });
  });
}

async function mockWorstCaseNotes(page: Page): Promise<void> {
  await page.route(listPattern, async (route) => {
    if (route.request().method() !== 'GET') {
      await route.fallback();

      return;
    }

    const items = Array.from({ length: pageSize }, (_, index) => ({
      noteId: `00000000-0000-7000-8000-${String(index + 1).padStart(12, '0')}`,
      title: index === 0 ? unbrokenTitle : `Note ${String(index + 1)} ${'title words '.repeat(6)}`,
      excerpt: `${longUrl} ${'excerpt words '.repeat(20)}`.slice(0, 160),
      author: person(index % 2 === 0 ? longAuthorName : installerName),
      editedAt: '2026-12-16T14:05:00Z',
    }));

    await fulfillJson(route, { items, page: 1, pageSize, total: 55 });
  });
  await page.route(detailPattern, async (route) => {
    if (route.request().method() !== 'GET') {
      await route.fallback();

      return;
    }

    const history = Array.from({ length: pageSize }, (_, index) => ({
      action: index === pageSize - 1 ? 'created' : 'edited',
      actor: person(longAuthorName),
      occurredAt: '2026-12-16T14:05:00Z',
    }));

    await fulfillJson(route, {
      noteId: worstCaseNoteId,
      title: unbrokenTitle,
      body: worstCaseBody,
      author: person(longAuthorName),
      createdAt: '2026-12-01T09:00:00Z',
      editedAt: '2026-12-16T14:05:00Z',
      version: 7,
      canEdit: true,
      canDelete: true,
      history,
      historyTotal: 45,
    });
  });
}

test('@visual notes screens in every state', async ({
  page,
  context,
  mailbox,
  virtualAuthenticator,
  freshInstallation,
  appLocale,
  copy,
  account,
  organization,
  members,
  notes,
}) => {
  expect(freshInstallation).toBeUndefined();
  test.skip(!test.info().project.name.endsWith('-desktop'), 'The sweep sets its own viewports.');
  test.setTimeout(1_800_000);
  prepareScreensFolder();
  const prefix = `notes-${test.info().project.name.replace(/-desktop$/u, '')}`;
  const screens = { appLocale, copy, account, members, organization };
  const dialog = page.getByRole('dialog');
  const titleField = page.getByLabel(notes.titleLabel, { exact: true });
  const bodyField = page.getByLabel(notes.bodyLabel, { exact: true });
  const searchBox = page.getByRole('searchbox', { name: notes.searchLabel });
  const ownTitle = 'Quarterly plan';
  const colleagueTitle = 'Onboarding checklist';

  await createInstallerAccount({ page, context, mailbox, virtualAuthenticator, ...screens });
  const organizationId = await openMembers(page, screens);
  const device = await inviteAndAcceptNewMember({
    administrator: page,
    mailbox,
    virtualAuthenticator,
    screens,
    organizationName: installerOrganizationName,
    newcomer: peter,
  });

  await gotoNotes(page, appLocale, notes, organizationId);
  await expect(page.getByRole('heading', { name: notes.emptyTitle })).toBeVisible();
  await captureForApproval(page, '01-notes-empty');
  await captureAllSizes(page, prefix, 'notes-empty');

  await mockUnavailableList(page);
  await page.reload();
  await expect(page.getByRole('heading', { name: notes.unavailableTitle })).toBeVisible();
  await captureAllSizes(page, prefix, 'notes-unavailable');
  await page.unrouteAll({ behavior: 'ignoreErrors' });

  await gotoNotes(device.page, appLocale, notes, organizationId);
  await createNote(
    device.page,
    notes,
    colleagueTitle,
    'Laptop, badge and accounts.\nIntroduce the new teammate to the whole team.',
  );
  await gotoNotes(page, appLocale, notes, organizationId);
  await createNote(
    page,
    notes,
    'Budget review',
    'Compare the forecast with the real numbers of the quarter and list the differences.',
  );
  await gotoNotes(page, appLocale, notes, organizationId);
  await createNote(page, notes, ownTitle, 'First draft of the plan.\nSecond line of the draft.');
  await startEditing(page, notes);
  await bodyField.fill('Second draft of the plan.\n\nGoals\n- Ship the example\n- Keep it small');
  await saveNote(page, notes);
  await expect(page.getByText(notes.messageSaved)).toBeVisible();
  await captureForApproval(page, '04-note-detail');
  await captureAllSizes(page, prefix, 'note-detail');

  await gotoNotes(page, appLocale, notes, organizationId);
  await expect(noteRow(page, colleagueTitle)).toBeVisible();
  await captureForApproval(page, '02-notes-list');
  await captureAllSizes(page, prefix, 'notes-list');

  await searchBox.fill('no such title');
  await expect(page.getByText(notes.noResults)).toBeVisible();
  await captureForApproval(page, '03-notes-search-empty');
  await captureAllSizes(page, prefix, 'notes-search-empty');
  await page.getByRole('button', { name: notes.clearSearch, exact: true }).click();

  await openNote(page, colleagueTitle);
  await captureAllSizes(page, prefix, 'note-detail-administrator');

  await openDeleteDialog(page, notes);
  await expect(page.getByText(notes.deleteAuthorTold)).toBeVisible();
  await captureForApproval(page, '07-note-delete-dialog-administrator');
  await captureAllSizes(page, prefix, 'note-delete-dialog-administrator', inDialog);
  await dialog.getByRole('button', { name: notes.cancel, exact: true }).click();
  await expect(dialog).toHaveCount(0);

  await gotoNotes(page, appLocale, notes, organizationId);
  await openNote(page, ownTitle);
  await openDeleteDialog(page, notes);
  await captureAllSizes(page, prefix, 'note-delete-dialog', inDialog);
  await dialog.getByRole('button', { name: notes.cancel, exact: true }).click();
  await expect(dialog).toHaveCount(0);

  await gotoNotes(page, appLocale, notes, organizationId);
  await startNewNote(page, notes);
  await captureAllSizes(page, prefix, 'note-editor-new');
  await saveNote(page, notes);
  await expect(page.getByText(notes.titleRequired)).toBeVisible();
  await captureForApproval(page, '05-note-editor-errors');
  await captureAllSizes(page, prefix, 'note-editor-errors');

  await gotoNotes(page, appLocale, notes, organizationId);
  await openNote(page, ownTitle);
  await startEditing(page, notes);
  await expect(titleField).toHaveValue(ownTitle);
  await captureForApproval(page, '06-note-editor-edit');
  await captureAllSizes(page, prefix, 'note-editor-edit');

  const staleTab = await context.newPage();

  await staleTab.goto(page.url());
  await expect(staleTab.getByRole('heading', { name: notes.editTitle, level: 1 })).toBeVisible();
  await staleTab.getByLabel(notes.bodyLabel, { exact: true }).fill('Changed in another tab.');
  await saveNote(staleTab, notes);
  await expect(staleTab.getByText(notes.messageSaved)).toBeVisible();
  await staleTab.close();
  await bodyField.fill('Typed too late.');
  await saveNote(page, notes);
  await expect(page.getByText(notes.versionMismatch)).toBeVisible();
  await page.getByText(notes.unsavedText, { exact: true }).click();
  await expect(page.getByText('Typed too late.', { exact: true })).toBeVisible();
  await captureForApproval(page, '09-note-editor-stale');
  await captureAllSizes(page, prefix, 'note-editor-stale');

  await gotoNotes(page, appLocale, notes, organizationId);
  await startNewNote(page, notes);
  await fillNote(page, notes, unbrokenTitle, 'x'.repeat(4000));
  await captureAllSizes(page, prefix, 'note-editor-full');

  await mockWorstCaseNotes(page);
  await gotoNotes(page, appLocale, notes, organizationId);
  await expect(noteRow(page, unbrokenTitle)).toBeVisible();
  await captureAllSizes(page, prefix, 'worst-case-list');
  await page.goto(`${notesPath(appLocale, organizationId)}/${worstCaseNoteId}`);
  await expect(page.getByRole('heading', { name: unbrokenTitle, level: 1 })).toBeVisible();
  await captureAllSizes(page, prefix, 'worst-case-detail');
  await page.unrouteAll({ behavior: 'ignoreErrors' });

  await gotoNotes(page, appLocale, notes, organizationId);
  await openNote(page, colleagueTitle);
  const colleagueNoteId = noteIdFrom(page);

  await gotoMembers(page, screens, organizationId);
  await openMemberDetail(page, peter.name);
  await removeMember(page, members);
  await expect(page.getByText(members.messageRemoved)).toBeVisible();
  await page.goto(`${notesPath(appLocale, organizationId)}/${colleagueNoteId}`);
  await expect(page.getByRole('heading', { name: colleagueTitle, level: 1 })).toBeVisible();
  await expect(page.locator('article')).toContainText(notes.former);
  await captureForApproval(page, '08-note-detail-former-author');
  await captureAllSizes(page, prefix, 'note-detail-former-author');
});
