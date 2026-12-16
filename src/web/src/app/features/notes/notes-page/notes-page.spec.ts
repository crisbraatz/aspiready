import { TestBed } from '@angular/core/testing';
import { convertToParamMap, ActivatedRoute, provideRouter, Router } from '@angular/router';
import { BehaviorSubject } from 'rxjs';
import { afterEach, describe, expect, it, vi } from 'vitest';

import { MyOrganizationResponse, NoteSummaryResponse } from '../../../api/generated/model';
import { OrganizationAccessNotice } from '../../organizations/organization-access-notice';
import { Organizations } from '../../organizations/organizations';
import { NoteNotice, NoteNoticeKind } from '../note-notice';
import { NoteLoad, Notes, NotesList } from '../notes';
import { NotesPage } from './notes-page';

const organization: MyOrganizationResponse = {
  organizationId: 'org-1',
  name: 'Acme Ltd',
  status: 'active',
  logoVersion: null,
  needsConfiguration: false,
  ready: true,
  role: 'member',
};

function note(overrides: Partial<NoteSummaryResponse>): NoteSummaryResponse {
  return {
    noteId: 'n1',
    title: 'Quarterly planning',
    excerpt: 'Agenda for the review…',
    author: { state: 'active', accountId: 'a1', name: 'Ana Barros', photoVersion: null },
    editedAt: '2026-12-16T14:05:00Z',
    ...overrides,
  };
}

function list(items: NoteSummaryResponse[], total = items.length): NotesList {
  return { items, page: 1, total };
}

interface Setup {
  readonly notes?: NoteLoad<NotesList>;
  readonly organizations?: readonly MyOrganizationResponse[] | null;
  readonly query?: Record<string, string>;
  readonly announced?: NoteNoticeKind;
}

describe('NotesPage', () => {
  afterEach(() => {
    vi.useRealTimers();
  });

  async function render(setup: Setup) {
    const listNotes = vi.fn<Notes['list']>(() =>
      Promise.resolve(setup.notes ?? { kind: 'loaded', value: list([note({})]) }),
    );
    const noteNotice = new NoteNotice();
    const accessNotice = new OrganizationAccessNotice();

    if (setup.announced !== undefined) {
      noteNotice.announce(setup.announced);
    }

    const query = new BehaviorSubject(convertToParamMap(setup.query ?? {}));
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        {
          provide: ActivatedRoute,
          useValue: {
            snapshot: { paramMap: new Map([['organizationId', 'org-1']]) },
            queryParamMap: query,
          },
        },
        {
          provide: Organizations,
          useValue: {
            list: () =>
              Promise.resolve(
                setup.organizations === undefined ? [organization] : setup.organizations,
              ),
          },
        },
        { provide: Notes, useValue: { list: listNotes } },
        { provide: NoteNotice, useValue: noteNotice },
        { provide: OrganizationAccessNotice, useValue: accessNotice },
      ],
    });
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const leave = vi.spyOn(accessNotice, 'leave').mockResolvedValue();
    const fixture = TestBed.createComponent(NotesPage);
    await fixture.whenStable();
    await vi.waitFor(() => {
      expect(
        leave.mock.calls.length > 0 ||
          (fixture.nativeElement as HTMLElement).querySelector('mat-progress-bar') === null,
      ).toBe(true);
    });

    return { fixture, element: fixture.nativeElement as HTMLElement, listNotes, navigate, leave };
  }

  it('shows the title, the organization and the New note action', async () => {
    const { element } = await render({});

    expect(element.querySelector('h1')?.textContent.trim()).toBe('Notes');
    expect(element.textContent).toContain('Acme Ltd');
    expect(
      element.querySelector('a[href="/organizations/org-1/notes/new"]')?.textContent,
    ).toContain('New note');
  });

  it('lists each note as one link with title, excerpt, author and date', async () => {
    const { element } = await render({
      notes: {
        kind: 'loaded',
        value: list([
          note({}),
          note({
            noteId: 'n2',
            title: 'Supplier contacts',
            author: { state: 'former', accountId: null, name: null, photoVersion: null },
          }),
        ]),
      },
    });
    const rows = Array.from(element.querySelectorAll('ul li a'));

    expect(rows).toHaveLength(2);
    expect(rows[0]?.getAttribute('href')).toBe('/organizations/org-1/notes/n1');
    expect(rows[0]?.hasAttribute('aria-label')).toBe(false);
    expect(rows[0]?.textContent).toContain('Quarterly planning');
    expect(rows[0]?.textContent).toContain('Agenda for the review…');
    expect(rows[0]?.textContent).toContain('Ana Barros');
    expect(rows[0]?.textContent).toContain('Updated');
    expect(rows[0]?.querySelector('time')?.getAttribute('datetime')).toBe('2026-12-16T14:05:00Z');
    expect(rows[1]?.textContent).toContain('Former member');
  });

  it('shows the empty state with the example notice and no search', async () => {
    const { element } = await render({ notes: { kind: 'loaded', value: list([]) } });

    expect(element.textContent).toContain('No notes yet');
    expect(element.textContent).toContain('This is an example feature');
    expect(element.querySelector('input[type="search"]')).toBeNull();
    expect(element.querySelectorAll('a[href="/organizations/org-1/notes/new"]')).toHaveLength(2);
  });

  it('shows a search without a match, with Clear search and no example notice', async () => {
    const { element, navigate } = await render({
      query: { search: 'zzz' },
      notes: { kind: 'loaded', value: list([]) },
    });

    expect(element.textContent).toContain('No notes match your search.');
    expect(element.textContent).not.toContain('example feature');
    expect(element.querySelector<HTMLInputElement>('input[type="search"]')?.value).toBe('zzz');

    Array.from(element.querySelectorAll('button'))
      .find((button) => button.textContent.includes('Clear search'))
      ?.click();

    expect(navigate).toHaveBeenCalledWith(
      [],
      expect.objectContaining({ queryParams: { search: null, page: null } }),
    );
  });

  it('asks for the page and the search found in the URL', async () => {
    const { listNotes } = await render({ query: { search: 'plan', page: '3' } });

    expect(listNotes).toHaveBeenCalledWith('org-1', 'plan', 3);
  });

  it('puts the search in the URL after 300 ms and goes back to page 1', async () => {
    const { element, navigate } = await render({ query: { page: '2' } });
    const input = element.querySelector<HTMLInputElement>('input[type="search"]');
    vi.useFakeTimers();

    if (input !== null) {
      input.value = ' plan ';
      input.dispatchEvent(new Event('input'));
    }

    vi.advanceTimersByTime(299);

    expect(navigate).not.toHaveBeenCalled();

    vi.advanceTimersByTime(1);

    expect(navigate).toHaveBeenCalledWith(
      [],
      expect.objectContaining({ replaceUrl: true, queryParams: { search: 'plan', page: null } }),
    );
  });

  it('pages through the URL', async () => {
    const { element, navigate } = await render({
      notes: { kind: 'loaded', value: list([note({})], 45) },
    });

    element.querySelectorAll<HTMLButtonElement>('nav button')[1].click();

    expect(navigate).toHaveBeenCalledWith(
      [],
      expect.objectContaining({ queryParams: { search: null, page: 2 } }),
    );
  });

  it('says the notes are unavailable and tries again', async () => {
    const { element, listNotes } = await render({ notes: { kind: 'unavailable' } });

    expect(element.textContent).toContain('Notes are temporarily unavailable');

    element.querySelector<HTMLButtonElement>('button')?.click();

    await vi.waitFor(() => {
      expect(listNotes).toHaveBeenCalledTimes(2);
    });
  });

  it('shows an error with Try again when loading fails', async () => {
    const { element } = await render({ notes: { kind: 'failed' } });

    expect(element.textContent).toContain("We can't load the notes");
    expect(element.textContent).toContain('Try again');
  });

  it('returns to My organizations when access is lost', async () => {
    const { leave } = await render({ notes: { kind: 'lostAccess' } });

    expect(leave).toHaveBeenCalled();
  });

  it('returns to My organizations when the organization is not in the list', async () => {
    const { leave } = await render({ organizations: [] });

    expect(leave).toHaveBeenCalled();
  });

  it.each([
    ['deleted', 'Note deleted.'],
    ['gone', 'That note no longer exists.'],
  ] as const)('shows the %s notice once', async (announced, text) => {
    const { element } = await render({ announced });

    expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe(text);
  });
});
