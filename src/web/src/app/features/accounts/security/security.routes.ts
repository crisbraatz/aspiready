import { Routes } from '@angular/router';

import { signedInGuard } from '../../../core/auth/signed-in-guard';
import { organizationSetupGuard } from '../../organizations/organization-setup-guard';

export const securityRoutes: Routes = [
  {
    path: 'security',
    title: $localize`:@@security.pageTitle:Security – aspiready`,
    canActivate: [signedInGuard, organizationSetupGuard],
    loadComponent: () => import('./security-page/security-page').then((m) => m.SecurityPage),
  },
  { path: '**', redirectTo: 'security' },
];
