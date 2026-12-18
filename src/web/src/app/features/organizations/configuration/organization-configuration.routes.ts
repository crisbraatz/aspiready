import { Routes } from '@angular/router';

import { signedInGuard } from '../../../core/auth/signed-in-guard';
import { PRODUCT_NAME } from '../../../core/brand/product-name';

export const organizationConfigurationRoutes: Routes = [
  {
    path: '',
    pathMatch: 'full',
    title: $localize`:@@organization.pageTitle.configure:Set up your organization – ${PRODUCT_NAME.display}:productName:`,
    canActivate: [signedInGuard],
    loadComponent: () =>
      import('./organization-configuration-page/organization-configuration-page').then(
        (m) => m.OrganizationConfigurationPage,
      ),
  },
];
