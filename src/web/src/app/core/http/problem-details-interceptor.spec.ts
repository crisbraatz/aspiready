import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';

import { ProblemDetailsError } from './problem-details-error';
import { problemDetailsInterceptor } from './problem-details-interceptor';
import { problemMessages } from './problem-messages';

describe('problemDetailsInterceptor', () => {
  let http: HttpClient;
  let controller: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([problemDetailsInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    http = TestBed.inject(HttpClient);
    controller = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    controller.verify();
  });

  function failWith(
    body: string | object,
    status: number,
    headers: Record<string, string> = {},
  ): Promise<ProblemDetailsError> {
    const result = new Promise<ProblemDetailsError>((resolve, reject) => {
      http.get('/api/test').subscribe({
        next: () => {
          reject(new Error('expected failure'));
        },
        error: (error: unknown) => {
          resolve(error as ProblemDetailsError);
        },
      });
    });
    controller.expectOne('/api/test').flush(body, { status, statusText: 'Error', headers });
    return result;
  }

  it('maps a ProblemDetails body to a typed error with its code', async () => {
    const error = await failWith({ status: 410, code: 'invitation.expired' }, 410);

    expect(error).toBeInstanceOf(ProblemDetailsError);
    expect(error.status).toBe(410);
    expect(error.code).toBe('invitation.expired');
    expect(error.message).toBe(problemMessages['invitation.expired']);
    expect(error.fieldErrors).toEqual({});
    expect(error.retryAfterSeconds).toBeNull();
  });

  it('maps field errors and normalizes their codes', async () => {
    const error = await failWith(
      {
        code: 'problem.generic',
        errors: { name: ['account.name.tooLong', 'something.unknown'] },
      },
      400,
    );

    expect(error.fieldErrors).toEqual({ name: ['account.name.tooLong', 'problem.generic'] });
  });

  it('reads Retry-After seconds', async () => {
    const error = await failWith({ code: 'rateLimit.exceeded' }, 429, { 'Retry-After': '120' });

    expect(error.code).toBe('rateLimit.exceeded');
    expect(error.retryAfterSeconds).toBe(120);
  });

  it('reads attemptsRemaining from the ProblemDetails extension', async () => {
    const error = await failWith({ code: 'totp.codeInvalid', attemptsRemaining: 3 }, 400);

    expect(error.code).toBe('totp.codeInvalid');
    expect(error.attemptsRemaining).toBe(3);
  });

  it.each([-1, 2.5, '3'])('ignores attemptsRemaining %j', async (value) => {
    const error = await failWith({ code: 'totp.codeInvalid', attemptsRemaining: value }, 400);

    expect(error.attemptsRemaining).toBeNull();
  });

  it('leaves attemptsRemaining empty when the response has none', async () => {
    const error = await failWith({ code: 'signIn.failed' }, 400);

    expect(error.attemptsRemaining).toBeNull();
  });

  it('ignores an invalid Retry-After value', async () => {
    const error = await failWith({ code: 'rateLimit.exceeded' }, 429, { 'Retry-After': 'soon' });

    expect(error.retryAfterSeconds).toBeNull();
  });

  it('keeps the general rate-limit code and its wait', async () => {
    const error = await failWith({ status: 429, code: 'rateLimit.general' }, 429, {
      'Retry-After': '42',
    });

    expect(error.code).toBe('rateLimit.general');
    expect(error.retryAfterSeconds).toBe(42);
    expect(error.message).toBe(problemMessages['rateLimit.general']);
  });

  it('maps an unknown code to problem.generic', async () => {
    const error = await failWith({ code: 'made.up' }, 400);

    expect(error.code).toBe('problem.generic');
    expect(error.message).toBe(problemMessages['problem.generic']);
  });

  it('maps a body that is not ProblemDetails to problem.generic', async () => {
    const error = await failWith('<html>Bad gateway</html>', 502);

    expect(error.status).toBe(502);
    expect(error.code).toBe('problem.generic');
  });

  it('lets successful responses through', async () => {
    const result = new Promise<unknown>((resolve) => {
      http.get('/api/test').subscribe(resolve);
    });
    controller.expectOne('/api/test').flush({ ok: true });

    expect(await result).toEqual({ ok: true });
  });
});
