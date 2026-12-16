import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';

import { problemDetailsInterceptor } from '../../core/http/problem-details-interceptor';
import { Notes } from './notes';

describe('Notes', () => {
  let service: Notes;
  let controller: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([problemDetailsInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    service = TestBed.inject(Notes);
    controller = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    controller.verify();
  });

  async function answer(
    url: string,
    body: object | null,
    status = 200,
    headers: Record<string, string> = {},
  ) {
    await Promise.resolve();
    const request = controller.expectOne(url);
    request.flush(body, { status, statusText: 'Status', headers });

    return request.request;
  }

  const note = { noteId: 'n1', title: 'Plan', body: 'Text', version: '7' };

  it('lists a page of notes and converts the paging numbers', async () => {
    const result = service.list('org-1', '', 2);

    await answer('/api/organizations/org-1/notes?page=2', {
      items: [],
      page: '2',
      pageSize: '20',
      total: '43',
    });

    expect(await result).toEqual({ kind: 'loaded', value: { items: [], page: 2, total: 43 } });
  });

  it('sends the search only when there is one', async () => {
    const result = service.list('org-1', 'plan', 1);

    await answer('/api/organizations/org-1/notes?page=1&search=plan', {
      items: [],
      page: '1',
      pageSize: '20',
      total: '0',
    });

    expect(await result).toMatchObject({ kind: 'loaded' });
  });

  it.each([
    [404, 'organization.notFound', 'lostAccess'],
    [404, 'note.notFound', 'noteGone'],
    [503, 'organization.unavailable', 'unavailable'],
    [500, 'problem.generic', 'failed'],
    [429, 'rateLimit.exceeded', 'failed'],
  ])('reads a %i %s as %s when loading', async (status, code, kind) => {
    const result = service.detail('org-1', 'n1');

    await answer('/api/organizations/org-1/notes/n1', { code }, status);

    expect(await result).toEqual({ kind });
  });

  it('loads the detail of a note', async () => {
    const result = service.detail('org-1', 'n1');

    await answer('/api/organizations/org-1/notes/n1', note);

    expect(await result).toEqual({ kind: 'loaded', value: note });
  });

  it('creates a note', async () => {
    const result = service.create('org-1', 'Plan', 'Text');

    const request = await answer('/api/organizations/org-1/notes', note, 201);

    expect(request.method).toBe('POST');
    expect(request.body).toEqual({ title: 'Plan', body: 'Text' });
    expect(await result).toEqual({ kind: 'saved', note });
  });

  it('edits a note with the version in If-Match', async () => {
    const result = service.edit('org-1', 'n1', 'Plan', 'Text', '7');

    const request = await answer('/api/organizations/org-1/notes/n1', note);

    expect(request.method).toBe('PUT');
    expect(request.headers.get('If-Match')).toBe('7');
    expect(await result).toEqual({ kind: 'saved', note });
  });

  it('reports a stale edit as a version mismatch', async () => {
    const result = service.edit('org-1', 'n1', 'Plan', 'Text', '6');

    await answer('/api/organizations/org-1/notes/n1', { code: 'note.versionMismatch' }, 412);

    expect(await result).toEqual({ kind: 'versionMismatch' });
  });

  it.each([
    [{ Title: ['note.title.required'] }, { title: 'note.title.required', body: null }],
    [{ body: ['note.body.tooLong'] }, { title: null, body: 'note.body.tooLong' }],
    [
      { title: ['note.title.invalid'], body: ['note.body.invalid'] },
      { title: 'note.title.invalid', body: 'note.body.invalid' },
    ],
  ])('reads the field problems %j of a rejected note', async (errors, problems) => {
    const result = service.create('org-1', '', '');

    await answer('/api/organizations/org-1/notes', { code: 'problem.generic', errors }, 400);

    expect(await result).toEqual({ kind: 'fieldsRejected', problems });
  });

  it('reads a single field code carried by the problem itself', async () => {
    const result = service.create('org-1', '', '');

    await answer('/api/organizations/org-1/notes', { code: 'note.title.required' }, 400);

    expect(await result).toEqual({
      kind: 'fieldsRejected',
      problems: { title: 'note.title.required', body: null },
    });
  });

  it('reports a rate limit with the seconds to wait', async () => {
    const result = service.create('org-1', 'Plan', 'Text');

    await answer('/api/organizations/org-1/notes', { code: 'rateLimit.exceeded' }, 429, {
      'Retry-After': '90',
    });

    expect(await result).toEqual({ kind: 'rateLimited', retryAfterSeconds: 90 });
  });

  it.each([
    [404, 'note.notFound', 'noteGone'],
    [404, 'organization.notFound', 'lostAccess'],
    [503, 'organization.unavailable', 'unavailable'],
  ])('reports %i %s of an edit as %s', async (status, code, kind) => {
    const result = service.edit('org-1', 'n1', 'Plan', 'Text', '7');

    await answer('/api/organizations/org-1/notes/n1', { code }, status);

    expect(await result).toEqual({ kind });
  });

  it('deletes a note', async () => {
    const result = service.remove('org-1', 'n1');

    const request = await answer('/api/organizations/org-1/notes/n1', null, 204);

    expect(request.method).toBe('DELETE');
    expect(await result).toEqual({ kind: 'deleted' });
  });

  it('reports a refused delete with its problem', async () => {
    const result = service.remove('org-1', 'n1');

    await answer('/api/organizations/org-1/notes/n1', { code: 'authorization.forbidden' }, 403);

    expect(await result).toEqual({ kind: 'failed', problemCode: 'authorization.forbidden' });
  });

  it('reports a note that is already gone', async () => {
    const result = service.remove('org-1', 'n1');

    await answer('/api/organizations/org-1/notes/n1', { code: 'note.notFound' }, 404);

    expect(await result).toEqual({ kind: 'noteGone' });
  });
});
