import { Routes } from '@angular/router';

import { signedInGuard } from '../../../core/auth/signed-in-guard';

export const organizationConfigurationRoutes: Routes = [
  {
    path: '',
    pathMatch: 'full',
    title: $localize`:@@organization.pageTitle.configure:Set up your organization – aspiready`,
    canActivate: [signedInGuard],
    loadComponent: () =>
      import('./organization-configuration-page/organization-configuration-page').then(
        (m) => m.OrganizationConfigurationPage,
      ),
  },
];
