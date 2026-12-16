import { Routes } from '@angular/router';

export const routes: Routes = [
  {
    path: '',
    pathMatch: 'full',
    loadChildren: () => import('./features/landing/landing.routes').then((m) => m.landingRoutes),
  },
  {
    path: 'sign-in',
    loadChildren: () =>
      import('./features/accounts/sign-in/sign-in.routes').then((m) => m.signInRoutes),
  },
  {
    path: 'platform',
    loadComponent: () => import('./core/layout/admin-shell/admin-shell').then((m) => m.AdminShell),
    loadChildren: () => import('./features/platform/platform.routes').then((m) => m.platformRoutes),
  },
  {
    path: 'recovery',
    loadChildren: () =>
      import('./features/accounts/recovery/recovery.routes').then((m) => m.recoveryRoutes),
  },
  {
    path: 'invitation',
    loadChildren: () =>
      import('./features/invitations/acceptance/invitation-acceptance.routes').then(
        (m) => m.invitationAcceptanceRoutes,
      ),
  },
  {
    path: 'organizations/:organizationId/configure',
    loadChildren: () =>
      import('./features/organizations/configuration/organization-configuration.routes').then(
        (m) => m.organizationConfigurationRoutes,
      ),
  },
  {
    path: '',
    loadComponent: () => import('./core/layout/app-shell/app-shell').then((m) => m.AppShell),
    children: [
      {
        path: 'organizations',
        loadChildren: () =>
          import('./features/organizations/organizations.routes').then(
            (m) => m.organizationsRoutes,
          ),
      },
      {
        path: 'account',
        loadChildren: () =>
          import('./features/accounts/account.routes').then((m) => m.accountRoutes),
      },
    ],
  },
  { path: '**', redirectTo: '' },
];
