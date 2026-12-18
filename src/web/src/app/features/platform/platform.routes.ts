import { Routes } from '@angular/router';

import { signedInGuard } from '../../core/auth/signed-in-guard';
import { PRODUCT_NAME } from '../../core/brand/product-name';
import { organizationSetupGuard } from '../organizations/organization-setup-guard';

export const platformRoutes: Routes = [
  {
    path: 'organizations',
    title: $localize`:@@platform.organizations.pageTitle:Organizations (Platform admin) – ${PRODUCT_NAME.display}:productName:`,
    canActivate: [signedInGuard, organizationSetupGuard],
    loadComponent: () =>
      import('./organizations/platform-organizations-page/platform-organizations-page').then(
        (m) => m.PlatformOrganizationsPage,
      ),
  },
  {
    path: 'organizations/:organizationId',
    title: $localize`:@@platform.organization.pageTitle:Organization (Platform admin) – ${PRODUCT_NAME.display}:productName:`,
    canActivate: [signedInGuard, organizationSetupGuard],
    loadComponent: () =>
      import('./organizations/platform-organization-detail-page/platform-organization-detail-page').then(
        (m) => m.PlatformOrganizationDetailPage,
      ),
  },
  {
    path: 'accounts',
    title: $localize`:@@platform.accounts.pageTitle:Accounts (Platform admin) – ${PRODUCT_NAME.display}:productName:`,
    canActivate: [signedInGuard, organizationSetupGuard],
    loadComponent: () =>
      import('./accounts/platform-accounts-page/platform-accounts-page').then(
        (m) => m.PlatformAccountsPage,
      ),
  },
  {
    path: 'accounts/:accountId',
    title: $localize`:@@platform.account.pageTitle:Account (Platform admin) – ${PRODUCT_NAME.display}:productName:`,
    canActivate: [signedInGuard, organizationSetupGuard],
    loadComponent: () =>
      import('./accounts/platform-account-detail-page/platform-account-detail-page').then(
        (m) => m.PlatformAccountDetailPage,
      ),
  },
  { path: '**', redirectTo: 'organizations' },
];
