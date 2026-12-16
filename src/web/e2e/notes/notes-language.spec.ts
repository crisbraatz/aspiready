import { expect, test } from '../fixtures';
import { expectNoAccessibilityViolations } from '../support/accessibility';
import { createInstallerAccount, installerName } from '../support/account-flow';
import { openMembers, organizationIdFrom } from '../support/member-flow';
import { createNote, expectNotesPage, notesPath, openNotesFromSidebar } from '../support/note-flow';
import { noteStrings } from '../support/note-strings';
import { expectNoLanguageSelector, shellOf } from '../support/shell-flow';
import { type AppLocale } from '../support/strings';

const nextLocale: Readonly<Record<AppLocale, AppLocale>> = {
  en: 'pt-BR',
  'pt-BR': 'es',
  es: 'en',
};

test.describe('notes pages in another language', () => {
  test.skip(
    ({ isMobile, colorScheme }) => isMobile || colorScheme !== 'light',
    'The language flow is checked once per locale.',
  );

  test.beforeEach(({ freshInstallation }) => {
    expect(freshInstallation).toBeUndefined();
  });

  test('renders the same pages in the other language', async ({
    page,
    context,
    mailbox,
    virtualAuthenticator,
    appLocale,
    copy,
    account,
    members,
    organization,
  }) => {
    const screens = { appLocale, copy, account, members, organization };
    const target = nextLocale[appLocale];
    const targetNotes = noteStrings[target];
    const title = 'Plano trimestral';

    await createInstallerAccount({ page, context, mailbox, virtualAuthenticator, ...screens });
    const organizationId = await openMembers(page, screens);

    await page.goto(notesPath(target, organizationId));
    await expectNotesPage(page, targetNotes);
    await expect(page.getByRole('heading', { name: targetNotes.emptyTitle })).toBeVisible();
    await expect(page.getByText(targetNotes.emptyExample)).toBeVisible();
    await expect(
      page.getByRole('navigation').getByRole('link', { name: shellOf(target).notes, exact: true }),
    ).toBeVisible();
    await expectNoLanguageSelector(page);
    await expectNoAccessibilityViolations(page);

    await createNote(page, targetNotes, title, 'Texto de exemplo');
    await expect(page.getByText(targetNotes.historyCreated, { exact: true })).toBeVisible();
    await expect(page.getByRole('heading', { name: targetNotes.historyTitle })).toBeVisible();
    await expect(page.locator('article')).toContainText(installerName);
    await expectNoLanguageSelector(page);
    await expectNoAccessibilityViolations(page);

    await openNotesFromSidebar(page, target);
    await expect(page.getByText(targetNotes.found(1))).toBeAttached();
    await expectNoAccessibilityViolations(page);

    await page.goto(notesPath(appLocale, organizationId));
    await expectNotesPage(page, noteStrings[appLocale]);
    expect(organizationIdFrom(page)).toBe(organizationId);
    await expect(page.getByText(title)).toBeVisible();
  });
});
