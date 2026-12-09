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
});
