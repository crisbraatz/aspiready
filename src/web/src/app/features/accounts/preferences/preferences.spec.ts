import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';

import { problemDetailsInterceptor } from '../../../core/http/problem-details-interceptor';
import { Preferences } from './preferences';

describe('Preferences', () => {
  let controller: HttpTestingController;
  let service: Preferences;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([problemDetailsInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    controller = TestBed.inject(HttpTestingController);
    service = TestBed.inject(Preferences);
  });

  afterEach(() => {
    controller.verify();
  });

  it('sends the language', async () => {
    const changing = service.changeLanguage('pt-BR');
    const request = controller.expectOne('/api/account/language');
    request.flush(null, { status: 204, statusText: 'No Content' });

    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toEqual({ language: 'pt-BR' });
    expect(await changing).toEqual({ kind: 'saved' });
  });

  it('sends the appearance', async () => {
    const changing = service.changeAppearance('Dark');
    const request = controller.expectOne('/api/account/appearance');
    request.flush(null, { status: 204, statusText: 'No Content' });

    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toEqual({ appearance: 'Dark' });
    expect(await changing).toEqual({ kind: 'saved' });
  });

  it('reports the problem code of a rejected language', async () => {
    const changing = service.changeLanguage('es');
    controller.expectOne('/api/account/language').flush(
      { status: 400, code: 'account.language.unsupported' },
      {
        status: 400,
        statusText: 'Bad Request',
        headers: { 'Content-Type': 'application/problem+json' },
      },
    );

    expect(await changing).toEqual({ kind: 'failed', problemCode: 'account.language.unsupported' });
  });

  it('reports a rate limit with the wait', async () => {
    const changing = service.changeAppearance('Light');
    controller.expectOne('/api/account/appearance').flush(
      { status: 429, code: 'rateLimit.exceeded' },
      {
        status: 429,
        statusText: 'Too Many Requests',
        headers: { 'Content-Type': 'application/problem+json', 'Retry-After': '30' },
      },
    );

    expect(await changing).toEqual({ kind: 'rateLimited', retryAfterSeconds: 30 });
  });
});
