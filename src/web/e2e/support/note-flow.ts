import { expect, type Locator, type Page } from '@playwright/test';

import { type NoteStrings } from './note-strings';
import { shellOf, sidebarLink, uuidPattern } from './shell-flow';
import { type AppLocale } from './strings';

export function notesPath(appLocale: AppLocale, organizationId: string): string {
  return `/${appLocale}/organizations/${organizationId}/notes`;
}

export function noteIdFrom(page: Page): string {
  const match = new RegExp(`/notes/(${uuidPattern})(?:[/?#]|$)`, 'u').exec(page.url());

  if (match === null) {
    throw new Error(`No note id in ${page.url()}.`);
  }

  return match[1];
}

export async function expectNotesPage(page: Page, notes: NoteStrings): Promise<void> {
  await expect(page.getByRole('heading', { name: notes.pageTitle, level: 1 })).toBeVisible();
}

export async function openNotesFromSidebar(page: Page, appLocale: AppLocale): Promise<void> {
  await sidebarLink(page, appLocale, shellOf(appLocale).notes).click();
  await expect(page).toHaveURL(
    new RegExp(`/${appLocale}/organizations/${uuidPattern}/notes$`, 'u'),
  );
}

export async function gotoNotes(
  page: Page,
  appLocale: AppLocale,
  notes: NoteStrings,
  organizationId: string,
): Promise<void> {
  await page.goto(notesPath(appLocale, organizationId));
  await expectNotesPage(page, notes);
}

export async function startNewNote(page: Page, notes: NoteStrings): Promise<void> {
  await page.getByRole('link', { name: notes.newNote, exact: true }).first().click();
  await expect(page.getByRole('heading', { name: notes.newTitle, level: 1 })).toBeVisible();
}

export async function fillNote(
  page: Page,
  notes: NoteStrings,
  title: string,
  body: string,
): Promise<void> {
  await page.getByLabel(notes.titleLabel, { exact: true }).fill(title);
  await page.getByLabel(notes.bodyLabel, { exact: true }).fill(body);
}

export async function saveNote(page: Page, notes: NoteStrings): Promise<void> {
  await page.getByRole('button', { name: notes.save, exact: true }).click();
}

export async function createNote(
  page: Page,
  notes: NoteStrings,
  title: string,
  body: string,
): Promise<string> {
  await startNewNote(page, notes);
  await fillNote(page, notes, title, body);
  await saveNote(page, notes);
  await expect(page.getByRole('heading', { name: title, level: 1 })).toBeVisible();
  await expect(page.getByText(notes.messageCreated)).toBeVisible();

  return noteIdFrom(page);
}

export function noteRow(page: Page, title: string): Locator {
  return page
    .getByRole('list')
    .getByRole('link')
    .filter({
      has: page.getByText(title, { exact: true }),
    });
}

export async function openNote(page: Page, title: string): Promise<void> {
  await noteRow(page, title).click();
  await expect(page.getByRole('heading', { name: title, level: 1 })).toBeVisible();
}

export async function startEditing(page: Page, notes: NoteStrings): Promise<void> {
  await page.getByRole('link', { name: notes.edit, exact: true }).click();
  await expect(page.getByRole('heading', { name: notes.editTitle, level: 1 })).toBeVisible();
}

export async function openDeleteDialog(page: Page, notes: NoteStrings): Promise<void> {
  await page.getByRole('button', { name: notes.actions, exact: true }).click();
  await page.getByRole('menuitem', { name: notes.delete, exact: true }).click();
  await expect(
    page.getByRole('dialog').getByRole('heading', { name: notes.deleteTitle }),
  ).toBeVisible();
}

export async function confirmDeletion(page: Page, notes: NoteStrings): Promise<void> {
  const dialog = page.getByRole('dialog');

  await dialog.getByRole('button', { name: notes.delete, exact: true }).click();
  await expect(dialog).toHaveCount(0);
  await expectNotesPage(page, notes);
}

export async function deleteOpenedNote(page: Page, notes: NoteStrings): Promise<void> {
  await openDeleteDialog(page, notes);
  await confirmDeletion(page, notes);
}
