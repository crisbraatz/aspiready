import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';

import { problemDetailsInterceptor } from '../../../core/http/problem-details-interceptor';
import { AccountDeletion } from './account-deletion';

describe('AccountDeletion', () => {
  let controller: HttpTestingController;
  let service: AccountDeletion;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([problemDetailsInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    controller = TestBed.inject(HttpTestingController);
    service = TestBed.inject(AccountDeletion);
  });

  afterEach(() => {
    controller.verify();
  });

  function problem(
    code: string,
    status: number,
    retryAfter?: string,
  ): {
    body: object;
    options: { status: number; statusText: string; headers: Record<string, string> };
  } {
    return {
      body: { code, status },
      options: {
        status,
        statusText: 'Error',
        headers: retryAfter === undefined ? {} : { 'Retry-After': retryAfter },
      },
    };
  }

  describe('blockers', () => {
    it('reads the blockers of the account', async () => {
      const loading = service.blockers();
      controller.expectOne('/api/account/deletion').flush({
        blockers: [
          {
            kind: 'platformAdministrator',
            organizationId: null,
            organizationName: null,
            organizationStatus: null,
          },
          {
            kind: 'organizationAdministrator',
            organizationId: 'o1',
            organizationName: 'Acme',
            organizationStatus: 'suspended',
          },
        ],
      });

      expect(await loading).toEqual({
        kind: 'loaded',
        blockers: [
          {
            kind: 'platformAdministrator',
            organizationId: null,
            organizationName: null,
            organizationStatus: null,
          },
          {
            kind: 'organizationAdministrator',
            organizationId: 'o1',
            organizationName: 'Acme',
            organizationStatus: 'suspended',
          },
        ],
      });
    });

    it('reports a failed load', async () => {
      const loading = service.blockers();
      controller.expectOne('/api/account/deletion').flush(null, { status: 500, statusText: 'x' });

      expect(await loading).toEqual({ kind: 'failed' });
    });
  });

  describe('delete', () => {
    it('sends the grant and the typed e-mail', async () => {
      const deleting = service.delete('grant-1', 'ana@example.test');
      const call = controller.expectOne('/api/account');
      call.flush(null, { status: 204, statusText: 'No Content' });

      expect(call.request.method).toBe('DELETE');
      expect(call.request.body).toEqual({ grantId: 'grant-1', email: 'ana@example.test' });
      expect(await deleting).toEqual({ kind: 'deleted' });
    });

    it('reports blockers found at the moment of the deletion', async () => {
      const deleting = service.delete('grant-1', 'ana@example.test');
      const { body, options } = problem('account.deletion.blocked', 409);
      controller.expectOne('/api/account').flush(body, options);

      expect(await deleting).toEqual({ kind: 'blocked' });
    });

    it('reports a typed e-mail that does not match', async () => {
      const deleting = service.delete('grant-1', 'other@example.test');
      const { body, options } = problem('account.deletion.emailMismatch', 400);
      controller.expectOne('/api/account').flush(body, options);

      expect(await deleting).toEqual({ kind: 'emailMismatch' });
    });

    it.each(['grant.invalid', 'grant.required'])('reports %s as an expired grant', async (code) => {
      const deleting = service.delete('grant-1', 'ana@example.test');
      const { body, options } = problem(code, 403);
      controller.expectOne('/api/account').flush(body, options);

      expect(await deleting).toEqual({ kind: 'expired' });
    });

    it('reports a rate limit with the seconds to wait', async () => {
      const deleting = service.delete('grant-1', 'ana@example.test');
      const { body, options } = problem('rateLimit.exceeded', 429, '90');
      controller.expectOne('/api/account').flush(body, options);

      expect(await deleting).toEqual({ kind: 'rateLimited', retryAfterSeconds: 90 });
    });

    it('reports any other failure', async () => {
      const deleting = service.delete('grant-1', 'ana@example.test');
      const { body, options } = problem('rateLimit.unavailable', 503);
      controller.expectOne('/api/account').flush(body, options);

      expect(await deleting).toEqual({ kind: 'failed', problemCode: 'rateLimit.unavailable' });
    });
  });
});
