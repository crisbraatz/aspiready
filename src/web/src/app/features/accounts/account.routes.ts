import { Routes } from '@angular/router';

import { signedInGuard } from '../../core/auth/signed-in-guard';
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
        title: $localize`:@@account.profile.pageTitle:Profile – aspiready`,
        loadComponent: () =>
          import('./profile/profile-page/profile-page').then((m) => m.ProfilePage),
      },
      {
        path: 'preferences',
        title: $localize`:@@account.preferences.pageTitle:Preferences – aspiready`,
        loadComponent: () =>
          import('./preferences/preferences-page/preferences-page').then((m) => m.PreferencesPage),
      },
      {
        path: 'security',
        title: $localize`:@@security.pageTitle:Security – aspiready`,
        loadComponent: () =>
          import('./security/security-page/security-page').then((m) => m.SecurityPage),
      },
      { path: '**', redirectTo: 'profile' },
    ],
  },
];
