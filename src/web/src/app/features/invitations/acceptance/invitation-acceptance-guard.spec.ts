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

import { invitationNameGuard, invitationSummaryGuard } from './invitation-acceptance-guard';
import { InvitationAcceptance } from './invitation-acceptance';

describe('invitation acceptance guards', () => {
  function setUp(summaryKnown: boolean, name: string): Router {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        {
          provide: InvitationAcceptance,
          useValue: {
            ensureSummary: vi.fn(() => Promise.resolve(summaryKnown)),
            name: signal(name),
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
});
