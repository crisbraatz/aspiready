import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';

import { GeneralRateLimit } from './general-rate-limit';
import { generalRateLimitInterceptor } from './general-rate-limit-interceptor';

describe('generalRateLimitInterceptor', () => {
  let http: HttpClient;
  let controller: HttpTestingController;
  let limit: GeneralRateLimit;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([generalRateLimitInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    http = TestBed.inject(HttpClient);
    controller = TestBed.inject(HttpTestingController);
    limit = TestBed.inject(GeneralRateLimit);
  });

  afterEach(() => {
    controller.verify();
  });

  function fail(
    body: object | string,
    status: number,
    headers: Record<string, string> = {},
  ): Promise<unknown> {
    const result = new Promise<unknown>((resolve) => {
      http.get('/api/test').subscribe({
        next: () => {
          resolve(null);
        },
        error: (error: unknown) => {
          resolve(error);
        },
      });
    });
    controller.expectOne('/api/test').flush(body, { status, statusText: 'Error', headers });

    return result;
  }

  it('reports the wait of a general rate limit', async () => {
    await fail({ status: 429, code: 'rateLimit.general' }, 429, { 'Retry-After': '42' });

    expect(limit.wait()?.seconds).toBe(42);
  });

  it('waits a minute when the header is missing', async () => {
    await fail({ status: 429, code: 'rateLimit.general' }, 429);

    expect(limit.wait()?.seconds).toBe(60);
  });

  it('ignores the rate limits of a single action', async () => {
    await fail({ status: 429, code: 'rateLimit.exceeded' }, 429, { 'Retry-After': '30' });

    expect(limit.wait()).toBeNull();
  });

  it('ignores the same code on another status', async () => {
    await fail({ status: 503, code: 'rateLimit.general' }, 503);

    expect(limit.wait()).toBeNull();
  });

  it('ignores a rate limit without a problem body', async () => {
    await fail('slow down', 429);

    expect(limit.wait()).toBeNull();
  });

  it('passes the error on to the caller', async () => {
    const error = await fail({ status: 429, code: 'rateLimit.general' }, 429);

    expect(error).toMatchObject({ status: 429 });
  });

  it('does not send the request again', async () => {
    await fail({ status: 429, code: 'rateLimit.general' }, 429, { 'Retry-After': '1' });

    controller.expectNone('/api/test');
  });
});
