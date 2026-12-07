import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';

import { Recovery, RecoveryStage, StateOutcome } from './recovery';

export function recoveryStageGuard(required: RecoveryStage): CanActivateFn {
  return async () => {
    const router = inject(Router);
    const stage = await inject(Recovery).ensureStage();

    return stage === required || router.createUrlTree(destinationOf(stage));
  };
}

export const recoveryTotpGuard: CanActivateFn = async () => {
  const recovery = inject(Recovery);
  const router = inject(Router);
  const stage = await recovery.ensureStage();

  if (stage !== 'session') {
    return router.createUrlTree(destinationOf(stage));
  }

  return (
    (recovery.passkeyRegistered() && recovery.totpRequired()) ||
    router.createUrlTree(destinationOf(stage))
  );
};

function destinationOf(stage: StateOutcome): string[] {
  switch (stage) {
    case 'proof':
      return ['/recovery', 'proof'];
    case 'session':
      return ['/recovery', 'session', 'passkey'];
    case 'invalid':
    case 'rateLimited':
    case 'unavailable':
    case 'error':
      return ['/recovery'];
  }
}
