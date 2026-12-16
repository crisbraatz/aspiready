import { HttpClient, HttpContext, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { MatDialog } from '@angular/material/dialog';
import { provideRouter, Router } from '@angular/router';
import { afterEach, beforeEach, describe, expect, it, type MockInstance, vi } from 'vitest';

import { problemDetailsInterceptor } from '../http/problem-details-interceptor';
import { CurrentAccount } from '../session/current-account';
import { MyOrganizations } from '../session/my-organizations';
import { authenticationRedirectInterceptor } from './authentication-redirect-interceptor';
import { skipAuthenticationRedirect } from './skip-authentication-redirect';

describe('authenticationRedirectInterceptor', () => {
  let http: HttpClient;
  let controller: HttpTestingController;
  let router: Router;
  let navigate: MockInstance<Router['navigate']>;
  let closeAll: MockInstance<MatDialog['closeAll']>;
  let clearAccount: MockInstance<CurrentAccount['clear']>;
  let clearOrganizations: MockInstance<MyOrganizations['clear']>;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(
          withInterceptors([problemDetailsInterceptor, authenticationRedirectInterceptor]),
        ),
        provideHttpClientTesting(),
      ],
    });
    http = TestBed.inject(HttpClient);
    controller = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
    navigate = vi.spyOn(router, 'navigate').mockResolvedValue(true);
    closeAll = vi.spyOn(TestBed.inject(MatDialog), 'closeAll');
    clearAccount = vi.spyOn(TestBed.inject(CurrentAccount), 'clear');
    clearOrganizations = vi.spyOn(TestBed.inject(MyOrganizations), 'clear');
  });

  afterEach(() => {
    controller.verify();
  });

  function fail(
    url: string,
    status: number,
    body: object,
    context: HttpContext = new HttpContext(),
  ): void {
    http.get(url, { context }).subscribe({ error: () => undefined });
    controller.expectOne(url).flush(body, { status, statusText: 'Error' });
  }

  function currentUrl(url: string): void {
    vi.spyOn(router, 'url', 'get').mockReturnValue(url);
  }

  it('sends an expired session on an account call to sign-in with the current URL', async () => {
    currentUrl('/account/security');

    fail('/api/account/sessions', 401, { code: 'authentication.required' });

    await vi.waitFor(() => {
      expect(navigate).toHaveBeenCalledExactlyOnceWith(['/sign-in'], {
        queryParams: { returnUrl: '/account/security' },
      });
    });
  });

  it('forgets the cached account and organizations before navigating', async () => {
    currentUrl('/account/security');

    fail('/api/account/sessions', 401, { code: 'authentication.required' });

    await vi.waitFor(() => {
      expect(navigate).toHaveBeenCalledOnce();
    });
    expect(clearAccount).toHaveBeenCalledOnce();
    expect(clearOrganizations).toHaveBeenCalledOnce();
    expect(clearAccount.mock.invocationCallOrder[0]).toBeLessThan(
      navigate.mock.invocationCallOrder[0],
    );
  });

  it('closes the dialogs before navigating', async () => {
    currentUrl('/account/security');

    fail('/api/account/sessions', 401, { code: 'authentication.required' });

    await vi.waitFor(() => {
      expect(navigate).toHaveBeenCalledOnce();
    });
    expect(closeAll.mock.invocationCallOrder[0]).toBeLessThan(navigate.mock.invocationCallOrder[0]);
  });

  it.each(['/api/organizations', '/api/organizations/0193/name', '/api/platform/organizations'])(
    'also reacts to a 401 from %s',
    async (url) => {
      currentUrl('/organizations');

      fail(url, 401, { code: 'authentication.required' });

      await vi.waitFor(() => {
        expect(navigate).toHaveBeenCalledExactlyOnceWith(['/sign-in'], {
          queryParams: { returnUrl: '/organizations' },
        });
      });
    },
  );

  it('closes the open dialogs when the session expires', async () => {
    currentUrl('/account/security');

    fail('/api/account/totp/enrollment', 401, { code: 'authentication.required' });

    await vi.waitFor(() => {
      expect(closeAll).toHaveBeenCalledOnce();
    });
  });

  it('also reacts to a 401 from sign-out', async () => {
    currentUrl('/account/security');

    fail('/api/auth/sign-out', 401, { code: 'authentication.required' });

    await vi.waitFor(() => {
      expect(navigate).toHaveBeenCalledOnce();
    });
  });

  it('leaves the error for the caller', async () => {
    currentUrl('/account/security');
    const result = new Promise<unknown>((resolve) => {
      http.get('/api/account/security').subscribe({ error: resolve });
    });
    controller
      .expectOne('/api/account/security')
      .flush({ code: 'authentication.required' }, { status: 401, statusText: 'Unauthorized' });

    expect(await result).toMatchObject({ status: 401, code: 'authentication.required' });
  });

  it('does not add a return URL that is not a local path', async () => {
    currentUrl('');

    fail('/api/account/sessions', 401, { code: 'authentication.required' });

    await vi.waitFor(() => {
      expect(navigate).toHaveBeenCalledExactlyOnceWith(['/sign-in'], { queryParams: {} });
    });
  });

  it('stays quiet on the sign-in pages', () => {
    currentUrl('/sign-in/code?returnUrl=%2Faccount%2Fsecurity');

    fail('/api/account/sessions', 401, { code: 'authentication.required' });

    expect(navigate).not.toHaveBeenCalled();
    expect(closeAll).not.toHaveBeenCalled();
  });

  it('stays quiet when the caller opted out', () => {
    currentUrl('/account/security');

    fail(
      '/api/account/security',
      401,
      { code: 'authentication.required' },
      new HttpContext().set(skipAuthenticationRedirect, true),
    );

    expect(navigate).not.toHaveBeenCalled();
  });

  it.each([
    ['/api/auth/sign-in', 401, { code: 'authentication.required' }],
    ['/api/invitations/current', 401, { code: 'authentication.required' }],
    ['/api/account/sessions', 403, { code: 'authentication.required' }],
    ['/api/account/sessions', 401, { code: 'problem.generic' }],
    ['/api/account/sessions', 500, { code: 'authentication.required' }],
  ])('ignores %s answering %i with %j', (url, status, body) => {
    currentUrl('/account/security');

    fail(url, status, body);

    expect(navigate).not.toHaveBeenCalled();
  });
});
