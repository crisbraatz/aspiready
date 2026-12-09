import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { LOCALE_ID } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';

import { problemDetailsInterceptor } from '../../../core/http/problem-details-interceptor';
import { PlatformOrganizations } from './platform-organizations';

describe('PlatformOrganizations', () => {
  let service: PlatformOrganizations;
  let controller: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([problemDetailsInterceptor])),
        provideHttpClientTesting(),
        { provide: LOCALE_ID, useValue: 'pt-BR' },
      ],
    });
    service = TestBed.inject(PlatformOrganizations);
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

  it('lists a page of 20 and converts the paging numbers', async () => {
    const result = service.list(2);

    const request = await answer('/api/platform/organizations?page=2&pageSize=20', {
      items: [],
      page: '2',
      pageSize: '20',
      total: '75',
      allowMultiple: false,
    });

    expect(request.method).toBe('GET');
    expect(await result).toEqual({
      kind: 'loaded',
      page: { items: [], page: 2, total: 75, allowMultiple: false },
    });
  });

  it.each([
    [403, 'forbidden'],
    [500, 'failed'],
  ])('maps a %i list answer to %s', async (status, kind) => {
    const result = service.list(1);

    await answer(
      '/api/platform/organizations?page=1&pageSize=20',
      { code: 'authorization.forbidden' },
      status,
    );

    expect(await result).toEqual({ kind });
  });

  it('creates an organization in the language of the page', async () => {
    const result = service.create('Acme', 'ana@example.com');

    const request = await answer('/api/platform/organizations', { organizationId: 'a' }, 201);

    expect(request.method).toBe('POST');
    expect(request.body).toEqual({
      name: 'Acme',
      responsibleEmail: 'ana@example.com',
      language: 'pt-BR',
    });
    expect(await result).toEqual({ kind: 'created' });
  });

  it('maps a taken name to a name rejection', async () => {
    const result = service.create('Acme', 'ana@example.com');

    await answer('/api/platform/organizations', { code: 'organization.name.taken' }, 409);

    expect(await result).toEqual({ kind: 'nameRejected', problemCode: 'organization.name.taken' });
  });

  it('maps a field error on the name to a name rejection', async () => {
    const result = service.create('', 'ana@example.com');

    await answer(
      '/api/platform/organizations',
      { code: 'problem.validation', errors: { Name: ['organization.name.required'] } },
      400,
    );

    expect(await result).toEqual({
      kind: 'nameRejected',
      problemCode: 'organization.name.required',
    });
  });

  it('maps an invalid address to an e-mail rejection', async () => {
    const result = service.create('Acme', 'ana');

    await answer(
      '/api/platform/organizations',
      { code: 'problem.validation', errors: { ResponsibleEmail: ['invitation.email.format'] } },
      400,
    );

    expect(await result).toEqual({ kind: 'emailRejected' });
  });

  it('keeps the retry delay of a rate limited creation', async () => {
    const result = service.create('Acme', 'ana@example.com');

    await answer('/api/platform/organizations', { code: 'rateLimit.exceeded' }, 429, {
      'Retry-After': '90',
    });

    expect(await result).toEqual({ kind: 'rateLimited', retryAfterSeconds: 90 });
  });

  it('reports another creation failure with its code', async () => {
    const result = service.create('Acme', 'ana@example.com');

    await answer('/api/platform/organizations', { code: 'organization.multipleNotAllowed' }, 409);

    expect(await result).toEqual({
      kind: 'failed',
      problemCode: 'organization.multipleNotAllowed',
    });
  });

  it('resends an invitation', async () => {
    const result = service.resend('a');

    const request = await answer('/api/platform/organizations/a/invitation/resend', null, 204);

    expect(request.method).toBe('POST');
    expect(await result).toEqual({ kind: 'done' });
  });

  it('changes the recipient in the language of the page', async () => {
    const result = service.changeRecipient('a', 'bo@example.com');

    const request = await answer('/api/platform/organizations/a/invitation', null, 204);

    expect(request.method).toBe('PUT');
    expect(request.body).toEqual({ email: 'bo@example.com', language: 'pt-BR' });
    expect(await result).toEqual({ kind: 'done' });
  });

  it('reports an invalid recipient address', async () => {
    const result = service.changeRecipient('a', 'bo');

    await answer(
      '/api/platform/organizations/a/invitation',
      { code: 'invitation.email.format' },
      400,
    );

    expect(await result).toEqual({ kind: 'emailRejected' });
  });

  it('revokes an invitation', async () => {
    const result = service.revoke('a');

    const request = await answer('/api/platform/organizations/a/invitation', null, 204);

    expect(request.method).toBe('DELETE');
    expect(await result).toEqual({ kind: 'done' });
  });

  it('reports an invitation that is no longer pending', async () => {
    const result = service.revoke('a');

    await answer(
      '/api/platform/organizations/a/invitation',
      { code: 'invitation.notPending' },
      409,
    );

    expect(await result).toEqual({ kind: 'failed', problemCode: 'invitation.notPending' });
  });

  describe('detail', () => {
    const detail = {
      organizationId: 'o1',
      name: 'Acme Ltd',
      status: 'active',
      responsibleEmail: null,
      invitationManageable: false,
      databaseName: 'org_1',
      logoVersion: null,
      createdAt: '2026-12-01T10:00:00Z',
      version: '3',
    };

    it('loads the detail of an organization', async () => {
      const result = service.detail('o1');

      const request = await answer('/api/platform/organizations/o1', detail);

      expect(request.method).toBe('GET');
      expect(await result).toEqual({ kind: 'loaded', value: detail });
    });

    it.each([
      [403, 'authorization.forbidden', 'forbidden'],
      [404, 'organization.notFound', 'notFound'],
      [500, 'problem.generic', 'failed'],
    ])('maps a %i detail answer to %s', async (status, code, kind) => {
      const result = service.detail('o1');

      await answer('/api/platform/organizations/o1', { code }, status);

      expect(await result).toEqual({ kind });
    });

    it('lists the members of an organization and converts the paging numbers', async () => {
      const result = service.members('o1', 2);

      await answer('/api/platform/organizations/o1/members?page=2', {
        items: [],
        page: '2',
        pageSize: '20',
        total: '33',
      });

      expect(await result).toEqual({
        kind: 'loaded',
        value: { items: [], page: 2, total: 33 },
      });
    });

    it('lists the pending invitations of an organization and converts the paging numbers', async () => {
      const result = service.invitations('o1', 1);

      await answer('/api/platform/organizations/o1/invitations?page=1', {
        items: [],
        page: '1',
        pageSize: '20',
        total: '2',
      });

      expect(await result).toEqual({
        kind: 'loaded',
        value: { items: [], page: 1, total: 2 },
      });
    });

    it('maps a missing organization on the lists to not found', async () => {
      const members = service.members('o1', 1);
      await answer(
        '/api/platform/organizations/o1/members?page=1',
        { code: 'organization.notFound' },
        404,
      );
      const invitations = service.invitations('o1', 1);
      await answer(
        '/api/platform/organizations/o1/invitations?page=1',
        { code: 'authorization.forbidden' },
        403,
      );

      expect(await members).toEqual({ kind: 'notFound' });
      expect(await invitations).toEqual({ kind: 'forbidden' });
    });
  });

  describe('suspension', () => {
    const suspended = {
      organizationId: 'o1',
      name: 'Acme Ltd',
      status: 'suspended',
      responsibleEmail: null,
      invitationManageable: false,
      databaseName: 'org_1',
      logoVersion: null,
      createdAt: '2026-12-01T10:00:00Z',
      version: '4',
    };

    it('suspends with the loaded version in If-Match', async () => {
      const result = service.suspend('o1', '3');

      const request = await answer('/api/platform/organizations/o1/suspension', suspended);

      expect(request.method).toBe('POST');
      expect(request.headers.get('If-Match')).toBe('3');
      expect(await result).toEqual({ kind: 'changed', organization: suspended });
    });

    it('reactivates with the loaded version in If-Match', async () => {
      const result = service.reactivate('o1', 4);

      const request = await answer('/api/platform/organizations/o1/suspension', suspended);

      expect(request.method).toBe('DELETE');
      expect(request.headers.get('If-Match')).toBe('4');
      expect(await result).toEqual({ kind: 'changed', organization: suspended });
    });

    it.each([
      [412, 'organization.versionMismatch', { kind: 'versionMismatch' }],
      [403, 'authorization.forbidden', { kind: 'forbidden' }],
      [404, 'organization.notFound', { kind: 'notFound' }],
      [409, 'organization.notActive', { kind: 'failed', problemCode: 'organization.notActive' }],
      [
        409,
        'organization.notSuspended',
        { kind: 'failed', problemCode: 'organization.notSuspended' },
      ],
    ])('maps %i %s', async (status, code, expected) => {
      const result = service.suspend('o1', '3');

      await answer('/api/platform/organizations/o1/suspension', { code }, status);

      expect(await result).toEqual(expected);
    });

    it('reports a rate limit with its countdown', async () => {
      const result = service.reactivate('o1', '3');

      await answer(
        '/api/platform/organizations/o1/suspension',
        { code: 'rateLimit.exceeded' },
        429,
        {
          'Retry-After': '45',
        },
      );

      expect(await result).toEqual({ kind: 'rateLimited', retryAfterSeconds: 45 });
    });
  });
});
