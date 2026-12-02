import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

import { problemDetailsInterceptor } from '../http/problem-details-interceptor';
import { signedInGuard } from './signed-in-guard';

@Component({ template: '' })
class EmptyPage {}

describe('signedInGuard', () => {
  let controller: HttpTestingController;
  let router: Router;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([
          { path: 'account/security', canActivate: [signedInGuard], component: EmptyPage },
          { path: 'sign-in', component: EmptyPage },
        ]),
        provideHttpClient(withInterceptors([problemDetailsInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    controller = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
  });

  afterEach(() => {
    controller.verify();
  });

  async function visit(url: string, status: number, body: object): Promise<string> {
    const navigation = router.navigateByUrl(url);
    const request = await vi.waitFor(() => controller.expectOne('/api/account/security'));
    request.flush(body, { status, statusText: 'Status' });
    await navigation;

    return router.url;
  }

  it('lets a signed-in account through', async () => {
    expect(await visit('/account/security', 200, { name: 'Ana' })).toBe('/account/security');
  });

  it('sends a visitor without a session to sign-in and back to where they were going', async () => {
    const url = await visit('/account/security', 401, { code: 'authentication.required' });

    expect(url).toBe('/sign-in?returnUrl=%2Faccount%2Fsecurity');
  });

  it('keeps the query of the target in the return URL', async () => {
    const url = await visit('/account/security?tab=sessions', 401, {
      code: 'authentication.required',
    });

    expect(url).toBe('/sign-in?returnUrl=%2Faccount%2Fsecurity%3Ftab%3Dsessions');
  });

  it('lets the page show its own failure when the check fails for another reason', async () => {
    const url = await visit('/account/security', 503, { code: 'rateLimit.unavailable' });

    expect(url).toBe('/account/security');
  });
});
