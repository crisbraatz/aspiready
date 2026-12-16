import { expect, test } from '../fixtures';
import { createInstallerAccount, installerName } from '../support/account-flow';
import { inviteAndAcceptNewMember, openMembers, peter } from '../support/member-flow';
import {
  confirmDeletion,
  createNote,
  gotoNotes,
  noteIdFrom,
  openDeleteDialog,
  openNote,
  openNotesFromSidebar,
} from '../support/note-flow';
import { installerOrganizationName } from '../support/organization-flow';

test.describe('note deletion e-mail', () => {
  test.skip(
    ({ isMobile, colorScheme }) => isMobile || colorScheme !== 'light',
    'The e-mail flow is checked once per locale.',
  );

  test.beforeEach(({ freshInstallation }) => {
    expect(freshInstallation).toBeUndefined();
  });

  test('tells the author in their language, without the title, only when an administrator deletes it', async ({
    page,
    context,
    mailbox,
    virtualAuthenticator,
    appLocale,
    copy,
    account,
    members,
    organization,
    notes,
  }) => {
    const screens = { appLocale, copy, account, members, organization };
    const ownTitle = 'Administrator private memo';
    const secretTitle = 'Confidential layoffs plan';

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
    const person = device.page;

    await openNotesFromSidebar(person, appLocale);
    await createNote(person, notes, secretTitle, 'Body text that must stay out of the e-mail');
    const noteId = noteIdFrom(person);

    await gotoNotes(page, appLocale, notes, organizationId);
    await createNote(page, notes, ownTitle, '');
    const installerMessagesBefore = await mailbox.countMessagesTo(mailbox.installerEmail);

    await openDeleteDialog(page, notes);
    await confirmDeletion(page, notes);
    await expect(page.getByText(notes.messageDeleted)).toBeVisible();

    await gotoNotes(page, appLocale, notes, organizationId);
    await openNote(page, secretTitle);
    expect(noteIdFrom(page)).toBe(noteId);
    await openDeleteDialog(page, notes);
    await expect(page.getByText(notes.deleteAuthorTold)).toBeVisible();
    await confirmDeletion(page, notes);

    const mail = await mailbox.messageTo(peter.email, notes.emailSubject);

    expect(mail.text).toContain(notes.emailBody(installerOrganizationName));
    expect(mail.html).toContain(installerOrganizationName);
    for (const content of [mail.text, mail.html, mail.subject]) {
      expect(content).not.toContain(secretTitle);
      expect(content).not.toContain('Body text that must stay out');
      expect(content).not.toContain(installerName);
    }
    expect(await mailbox.countMessagesTo(mailbox.installerEmail)).toBe(installerMessagesBefore);
  });
});
