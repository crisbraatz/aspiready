import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

import { problemDetailsInterceptor } from '../../core/http/problem-details-interceptor';
import { SignedInDestination } from '../../core/navigation/signed-in-destination';
import { landingGuard } from './landing-guard';

@Component({ template: '' })
class EmptyPage {}

describe('landingGuard', () => {
  const resolve = vi.fn<() => Promise<string>>();
  let controller: HttpTestingController;
  let router: Router;

  beforeEach(() => {
    resolve.mockReset();
    resolve.mockResolvedValue('/organizations/0193-a');
    TestBed.configureTestingModule({
      providers: [
        provideRouter([
          { path: '', pathMatch: 'full', canActivate: [landingGuard], component: EmptyPage },
          { path: 'organizations/:organizationId', component: EmptyPage },
        ]),
        provideHttpClient(withInterceptors([problemDetailsInterceptor])),
        provideHttpClientTesting(),
        { provide: SignedInDestination, useValue: { resolve } },
      ],
    });
    controller = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
  });

  afterEach(() => {
    controller.verify();
  });

  async function visitLanding(status: number, body: object): Promise<string> {
    const navigation = router.navigateByUrl('/');
    const request = await vi.waitFor(() => controller.expectOne('/api/account/security'));
    request.flush(body, { status, statusText: 'Status' });
    await navigation;

    return router.url;
  }

  it('sends a signed-in visitor to their destination', async () => {
    expect(await visitLanding(200, { name: 'Ana' })).toBe('/organizations/0193-a');
    expect(resolve).toHaveBeenCalledOnce();
  });

  it('shows the landing to a visitor without a session', async () => {
    expect(await visitLanding(401, { code: 'authentication.required' })).toBe('/');
    expect(resolve).not.toHaveBeenCalled();
  });

  it('shows the landing when the session check fails for another reason', async () => {
    expect(await visitLanding(503, { code: 'rateLimit.unavailable' })).toBe('/');
    expect(resolve).not.toHaveBeenCalled();
  });

  it('shows the landing when the destination cannot be resolved', async () => {
    resolve.mockRejectedValue(new Error('offline'));

    expect(await visitLanding(200, { name: 'Ana' })).toBe('/');
  });
});
