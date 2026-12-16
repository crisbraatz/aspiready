import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

import { problemDetailsInterceptor } from '../http/problem-details-interceptor';
import { CurrentAccount } from '../session/current-account';
import { MyOrganizations } from '../session/my-organizations';
import { SignOut } from './sign-out';
import { withInterceptors } from '@angular/common/http';

describe('SignOut', () => {
  const clearAccount = vi.fn();
  const clearOrganizations = vi.fn();
  let controller: HttpTestingController;
  let service: SignOut;
  let navigate: ReturnType<typeof vi.spyOn>;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(withInterceptors([problemDetailsInterceptor])),
        provideHttpClientTesting(),
        { provide: CurrentAccount, useValue: { clear: clearAccount } },
        { provide: MyOrganizations, useValue: { clear: clearOrganizations } },
      ],
    });
    service = TestBed.inject(SignOut);
    controller = TestBed.inject(HttpTestingController);
    navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
  });

  afterEach(() => {
    controller.verify();
    vi.clearAllMocks();
  });

  it('ends the session, forgets the account and opens the sign-in page', async () => {
    const running = service.run();
    expect(service.pending()).toBe(true);
    controller
      .expectOne('/api/auth/sign-out')
      .flush(null, { status: 204, statusText: 'No Content' });

    expect(await running).toEqual({ kind: 'signedOut' });
    expect(clearAccount).toHaveBeenCalledOnce();
    expect(clearOrganizations).toHaveBeenCalledOnce();
    expect(navigate).toHaveBeenCalledExactlyOnceWith(['/sign-in']);
    expect(service.pending()).toBe(false);
  });

  it('stays on the page and keeps the account when signing out fails', async () => {
    const running = service.run();
    controller
      .expectOne('/api/auth/sign-out')
      .flush({ code: 'problem.generic' }, { status: 500, statusText: 'Error' });

    expect(await running).toEqual({ kind: 'failed', problemCode: 'problem.generic' });
    expect(clearAccount).not.toHaveBeenCalled();
    expect(navigate).not.toHaveBeenCalled();
    expect(service.pending()).toBe(false);
  });
});
