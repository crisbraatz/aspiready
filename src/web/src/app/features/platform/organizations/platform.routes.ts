import { Routes } from '@angular/router';

import { signedInGuard } from '../../../core/auth/signed-in-guard';
import { organizationSetupGuard } from '../../organizations/organization-setup-guard';

export const platformRoutes: Routes = [
  {
    path: 'organizations',
    title: $localize`:@@platform.organizations.pageTitle:Organizations (Platform admin) – aspiready`,
    canActivate: [signedInGuard, organizationSetupGuard],
    loadComponent: () =>
      import('./platform-organizations-page/platform-organizations-page').then(
        (m) => m.PlatformOrganizationsPage,
      ),
  },
  { path: '**', redirectTo: 'organizations' },
];
