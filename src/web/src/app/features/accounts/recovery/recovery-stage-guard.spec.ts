import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import {
  ActivatedRouteSnapshot,
  CanActivateFn,
  provideRouter,
  Router,
  RouterStateSnapshot,
  UrlTree,
} from '@angular/router';
import { describe, expect, it, vi } from 'vitest';

import { Recovery, StateOutcome } from './recovery';
import { recoveryStageGuard, recoveryTotpGuard } from './recovery-stage-guard';

describe('recovery guards', () => {
  function setUp(
    stage: StateOutcome,
    session: { passkeyRegistered?: boolean; totpRequired?: boolean } = {},
  ): Router {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        {
          provide: Recovery,
          useValue: {
            ensureStage: vi.fn(() => Promise.resolve(stage)),
            passkeyRegistered: signal(session.passkeyRegistered ?? false),
            totpRequired: signal(session.totpRequired ?? false),
          },
        },
      ],
    });

    return TestBed.inject(Router);
  }

  function run(guard: CanActivateFn): Promise<boolean | UrlTree> {
    const { snapshot } = TestBed.inject(Router).routerState;
    const route: ActivatedRouteSnapshot = snapshot.root;
    const state: RouterStateSnapshot = snapshot;

    return TestBed.runInInjectionContext(() => guard(route, state)) as Promise<boolean | UrlTree>;
  }

  async function destination(router: Router, guard: CanActivateFn): Promise<string> {
    return router.serializeUrl((await run(guard)) as UrlTree);
  }

  it('lets the proof page through in the proof stage', async () => {
    setUp('proof');

    expect(await run(recoveryStageGuard('proof'))).toBe(true);
  });

  it('lets the session pages through in the session stage', async () => {
    setUp('session');

    expect(await run(recoveryStageGuard('session'))).toBe(true);
  });

  it('sends the session pages back to the proof page in the proof stage', async () => {
    const router = setUp('proof');

    expect(await destination(router, recoveryStageGuard('session'))).toBe('/recovery/proof');
  });

  it('sends the proof page to the new passkey step in the session stage', async () => {
    const router = setUp('session');

    expect(await destination(router, recoveryStageGuard('proof'))).toBe(
      '/recovery/session/passkey',
    );
  });

  it.each<StateOutcome>(['invalid', 'rateLimited', 'unavailable', 'error'])(
    'sends a %s recovery back to the e-mail page',
    async (stage) => {
      const router = setUp(stage);

      expect(await destination(router, recoveryStageGuard('proof'))).toBe('/recovery');
      expect(await destination(router, recoveryTotpGuard)).toBe('/recovery');
    },
  );

  it('lets the authenticator step through once the passkey exists and the account needs it', async () => {
    setUp('session', { passkeyRegistered: true, totpRequired: true });

    expect(await run(recoveryTotpGuard)).toBe(true);
  });

  it('sends the authenticator step back to the passkey step before the passkey exists', async () => {
    const router = setUp('session', { passkeyRegistered: false, totpRequired: true });

    expect(await destination(router, recoveryTotpGuard)).toBe('/recovery/session/passkey');
  });

  it('sends the authenticator step back to the passkey step when the account has no TOTP', async () => {
    const router = setUp('session', { passkeyRegistered: true, totpRequired: false });

    expect(await destination(router, recoveryTotpGuard)).toBe('/recovery/session/passkey');
  });

  it('sends the authenticator step to the proof page in the proof stage', async () => {
    const router = setUp('proof');

    expect(await destination(router, recoveryTotpGuard)).toBe('/recovery/proof');
  });
});
