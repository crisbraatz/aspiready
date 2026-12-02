import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';

import { InvitationAcceptance } from './invitation-acceptance';

export const invitationSummaryGuard: CanActivateFn = async () => {
  const acceptance = inject(InvitationAcceptance);
  const router = inject(Router);

  return (await acceptance.ensureSummary()) || router.createUrlTree(['/invitation']);
};

export const invitationNameGuard: CanActivateFn = () => {
  const acceptance = inject(InvitationAcceptance);
  const router = inject(Router);

  return acceptance.name() !== '' || router.createUrlTree(['/invitation', 'name']);
};
