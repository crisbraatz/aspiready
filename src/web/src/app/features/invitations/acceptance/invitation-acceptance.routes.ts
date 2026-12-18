import { Routes } from '@angular/router';

import { PRODUCT_NAME } from '../../../core/brand/product-name';
import {
  invitationExistingAccountGuard,
  invitationNameGuard,
  invitationNewAccountGuard,
  invitationSummaryGuard,
} from './invitation-acceptance-guard';

export const invitationAcceptanceRoutes: Routes = [
  {
    path: '',
    pathMatch: 'full',
    title: $localize`:@@invitation.pageTitle.entry:Your invitation – ${PRODUCT_NAME.display}:productName:`,
    loadComponent: () =>
      import('./invitation-entry-page/invitation-entry-page').then((m) => m.InvitationEntryPage),
  },
  {
    path: 'name',
    title: $localize`:@@invitation.pageTitle.name:Accept your invitation – ${PRODUCT_NAME.display}:productName:`,
    canActivate: [invitationSummaryGuard, invitationNewAccountGuard],
    loadComponent: () =>
      import('./accept-invitation-page/accept-invitation-page').then((m) => m.AcceptInvitationPage),
  },
  {
    path: 'join',
    title: $localize`:@@invitation.pageTitle.join:Join your organization – ${PRODUCT_NAME.display}:productName:`,
    canActivate: [invitationSummaryGuard, invitationExistingAccountGuard],
    loadComponent: () =>
      import('./join-organization-page/join-organization-page').then((m) => m.JoinOrganizationPage),
  },
  {
    path: 'passkey',
    title: $localize`:@@invitation.pageTitle.passkey:Create your passkey – ${PRODUCT_NAME.display}:productName:`,
    canActivate: [invitationSummaryGuard, invitationNewAccountGuard, invitationNameGuard],
    loadComponent: () =>
      import('./register-passkey-page/register-passkey-page').then((m) => m.RegisterPasskeyPage),
  },
  {
    path: 'recovery-key',
    title: $localize`:@@invitation.pageTitle.recoveryKey:Save your recovery key – ${PRODUCT_NAME.display}:productName:`,
    loadComponent: () =>
      import('./recovery-key-page/recovery-key-page').then((m) => m.RecoveryKeyPage),
  },
  { path: '**', redirectTo: '' },
];
