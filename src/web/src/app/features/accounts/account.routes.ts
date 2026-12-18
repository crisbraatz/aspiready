import { Routes } from '@angular/router';

import { signedInGuard } from '../../core/auth/signed-in-guard';
import { PRODUCT_NAME } from '../../core/brand/product-name';
import { organizationSetupGuard } from '../organizations/organization-setup-guard';

export const accountRoutes: Routes = [
  {
    path: '',
    canActivate: [signedInGuard, organizationSetupGuard],
    loadComponent: () =>
      import('./account-area/account-area-page/account-area-page').then((m) => m.AccountAreaPage),
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'profile' },
      {
        path: 'profile',
        title: $localize`:@@account.profile.pageTitle:Profile – ${PRODUCT_NAME.display}:productName:`,
        loadComponent: () =>
          import('./profile/profile-page/profile-page').then((m) => m.ProfilePage),
      },
      {
        path: 'preferences',
        title: $localize`:@@account.preferences.pageTitle:Preferences – ${PRODUCT_NAME.display}:productName:`,
        loadComponent: () =>
          import('./preferences/preferences-page/preferences-page').then((m) => m.PreferencesPage),
      },
      {
        path: 'security',
        title: $localize`:@@security.pageTitle:Security – ${PRODUCT_NAME.display}:productName:`,
        loadComponent: () =>
          import('./security/security-page/security-page').then((m) => m.SecurityPage),
      },
      { path: '**', redirectTo: 'profile' },
    ],
  },
];
