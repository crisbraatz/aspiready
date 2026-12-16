import { expect, test } from '../fixtures';
import { expectNoAccessibilityViolations } from '../support/accessibility';
import { createInstallerAccount, installerName } from '../support/account-flow';
import {
  createNote,
  fillNote,
  openDeleteDialog,
  confirmDeletion,
  openNote,
  openNotesFromSidebar,
  saveNote,
  startEditing,
  startNewNote,
  noteRow,
} from '../support/note-flow';
import { expectSidebarLinks, shellOf } from '../support/shell-flow';

test.describe('notes', () => {
  test.skip(
    ({ isMobile, colorScheme }) => isMobile || colorScheme !== 'light',
    'The notes flow is checked once per locale.',
  );

  test.beforeEach(({ freshInstallation }) => {
    expect(freshInstallation).toBeUndefined();
  });

  test('an administrator writes, searches, edits, outdates and deletes notes', async ({
    page,
    context,
    mailbox,
    virtualAuthenticator,
    appLocale,
    copy,
    account,
    notes,
  }) => {
    const shell = shellOf(appLocale);
    const firstTitle = 'Quarterly plan';
    const secondTitle = 'Budget review';
    const firstBody = 'Line one\nLine two';
    const searchBox = page.getByRole('searchbox', { name: notes.searchLabel });

    await createInstallerAccount({
      page,
      context,
      mailbox,
      virtualAuthenticator,
      appLocale,
      copy,
      account,
    });
    await expectSidebarLinks(page, appLocale, [
      shell.overview,
      shell.members,
      shell.notes,
      shell.settings,
    ]);

    await openNotesFromSidebar(page, appLocale);
    await expect(page.getByRole('heading', { name: notes.emptyTitle })).toBeVisible();
    await expect(page.getByText(notes.emptyExample)).toBeVisible();
    await expectNoAccessibilityViolations(page);

    await page.getByRole('link', { name: notes.emptyAction, exact: true }).click();
    await expect(page.getByRole('heading', { name: notes.newTitle, level: 1 })).toBeVisible();
    await expectNoAccessibilityViolations(page);
    await saveNote(page, notes);
    await expect(page.getByText(notes.titleRequired)).toBeVisible();
    await expect(page.getByLabel(notes.titleLabel, { exact: true })).toBeFocused();
    await expectNoAccessibilityViolations(page);

    await fillNote(page, notes, firstTitle, firstBody);
    await saveNote(page, notes);
    await expect(page.getByRole('heading', { name: firstTitle, level: 1 })).toBeVisible();
    await expect(page.getByText(notes.messageCreated)).toBeVisible();
    await expect(page.locator('article')).toContainText(installerName);
    await expect(page.locator('article p').filter({ hasText: 'Line two' })).toBeVisible();
    await expect(page.getByRole('heading', { name: notes.historyTitle })).toBeVisible();
    await expect(page.getByText(notes.historyCreated, { exact: true })).toHaveCount(1);
    await expect(page.getByText(notes.historyEdited, { exact: true })).toHaveCount(0);
    await expectNoAccessibilityViolations(page);

    await startEditing(page, notes);
    await expect(page.getByLabel(notes.bodyLabel, { exact: true })).toHaveValue(firstBody);
    await page.getByLabel(notes.bodyLabel, { exact: true }).fill(`${firstBody}\nLine three`);
    await saveNote(page, notes);
    await expect(page.getByText(notes.messageSaved)).toBeVisible();
    await expect(page.locator('article p').filter({ hasText: 'Line three' })).toBeVisible();
    await expect(page.getByText(notes.historyEdited, { exact: true })).toHaveCount(1);
    await expect(page.getByText(notes.historyCreated, { exact: true })).toHaveCount(1);

    await openNotesFromSidebar(page, appLocale);
    await createNote(page, notes, secondTitle, '');
    await expect(page.getByText(notes.noText)).toBeVisible();
    await openNotesFromSidebar(page, appLocale);
    await expect(page.getByText(notes.found(2))).toBeAttached();
    await expect(noteRow(page, firstTitle)).toBeVisible();
    await expect(noteRow(page, secondTitle)).toBeVisible();
    await expectNoAccessibilityViolations(page);

    await searchBox.fill('BUDGET');
    await expect(noteRow(page, firstTitle)).toHaveCount(0);
    await expect(noteRow(page, secondTitle)).toBeVisible();
    await searchBox.fill('no such title');
    await expect(page.getByText(notes.noResults)).toBeVisible();
    await expectNoAccessibilityViolations(page);
    await page.getByRole('button', { name: notes.clearSearch, exact: true }).click();
    await expect(noteRow(page, firstTitle)).toBeVisible();
    await expect(searchBox).toHaveValue('');

    await openNote(page, firstTitle);
    await startEditing(page, notes);

    const staleTab = await context.newPage();

    await staleTab.goto(page.url());
    await expect(staleTab.getByRole('heading', { name: notes.editTitle, level: 1 })).toBeVisible();
    await staleTab.getByLabel(notes.bodyLabel, { exact: true }).fill('Changed elsewhere');
    await saveNote(staleTab, notes);
    await expect(staleTab.getByText(notes.messageSaved)).toBeVisible();
    await staleTab.close();

    await page.getByLabel(notes.bodyLabel, { exact: true }).fill('Typed too late');
    await saveNote(page, notes);
    await expect(page.getByText(notes.versionMismatch)).toBeVisible();
    await expect(page.getByLabel(notes.bodyLabel, { exact: true })).toHaveValue(
      'Changed elsewhere',
    );
    await expect(page.getByRole('alert')).toBeFocused();
    await page.getByText(notes.unsavedText, { exact: true }).click();
    await expect(page.getByText('Typed too late', { exact: true })).toBeVisible();
    await expectNoAccessibilityViolations(page);
    await saveNote(page, notes);
    await expect(page.getByText(notes.messageSaved)).toBeVisible();

    await openNotesFromSidebar(page, appLocale);
    await openNote(page, secondTitle);
    await openDeleteDialog(page, notes);
    await expect(page.getByText(notes.deleteBody(secondTitle))).toBeVisible();
    await expect(page.getByText(notes.deleteAuthorTold)).toHaveCount(0);
    await expectNoAccessibilityViolations(page);
    await confirmDeletion(page, notes);
    await expect(page.getByText(notes.messageDeleted)).toBeVisible();
    await expect(noteRow(page, secondTitle)).toHaveCount(0);
    await expect(noteRow(page, firstTitle)).toBeVisible();
    await startNewNote(page, notes);
    await expectNoAccessibilityViolations(page);
  });
});
