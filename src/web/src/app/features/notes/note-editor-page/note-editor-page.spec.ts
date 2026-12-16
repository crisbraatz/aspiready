import { Clipboard } from '@angular/cdk/clipboard';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter, Router } from '@angular/router';
import { describe, expect, it, vi } from 'vitest';

import { NoteResponse } from '../../../api/generated/model';
import { OrganizationAccessNotice } from '../../organizations/organization-access-notice';
import { NoteNotice } from '../note-notice';
import { NoteLoad, NoteSaveOutcome, Notes } from '../notes';
import { NoteEditorPage } from './note-editor-page';

const saved: NoteResponse = {
  noteId: 'n9',
  title: 'Plan',
  body: 'Text',
  author: { state: 'active', accountId: 'a1', name: 'Ana Barros', photoVersion: null },
  createdAt: '2026-12-14T10:00:00Z',
  editedAt: '2026-12-14T10:00:00Z',
  version: '7',
  canEdit: true,
  canDelete: true,
  history: [],
  historyTotal: '1',
};

interface Setup {
  readonly noteId?: string;
  readonly detail?: NoteLoad<NoteResponse>;
  readonly outcome?: NoteSaveOutcome;
}

describe('NoteEditorPage', () => {
  async function render(setup: Setup) {
    const detail = vi.fn<Notes['detail']>(() =>
      Promise.resolve(setup.detail ?? { kind: 'loaded', value: saved }),
    );
    const create = vi.fn<Notes['create']>(() =>
      Promise.resolve(setup.outcome ?? { kind: 'saved', note: saved }),
    );
    const edit = vi.fn<Notes['edit']>(() =>
      Promise.resolve(setup.outcome ?? { kind: 'saved', note: saved }),
    );
    const noteNotice = new NoteNotice();
    const accessNotice = new OrganizationAccessNotice();
    const params: Record<string, string> = { organizationId: 'org-1' };

    if (setup.noteId !== undefined) {
      params['noteId'] = setup.noteId;
    }

    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        {
          provide: ActivatedRoute,
          useValue: { snapshot: { paramMap: convertToParamMap(params) } },
        },
        { provide: Notes, useValue: { detail, create, edit } },
        { provide: NoteNotice, useValue: noteNotice },
        { provide: OrganizationAccessNotice, useValue: accessNotice },
      ],
    });
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const leave = vi.spyOn(accessNotice, 'leave').mockResolvedValue();
    const fixture = TestBed.createComponent(NoteEditorPage);
    await fixture.whenStable();
    await vi.waitFor(() => {
      expect(
        navigate.mock.calls.length > 0 ||
          leave.mock.calls.length > 0 ||
          (fixture.nativeElement as HTMLElement).querySelector('mat-progress-bar') === null,
      ).toBe(true);
    });

    const element = fixture.nativeElement as HTMLElement;

    return {
      fixture,
      element,
      detail,
      create,
      edit,
      navigate,
      leave,
      noteNotice,
      title: () => element.querySelector<HTMLInputElement>('input'),
      body: () => element.querySelector<HTMLTextAreaElement>('textarea'),
      type: async (field: HTMLInputElement | HTMLTextAreaElement | null, value: string) => {
        if (field !== null) {
          field.value = value;
          field.dispatchEvent(new Event('input'));
        }

        await fixture.whenStable();
      },
      submit: async () => {
        element.querySelector('form')?.dispatchEvent(new Event('submit', { cancelable: true }));
        await fixture.whenStable();
      },
    };
  }

  it('shows an empty new note form with its counters', async () => {
    const { element, title, body } = await render({});

    expect(element.querySelector('h1')?.textContent.trim()).toBe('New note');
    expect(title()?.value).toBe('');
    expect(body()?.value).toBe('');
    expect(element.textContent).toContain('0/120');
    expect(element.textContent).toContain('0/4000');
    expect(element.querySelector('a[href="/organizations/org-1/notes"]')?.textContent).toContain(
      'Notes',
    );
  });

  it('counts what is typed', async () => {
    const { element, title, body, type } = await render({});

    await type(title(), 'Plan');
    await type(body(), 'Hello there');

    expect(element.textContent).toContain('4/120');
    expect(element.textContent).toContain('11/4000');
  });

  it('asks for a title before sending anything and focuses it', async () => {
    const { element, create, submit, title } = await render({});

    await submit();

    expect(create).not.toHaveBeenCalled();
    expect(element.querySelector('mat-error')?.textContent).toContain('Enter a title.');
    expect(document.activeElement).toBe(title());
  });

  it('refuses a title that is too long and a text that is too long', async () => {
    const { element, create, submit, title, body, type } = await render({});

    await type(title(), 'x'.repeat(121));
    await type(body(), 'y'.repeat(4001));
    await submit();

    expect(create).not.toHaveBeenCalled();
    const errors = Array.from(element.querySelectorAll('mat-error')).map((error) =>
      error.textContent.trim(),
    );

    expect(errors).toEqual(['Use 120 characters or fewer.', 'Use 4000 characters or fewer.']);
  });

  it('creates the note and opens it', async () => {
    const { create, submit, title, body, type, navigate, noteNotice } = await render({});

    await type(title(), '  Plan  ');
    await type(body(), 'Text');
    await submit();

    await vi.waitFor(() => {
      expect(navigate).toHaveBeenCalledWith(['/organizations', 'org-1', 'notes', 'n9']);
    });
    expect(create).toHaveBeenCalledWith('org-1', 'Plan', 'Text');
    expect(noteNotice.take()).toBe('created');
  });

  it('disables Save while sending and sends once', async () => {
    let finish: (outcome: NoteSaveOutcome) => void = () => undefined;
    const { element, create, submit, title, type, fixture } = await render({});
    create.mockReturnValue(
      new Promise((resolve) => {
        finish = resolve;
      }),
    );

    await type(title(), 'Plan');
    await submit();
    await submit();

    const save = element.querySelector<HTMLButtonElement>('button[type="submit"]');

    expect(create).toHaveBeenCalledTimes(1);
    expect(save?.getAttribute('aria-disabled')).toBe('true');
    expect(save?.getAttribute('aria-busy')).toBe('true');

    finish({ kind: 'saved', note: saved });
    await fixture.whenStable();
  });

  it('binds the problems of the server to their fields and focuses the first', async () => {
    const { element, submit, title, body, type } = await render({
      outcome: {
        kind: 'fieldsRejected',
        problems: { title: 'note.title.invalid', body: 'note.body.invalid' },
      },
    });

    await type(title(), 'Plan');
    await type(body(), 'Text');
    await submit();

    await vi.waitFor(() => {
      expect(element.querySelectorAll('mat-error')).toHaveLength(2);
    });
    expect(element.textContent).toContain(
      'Remove the control or hidden characters from the title.',
    );
    expect(document.activeElement).toBe(title());
  });

  it('shows the rate limit notice', async () => {
    const { element, submit, title, type } = await render({
      outcome: { kind: 'rateLimited', retryAfterSeconds: 90 },
    });

    await type(title(), 'Plan');
    await submit();

    await vi.waitFor(() => {
      expect(element.querySelector('app-rate-limit-notice')).not.toBeNull();
    });
  });

  it('shows the failure and keeps what was typed', async () => {
    const { element, submit, title, type } = await render({
      outcome: { kind: 'failed', problemCode: 'problem.generic' },
    });

    await type(title(), 'Plan');
    await submit();

    await vi.waitFor(() => {
      expect(element.querySelector('[role="alert"]')?.textContent).toContain(
        'Something went wrong',
      );
    });
    expect(title()?.value).toBe('Plan');
  });

  describe('editing', () => {
    const existing: NoteResponse = { ...saved, noteId: 'n1', title: 'Old', body: 'Old text' };

    it('fills the form with the note and links back to it', async () => {
      const { element, title, body, detail } = await render({
        noteId: 'n1',
        detail: { kind: 'loaded', value: existing },
      });

      expect(detail).toHaveBeenCalledWith('org-1', 'n1');
      expect(element.querySelector('h1')?.textContent.trim()).toBe('Edit note');
      expect(title()?.value).toBe('Old');
      expect(body()?.value).toBe('Old text');
      expect(
        element.querySelector('a[href="/organizations/org-1/notes/n1"]')?.textContent,
      ).toContain('Old');
    });

    it('sends the version it loaded and opens the note', async () => {
      const { edit, submit, title, type, navigate, noteNotice } = await render({
        noteId: 'n1',
        detail: { kind: 'loaded', value: existing },
        outcome: { kind: 'saved', note: existing },
      });

      await type(title(), 'New');
      await submit();

      await vi.waitFor(() => {
        expect(navigate).toHaveBeenCalledWith(['/organizations', 'org-1', 'notes', 'n1']);
      });
      expect(edit).toHaveBeenCalledWith('org-1', 'n1', 'New', 'Old text', '7');
      expect(noteNotice.take()).toBe('saved');
    });

    it('shows the latest note with a notice and keeps what was typed readable on a stale version', async () => {
      const latest: NoteResponse = {
        ...existing,
        title: 'Latest',
        body: 'Latest text',
        version: '8',
      };
      const { element, detail, submit, title, type } = await render({
        noteId: 'n1',
        detail: { kind: 'loaded', value: existing },
        outcome: { kind: 'versionMismatch' },
      });
      detail.mockResolvedValue({ kind: 'loaded', value: latest });

      await type(title(), 'Mine');
      await submit();

      await vi.waitFor(() => {
        expect(title()?.value).toBe('Latest');
      });
      expect(element.querySelector('[role="alert"]')?.textContent).toContain(
        'This note changed since you opened it.',
      );
      expect(document.activeElement).toBe(element.querySelector('[role="alert"]'));
      const draft = element.querySelector('details');

      expect(draft?.textContent).toContain('Your unsaved text');
      expect(draft?.textContent).toContain('Mine');
      expect(draft?.textContent).toContain(existing.body);
    });

    it('copies the unsaved text after a stale version', async () => {
      const { element, detail, submit, title, type, fixture } = await render({
        noteId: 'n1',
        detail: { kind: 'loaded', value: existing },
        outcome: { kind: 'versionMismatch' },
      });
      const copy = vi.spyOn(TestBed.inject(Clipboard), 'copy').mockReturnValue(true);
      detail.mockResolvedValue({ kind: 'loaded', value: { ...existing, version: '8' } });

      await type(title(), 'Mine');
      await submit();
      await vi.waitFor(() => {
        expect(element.querySelector('details')).not.toBeNull();
      });
      element.querySelector<HTMLButtonElement>('details button')?.click();
      await fixture.whenStable();

      expect(copy).toHaveBeenCalledWith('Mine\n\nOld text');
      expect(element.querySelector('details [role="status"]')?.textContent).toContain('Copied.');
    });

    it('goes to the list with a notice when the note is gone', async () => {
      const { navigate, noteNotice } = await render({ noteId: 'n1', detail: { kind: 'noteGone' } });

      expect(navigate).toHaveBeenCalledWith(['/organizations', 'org-1', 'notes'], {
        replaceUrl: true,
      });
      expect(noteNotice.take()).toBe('gone');
    });

    it('goes to the list with a notice when saving finds the note gone', async () => {
      const { submit, navigate, noteNotice, title, type } = await render({
        noteId: 'n1',
        detail: { kind: 'loaded', value: existing },
        outcome: { kind: 'noteGone' },
      });

      await type(title(), 'New');
      await submit();

      await vi.waitFor(() => {
        expect(navigate).toHaveBeenCalledWith(['/organizations', 'org-1', 'notes'], {
          replaceUrl: true,
        });
      });
      expect(noteNotice.take()).toBe('gone');
    });

    it('opens the note instead when the viewer cannot edit it', async () => {
      const { navigate } = await render({
        noteId: 'n1',
        detail: { kind: 'loaded', value: { ...existing, canEdit: false } },
      });

      expect(navigate).toHaveBeenCalledWith(['/organizations', 'org-1', 'notes', 'n1'], {
        replaceUrl: true,
      });
    });

    it('returns to My organizations when access is lost', async () => {
      const { leave } = await render({ noteId: 'n1', detail: { kind: 'lostAccess' } });

      expect(leave).toHaveBeenCalled();
    });

    it('says the notes are unavailable and loads again on Try again', async () => {
      const { element, detail } = await render({ noteId: 'n1', detail: { kind: 'unavailable' } });

      expect(element.textContent).toContain('Notes are temporarily unavailable');

      element.querySelector<HTMLButtonElement>('button')?.click();

      await vi.waitFor(() => {
        expect(detail).toHaveBeenCalledTimes(2);
      });
    });

    it('shows an error with Try again when loading fails', async () => {
      const { element } = await render({ noteId: 'n1', detail: { kind: 'failed' } });

      expect(element.textContent).toContain("We can't load this note");
    });
  });
});
