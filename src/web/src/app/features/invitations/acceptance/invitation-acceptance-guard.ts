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

export const invitationNewAccountGuard: CanActivateFn = async () => {
  const acceptance = inject(InvitationAcceptance);
  const router = inject(Router);

  await acceptance.ensureSummary();

  return !acceptance.existingAccount() || router.createUrlTree(['/invitation', 'join']);
};

export const invitationExistingAccountGuard: CanActivateFn = async () => {
  const acceptance = inject(InvitationAcceptance);
  const router = inject(Router);

  await acceptance.ensureSummary();

  return acceptance.existingAccount() || router.createUrlTree(['/invitation', 'name']);
};
