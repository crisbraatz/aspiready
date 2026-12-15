import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';

import { problemDetailsInterceptor } from '../../../core/http/problem-details-interceptor';
import { EmailChange } from './email-change';

const timing = { resendAvailableAt: '2026-12-14T10:01:00Z', expiresAt: '2026-12-14T10:15:00Z' };

describe('EmailChange', () => {
  let controller: HttpTestingController;
  let service: EmailChange;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([problemDetailsInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    controller = TestBed.inject(HttpTestingController);
    service = TestBed.inject(EmailChange);
  });

  afterEach(() => {
    controller.verify();
  });

  function problem(
    code: string,
    status: number,
    extra: { errors?: Record<string, string[]>; retryAfter?: string } = {},
  ): {
    body: object;
    options: { status: number; statusText: string; headers: Record<string, string> };
  } {
    return {
      body: { code, status, errors: extra.errors },
      options: {
        status,
        statusText: 'Error',
        headers: extra.retryAfter === undefined ? {} : { 'Retry-After': extra.retryAfter },
      },
    };
  }

  describe('request', () => {
    it('sends the grant and the address and reads the timing', async () => {
      const requesting = service.request('grant-1', 'new@example.test');
      const call = controller.expectOne('/api/account/email-change');
      call.flush(timing, { status: 202, statusText: 'Accepted' });

      expect(call.request.method).toBe('POST');
      expect(call.request.body).toEqual({ grantId: 'grant-1', email: 'new@example.test' });
      expect(await requesting).toEqual({
        kind: 'requested',
        resendAvailableAt: new Date('2026-12-14T10:01:00Z'),
        expiresAt: new Date('2026-12-14T10:15:00Z'),
      });
    });

    it.each(['emailChange.email.format', 'emailChange.sameAddress'] as const)(
      'reports %s as an address problem',
      async (code) => {
        const requesting = service.request('grant-1', 'bad');
        const { body, options } = problem(code, 400, { errors: { email: [code] } });
        controller.expectOne('/api/account/email-change').flush(body, options);

        expect(await requesting).toEqual({ kind: 'addressRejected', problemCode: code });
      },
    );

    it.each(['grant.invalid', 'grant.required'])('reports %s as an expired grant', async (code) => {
      const requesting = service.request('grant-1', 'new@example.test');
      const { body, options } = problem(code, 403);
      controller.expectOne('/api/account/email-change').flush(body, options);

      expect(await requesting).toEqual({ kind: 'expired' });
    });

    it('reports a rate limit with the seconds to wait', async () => {
      const requesting = service.request('grant-1', 'new@example.test');
      const { body, options } = problem('rateLimit.exceeded', 429, { retryAfter: '90' });
      controller.expectOne('/api/account/email-change').flush(body, options);

      expect(await requesting).toEqual({ kind: 'rateLimited', retryAfterSeconds: 90 });
    });

    it('reports any other failure', async () => {
      const requesting = service.request('grant-1', 'new@example.test');
      const { body, options } = problem('rateLimit.unavailable', 503);
      controller.expectOne('/api/account/email-change').flush(body, options);

      expect(await requesting).toEqual({ kind: 'failed', problemCode: 'rateLimit.unavailable' });
    });
  });

  describe('resend', () => {
    it('reads the new timing', async () => {
      const resending = service.resend();
      const call = controller.expectOne('/api/account/email-change/resend');
      call.flush(timing, { status: 202, statusText: 'Accepted' });

      expect(call.request.method).toBe('POST');
      expect(await resending).toMatchObject({ kind: 'sent' });
    });

    it('reports that nothing is pending', async () => {
      const resending = service.resend();
      const { body, options } = problem('emailChange.notPending', 400);
      controller.expectOne('/api/account/email-change/resend').flush(body, options);

      expect(await resending).toEqual({ kind: 'notPending' });
    });

    it('reports the rate limit of a resend that came too soon', async () => {
      const resending = service.resend();
      const { body, options } = problem('rateLimit.exceeded', 429, { retryAfter: '40' });
      controller.expectOne('/api/account/email-change/resend').flush(body, options);

      expect(await resending).toEqual({ kind: 'rateLimited', retryAfterSeconds: 40 });
    });
  });

  describe('confirm', () => {
    it('sends the code', async () => {
      const confirming = service.confirm('042917');
      const call = controller.expectOne('/api/account/email-change/confirmation');
      call.flush(null, { status: 204, statusText: 'No Content' });

      expect(call.request.body).toEqual({ code: '042917' });
      expect(await confirming).toEqual({ kind: 'changed' });
    });

    it('reports a code that did not work', async () => {
      const confirming = service.confirm('111111');
      const { body, options } = problem('emailChange.codeInvalid', 400);
      controller.expectOne('/api/account/email-change/confirmation').flush(body, options);

      expect(await confirming).toEqual({ kind: 'codeInvalid' });
    });

    it('reports an address that is no longer available', async () => {
      const confirming = service.confirm('042917');
      const { body, options } = problem('emailChange.unavailable', 409);
      controller.expectOne('/api/account/email-change/confirmation').flush(body, options);

      expect(await confirming).toEqual({ kind: 'unavailable' });
    });

    it('reports a rate limit', async () => {
      const confirming = service.confirm('042917');
      const { body, options } = problem('rateLimit.exceeded', 429);
      controller.expectOne('/api/account/email-change/confirmation').flush(body, options);

      expect(await confirming).toEqual({ kind: 'rateLimited', retryAfterSeconds: null });
    });
  });

  describe('cancel', () => {
    it('deletes the pending change', async () => {
      const cancelling = service.cancel();
      const call = controller.expectOne('/api/account/email-change');
      call.flush(null, { status: 204, statusText: 'No Content' });
      await cancelling;

      expect(call.request.method).toBe('DELETE');
    });

    it('never fails', async () => {
      const cancelling = service.cancel();
      controller
        .expectOne('/api/account/email-change')
        .flush(null, { status: 500, statusText: 'Error' });

      await expect(cancelling).resolves.toBeUndefined();
    });
  });
});
