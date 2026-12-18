import { Routes } from '@angular/router';

import { PRODUCT_NAME } from '../../../core/brand/product-name';
import { recoveryStageGuard, recoveryTotpGuard } from './recovery-stage-guard';

export const recoveryRoutes: Routes = [
  {
    path: '',
    pathMatch: 'full',
    title: $localize`:@@recovery.pageTitle.email:Recover your account – ${PRODUCT_NAME.display}:productName:`,
    loadComponent: () =>
      import('./recovery-email-page/recovery-email-page').then((m) => m.RecoveryEmailPage),
  },
  {
    path: 'proof',
    title: $localize`:@@recovery.pageTitle.proof:Enter your code and key – ${PRODUCT_NAME.display}:productName:`,
    canActivate: [recoveryStageGuard('proof')],
    loadComponent: () =>
      import('./recovery-proof-page/recovery-proof-page').then((m) => m.RecoveryProofPage),
  },
  {
    path: 'support',
    title: $localize`:@@recovery.pageTitle.support:Contact support – ${PRODUCT_NAME.display}:productName:`,
    loadComponent: () =>
      import('./recovery-support-page/recovery-support-page').then((m) => m.RecoverySupportPage),
  },
  {
    path: 'session/passkey',
    title: $localize`:@@recovery.pageTitle.passkey:Create a new passkey – ${PRODUCT_NAME.display}:productName:`,
    canActivate: [recoveryStageGuard('session')],
    loadComponent: () =>
      import('./recovery-passkey-page/recovery-passkey-page').then((m) => m.RecoveryPasskeyPage),
  },
  {
    path: 'session/totp',
    title: $localize`:@@recovery.pageTitle.totp:Set up two-step verification – ${PRODUCT_NAME.display}:productName:`,
    canActivate: [recoveryTotpGuard],
    loadComponent: () =>
      import('./recovery-totp-page/recovery-totp-page').then((m) => m.RecoveryTotpPage),
  },
  {
    path: 'session/key',
    title: $localize`:@@recovery.pageTitle.key:Save your new recovery key – ${PRODUCT_NAME.display}:productName:`,
    loadComponent: () =>
      import('./recovery-key-step-page/recovery-key-step-page').then((m) => m.RecoveryKeyStepPage),
  },
  {
    path: 'session/done',
    title: $localize`:@@recovery.pageTitle.done:You're back in – ${PRODUCT_NAME.display}:productName:`,
    loadComponent: () =>
      import('./recovery-done-page/recovery-done-page').then((m) => m.RecoveryDonePage),
  },
  { path: '**', redirectTo: '' },
];
