import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';

import { problemDetailsInterceptor } from '../../../core/http/problem-details-interceptor';
import { RecoveryKeyManagement } from './recovery-key-management';

describe('RecoveryKeyManagement', () => {
  let controller: HttpTestingController;
  let management: RecoveryKeyManagement;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([problemDetailsInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    controller = TestBed.inject(HttpTestingController);
    management = TestBed.inject(RecoveryKeyManagement);
  });

  afterEach(() => {
    controller.verify();
  });

  function answer(url: string, body: object | null, status: number): void {
    controller.expectOne(url).flush(body, { status, statusText: 'Status' });
  }

  describe('regenerate', () => {
    const url = '/api/account/recovery-key';

    it('sends the grant and returns the new key', async () => {
      const result = management.regenerate('grant-1');
      const request = controller.expectOne(url);
      request.flush({ recoveryKey: 'AAAA-BBBB' });

      expect(request.request.body).toEqual({ grantId: 'grant-1' });
      expect(await result).toEqual({ kind: 'created', recoveryKey: 'AAAA-BBBB' });
    });

    it.each(['grant.invalid', 'grant.required'])('reports %s as an expired grant', async (code) => {
      const result = management.regenerate('grant-1');
      answer(url, { code }, 403);

      expect(await result).toEqual({ kind: 'expired' });
    });

    it('reports any other problem with its code', async () => {
      const result = management.regenerate('grant-1');
      answer(url, { code: 'rateLimit.unavailable' }, 503);

      expect(await result).toEqual({ kind: 'failed', problemCode: 'rateLimit.unavailable' });
    });
  });

  describe('acknowledge', () => {
    const url = '/api/account/recovery-key/acknowledgment';

    it('stores the acknowledgment', async () => {
      const result = management.acknowledge();
      answer(url, null, 204);

      expect(await result).toEqual({ kind: 'saved' });
    });

    it('reports the problem when it cannot be stored', async () => {
      const result = management.acknowledge();
      answer(url, { code: 'authentication.required' }, 401);

      expect(await result).toEqual({ kind: 'failed', problemCode: 'authentication.required' });
    });
  });
});
