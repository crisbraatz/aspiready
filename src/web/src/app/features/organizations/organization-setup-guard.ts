import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';

import { Organizations } from './organizations';

export const organizationSetupGuard: CanActivateFn = async () => {
  const organizations = inject(Organizations);
  const router = inject(Router);
  const pending = await organizations.findNeedingConfiguration();

  return (
    pending === null ||
    router.createUrlTree(['/organizations', pending.organizationId, 'configure'])
  );
};
