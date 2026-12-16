import { expect, test } from '../fixtures';
import { createInstallerAccount } from '../support/account-flow';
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
  deleteOpenedNote,
  gotoNotes,
  noteIdFrom,
  openNote,
  openNotesFromSidebar,
  noteRow,
} from '../support/note-flow';
import { installerOrganizationName } from '../support/organization-flow';
import { expectNoAccessibilityViolations } from '../support/accessibility';

test.describe('notes of a former member', () => {
  test.skip(
    ({ isMobile, colorScheme }) => isMobile || colorScheme !== 'light',
    'The former member flow is checked once per locale.',
  );

  test.beforeEach(({ freshInstallation }) => {
    expect(freshInstallation).toBeUndefined();
  });

  test('shows Former member, offers no Edit to anyone and lets an administrator delete it', async ({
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
    const title = 'Plan of the departing member';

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

    await openNotesFromSidebar(device.page, appLocale);
    await createNote(device.page, notes, title, 'Written before leaving');
    await expect(device.page.getByRole('link', { name: notes.edit, exact: true })).toBeVisible();
    const noteId = noteIdFrom(device.page);

    await gotoMembers(page, screens, organizationId);
    await openMemberDetail(page, peter.name);
    await removeMember(page, members);
    await expect(page.getByText(members.messageRemoved)).toBeVisible();

    await gotoNotes(page, appLocale, notes, organizationId);
    await expect(noteRow(page, title)).toContainText(notes.former);
    await expect(page.getByText(peter.name)).toHaveCount(0);
    await expectNoAccessibilityViolations(page);

    await openNote(page, title);
    expect(noteIdFrom(page)).toBe(noteId);
    await expect(page.locator('article')).toContainText(notes.former);
    await expect(page.getByText(peter.name)).toHaveCount(0);
    await expect(page.getByRole('link', { name: notes.edit, exact: true })).toHaveCount(0);
    await expect(page.getByRole('button', { name: notes.actions, exact: true })).toBeVisible();
    await expectNoAccessibilityViolations(page);

    await page.goto(`${page.url()}/edit`);
    await expect(page.getByRole('heading', { name: title, level: 1 })).toBeVisible();
    await expect(page.getByRole('heading', { name: notes.editTitle, level: 1 })).toHaveCount(0);

    await gotoNotes(page, appLocale, notes, organizationId);
    await openNote(page, title);
    await deleteOpenedNote(page, notes);
    await expect(page.getByText(notes.messageDeleted)).toBeVisible();
    await expect(noteRow(page, title)).toHaveCount(0);
  });
});
