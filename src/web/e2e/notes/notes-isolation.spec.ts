import { expect, test } from '../fixtures';
import { createInstallerAccount } from '../support/account-flow';
import { fetchAnswer } from '../support/member-flow';
import {
  createNote,
  expectNotesPage,
  notesPath,
  openNotesFromSidebar,
  noteRow,
} from '../support/note-flow';
import { joinSecondOrganization } from '../support/second-organization';
import { organizationIdOfUrl } from '../support/shell-flow';

test.describe('notes isolation between organizations', () => {
  test.skip(
    ({ isMobile, colorScheme }) => isMobile || colorScheme !== 'light',
    'The isolation flow is checked once per locale.',
  );

  test.beforeEach(({ freshInstallation }) => {
    expect(freshInstallation).toBeUndefined();
  });

  test('never shows a note of one organization in another', async ({
    page,
    context,
    mailbox,
    virtualAuthenticator,
    appLocale,
    copy,
    account,
    organization,
    notes,
  }) => {
    const title = 'Only for the first organization';
    const screens = { appLocale, copy, account, organization };

    await createInstallerAccount({ page, context, mailbox, virtualAuthenticator, ...screens });
    const firstId = organizationIdOfUrl(page.url());
    const firstInvitation = await mailbox.latestInvitationLink();

    await openNotesFromSidebar(page, appLocale);
    const noteId = await createNote(page, notes, title, 'Private to the first organization');

    await joinSecondOrganization({ page, mailbox, appLocale, organization, firstInvitation });
    const secondId = organizationIdOfUrl(page.url());

    expect(secondId).not.toBe(firstId);
    await openNotesFromSidebar(page, appLocale);
    await expect(page.getByRole('heading', { name: notes.emptyTitle })).toBeVisible();
    await expect(page.getByText(title)).toHaveCount(0);

    await page.goto(`${notesPath(appLocale, secondId)}/${noteId}`);
    await expect(page.getByRole('heading', { name: notes.goneTitle, level: 1 })).toBeVisible();
    await expect(page.getByText(title)).toHaveCount(0);
    expect(await fetchAnswer(page, `/api/organizations/${secondId}/notes/${noteId}`)).toEqual({
      status: 404,
      code: 'note.notFound',
    });

    await page.goto(notesPath(appLocale, firstId));
    await expectNotesPage(page, notes);
    await expect(noteRow(page, title)).toBeVisible();
    expect(await fetchAnswer(page, `/api/organizations/${firstId}/notes/${noteId}`)).toEqual({
      status: 200,
      code: null,
    });
  });
});
