import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';

import { problemDetailsInterceptor } from '../../../core/http/problem-details-interceptor';
import { PlatformAccounts } from './platform-accounts';

describe('PlatformAccounts', () => {
  let service: PlatformAccounts;
  let controller: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([problemDetailsInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    service = TestBed.inject(PlatformAccounts);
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

  it('lists a page without sending the default filters and converts the paging numbers', async () => {
    const result = service.list('', 'all', 1);

    const request = await answer('/api/platform/accounts?page=1', {
      items: [],
      page: '1',
      pageSize: '20',
      total: '41',
    });

    expect(request.method).toBe('GET');
    expect(await result).toEqual({
      kind: 'loaded',
      page: { items: [], page: 1, total: 41 },
    });
  });

  it('sends the search and the status filter', async () => {
    const result = service.list('ana', 'blocked', 3);

    await answer('/api/platform/accounts?page=3&search=ana&status=blocked', {
      items: [],
      page: '3',
      pageSize: '20',
      total: '0',
    });

    expect(await result).toEqual({ kind: 'loaded', page: { items: [], page: 3, total: 0 } });
  });

  it.each([
    [403, 'forbidden'],
    [500, 'failed'],
    [400, 'failed'],
  ])('maps a %i list answer to %s', async (status, kind) => {
    const result = service.list('', 'all', 1);

    await answer('/api/platform/accounts?page=1', { code: 'authorization.forbidden' }, status);

    expect(await result).toEqual({ kind });
  });

  describe('detail', () => {
    const detail = {
      accountId: 'a1',
      name: 'Ana Beatriz',
      email: 'ana@example.test',
      status: 'active',
      createdAt: '2026-12-03T10:00:00Z',
      lastAccessAt: null,
      isPlatformAdministrator: false,
      activeSessionCount: '2',
      isSelf: false,
      version: '5',
    };

    it('loads the detail of an account', async () => {
      const result = service.detail('a1');

      await answer('/api/platform/accounts/a1', detail);

      expect(await result).toEqual({ kind: 'loaded', value: detail });
    });

    it.each([
      [403, 'authorization.forbidden', 'forbidden'],
      [404, 'account.notFound', 'notFound'],
      [500, 'problem.generic', 'failed'],
    ])('maps a %i detail answer to %s', async (status, code, kind) => {
      const result = service.detail('a1');

      await answer('/api/platform/accounts/a1', { code }, status);

      expect(await result).toEqual({ kind });
    });

    it('lists the organizations of an account and converts the paging numbers', async () => {
      const result = service.organizations('a1', 2);

      await answer('/api/platform/accounts/a1/organizations?page=2', {
        items: [],
        page: '2',
        pageSize: '20',
        total: '25',
      });

      expect(await result).toEqual({
        kind: 'loaded',
        value: { items: [], page: 2, total: 25 },
      });
    });

    it('maps a missing account on the organizations to not found', async () => {
      const result = service.organizations('a1', 1);

      await answer(
        '/api/platform/accounts/a1/organizations?page=1',
        { code: 'account.notFound' },
        404,
      );

      expect(await result).toEqual({ kind: 'notFound' });
    });
  });

  describe('block and unblock', () => {
    const changed = { accountId: 'a1', status: 'blocked', version: '6' };

    it('blocks with the loaded version in If-Match', async () => {
      const result = service.block('a1', '5');

      const request = await answer('/api/platform/accounts/a1/block', changed);

      expect(request.method).toBe('POST');
      expect(request.headers.get('If-Match')).toBe('5');
      expect(await result).toEqual({ kind: 'changed', account: changed });
    });

    it('unblocks with the loaded version in If-Match', async () => {
      const result = service.unblock('a1', 6);

      const request = await answer('/api/platform/accounts/a1/block', changed);

      expect(request.method).toBe('DELETE');
      expect(request.headers.get('If-Match')).toBe('6');
      expect(await result).toEqual({ kind: 'changed', account: changed });
    });

    it('reports a stale version', async () => {
      const result = service.block('a1', '5');

      await answer('/api/platform/accounts/a1/block', { code: 'account.versionMismatch' }, 412);

      expect(await result).toEqual({ kind: 'versionMismatch' });
    });

    it('reports a caller who is no longer a platform administrator', async () => {
      const result = service.block('a1', '5');

      await answer('/api/platform/accounts/a1/block', { code: 'authorization.forbidden' }, 403);

      expect(await result).toEqual({ kind: 'forbidden' });
    });

    it('reports an account that is gone', async () => {
      const result = service.unblock('a1', '5');

      await answer('/api/platform/accounts/a1/block', { code: 'account.notFound' }, 404);

      expect(await result).toEqual({ kind: 'notFound' });
    });

    it.each(['account.self', 'account.lastPlatformAdministrator'])(
      'reports %s as a failure the dialog can say',
      async (code) => {
        const result = service.block('a1', '5');

        await answer('/api/platform/accounts/a1/block', { code }, 409);

        expect(await result).toEqual({ kind: 'failed', problemCode: code });
      },
    );

    it('reports a rate limit with its countdown', async () => {
      const result = service.block('a1', '5');

      await answer('/api/platform/accounts/a1/block', { code: 'rateLimit.exceeded' }, 429, {
        'Retry-After': '30',
      });

      expect(await result).toEqual({ kind: 'rateLimited', retryAfterSeconds: 30 });
    });
  });

  describe('platform administrator', () => {
    const changed = { accountId: 'a1', isPlatformAdministrator: true, version: '6' };

    it('grants with the grant id in the body and the loaded version in If-Match', async () => {
      const result = service.grantAdministrator('a1', 'grant-1', '5');

      const request = await answer('/api/platform/accounts/a1/platform-administrator', changed);

      expect(request.method).toBe('POST');
      expect(request.headers.get('If-Match')).toBe('5');
      expect(request.body).toEqual({ grantId: 'grant-1' });
      expect(await result).toEqual({ kind: 'changed', account: changed });
    });

    it('revokes with the grant id in the body and the loaded version in If-Match', async () => {
      const result = service.revokeAdministrator('a1', 'grant-1', 6);

      const request = await answer(
        '/api/platform/accounts/a1/platform-administrator/revocation',
        changed,
      );

      expect(request.method).toBe('POST');
      expect(request.headers.get('If-Match')).toBe('6');
      expect(request.body).toEqual({ grantId: 'grant-1' });
      expect(await result).toEqual({ kind: 'changed', account: changed });
    });

    it.each(['grant.invalid', 'grant.required'])('reports %s as an expired grant', async (code) => {
      const result = service.grantAdministrator('a1', 'grant-1', '5');

      await answer('/api/platform/accounts/a1/platform-administrator', { code }, 403);

      expect(await result).toEqual({ kind: 'grantExpired' });
    });

    it('reports a caller who is no longer a platform administrator as forbidden', async () => {
      const result = service.revokeAdministrator('a1', 'grant-1', '5');

      await answer(
        '/api/platform/accounts/a1/platform-administrator/revocation',
        { code: 'authorization.forbidden' },
        403,
      );

      expect(await result).toEqual({ kind: 'forbidden' });
    });

    it('reports a stale version', async () => {
      const result = service.grantAdministrator('a1', 'grant-1', '5');

      await answer(
        '/api/platform/accounts/a1/platform-administrator',
        { code: 'account.versionMismatch' },
        412,
      );

      expect(await result).toEqual({ kind: 'versionMismatch' });
    });

    it('reports the last administrator refusal as a failure the dialog can say', async () => {
      const result = service.revokeAdministrator('a1', 'grant-1', '5');

      await answer(
        '/api/platform/accounts/a1/platform-administrator/revocation',
        { code: 'account.lastPlatformAdministrator' },
        409,
      );

      expect(await result).toEqual({
        kind: 'failed',
        problemCode: 'account.lastPlatformAdministrator',
      });
    });

    it('reports a rate limit with its countdown', async () => {
      const result = service.grantAdministrator('a1', 'grant-1', '5');

      await answer(
        '/api/platform/accounts/a1/platform-administrator',
        { code: 'rateLimit.exceeded' },
        429,
        { 'Retry-After': '45' },
      );

      expect(await result).toEqual({ kind: 'rateLimited', retryAfterSeconds: 45 });
    });
  });
});
