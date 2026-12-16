import { TestBed } from '@angular/core/testing';
import { MatDialog } from '@angular/material/dialog';
import { ActivatedRoute, provideRouter, Router } from '@angular/router';
import { Observable, of } from 'rxjs';
import { describe, expect, it, vi } from 'vitest';

import { NoteResponse } from '../../../api/generated/model';
import { OrganizationAccessNotice } from '../../organizations/organization-access-notice';
import { DeleteNoteDialog } from '../delete-note-dialog/delete-note-dialog';
import { DeleteNoteDialogData } from '../delete-note-dialog/delete-note-dialog-data';
import { NoteNotice, NoteNoticeKind } from '../note-notice';
import { NoteLoad, Notes } from '../notes';
import { NoteDetailPage } from './note-detail-page';

const author = { state: 'active', accountId: 'a1', name: 'Ana Barros', photoVersion: null };

function note(overrides: Partial<NoteResponse>): NoteResponse {
  return {
    noteId: 'n1',
    title: 'Quarterly planning',
    body: 'Line one\nLine two',
    author,
    createdAt: '2026-12-14T10:00:00Z',
    editedAt: '2026-12-16T14:05:00Z',
    version: '7',
    canEdit: true,
    canDelete: true,
    history: [
      { action: 'edited', actor: author, occurredAt: '2026-12-16T14:05:00Z' },
      {
        action: 'created',
        actor: { state: 'former', accountId: null, name: null, photoVersion: null },
        occurredAt: '2026-12-14T10:00:00Z',
      },
    ],
    historyTotal: '2',
    ...overrides,
  };
}

interface Setup {
  readonly detail?: NoteLoad<NoteResponse>;
  readonly dialogResult?: unknown;
  readonly announced?: NoteNoticeKind;
}

describe('NoteDetailPage', () => {
  async function render(setup: Setup) {
    const detail = vi.fn<Notes['detail']>(() =>
      Promise.resolve(setup.detail ?? { kind: 'loaded', value: note({}) }),
    );
    const open =
      vi.fn<(component: unknown, config: unknown) => { afterClosed: () => Observable<unknown> }>();
    open.mockReturnValue({ afterClosed: () => of(setup.dialogResult) });
    const noteNotice = new NoteNotice();
    const accessNotice = new OrganizationAccessNotice();

    if (setup.announced !== undefined) {
      noteNotice.announce(setup.announced);
    }

    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        {
          provide: ActivatedRoute,
          useValue: {
            snapshot: {
              paramMap: new Map([
                ['organizationId', 'org-1'],
                ['noteId', 'n1'],
              ]),
            },
          },
        },
        { provide: Notes, useValue: { detail } },
        { provide: MatDialog, useValue: { open } },
        { provide: NoteNotice, useValue: noteNotice },
        { provide: OrganizationAccessNotice, useValue: accessNotice },
      ],
    });
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const leave = vi.spyOn(accessNotice, 'leave').mockResolvedValue();
    const fixture = TestBed.createComponent(NoteDetailPage);
    await fixture.whenStable();
    await vi.waitFor(() => {
      expect(
        leave.mock.calls.length > 0 ||
          (fixture.nativeElement as HTMLElement).querySelector('mat-progress-bar') === null,
      ).toBe(true);
    });

    return {
      fixture,
      element: fixture.nativeElement as HTMLElement,
      detail,
      open,
      navigate,
      leave,
      noteNotice,
    };
  }

  function editAction(element: HTMLElement): Element | null {
    return element.querySelector('a[href="/organizations/org-1/notes/n1/edit"]');
  }

  function actionsMenu(element: HTMLElement): HTMLButtonElement | null {
    return element.querySelector('button[aria-label="Note actions"]');
  }

  async function chooseDelete(element: HTMLElement): Promise<void> {
    actionsMenu(element)?.click();
    await vi.waitFor(() => {
      expect(document.querySelector('button[role="menuitem"]')).not.toBeNull();
    });
    document.querySelector<HTMLButtonElement>('button[role="menuitem"]')?.click();
  }

  it('shows the back link, the title, the author, the dates and the body as plain text', async () => {
    const { element } = await render({
      detail: { kind: 'loaded', value: note({ body: '<b>bold</b>\nsecond line' }) },
    });
    const body = Array.from(element.querySelectorAll('article p')).at(-1);

    expect(element.querySelector('a[href="/organizations/org-1/notes"]')?.textContent).toContain(
      'Notes',
    );
    expect(element.querySelector('h1')?.textContent.trim()).toBe('Quarterly planning');
    expect(element.querySelector('article')?.textContent).toContain('Ana Barros');
    expect(element.querySelector('article')?.textContent).toContain('Created');
    expect(element.querySelector('article')?.textContent).toContain('Updated');
    expect(body?.textContent).toBe('<b>bold</b>\nsecond line');
    expect(body?.querySelector('b')).toBeNull();
    expect(body?.className).toContain('whitespace-pre-wrap');
  });

  it('offers Edit and the Delete menu to the author', async () => {
    const { element } = await render({});

    expect(editAction(element)).not.toBeNull();
    expect(actionsMenu(element)).not.toBeNull();
  });

  it('offers only Delete to an administrator who is not the author', async () => {
    const { element } = await render({
      detail: { kind: 'loaded', value: note({ canEdit: false, canDelete: true }) },
    });

    expect(editAction(element)).toBeNull();
    expect(actionsMenu(element)).not.toBeNull();
  });

  it('offers nothing to a member who is not the author', async () => {
    const { element } = await render({
      detail: { kind: 'loaded', value: note({ canEdit: false, canDelete: false }) },
    });

    expect(editAction(element)).toBeNull();
    expect(actionsMenu(element)).toBeNull();
  });

  it('lists the history newest first with people, actions and times', async () => {
    const { element } = await render({});
    const entries = Array.from(element.querySelectorAll('ol li'));

    expect(entries).toHaveLength(2);
    expect(entries[0]?.textContent).toContain('Ana Barros');
    expect(entries[0]?.textContent).toContain('edited the note');
    expect(entries[1]?.textContent).toContain('Former member');
    expect(entries[1]?.textContent).toContain('created the note');
    expect(entries[1]?.querySelector('time')?.getAttribute('datetime')).toBe(
      '2026-12-14T10:00:00Z',
    );
    expect(element.textContent).not.toContain('Showing the latest');
  });

  it('says how many changes are shown when the history is truncated', async () => {
    const { element } = await render({
      detail: { kind: 'loaded', value: note({ historyTotal: '27' }) },
    });

    expect(element.textContent).toContain('Showing the latest 2 of 27 changes');
  });

  it('shows a plain sentence for a note without text', async () => {
    const { element } = await render({ detail: { kind: 'loaded', value: note({ body: '' }) } });

    expect(element.textContent).toContain('This note has no text.');
  });

  it('says the note cannot be found, with a way back', async () => {
    const { element } = await render({ detail: { kind: 'noteGone' } });

    expect(element.textContent).toContain("We can't find this note");
    expect(element.querySelectorAll('a[href="/organizations/org-1/notes"]')).toHaveLength(2);
  });

  it('says the notes are unavailable and loads again on Try again', async () => {
    const { element, detail } = await render({ detail: { kind: 'unavailable' } });

    expect(element.textContent).toContain('Notes are temporarily unavailable');

    element.querySelector<HTMLButtonElement>('button')?.click();

    await vi.waitFor(() => {
      expect(detail).toHaveBeenCalledTimes(2);
    });
  });

  it('shows an error with Try again when loading fails', async () => {
    const { element } = await render({ detail: { kind: 'failed' } });

    expect(element.textContent).toContain("We can't load this note");
  });

  it('returns to My organizations when access is lost', async () => {
    const { leave } = await render({ detail: { kind: 'lostAccess' } });

    expect(leave).toHaveBeenCalled();
  });

  it.each([
    ['created', 'Note created.'],
    ['saved', 'Note saved.'],
  ] as const)('shows the %s notice', async (announced, text) => {
    const { element } = await render({ announced });

    expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe(text);
  });

  it('opens the delete dialog telling the author when it is another member’s note', async () => {
    const { element, open } = await render({
      detail: { kind: 'loaded', value: note({ canEdit: false, canDelete: true }) },
    });

    await chooseDelete(element);

    await vi.waitFor(() => {
      expect(open).toHaveBeenCalled();
    });

    const data = (open.mock.calls[0]?.[1] as { data: DeleteNoteDialogData }).data;

    expect(open.mock.calls[0]?.[0]).toBe(DeleteNoteDialog);
    expect(data).toEqual({
      organizationId: 'org-1',
      noteId: 'n1',
      title: 'Quarterly planning',
      authorIsTold: true,
    });
  });

  it('does not tell the author when they delete their own note', async () => {
    const { element, open } = await render({});

    await chooseDelete(element);

    await vi.waitFor(() => {
      expect(open).toHaveBeenCalled();
    });

    const data = (open.mock.calls[0]?.[1] as { data: DeleteNoteDialogData }).data;

    expect(data.authorIsTold).toBe(false);
  });

  it('does not tell a deleted author', async () => {
    const { element, open } = await render({
      detail: {
        kind: 'loaded',
        value: note({
          canEdit: false,
          author: { state: 'deleted', accountId: null, name: null, photoVersion: null },
        }),
      },
    });

    await chooseDelete(element);

    await vi.waitFor(() => {
      expect(open).toHaveBeenCalled();
    });

    const data = (open.mock.calls[0]?.[1] as { data: DeleteNoteDialogData }).data;

    expect(data.authorIsTold).toBe(false);
  });

  it('returns to the list with a notice after a deletion', async () => {
    const { element, navigate, noteNotice } = await render({ dialogResult: { kind: 'deleted' } });

    await chooseDelete(element);

    await vi.waitFor(() => {
      expect(navigate).toHaveBeenCalledWith(['/organizations', 'org-1', 'notes']);
    });
    expect(noteNotice.take()).toBe('deleted');
  });

  it('returns to the list with a gone notice when the note was already deleted', async () => {
    const { element, navigate, noteNotice } = await render({ dialogResult: { kind: 'noteGone' } });

    await chooseDelete(element);

    await vi.waitFor(() => {
      expect(navigate).toHaveBeenCalled();
    });
    expect(noteNotice.take()).toBe('gone');
  });

  it('leaves to My organizations when the dialog reports lost access', async () => {
    const { element, leave } = await render({ dialogResult: { kind: 'lostAccess' } });

    await chooseDelete(element);

    await vi.waitFor(() => {
      expect(leave).toHaveBeenCalled();
    });
  });
});
