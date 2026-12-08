import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import {
  ActivatedRouteSnapshot,
  provideRouter,
  Router,
  RouterStateSnapshot,
  UrlTree,
} from '@angular/router';
import { describe, expect, it, vi } from 'vitest';

import {
  invitationExistingAccountGuard,
  invitationNameGuard,
  invitationNewAccountGuard,
  invitationSummaryGuard,
} from './invitation-acceptance-guard';
import { InvitationAcceptance } from './invitation-acceptance';

describe('invitation acceptance guards', () => {
  function setUp(summaryKnown: boolean, name: string, existingAccount = false): Router {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        {
          provide: InvitationAcceptance,
          useValue: {
            ensureSummary: vi.fn(() => Promise.resolve(summaryKnown)),
            name: signal(name),
            existingAccount: signal(existingAccount),
          },
        },
      ],
    });

    return TestBed.inject(Router);
  }

  function snapshots(): [ActivatedRouteSnapshot, RouterStateSnapshot] {
    const { snapshot } = TestBed.inject(Router).routerState;

    return [snapshot.root, snapshot];
  }

  it('lets the invitation summary through when the invitation is valid', async () => {
    setUp(true, '');

    const result = await TestBed.runInInjectionContext(() =>
      invitationSummaryGuard(...snapshots()),
    );

    expect(result).toBe(true);
  });

  it('sends an invalid invitation back to the entry page', async () => {
    const router = setUp(false, '');

    const result = await TestBed.runInInjectionContext(() =>
      invitationSummaryGuard(...snapshots()),
    );

    expect(router.serializeUrl(result as UrlTree)).toBe('/invitation');
  });

  it('lets the passkey step through once a name is known', () => {
    setUp(true, 'Ana');

    expect(TestBed.runInInjectionContext(() => invitationNameGuard(...snapshots()))).toBe(true);
  });

  it('sends the passkey step back to the name step without a name', () => {
    const router = setUp(true, '');

    const result = TestBed.runInInjectionContext(() => invitationNameGuard(...snapshots()));

    expect(router.serializeUrl(result as UrlTree)).toBe('/invitation/name');
  });

  it('lets a new account into the name step', async () => {
    setUp(true, '', false);

    const result = await TestBed.runInInjectionContext(() =>
      invitationNewAccountGuard(...snapshots()),
    );

    expect(result).toBe(true);
  });

  it('sends an existing account from the name step to the join step', async () => {
    const router = setUp(true, '', true);

    const result = await TestBed.runInInjectionContext(() =>
      invitationNewAccountGuard(...snapshots()),
    );

    expect(router.serializeUrl(result as UrlTree)).toBe('/invitation/join');
  });

  it('lets an existing account into the join step', async () => {
    setUp(true, '', true);

    const result = await TestBed.runInInjectionContext(() =>
      invitationExistingAccountGuard(...snapshots()),
    );

    expect(result).toBe(true);
  });

  it('sends a new account from the join step to the name step', async () => {
    const router = setUp(true, '', false);

    const result = await TestBed.runInInjectionContext(() =>
      invitationExistingAccountGuard(...snapshots()),
    );

    expect(router.serializeUrl(result as UrlTree)).toBe('/invitation/name');
  });
});
